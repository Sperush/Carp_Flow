using System;
using UnityEngine;

namespace CarpFlow
{
    [Serializable]
    public class BoosterDefinition
    {
        public BoosterId id;
        public string displayName = "Booster";
        [TextArea] public string description;
        public Sprite icon;
        [Tooltip("Full-width banner shown while the booster is being used.")]
        public Sprite banner;
        public int unlockLevel = 5;
        public int gemPrice = 100;
        [Tooltip("Free amount given when the booster unlocks.")]
        public int unlockGift = 3;
        public Gameplay.BoosterTargetKind targetKind = Gameplay.BoosterTargetKind.SelectTaskSlot;
        public int targetCount = 1;
    }

    [CreateAssetMenu(menuName = "CarpFlow/Booster Config", fileName = "BoosterConfig")]
    public class BoosterConfig : ScriptableObject
    {
        public BoosterDefinition[] boosters = Array.Empty<BoosterDefinition>();
        [Tooltip("How many pond fish the Rainbow booster converts.")]
        public int rainbowFishCount = 3;

        public BoosterDefinition Get(BoosterId id)
        {
            foreach (var b in boosters)
                if (b.id == id)
                    return b;
            return null;
        }
    }
}
