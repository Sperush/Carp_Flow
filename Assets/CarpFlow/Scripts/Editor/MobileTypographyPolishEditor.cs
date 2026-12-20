using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// One-time safe mobile readability pass for TMP font sizes, auto-size min floors,
    /// and compact pill/badge/frame RectTransforms across CarpFlow V4 scenes and UI prefabs.
    /// </summary>
    [InitializeOnLoad]
    public static class MobileTypographyPolishEditor
    {
        private const string AppliedPrefKey = "CarpFlow.MobileTypographyPolishV1Applied";
        private static readonly string[] ScenePaths =
        {
            "Assets/CarpFlow/Scenes/CarpFlow_Main_V4.unity",
            "Assets/CarpFlow/Scenes/CarpFlow_Loading_V4.unity",
        };
        private static readonly string[] PrefabPaths =
        {
            "Assets/CarpFlow/Prefabs/UI/ChestRewardSlot.prefab",
            "Assets/CarpFlow/Prefabs/UI/Slot_0.prefab",
        };

        private static readonly string[] CompactFrameTokens =
        {
            "Pill", "Badge", "Chip", "Tag", "Bar", "Track",
            "TimerSub", "Tier", "Tab_", "Legend", "Glow", "RateBg", "ActionPill",
        };

        private static readonly string[] EqualWidthRowTokens =
        {
            "TabBar", "ShopTabs", "CollectionTabs", "ModeSwitcher", "LinksRow",
        };

        private struct Stats
        {
            public int UpgradedSmall;
            public int RaisedMinOnly;
            public int ResizedTextRects;
            public int ResizedFrames;
            public int TargetedTweaks;
            public int RemainingUnder20;
        }

        static MobileTypographyPolishEditor()
        {
            if (EditorPrefs.GetBool(AppliedPrefKey, false))
                return;

            EditorApplication.delayCall += TryRunDeferred;
        }

        private static void TryRunDeferred()
        {
            if (EditorPrefs.GetBool(AppliedPrefKey, false))
                return;

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryRunDeferred;
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
                EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
                return;
            }

            ApplyAll(saveAssets: true);
            EditorPrefs.SetBool(AppliedPrefKey, true);
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode)
                return;

            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            if (!EditorPrefs.GetBool(AppliedPrefKey, false))
            {
                EditorApplication.delayCall += TryRunDeferred;
            }
        }

        [MenuItem("Tools/CarpFlow/Apply Mobile Readability Font & Frame Pass")]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[MobileTypographyPolish] Exit Play Mode before running this pass.");
                return;
            }

            ApplyAll(saveAssets: true);
            EditorPrefs.SetBool(AppliedPrefKey, true);
        }

        public static void ApplyAll(bool saveAssets)
        {
            var stats = new Stats();

            for (int i = 0; i < ScenePaths.Length; i++)
            {
                ProcessScene(ScenePaths[i], ref stats, saveAssets);
            }

            for (int i = 0; i < PrefabPaths.Length; i++)
            {
                ProcessPrefab(PrefabPaths[i], ref stats, saveAssets);
            }

            if (saveAssets)
            {
                AssetDatabase.SaveAssets();
            }

            Debug.Log(
                $"[MobileTypographyPolish] Done! UpgradedSmall={stats.UpgradedSmall}, " +
                $"RaisedMinOnly={stats.RaisedMinOnly}, ResizedTextRects={stats.ResizedTextRects}, " +
                $"ResizedFrames={stats.ResizedFrames}, TargetedTweaks={stats.TargetedTweaks}, " +
                $"RemainingUnder20={stats.RemainingUnder20}");
        }

        private static void ProcessScene(string scenePath, ref Stats stats, bool saveAssets)
        {
            Scene openScene = SceneManager.GetSceneByPath(scenePath);
            bool openedByUs = false;
            if (!openScene.IsValid() || !openScene.isLoaded)
            {
                if (!System.IO.File.Exists(scenePath)) return;
                openScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                openedByUs = true;
            }

            bool dirty = ProcessRoots(openScene.GetRootGameObjects(), ref stats);
            if (dirty && saveAssets)
            {
                EditorSceneManager.MarkSceneDirty(openScene);
                EditorSceneManager.SaveScene(openScene);
            }

            if (openedByUs)
            {
                EditorSceneManager.CloseScene(openScene, removeScene: true);
            }
        }

        private static void ProcessPrefab(string prefabPath, ref Stats stats, bool saveAssets)
        {
            if (!System.IO.File.Exists(prefabPath)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                bool dirty = ProcessRoots(new[] { root }, ref stats);
                if (dirty && saveAssets)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static bool ProcessRoots(GameObject[] roots, ref Stats stats)
        {
            bool anyDirty = false;
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null) continue;
                var tmps = roots[r].GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    var tmp = tmps[i];
                    if (tmp == null) continue;
                    string path = GetPath(tmp.transform);
                    if (path.Contains("CheatPanelPopup"))
                        continue;

                    if (ApplyGenericTmpRule(tmp, ref stats))
                        anyDirty = true;
                }

                var transforms = roots[r].GetComponentsInChildren<RectTransform>(true);
                for (int i = 0; i < transforms.Length; i++)
                {
                    var rt = transforms[i];
                    if (rt == null) continue;
                    string path = GetPath(rt);
                    if (path.Contains("CheatPanelPopup"))
                        continue;

                    if (ApplyTargetedHotspot(rt, path, ref stats))
                        anyDirty = true;
                }

                // Count remaining player-facing TMPs with effective max size < 20
                for (int i = 0; i < tmps.Length; i++)
                {
                    var tmp = tmps[i];
                    if (tmp == null) continue;
                    string path = GetPath(tmp.transform);
                    if (path.Contains("CheatPanelPopup"))
                        continue;
                    float eff = tmp.enableAutoSizing
                        ? (tmp.fontSizeMax > 0f ? tmp.fontSizeMax : tmp.fontSize)
                        : tmp.fontSize;
                    if (eff < 20f)
                        stats.RemainingUnder20++;
                }
            }
            return anyDirty;
        }

        private static bool ApplyGenericTmpRule(TextMeshProUGUI tmp, ref Stats stats)
        {
            float eff = tmp.enableAutoSizing
                ? (tmp.fontSizeMax > 0f ? tmp.fontSizeMax : tmp.fontSize)
                : tmp.fontSize;

            if (eff >= 26f)
            {
                if (tmp.enableAutoSizing && tmp.fontSizeMin < 18f)
                {
                    float newMinLarge = Mathf.Min(eff - 2f, Mathf.Clamp(Mathf.Round(eff * 0.65f), 18f, 22f));
                    if (newMinLarge > tmp.fontSizeMin + 0.05f)
                    {
                        tmp.fontSizeMin = newMinLarge;
                        EditorUtility.SetDirty(tmp);
                        stats.RaisedMinOnly++;
                        return true;
                    }
                }
                return false;
            }

            float newMax;
            float newMin;
            if (eff < 18f)
            {
                newMax = Mathf.Clamp(Mathf.Round(eff + 6f), 21f, 23f);
                newMin = 16f;
            }
            else if (eff < 21f)
            {
                newMax = Mathf.Clamp(Mathf.Round(eff + 5f), 24f, 25f);
                newMin = 17f;
            }
            else if (eff < 24f)
            {
                newMax = Mathf.Clamp(Mathf.Round(eff + 4f), 26f, 27.5f);
                newMin = 18f;
            }
            else
            {
                newMax = Mathf.Clamp(Mathf.Round(eff + 3f), 28f, 29f);
                newMin = 19f;
            }

            bool dirty = false;
            var rt = tmp.rectTransform;
            var parentRt = rt.parent as RectTransform;
            bool parentHasHlg = parentRt != null && parentRt.GetComponent<HorizontalLayoutGroup>() != null;
            bool stretchX = !Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x);
            bool stretchY = !Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y);

            tmp.fontSize = newMax;
            tmp.fontSizeMax = newMax;
            tmp.fontSizeMin = Mathf.Min(newMin, newMax - 1f);

            bool isHlgAutoWidth = parentHasHlg && !stretchX && rt.sizeDelta.x <= 1f;
            if (!isHlgAutoWidth)
            {
                tmp.enableAutoSizing = true;
            }
            EditorUtility.SetDirty(tmp);
            stats.UpgradedSmall++;
            dirty = true;

            // Safe Text RectTransform adjustments
            bool rectChanged = false;
            if (stretchX)
            {
                bool isSymmetricX = Mathf.Abs(rt.offsetMin.x + rt.offsetMax.x) <= 6f;
                if (isSymmetricX && rt.offsetMin.x > 8f)
                {
                    rt.offsetMin = new Vector2(8f, rt.offsetMin.y);
                    rt.offsetMax = new Vector2(-8f, rt.offsetMax.y);
                    rectChanged = true;
                }
            }
            else if (rt.sizeDelta.x > 1f && !parentHasHlg && rt.sizeDelta.x < 160f)
            {
                float addW = Mathf.Min(18f, Mathf.Ceil((newMax - eff) * 3.5f));
                float maxW = (parentRt != null && parentRt.rect.width > 40f)
                    ? parentRt.rect.width - 8f
                    : rt.sizeDelta.x + addW;
                float targetW = Mathf.Max(rt.sizeDelta.x, Mathf.Min(rt.sizeDelta.x + addW, maxW));
                if (targetW > rt.sizeDelta.x + 0.1f)
                {
                    rt.sizeDelta = new Vector2(targetW, rt.sizeDelta.y);
                    rectChanged = true;
                }
            }

            if (stretchY)
            {
                bool isSymmetricY = Mathf.Abs(rt.offsetMin.y + rt.offsetMax.y) <= 4f;
                if (isSymmetricY && rt.offsetMin.y > 4f)
                {
                    rt.offsetMin = new Vector2(rt.offsetMin.x, 4f);
                    rt.offsetMax = new Vector2(rt.offsetMax.x, -4f);
                    rectChanged = true;
                }
            }
            else
            {
                float targetH;
                if (rt.sizeDelta.y < 54f)
                    targetH = Mathf.Max(rt.sizeDelta.y, Mathf.Ceil(newMax * 1.42f));
                else
                    targetH = rt.sizeDelta.y + Mathf.Min(12f, Mathf.Ceil((newMax - eff) * 2.2f));

                if (targetH > rt.sizeDelta.y + 0.1f)
                {
                    rt.sizeDelta = new Vector2(rt.sizeDelta.x, targetH);
                    rectChanged = true;
                }
            }

            if (rectChanged)
            {
                EditorUtility.SetDirty(rt);
                stats.ResizedTextRects++;
            }

            // Safe compact parent frame/pill/badge expansion
            if (TryExpandCompactParentFrame(parentRt, eff, newMax))
            {
                stats.ResizedFrames++;
            }

            return dirty;
        }

        private static bool TryExpandCompactParentFrame(RectTransform parentRt, float oldEff, float newMax)
        {
            if (parentRt == null) return false;
            var grandParentRt = parentRt.parent as RectTransform;
            if (grandParentRt != null && grandParentRt.GetComponent<GridLayoutGroup>() != null)
                return false;

            if (!NameContainsAny(parentRt.name, CompactFrameTokens))
                return false;

            bool pStretchX = !Mathf.Approximately(parentRt.anchorMin.x, parentRt.anchorMax.x);
            bool pStretchY = !Mathf.Approximately(parentRt.anchorMin.y, parentRt.anchorMax.y);

            if (!pStretchY && parentRt.sizeDelta.y > 68f) return false;
            if (!pStretchX && parentRt.sizeDelta.x > 360f) return false;

            // Skip square icon/avatar badges >= 56x56 (e.g. LevelBadge 64x64)
            if (!pStretchX && !pStretchY &&
                parentRt.sizeDelta.x >= 56f && parentRt.sizeDelta.y >= 56f &&
                Mathf.Abs(parentRt.sizeDelta.x - parentRt.sizeDelta.y) <= 6f)
                return false;

            bool changed = false;
            Vector2 sd = parentRt.sizeDelta;
            var le = parentRt.GetComponent<LayoutElement>();

            if (!pStretchY)
            {
                float targetH = Mathf.Min(sd.y + 8f, Mathf.Max(sd.y, Mathf.Ceil(newMax * 1.62f)));
                if (targetH > sd.y + 0.1f)
                {
                    sd.y = targetH;
                    changed = true;
                    if (le != null)
                    {
                        bool leChanged = false;
                        if (le.minHeight > 0f && le.minHeight < targetH) { le.minHeight = targetH; leChanged = true; }
                        if (le.preferredHeight > 0f && le.preferredHeight < targetH) { le.preferredHeight = targetH; leChanged = true; }
                        if (leChanged) EditorUtility.SetDirty(le);
                    }
                }
            }

            bool inEqualRow = grandParentRt != null && NameContainsAny(grandParentRt.name, EqualWidthRowTokens);
            if (!pStretchX && !inEqualRow && sd.x < 280f)
            {
                float deltaW = Mathf.Min(20f, Mathf.Ceil((newMax - oldEff) * 3.5f));
                float maxParentW = sd.x + deltaW;
                if (grandParentRt != null)
                {
                    bool gpStretchX = !Mathf.Approximately(grandParentRt.anchorMin.x, grandParentRt.anchorMax.x);
                    if (!gpStretchX && grandParentRt.sizeDelta.x > 40f)
                        maxParentW = Mathf.Min(maxParentW, grandParentRt.sizeDelta.x - 12f);
                }
                float targetW = Mathf.Max(sd.x, maxParentW);
                if (targetW > sd.x + 0.1f)
                {
                    sd.x = targetW;
                    changed = true;
                    if (le != null)
                    {
                        bool leChanged = false;
                        if (le.minWidth > 0f && le.minWidth < targetW) { le.minWidth = targetW; leChanged = true; }
                        if (le.preferredWidth > 0f && le.preferredWidth < targetW) { le.preferredWidth = targetW; leChanged = true; }
                        if (leChanged) EditorUtility.SetDirty(le);
                    }
                }
            }

            if (changed)
            {
                parentRt.sizeDelta = sd;
                EditorUtility.SetDirty(parentRt);
            }
            return changed;
        }

        private static bool ApplyTargetedHotspot(RectTransform rt, string path, ref Stats stats)
        {
            bool changed = false;

            if (path.EndsWith("GameHUD/TopLayout/DifficultBanner/DifficultyTag", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, 136f, 38f);
                changed |= EnsureChildLabelAuto(rt, "Label", 16f, 23f);
            }
            else if (path.EndsWith("GameHUD/TopLayout/DifficultBanner/TimeStarBar/TimerText", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, 104f, 38f);
                changed |= EnsureTmpAuto(rt.GetComponent<TextMeshProUGUI>(), 18f, 28f);
            }
            else if (path.EndsWith("HomeContent/RightSideBadges/LimitedPackBadge/TitlePill", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, 166f, 40f);
                changed |= EnsureChildLabelAuto(rt, "Label", 15f, 21f);
            }
            else if (path.EndsWith("HomeContent/TopBar/HeartPill/TimerSub", StringComparison.Ordinal) ||
                     path.EndsWith("CurrencyView/HeartPill/TimerSub", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, 112f, 36f);
                changed |= EnsureChildLabelAuto(rt, "Label", 15f, 23f);
            }
            else if (path.EndsWith("MapContent/MapModeSwitcher/ChallengeTab/BxhTag", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, 82f, 36f);
                changed |= EnsureChildLabelAuto(rt, "Label", 15f, 22f);
            }
            else if (path.EndsWith("CardTemplate/MythicBadge", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, 94f, 35f);
                changed |= EnsureChildLabelAuto(rt, "Label", 15f, 22f);
            }
            else if (path.Contains("DragonLeagueContent/") && path.EndsWith("/YouBadge", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, 84f, 38f);
                changed |= EnsureChildLabelAuto(rt, "Label", 16f, 23f);
            }
            else if (path.EndsWith("DragonLeagueContent/PinnedMyRankDock/MyRankCard_Outside/GapHintPill", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, 316f, 48f);
                var tgt = rt.Find("GapTargetText") as RectTransform;
                var delta = rt.Find("GapDeltaText") as RectTransform;
                if (tgt != null) changed |= EnsureMinSizeDelta(tgt, 128f, -1f);
                if (delta != null) changed |= EnsureMinSizeDelta(delta, 72f, -1f);
            }
            else if (path.EndsWith("ChestRewardSlot/RateBg", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, -1f, 36f);
                changed |= EnsureChildLabelAuto(rt, "Rate", 18f, 28f);
            }
            else if (path.EndsWith("Slot_0/Rate", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, -1f, 34f);
                changed |= EnsureTmpAuto(rt.GetComponent<TextMeshProUGUI>(), 17f, 26f);
            }
            else if (path.EndsWith("Slot_0/Amount", StringComparison.Ordinal))
            {
                changed |= EnsureMinSizeDelta(rt, -1f, 40f);
                changed |= EnsureTmpAuto(rt.GetComponent<TextMeshProUGUI>(), 19f, 30f);
            }

            if (changed) stats.TargetedTweaks++;
            return changed;
        }

        private static bool EnsureMinSizeDelta(RectTransform rt, float minW, float minH)
        {
            if (rt == null) return false;
            bool stretchX = !Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x);
            bool stretchY = !Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y);
            Vector2 sd = rt.sizeDelta;
            bool changed = false;

            if (!stretchX && minW > 0f && sd.x < minW)
            {
                sd.x = minW;
                changed = true;
            }
            if (!stretchY && minH > 0f && sd.y < minH)
            {
                sd.y = minH;
                changed = true;
            }
            if (changed)
            {
                rt.sizeDelta = sd;
                EditorUtility.SetDirty(rt);
            }
            return changed;
        }

        private static bool EnsureChildLabelAuto(RectTransform parentRt, string childName, float minSize, float maxSize)
        {
            var child = parentRt.Find(childName);
            if (child == null) return false;
            return EnsureTmpAuto(child.GetComponent<TextMeshProUGUI>(), minSize, maxSize);
        }

        private static bool EnsureTmpAuto(TextMeshProUGUI tmp, float minSize, float maxSize)
        {
            if (tmp == null) return false;
            bool changed = false;
            if (!tmp.enableAutoSizing) { tmp.enableAutoSizing = true; changed = true; }
            if (tmp.fontSizeMin < minSize - 0.05f) { tmp.fontSizeMin = minSize; changed = true; }
            if (tmp.fontSizeMax < maxSize - 0.05f) { tmp.fontSizeMax = maxSize; changed = true; }
            if (tmp.fontSize < maxSize - 0.05f) { tmp.fontSize = maxSize; changed = true; }
            if (changed) EditorUtility.SetDirty(tmp);
            return changed;
        }

        private static bool NameContainsAny(string name, string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                if (name.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static string GetPath(Transform t)
        {
            string p = t.name;
            Transform cur = t.parent;
            while (cur != null)
            {
                p = cur.name + "/" + p;
                cur = cur.parent;
            }
            return p;
        }
    }
}
