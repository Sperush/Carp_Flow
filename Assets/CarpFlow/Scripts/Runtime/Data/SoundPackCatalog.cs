using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow
{
    /// <summary>
    /// Central registry of all purchasable / switchable Sound &amp; Music packs.
    /// Supports one-click switching from Config Inspector now and runtime Shop selection later.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Audio/Sound Pack Catalog", fileName = "SoundPackCatalog")]
    public class SoundPackCatalog : ScriptableObject
    {
        public string defaultPackId = "zen_classic";
        [Tooltip("When true, runtime always loads defaultPackId from this Config catalog instead of PlayerData.soundPackId (until Shop pack equipping UI ships).")]
        public bool forceCatalogDefaultAtRuntime = true;
        public List<SoundPackDefinition> packs = new();

        public SoundPackDefinition Get(string id)
        {
            if (packs == null || packs.Count == 0) return null;

            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < packs.Count; i++)
                {
                    var p = packs[i];
                    if (p != null && string.Equals(p.packId, id, StringComparison.OrdinalIgnoreCase))
                        return p;
                }
            }

            if (!string.IsNullOrEmpty(defaultPackId))
            {
                for (int i = 0; i < packs.Count; i++)
                {
                    var p = packs[i];
                    if (p != null && string.Equals(p.packId, defaultPackId, StringComparison.OrdinalIgnoreCase))
                        return p;
                }
            }

            for (int i = 0; i < packs.Count; i++)
            {
                if (packs[i] != null) return packs[i];
            }
            return null;
        }

        public SoundPackDefinition GetForTheme(string themeId)
        {
            if (packs != null && !string.IsNullOrEmpty(themeId))
            {
                for (int i = 0; i < packs.Count; i++)
                {
                    var p = packs[i];
                    if (p != null && string.Equals(p.linkedThemeId, themeId, StringComparison.OrdinalIgnoreCase))
                        return p;
                }
            }
            return Get(defaultPackId);
        }

        public int IndexOf(string id)
        {
            if (packs == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < packs.Count; i++)
            {
                var p = packs[i];
                if (p != null && string.Equals(p.packId, id, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        public SoundPackDefinition GetNext(string currentId)
        {
            if (packs == null || packs.Count == 0) return null;
            int idx = IndexOf(currentId);
            for (int step = 1; step <= packs.Count; step++)
            {
                int candidateIdx = (idx + step + packs.Count) % packs.Count;
                if (packs[candidateIdx] != null) return packs[candidateIdx];
            }
            return null;
        }

        public void AddOrUpdate(SoundPackDefinition def)
        {
            if (def == null) return;
            packs ??= new List<SoundPackDefinition>();
            for (int i = 0; i < packs.Count; i++)
            {
                if (packs[i] == def || (packs[i] != null && string.Equals(packs[i].packId, def.packId, StringComparison.OrdinalIgnoreCase)))
                {
                    packs[i] = def;
                    return;
                }
            }
            packs.Add(def);
        }
    }
}
