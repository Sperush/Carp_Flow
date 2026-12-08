using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.RemoteConfig;
using UnityEngine;

namespace CarpFlow.Analytics
{
    /// <summary>
    /// Compact, versioned text format for one level attempt, designed to fit Firebase limits
    /// (string params &lt;= 100 chars, &lt;= 25 params per event) and to be replayed later.
    ///
    /// Token list separated by ',' — each token = &lt;dt&gt;&lt;code&gt;&lt;arg&gt;
    ///   dt   : centiseconds of GAME time (scaled, pauses excluded) since the previous token
    ///   L2   : tapped lane 2 and a fish was released
    ///   X2k  : tapped lane 2 but rejected (k = locked by bamboo, f = pond full, e = empty / head not ready)
    ///   B1   : booster started (BoosterId value)
    ///   Ts0 / Tp3 : booster target (s = task slot index, p = pond fish index)
    ///   A1 / C1   : booster applied / cancelled
    ///   R    : revive (Play On)
    ///   S2 / S1   : game speed changed to x2 / x1 (initial speed is the 'spd' header param)
    ///   P    : game paused (settings / any pausing popup, app in background)
    ///   G12  : game resumed after 12 real seconds of pause
    ///   UGameHUD.SettingsButton : a UI button was clicked during the attempt (screen.button)
    ///   W / F / Q : win / fail / quit (end of attempt)
    /// Example: "120L0,35L2,80X1f,210B1,40Tp3,5A1,300W"
    /// </summary>
    public static class ActionLogFormat
    {
        public const int Version = 2;

        public enum Kind { Tap, TapRejected, BoosterStart, BoosterTarget, BoosterApplied, BoosterCancelled, Revive, Win, Fail, Quit, Speed, Pause, Resume, UiClick }

        public struct Action
        {
            public float time;   // seconds of game time since attempt start
            public Kind kind;
            public int value;    // lane / booster id / target index
            public char detail;  // reject reason ('k','f','e') or target type ('s','p')
            public string text;  // UI click "screen.button"
            public override string ToString() => $"{time:0.00}s {kind} {value} {detail}{text}";
        }

        public static string Token(int dtCentis, char code, string arg = null) =>
            dtCentis.ToString(CultureInfo.InvariantCulture) + code + arg;

        /// <summary>Decodes the concatenated d0..dN params of every part of one attempt (join them in order first).</summary>
        public static List<Action> Parse(string data)
        {
            var list = new List<Action>();
            if (string.IsNullOrEmpty(data)) return list;
            int t = 0;
            foreach (var raw in data.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int i = 0;
                while (i < raw.Length && char.IsDigit(raw[i])) i++;
                if (i == 0 || i >= raw.Length) continue;
                t += int.Parse(raw.Substring(0, i), CultureInfo.InvariantCulture);
                char code = raw[i];
                string arg = raw.Substring(i + 1);
                var a = new Action { time = t / 100f };
                switch (code)
                {
                    case 'L': a.kind = Kind.Tap; a.value = Num(arg); break;
                    case 'X': a.kind = Kind.TapRejected; a.value = Num(arg.TrimEnd('k', 'f', 'e')); a.detail = arg.Length > 0 ? arg[arg.Length - 1] : ' '; break;
                    case 'B': a.kind = Kind.BoosterStart; a.value = Num(arg); break;
                    case 'T': a.kind = Kind.BoosterTarget; a.detail = arg.Length > 0 ? arg[0] : ' '; a.value = Num(arg.Length > 1 ? arg.Substring(1) : ""); break;
                    case 'A': a.kind = Kind.BoosterApplied; a.value = Num(arg); break;
                    case 'C': a.kind = Kind.BoosterCancelled; a.value = Num(arg); break;
                    case 'R': a.kind = Kind.Revive; break;
                    case 'W': a.kind = Kind.Win; break;
                    case 'F': a.kind = Kind.Fail; break;
                    case 'Q': a.kind = Kind.Quit; break;
                    case 'S': a.kind = Kind.Speed; a.value = Num(arg); break;
                    case 'P': a.kind = Kind.Pause; break;
                    case 'G': a.kind = Kind.Resume; a.value = Num(arg); break;
                    case 'U': a.kind = Kind.UiClick; a.text = arg; break;
                    default: continue;
                }
                list.Add(a);
            }
            return list;
        }

        private static int Num(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : -1;

        /// <summary>Keeps only [A-Za-z0-9_.] (',' and digits-first would break parsing) and caps the length.</summary>
        public static string SafeName(string s, int max = 32)
        {
            if (string.IsNullOrEmpty(s)) return "_";
            var sb = new StringBuilder(Math.Min(s.Length, max));
            foreach (char c in s)
            {
                if (sb.Length >= max) break;
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '.') sb.Append(c);
            }
            return sb.Length > 0 ? sb.ToString() : "_";
        }

        /// <summary>Short stable hash of the level content, so a replay can detect that the level was edited since.</summary>
        public static string LevelHash(LevelDefinition def)
        {
            if (def == null) return "0";
            string json = JsonUtility.ToJson(def);
            uint h = 2166136261;
            foreach (char c in json) { h ^= c; h *= 16777619; }
            return h.ToString("x8");
        }
    }
}
