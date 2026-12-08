using System;
using UnityEngine;

namespace CarpFlow
{
    public enum RewardType
    {
        Gems,
        DragonStorm,
        RainbowFish,
        Vortex,
        RareRainbowFish,
        InfiniteHearts,
    }

    [Serializable]
    public struct Reward
    {
        public RewardType type;
        public int amount;
        [Tooltip("Drop weight when part of a chest pool (<= 0 is treated as 1).")]
        public float weight;

        public Reward(RewardType type, int amount, float weight = 1f)
        {
            this.type = type;
            this.amount = amount;
            this.weight = weight;
        }

        public float EffectiveWeight => weight > 0f ? weight : 1f;

        public bool IsBooster => type is RewardType.DragonStorm or RewardType.RainbowFish or RewardType.Vortex;

        public static Reward Pick(Reward[] pool, Reward fallback = default)
        {
            if (pool == null || pool.Length == 0) return fallback;
            float total = 0;
            foreach (var reward in pool) total += reward.EffectiveWeight;
            float roll = UnityEngine.Random.value * total;
            foreach (var reward in pool)
            {
                roll -= reward.EffectiveWeight;
                if (roll <= 0) return reward;
            }
            return pool[pool.Length - 1];
        }
        public BoosterId Booster => (BoosterId)((int)type - 1);
        public static RewardType FromBooster(BoosterId id) => (RewardType)((int)id + 1);
    }

    [CreateAssetMenu(menuName = "CarpFlow/Koi Palette", fileName = "KoiPalette")]
    public class KoiPalette : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string name;
            public Color color = Color.white;
        }

        [Tooltip("Exactly 7 base colors (GDD order: Red, Yellow, Orange, Green, Blue, Purple, Pink).")]
        public Entry[] entries = new Entry[7];
        public Color hiddenColor = new Color(0.62f, 0.66f, 0.72f);

        public int Count => entries.Length;
        public Color Get(int i) => entries[Mathf.Clamp(i, 0, entries.Length - 1)].color;

        public string GetName(KoiColor c) =>
            c.IsMono ? entries[c.a].name : $"{entries[c.a].name} / {entries[c.b].name}";
    }
}
