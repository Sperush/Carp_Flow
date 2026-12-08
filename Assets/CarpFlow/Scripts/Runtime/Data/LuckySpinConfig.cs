using System;
using UnityEngine;

namespace CarpFlow
{
    [CreateAssetMenu(menuName = "CarpFlow/Lucky Spin Config", fileName = "LuckySpinConfig")]
    public class LuckySpinConfig : ScriptableObject
    {
        [Serializable]
        public class Segment
        {
            public Reward reward;
            [Min(0)] public float weight = 1f;
        }

        [Tooltip("Segments clockwise starting at the top (pointer). Must match the wheel art segment count.")]
        public Segment[] segments = Array.Empty<Segment>();
        public int freeSpinsPerDay = 1;
        public int adSpinsPerDay = 2;
        public int gemSpinsPerDay = 5;
        public int gemSpinCost = 75;
        [Min(1)] public int rareFishBuffDays = 2;
        public Sprite rareFishIcon;
        public Material rareFishMaterial;
        public Sprite heartIcon;
        public float spinDuration = 4f;
        public int extraTurns = 5;

        [Header("Bonus Chest")]
        [Min(1)] public int bonusChestSpinsRequired = 6;
        [Tooltip("If true, bonus chest progress carries across days and resets after each claim. If false, resets daily.")]
        public bool bonusChestRepeatable = true;
        public string bonusChestTitle = "LUCKY BONUS CHEST";
        [Tooltip("Weighted reward pool rolled when claiming the Lucky Spin Bonus Chest.")]
        public Reward[] bonusChestRewards = Array.Empty<Reward>();

        [Header("Visual Thresholds")]
        public int v4GemBagMinAmount = 25;
    }
}
