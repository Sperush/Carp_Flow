using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>
    /// Master ScriptableObject holding all Fish Definitions in the game.
    /// Supports dynamic adding, editing, deleting, sorting, and validating of fish.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Fish Collection Config", fileName = "FishCollectionConfig")]
    public class FishCollectionConfig : ScriptableObject
    {
        [Header("Default Art Assets")]
        [Tooltip("Fallback sprite used when a fish definition doesn't provide a custom sprite.")]
        public Sprite defaultFishSprite;

        [Tooltip("Icon displayed on locked fish cards.")]
        public Sprite lockIconSprite;

        [Tooltip("Material using CarpFlow/UI/KoiTintUI for rendering dual-color koi in Canvas.")]
        public Material koiUIMaterial;

        [Header("Animation Frames (Gameplay Swim)")]
        [Tooltip("100 sprites swimming animation from Assets/CarpFlow/Art/Gameplay/Koi_Frame/")]
        public Sprite[] swimFrames;

        [Header("Sanctuary Rules")]
        [Min(1)] public int maxBlessingSteps = 3;
        [Min(1)] public int maxSummonedFish = 7;
        [Min(0)] public int gemBonusPercentPerFish = 2;
        [Min(0)] public int maxTotalGemBonusPercent = 56;

        [Header("Fish Registry")]
        [Tooltip("List of all fish in the collection. Order determines the browse sequence.")]
        public List<FishDefinition> fishList = new();

        // Runtime lookup caches for O(1) queries
        [NonSerialized] private Dictionary<int, FishDefinition> _idCache;
        [NonSerialized] private Dictionary<int, List<FishDefinition>> _levelCache;
        [NonSerialized] private bool _cacheValid = false;

        public int Count => fishList != null ? fishList.Count : 0;

        private void OnEnable()
        {
            InvalidateCache();
        }

        public void InvalidateCache()
        {
            _cacheValid = false;
        }

        private void EnsureCache()
        {
            if (_cacheValid && _idCache != null && _levelCache != null) return;

            _idCache = new Dictionary<int, FishDefinition>(Count);
            _levelCache = new Dictionary<int, List<FishDefinition>>();

            if (fishList != null)
            {
                for (int i = 0; i < fishList.Count; i++)
                {
                    var f = fishList[i];
                    if (f == null) continue;

                    _idCache[f.id] = f;
                    if (!_levelCache.TryGetValue(f.unlockLevel, out var list))
                    {
                        list = new List<FishDefinition>();
                        _levelCache[f.unlockLevel] = list;
                    }
                    list.Add(f);
                }
            }

            _cacheValid = true;
        }

        public FishDefinition Get(int id)
        {
            EnsureCache();
            if (_idCache.TryGetValue(id, out var def)) return def;

            // Fallback by index if id not found directly
            if (fishList != null && id >= 0 && id < fishList.Count)
                return fishList[id];

            return null;
        }

        public FishDefinition GetByIndex(int index)
        {
            if (fishList == null || index < 0 || index >= fishList.Count) return null;
            return fishList[index];
        }

        public List<FishDefinition> GetAllByLevel(int level)
        {
            EnsureCache();
            if (_levelCache.TryGetValue(level, out var list)) return list;
            return new List<FishDefinition>();
        }

        public FishDefinition GetByLevel(int level)
        {
            EnsureCache();
            if (_levelCache.TryGetValue(level, out var list) && list.Count > 0) return list[0];
            return null;
        }

        public int IndexOfId(int id)
        {
            if (fishList == null) return -1;
            for (int i = 0; i < fishList.Count; i++)
            {
                if (fishList[i] != null && fishList[i].id == id) return i;
            }
            return -1;
        }

        /// <summary>
        /// Automatically sort all fish in ascending order by their unlockLevel,
        /// then re-index their IDs sequentially.
        /// </summary>
        public void SortByUnlockLevel()
        {
            if (fishList == null || fishList.Count == 0) return;

            fishList.Sort((a, b) =>
            {
                if (a == null && b == null) return 0;
                if (a == null) return 1;
                if (b == null) return -1;
                int cmp = a.unlockLevel.CompareTo(b.unlockLevel);
                if (cmp != 0) return cmp;
                return a.id.CompareTo(b.id);
            });

            ReindexIds();
            InvalidateCache();
        }

        /// <summary>
        /// Sequentially re-assign IDs (0..27 for level fish, preserving RareRainbowFishId = 28 for spin-unlocked Rainbow Koi).
        /// </summary>
        public void ReindexIds()
        {
            if (fishList == null) return;
            int nextLevelFishId = 0;
            for (int i = 0; i < fishList.Count; i++)
            {
                var f = fishList[i];
                if (f == null) continue;
                f.id = f.unlockLevel <= 0 ? FishDefinition.RareRainbowFishId : nextLevelFishId++;
            }
            InvalidateCache();
        }

        /// <summary>
        /// Add a new fish definition to the registry.
        /// </summary>
        public void AddFish(FishDefinition fish)
        {
            if (fish == null) return;
            if (fishList == null) fishList = new List<FishDefinition>();

            fish.id = fishList.Count;
            fishList.Add(fish);
            InvalidateCache();
        }

        /// <summary>
        /// Remove a fish definition by ID.
        /// </summary>
        public bool RemoveFish(int id)
        {
            if (fishList == null) return false;
            int idx = IndexOfId(id);
            if (idx >= 0)
            {
                fishList.RemoveAt(idx);
                ReindexIds();
                InvalidateCache();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Clone an existing fish definition at index and insert it right after.
        /// </summary>
        public FishDefinition DuplicateFish(int index)
        {
            if (fishList == null || index < 0 || index >= fishList.Count) return null;
            var original = fishList[index];
            if (original == null) return null;

            var clone = original.Clone();
            clone.displayName += " (Copy)";
            clone.unlockLevel += 1;
            fishList.Insert(index + 1, clone);
            ReindexIds();
            InvalidateCache();
            return clone;
        }

        /// <summary>
        /// Move a fish in the list from one index to another.
        /// </summary>
        public void MoveFish(int oldIndex, int newIndex)
        {
            if (fishList == null) return;
            if (oldIndex < 0 || oldIndex >= fishList.Count) return;
            if (newIndex < 0 || newIndex >= fishList.Count) return;
            if (oldIndex == newIndex) return;

            var item = fishList[oldIndex];
            fishList.RemoveAt(oldIndex);
            fishList.Insert(newIndex, item);
            ReindexIds();
            InvalidateCache();
        }

        /// <summary>
        /// Validate the list and return warnings (duplicate levels, invalid color indices, etc.)
        /// </summary>
        public List<string> ValidateList()
        {
            var warnings = new List<string>();
            if (fishList == null || fishList.Count == 0)
            {
                warnings.Add("Danh sách cá đang rỗng.");
                return warnings;
            }

            var levelSet = new HashSet<int>();
            for (int i = 0; i < fishList.Count; i++)
            {
                var f = fishList[i];
                if (f == null)
                {
                    warnings.Add($"Mục #{i + 1} bị null!");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(f.displayName))
                {
                    warnings.Add($"Mục #{i + 1} chưa đặt tên hiển thị (displayName).");
                }

                if (!f.IsRainbow)
                {
                    if (f.unlockLevel != 1 && levelSet.Contains(f.unlockLevel))
                    {
                        warnings.Add($"Trùng cấp độ mở khóa: Level {f.unlockLevel} được dùng bởi nhiều loài cá ({f.displayName}).");
                    }
                    else
                    {
                        levelSet.Add(f.unlockLevel);
                    }

                    if (i > 0 && !fishList[i - 1].IsRainbow && f.unlockLevel < fishList[i - 1].unlockLevel)
                    {
                        warnings.Add($"Thứ tự Level chưa tăng dần: #{i + 1} ({f.displayName} Lv.{f.unlockLevel}) thấp hơn mục #{i} (Lv.{fishList[i - 1].unlockLevel}). Nhấn '⚡ Sắp Xếp Theo Level' để sắp xếp.");
                    }
                }
            }

            return warnings;
        }

#if UNITY_EDITOR
        [ContextMenu("Populate 28 Fish From GDD Table")]
        public void PopulateDefaultTable()
        {
            // 7 Đơn sắc (Mono-color)
            // L1: Đỏ, Vàng (cả 2 mở khóa khi win Lv 1)
            // L2: Cam
            // L4: Lục
            // L7: Lam
            // L10: Tím
            // L12: Hồng
            var monoEntries = new (string code, string rainbow, string name, string title, int colorIndex, int unlockLv, string desc)[]
            {
                ("Đơn sắc 1", "Đỏ (Red)", "Kohaku Red", "Hỷ Khánh Cát Tường", 0, 1,
                    "Biểu tượng của may mắn, hỷ sự, xua đuổi tà ma; mang năng lượng tích cực tối cao, lòng dũng cảm và sự chính trực."),
                ("Đơn sắc 2", "Vàng (Yellow)", "Yamabuki Gold", "Hoàng Kim Quyền Uy", 1, 1,
                    "Mang năng lượng của sự bề thế, quyền uy, vinh hoa phú quý và nền móng gia tộc vững chãi."),
                ("Đơn sắc 3", "Cam (Orange)", "Mikan Orange", "Đại Cát Đại Lợi", 2, 2,
                    "Tượng trưng cho sự sinh sôi nảy nở, gia đình êm ấm và vạn sự hanh thông."),
                ("Đơn sắc 4", "Lục (Green)", "Midori Green", "Thanh Xuân Trường Thọ", 3, 4,
                    "Biểu tượng của sự đâm chồi nảy lộc, sức khỏe dồi dào, tinh thần kiên trì và phát triển không ngừng."),
                ("Đơn sắc 5", "Lam (Blue)", "Asagi Blue", "Thiên Thanh Chí Lớn", 4, 7,
                    "Tượng trưng cho chí hướng tự do, lòng trung thành, phẩm chất kiên định và tâm trí sáng suốt."),
                ("Đơn sắc 6", "Tím (Purple)", "Murasaki Purple", "Tử Khí Đông Lai", 5, 10,
                    "Biểu thị cho phúc khí cao quý, địa vị tôn quý, sự thông tuệ và nét thanh lịch ẩn mình."),
                ("Đơn sắc 7", "Hồng (Pink)", "Sakura Pink", "Duyên Lành Khởi Sắc", 6, 12,
                    "Tượng trưng cho nhân duyên tốt đẹp, sự hòa hợp trong các mối quan hệ, mang lại sinh khí nhẹ nhàng và khởi đầu đầy hy vọng.")
            };

            // 21 Nhị sắc (Bi-color) theo đúng tiến trình 120 level: Mở khóa #1 -> #21 từ L16 đến L116 (mỗi 5 level 1 loài):
            var biEntries = new (string code, string combo, string rainbow, string name, string title, int colA, int colB, int unlockLv, string desc)[]
            {
                // #1 - L16: Đỏ-Vàng (1-2)
                ("Nhị sắc 1-2", "Đơn sắc 1 + Đơn sắc 2", "Đỏ - Vàng", "Kohaku Flame", "Cá Chép Hóa Rồng", 0, 1, 16,
                    "Biểu tượng vượt Vũ Môn; đại diện cho học hành đỗ đạt, bứt phá giới hạn và thăng tiến danh vọng tột bậc."),
                // #2 - L21: Đỏ-Lục (1-4)
                ("Nhị sắc 1-4", "Đơn sắc 1 + Đơn sắc 4", "Đỏ - Lục", "Kohaku Forest", "Mộc Sinh Hỏa Lộc", 0, 3, 21,
                    "Tượng trưng cho cơ thể dẻo dai, sức sống mãnh liệt, không bệnh tật và nguồn năng lượng sáng tạo vô hạn."),
                // #3 - L26: Vàng-Lam (2-5)
                ("Nhị sắc 2-5", "Đơn sắc 2 + Đơn sắc 5", "Vàng - Lam", "Yamabuki Stream", "Tài Nguyên Quảng Tiến", 1, 4, 26,
                    "Tiền tài tuôn chảy dồi dào như nước, kinh doanh hanh thông và dòng vốn lưu động thuận lợi."),
                // #4 - L31: Cam-Tím (3-6)
                ("Nhị sắc 3-6", "Đơn sắc 3 + Đơn sắc 6", "Cam - Tím", "Mikan Twilight", "Tĩnh Tâm An Nhiên", 2, 5, 31,
                    "Giúp rũ bỏ muộn phiền, tìm lại sự thư thái tĩnh tại trong tâm hồn và cân bằng nhịp sống."),
                // #5 - L36: Lục-Hồng (4-7)
                ("Nhị sắc 4-7", "Đơn sắc 4 + Đơn sắc 7", "Lục - Hồng", "Midori Lotus", "Cư Trần Bất Nhiễm", 3, 6, 36,
                    "Thanh lọc năng lượng xấu, giữ tâm thanh tịnh, hướng thiện, giác ngộ và giàu lòng vị tha."),
                // #6 - L41: Đỏ-Lam (1-5)
                ("Nhị sắc 1-5", "Đơn sắc 1 + Đơn sắc 5", "Đỏ - Lam", "Kohaku Ocean", "Âm Dương Điều Hòa", 0, 4, 41,
                    "Tạo sự cân bằng hoàn hảo giữa những thái cực đối lập; đại diện cho bản lĩnh hóa giải xung đột, biến nguy thành an."),
                // #7 - L46: Vàng-Tím (2-6)
                ("Nhị sắc 2-6", "Đơn sắc 2 + Đơn sắc 6", "Vàng - Tím", "Yamabuki Amethyst", "Quý Nhân Phù Trợ", 1, 5, 46,
                    "Gia tăng trực giác nhạy bén, tâm trí sáng suốt và thu hút quý nhân đồng hành giúp đỡ trong sự nghiệp."),
                // #8 - L51: Cam-Hồng (3-7)
                ("Nhị sắc 3-7", "Đơn sắc 3 + Đơn sắc 7", "Cam - Hồng", "Mikan Coral", "Phúc Thọ An Khang", 2, 6, 51,
                    "Biểu tượng của sức mạnh nội tại và sự trường thọ, chúc phúc sức khỏe bách niên giai lão."),
                // #9 - L56: Lục-Lam (4-5)
                ("Nhị sắc 4-5", "Đơn sắc 4 + Đơn sắc 5", "Lục - Lam", "Midori Cyan", "Sơn Thủy Hữu Tình", 3, 4, 56,
                    "Đại diện cho cuộc sống tự do tự tại, giao hòa với thiên nhiên cùng tâm tính hiền hòa, nho nhã."),
                // #10 - L61: Đỏ-Tím (1-6)
                ("Nhị sắc 1-6", "Đơn sắc 1 + Đơn sắc 6", "Đỏ - Tím", "Kohaku Royal", "Vinh Hoa Khải Hoàn", 0, 5, 61,
                    "Biểu thị cho quyền lực tối thượng, địa vị xã hội đỉnh cao, tiếng tăm vang dội và sự kính trọng của người đời."),
                // #11 - L66: Vàng-Hồng (2-7)
                ("Nhị sắc 2-7", "Đơn sắc 2 + Đơn sắc 7", "Vàng - Hồng", "Yamabuki Blossom", "Kim Ngọc Mãn Đường", 1, 6, 66,
                    "Giàu sang phú quý đi đôi với hạnh phúc lứa đôi, con cái hiếu thảo, vẹn tròn cả tình lẫn tiền."),
                // #12 - L71: Cam-Lục (3-4)
                ("Nhị sắc 3-4", "Đơn sắc 3 + Đơn sắc 4", "Cam - Lục", "Mikan Jade", "Cát Tường Bảo Ngọc", 2, 3, 71,
                    "Bảo hộ bình an, trấn trạch vững vàng và thu hút những vận may bất ngờ."),
                // #13 - L76: Lam-Hồng (5-7)
                ("Nhị sắc 5-7", "Đơn sắc 5 + Đơn sắc 7", "Lam - Hồng", "Asagi Cloud", "Thanh Vân Đắc Lộ", 4, 6, 76,
                    "Tượng trưng cho thi cử đỗ đầu, công danh rộng mở và thăng quan tiến chức suôn sẻ, hiển hách."),
                // #14 - L81: Đỏ-Cam (1-3)
                ("Nhị sắc 1-3", "Đơn sắc 1 + Đơn sắc 3", "Đỏ - Cam", "Kohaku Sunset", "Hậu Vận Viên Mãn", 0, 2, 81,
                    "Mang lại sự an nhàn, ấm êm khi về già, con cháu sum vầy và của cải tích lũy bền vững."),
                // #15 - L86: Vàng-Lục (2-4)
                ("Nhị sắc 2-4", "Đơn sắc 2 + Đơn sắc 4", "Vàng - Lục", "Yamabuki Bamboo", "Tùng Trúc Kiên Cường", 1, 3, 86,
                    "Đại diện cho khí chất quân tử ngay thẳng, dẻo dai, bất khuất và sự nghiệp vững chãi trước mọi sóng gió."),
                // #16 - L91: Cam-Lam (3-5)
                ("Nhị sắc 3-5", "Đơn sắc 3 + Đơn sắc 5", "Cam - Lam", "Mikan Sky", "Hồng Hạc Bay Cao", 2, 4, 91,
                    "Tượng trưng cho chí hướng cao cả, tư duy phóng khoáng và khát vọng vươn tới những giá trị vĩ đại."),
                // #17 - L96: Lục-Tím (4-6)
                ("Nhị sắc 4-6", "Đơn sắc 4 + Đơn sắc 6", "Lục - Tím", "Midori Orchid", "Lan Bản Quân Tử", 3, 5, 96,
                    "Tôn vinh phẩm giá thanh cao, học vấn uyên bác và phong cách sống tinh tế, thoát tục."),
                // #18 - L101: Lam-Tím (5-6)
                ("Nhị sắc 5-6", "Đơn sắc 5 + Đơn sắc 6", "Lam - Tím", "Asagi Deep Sea", "Thâm Tàng Bất Lộ", 4, 5, 101,
                    "Biểu trưng cho trí tuệ sâu rộng nhưng khiêm nhường, kín đáo; giúp gia tăng sự tập trung cao độ trong học thuật và nghiên cứu."),
                // #19 - L106: Tím-Hồng (6-7)
                ("Nhị sắc 6-7", "Đơn sắc 6 + Đơn sắc 7", "Tím - Hồng", "Murasaki Velvet", "Gia Hòa Vạn Sự Hưng", 5, 6, 106,
                    "Đỉnh cao của hạnh phúc viên mãn: vợ chồng sắt son, gia đình hòa thuận giúp mọi việc hưng thịnh, phát đạt."),
                // #20 - L111: Đỏ-Hồng (1-7)
                ("Nhị sắc 1-7", "Đơn sắc 1 + Đơn sắc 7", "Đỏ - Hồng", "Kohaku Sakura", "Xuân Phong Đắc Ý", 0, 6, 111,
                    "Mang lại điềm lành, tinh thần vui vẻ, hân hoan và gia đạo luôn tràn ngập tiếng cười."),
                // #21 - L116: Vàng-Cam (2-3)
                ("Nhị sắc 2-3", "Đơn sắc 2 + Đơn sắc 3", "Vàng - Cam", "Yamabuki Amber", "Hổ Phách Chiêu Tài", 1, 2, 116,
                    "Xua đuổi năng lượng xấu, chiêu nạp tài lộc và giữ gìn tài sản bền vững không bị thất thoát.")
            };

            fishList = new List<FishDefinition>(29);
            fishList.Add(new FishDefinition
            {
                id = FishDefinition.RareRainbowFishId,
                code = "Ngũ sắc Đặc biệt",
                combo = "Vòng Quay May Mắn",
                rainbowPalette = "Thất Sắc Cầu Vồng (Rainbow)",
                displayName = "Niji Rainbow",
                title = "Thất Sắc Cát Tường",
                koiColor = KoiColor.Bi(0, 1),
                unlockLevel = 0,
                description = "Vạn sự viên mãn, phúc lộc song toàn, tâm nguyện sở cầu ắt thành hiện thực.",
                rewardGems = 40,
                graftingRate = 100,
                graftingCostGems = 0
            });
            int idx = 0;

            foreach (var m in monoEntries)
            {
                bool isStarter = idx <= 2;
                fishList.Add(new FishDefinition
                {
                    id = idx,
                    code = m.code,
                    combo = "",
                    rainbowPalette = m.rainbow,
                    displayName = m.name,
                    title = m.title,
                    koiColor = KoiColor.Mono(m.colorIndex),
                    unlockLevel = m.unlockLv,
                    description = m.desc,
                    rewardGems = isStarter ? 20 : 30,
                    graftingRate = 50,
                    graftingCostGems = isStarter ? 60 : 120
                });
                idx++;
            }

            foreach (var b in biEntries)
            {
                int costGems = idx <= 13 ? 210 : (idx <= 20 ? 300 : 420);
                int claimGems = idx <= 13 ? 40 : (idx <= 20 ? 50 : 60);
                fishList.Add(new FishDefinition
                {
                    id = idx,
                    code = b.code,
                    combo = b.combo,
                    rainbowPalette = b.rainbow,
                    displayName = b.name,
                    title = b.title,
                    koiColor = KoiColor.Bi(b.colA, b.colB),
                    unlockLevel = b.unlockLv,
                    description = b.desc,
                    rewardGems = claimGems,
                    graftingRate = 50,
                    graftingCostGems = costGems
                });
                idx++;
            }

            InvalidateCache();
        }
#endif
    }
}
