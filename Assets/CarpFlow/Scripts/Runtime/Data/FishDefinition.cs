using System;
using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>
    /// Configuration data for an individual Koi fish.
    /// Supports both Mono-color (Đơn sắc) and Bi-color (Nhị sắc) varieties.
    /// </summary>
    [Serializable]
    public class FishDefinition
    {
        [Tooltip("Unique fish identifier (0-indexed).")]
        public int id;

        [Tooltip("Category code, e.g. 'Đơn sắc 1' or 'Nhị sắc 1-2'.")]
        public string code = "Đơn sắc 1";

        [Tooltip("Combination description, e.g. 'Đơn sắc 1 + Đơn sắc 2' for bi-color fish.")]
        public string combo = "";

        [Tooltip("Rainbow color palette name, e.g. 'Đỏ (Red)' or 'Đỏ - Vàng'.")]
        public string rainbowPalette = "Đỏ (Red)";

        [Tooltip("Display name in Vietnamese / English, e.g. 'Kohaku Red'.")]
        public string displayName = "Kohaku Red";

        [Tooltip("Title / Danh xưng phong thủy của cá theo GDD, ví dụ: 'Hỷ Khánh Cát Tường'.")]
        public string title = "Hỷ Khánh Cát Tường";

        [Tooltip("Koi color setup: Mono(0..6) or Bi(a, b).")]
        public KoiColor koiColor = KoiColor.Mono(0);

        public const int RareRainbowFishId = 28;

        [Tooltip("Required player level to unlock this fish (0 = unlocked via Lucky Spin).")]
        [Min(0)]
        public int unlockLevel = 1;

        [Tooltip("Ý nghĩa và mô tả hiển thị trong Sổ sưu tầm.")]
        [TextArea(2, 5)]
        public string description = "";

        [Tooltip("Optional custom 2D sprite override. If empty, uses the shared koi frame sprite.")]
        public Sprite customSprite;

        [Tooltip("Gem bonus awarded to the player when claiming this fish.")]
        [Min(0)]
        public int rewardGems = 20;

        [Tooltip("Tỉ lệ thành công khi chúc phúc/ghép cá (Grafting), ví dụ: 50 = 50%.")]
        [Range(1, 100)]
        public int graftingRate = 50;

        [Tooltip("Chi phí Gems để chúc phúc/ghép cá.")]
        [Min(0)]
        public int graftingCostGems = 20;

        public bool IsRainbow => id == RareRainbowFishId || unlockLevel <= 0;

        public bool IsMono => !IsRainbow && koiColor.IsMono;

        public string Summary => IsRainbow
            ? $"[Lucky Spin] {displayName} - {title}"
            : $"[Lv.{unlockLevel}] {displayName} - {title}";

        public FishDefinition Clone()
        {
            return new FishDefinition
            {
                id = this.id,
                code = this.code,
                combo = this.combo,
                rainbowPalette = this.rainbowPalette,
                displayName = this.displayName,
                title = this.title,
                koiColor = this.koiColor,
                unlockLevel = this.unlockLevel,
                description = this.description,
                customSprite = this.customSprite,
                rewardGems = this.rewardGems,
                graftingRate = this.graftingRate,
                graftingCostGems = this.graftingCostGems
            };
        }
    }
}
