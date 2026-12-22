using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.RemoteConfig
{
    /// <summary>
    /// Resolves server-delivered <c>CF1...</c> Level Codes from Firebase Remote Config for both main progression
    /// levels (<see cref="RemoteKeys.LevelCodeOverrides"/>) and Weekly Challenge stages (<see cref="RemoteKeys.ChallengeLevelCodes"/>).
    /// Results are parsed once per raw Remote Config string and cached until the string changes.
    /// </summary>
    public static class LevelCodeRemoteResolver
    {
        private static string _cachedMainRaw;
        private static readonly Dictionary<int, string> _mainCodes = new();
        private static readonly Dictionary<int, LevelDefinition> _mainDefs = new();
        private static readonly HashSet<int> _mainInvalid = new();

        private static string _cachedChallengeRaw;
        private static readonly Dictionary<int, string> _challengeCodes = new();
        private static readonly Dictionary<int, LevelDefinition> _challengeDefs = new();
        private static readonly HashSet<int> _challengeInvalid = new();

        public static int MainOverrideCount
        {
            get
            {
                string raw = RemoteKeys.LevelCodeOverrides.Value ?? string.Empty;
                if (!string.Equals(raw, _cachedMainRaw, StringComparison.Ordinal))
                {
                    bool seq = !raw.Contains(":") && !raw.Contains("=");
                    RebuildMap(raw, _mainCodes, _mainDefs, _mainInvalid, ref _cachedMainRaw, sequentialStartsAtOne: seq);
                }
                return _mainCodes.Count;
            }
        }

        public static bool HasAnyMainOverride => MainOverrideCount > 0;

        public static bool TryGetLevelOverride(int levelNumber, out LevelDefinition def)
        {
            def = null;
            if (levelNumber < 1) return false;

            string raw = RemoteKeys.LevelCodeOverrides.Value ?? string.Empty;
            if (!string.Equals(raw, _cachedMainRaw, StringComparison.Ordinal))
            {
                bool seq = !raw.Contains(":") && !raw.Contains("=");
                RebuildMap(raw, _mainCodes, _mainDefs, _mainInvalid, ref _cachedMainRaw, sequentialStartsAtOne: seq);
            }

            if (_mainDefs.TryGetValue(levelNumber, out var cached) && cached != null)
            {
                def = cached;
                return true;
            }

            if (_mainInvalid.Contains(levelNumber) || !_mainCodes.TryGetValue(levelNumber, out string code) || string.IsNullOrEmpty(code))
                return false;

            if (!LevelCodeCodec.TryDecodeToDefinition(code, out var decodedDef, out string err, levelNumberOverride: levelNumber))
            {
                _mainInvalid.Add(levelNumber);
                Debug.LogWarning($"[LevelCodeRemoteResolver] Invalid level_code_overrides for Lv.{levelNumber}: {err}");
                return false;
            }

            decodedDef.name = $"Level_{levelNumber:000}_remote";
            _mainDefs[levelNumber] = decodedDef;
            def = decodedDef;
            return true;
        }

        public static bool TryGetChallengeOverride(int stage, out LevelDefinition def)
        {
            def = null;
            if (stage < 1) return false;

            string raw = RemoteKeys.ChallengeLevelCodes.Value ?? string.Empty;
            if (!string.Equals(raw, _cachedChallengeRaw, StringComparison.Ordinal))
            {
                RebuildMap(raw, _challengeCodes, _challengeDefs, _challengeInvalid, ref _cachedChallengeRaw, sequentialStartsAtOne: true);
            }

            if (_challengeDefs.TryGetValue(stage, out var cached) && cached != null)
            {
                def = cached;
                return true;
            }

            if (_challengeInvalid.Contains(stage) || !_challengeCodes.TryGetValue(stage, out string code) || string.IsNullOrEmpty(code))
                return false;

            if (!LevelCodeCodec.TryDecodeToDefinition(code, out var decodedDef, out string err, levelNumberOverride: stage))
            {
                _challengeInvalid.Add(stage);
                Debug.LogWarning($"[LevelCodeRemoteResolver] Invalid challenge_level_codes for Stage {stage}: {err}");
                return false;
            }

            decodedDef.name = $"Challenge_Stage{stage}_remote";
            _challengeDefs[stage] = decodedDef;
            def = decodedDef;
            return true;
        }

        public static void ClearCache()
        {
            DestroyCachedDefs(_mainDefs);
            _mainCodes.Clear();
            _mainInvalid.Clear();
            _cachedMainRaw = null;

            DestroyCachedDefs(_challengeDefs);
            _challengeCodes.Clear();
            _challengeInvalid.Clear();
            _cachedChallengeRaw = null;
        }

        private static void RebuildMap(
            string raw,
            Dictionary<int, string> codeMap,
            Dictionary<int, LevelDefinition> defCache,
            HashSet<int> invalidSet,
            ref string cachedRaw,
            bool sequentialStartsAtOne)
        {
            DestroyCachedDefs(defCache);
            codeMap.Clear();
            invalidSet.Clear();
            cachedRaw = raw;

            if (string.IsNullOrWhiteSpace(raw)) return;
            ParseEntries(raw, codeMap, sequentialStartsAtOne);
        }

        /// <summary>
        /// Supports compact JSON object (<c>{"10":"CF1..."}</c>), <c>key:code</c> / <c>key=code</c> pairs,
        /// and (for sequential lists like Challenge stages) bare comma/newline-separated <c>CF1...</c> entries.
        /// </summary>
        public static void ParseEntries(string raw, Dictionary<int, string> output, bool sequentialStartsAtOne)
        {
            if (output == null || string.IsNullOrWhiteSpace(raw)) return;
            string trimmed = raw.Trim();

            if (trimmed.StartsWith("{", StringComparison.Ordinal) && trimmed.EndsWith("}", StringComparison.Ordinal))
                trimmed = trimmed.Substring(1, trimmed.Length - 2);

            string[] tokens = trimmed.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.None);
            int seqIndex = 1;
            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i].Trim();
                if (string.IsNullOrEmpty(tok))
                {
                    if (sequentialStartsAtOne) seqIndex++;
                    continue;
                }

                int sep = tok.IndexOf(':');
                if (sep < 0) sep = tok.IndexOf('=');

                if (sep > 0)
                {
                    string keyStr = tok.Substring(0, sep).Trim().Trim('"', '\'');
                    string valStr = tok.Substring(sep + 1).Trim().Trim('"', '\'');
                    if (int.TryParse(keyStr, out int lv) && lv > 0 && !string.IsNullOrEmpty(valStr))
                        output[lv] = valStr;
                }
                else if (sequentialStartsAtOne)
                {
                    string valStr = tok.Trim('"', '\'');
                    if (!string.IsNullOrEmpty(valStr))
                        output[seqIndex] = valStr;
                    seqIndex++;
                }
            }
        }

        private static void DestroyCachedDefs(Dictionary<int, LevelDefinition> cache)
        {
            foreach (var kv in cache)
            {
                if (kv.Value == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(kv.Value);
                else UnityEngine.Object.DestroyImmediate(kv.Value);
            }
            cache.Clear();
        }
    }
}
