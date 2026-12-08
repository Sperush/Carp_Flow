using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow
{
    /// <summary>
    /// Central registry of all visual themes available in the game.
    /// Supports easy add/edit/remove in Inspector or via CarpFlow/Theme/Theme Manager.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Theme/Theme Catalog", fileName = "ThemeCatalog")]
    public class ThemeCatalog : ScriptableObject
    {
        public string defaultThemeId = "default";
        [Tooltip("When true, runtime always uses defaultThemeId from this Config catalog instead of PlayerData.themeId (used while in-game theme switcher is disabled).")]
        public bool forceCatalogDefaultAtRuntime = false;
        public List<ThemeDefinition> themes = new();

        public ThemeDefinition Get(string id)
        {
            if (themes == null || themes.Count == 0) return null;

            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < themes.Count; i++)
                {
                    var t = themes[i];
                    if (t != null && string.Equals(t.themeId, id, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }

            if (!string.IsNullOrEmpty(defaultThemeId))
            {
                for (int i = 0; i < themes.Count; i++)
                {
                    var t = themes[i];
                    if (t != null && string.Equals(t.themeId, defaultThemeId, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }

            for (int i = 0; i < themes.Count; i++)
            {
                if (themes[i] != null) return themes[i];
            }
            return null;
        }

        public int IndexOf(string id)
        {
            if (themes == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < themes.Count; i++)
            {
                var t = themes[i];
                if (t != null && string.Equals(t.themeId, id, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        public ThemeDefinition GetNext(string currentId)
        {
            if (themes == null || themes.Count == 0) return null;
            int idx = IndexOf(currentId);
            for (int step = 1; step <= themes.Count; step++)
            {
                int candidateIdx = (idx + step + themes.Count) % themes.Count;
                if (themes[candidateIdx] != null) return themes[candidateIdx];
            }
            return null;
        }

        public void AddOrUpdate(ThemeDefinition def)
        {
            if (def == null) return;
            if (themes == null) themes = new List<ThemeDefinition>();

            for (int i = 0; i < themes.Count; i++)
            {
                if (themes[i] == def || (themes[i] != null && string.Equals(themes[i].themeId, def.themeId, StringComparison.OrdinalIgnoreCase)))
                {
                    themes[i] = def;
                    return;
                }
            }
            themes.Add(def);
        }

        public bool Remove(string id)
        {
            if (themes == null || string.IsNullOrEmpty(id)) return false;
            bool removed = false;
            for (int i = themes.Count - 1; i >= 0; i--)
            {
                var t = themes[i];
                if (t == null || string.Equals(t.themeId, id, StringComparison.OrdinalIgnoreCase))
                {
                    themes.RemoveAt(i);
                    removed = true;
                }
            }
            return removed;
        }
    }
}
