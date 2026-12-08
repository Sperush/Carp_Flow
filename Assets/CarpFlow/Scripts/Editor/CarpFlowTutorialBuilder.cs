using System.Collections.Generic;
using CarpFlow.Tutorial;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>Creates / refreshes the default TutorialConfig asset and wires it into GameConfig.</summary>
    public static class CarpFlowTutorialBuilder
    {
        private const string ConfigPath = "Assets/CarpFlow/Data/TutorialConfig.asset";
        private const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";
        private const string HandPath = "Assets/CarpFlow/Art/UI/Icon_Hand.png";
        private const string FontPath = "Assets/CarpFlow/Art/Fonts/PANTON-SPERUSH SDF.asset";

        [MenuItem("CarpFlow/Tutorial/Create Or Reset Default Tutorials")]
        public static void CreateDefault()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<TutorialConfig>(ConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<TutorialConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
            }

            var game = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            cfg.handSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HandPath);
            if (cfg.font == null) cfg.font = game != null && game.font != null
                ? game.font
                : AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(FontPath);
            cfg.sequences = DefaultSequences();
            EditorUtility.SetDirty(cfg);

            if (game != null)
            {
                game.tutorials = cfg;
                EditorUtility.SetDirty(game);
            }

            AssetDatabase.SaveAssets();
            Selection.activeObject = cfg;
            Debug.Log($"[Tutorial] {cfg.sequences.Count} sequences written to {ConfigPath}");
        }

        [MenuItem("CarpFlow/Tutorial/Reset Tutorial Progress")]
        public static void ResetProgress()
        {
            var data = Core.PlayerData.Instance;
            if (data == null) return;
            data.tutorialsDone.Clear();
            EditorUtility.SetDirty(data);
            if (data.saveType == Core.SaveType.PlayerPrefs)
            {
                PlayerPrefs.SetString("carpflow.save.v1", JsonUtility.ToJson(data));
                PlayerPrefs.Save();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Tutorial] progress reset");
        }

        // ------------------------------------------------------------------ defaults
        private static List<TutorialSequence> DefaultSequences() => new()
        {
            new TutorialSequence
            {
                id = "basic_flow", trigger = TutorialTrigger.AtLevel, level = 1,
                steps = new List<TutorialStep>
                {
                    Info("Đưa cá Koi về đúng ô nhiệm vụ để giúp chúng hoá Rồng!", TutorialTargetKind.TaskSlot),
                    Do("Chạm vào làn để thả con cá đầu tiên xuống hồ.", TutorialTargetKind.LaneHead, TutorialAdvance.FishReleased),
                    Do("Thả thêm một con nữa nào!", TutorialTargetKind.LaneHead, TutorialAdvance.FishReleased),
                    Info("Cá cùng màu với nhiệm vụ sẽ tự bơi vào cổng Rồng.", TutorialTargetKind.Pond, pause: false),
                    Anchor("Hồ có sức chứa giới hạn – đừng để hồ bị đầy nhé!", "capacity"),
                },
            },
            new TutorialSequence
            {
                id = "pond_swipe", trigger = TutorialTrigger.AtLevel, level = 1,
                steps = new List<TutorialStep>
                {
                    Swipe("Vuốt mặt nước theo chiều bơi để giúp cá Koi bơi nhanh hơn!", TutorialAdvance.PondSwiped),
                    Swipe("Vuốt ngược chiều bơi để đàn cá quay đầu đổi hướng!", TutorialAdvance.PondReversed),
                },
            },
            new TutorialSequence
            {
                id = "mechanic_cloud", trigger = TutorialTrigger.FirstMechanic, mechanic = TutorialMechanic.Cloud, level = 1,
                steps = new List<TutorialStep>
                {
                    Info("Cá trong mây sẽ lộ màu khi lên đầu hàng.", TutorialTargetKind.CloudFish),
                },
            },
            new TutorialSequence
            {
                id = "mechanic_cave", trigger = TutorialTrigger.FirstMechanic, mechanic = TutorialMechanic.Cave, level = 1,
                steps = new List<TutorialStep>
                {
                    Info("Hang nước ngầm: mỗi khi con cá phía trước rời đi, hang sẽ đẩy ra một con mới cho đến khi hết.", TutorialTargetKind.Cave),
                },
            },
            new TutorialSequence
            {
                id = "mechanic_bamboo", trigger = TutorialTrigger.FirstMechanic, mechanic = TutorialMechanic.Bamboo, level = 1,
                steps = new List<TutorialStep>
                {
                    Info("Cọc trúc phong thuỷ chặn làn này. Hoàn thành ô nhiệm vụ được nối dây để mở khoá!", TutorialTargetKind.Bamboo),
                },
            },
            new TutorialSequence
            {
                id = "mechanic_magnetic_school", trigger = TutorialTrigger.FirstMechanic, mechanic = TutorialMechanic.MagneticSchool, level = 1,
                steps = new List<TutorialStep>
                {
                    Info("Đàn cá đồng tâm được nối dây linh khí sẽ cùng nhau phóng xuống hồ! Hãy chừa đủ chỗ trống trong hồ cho cả đàn nhé.", TutorialTargetKind.MagneticSchool),
                },
            },
            BoosterIntro(BoosterId.DragonStorm, "booster_dragon_storm",
                "Chọn một ô nhiệm vụ – Rồng sẽ hoàn thành nó ngay lập tức!", TutorialTargetKind.TaskSlot),
            BoosterIntro(BoosterId.RainbowFish, "booster_rainbow_fish",
                "Chạm lần lượt tối đa 3 cá trong hồ để biến chúng thành cá Cầu Vồng – hợp với mọi nhiệm vụ!", TutorialTargetKind.PondFish),
            BoosterIntro(BoosterId.Vortex, "booster_vortex", null, TutorialTargetKind.None),
        };

        private static TutorialSequence BoosterIntro(BoosterId id, string seqId, string targetMessage, TutorialTargetKind target)
        {
            var steps = new List<TutorialStep>
            {
                new()
                {
                    message = "Mở khoá {boosterName}! Chạm để dùng thử miễn phí.",
                    target = TutorialTargetKind.UIAnchor, anchorKey = "booster_{booster}",
                    advance = target == TutorialTargetKind.None ? TutorialAdvance.BoosterFinished : TutorialAdvance.BoosterActivated,
                    timeout = 20f,
                },
            };

            if (target != TutorialTargetKind.None)
            {
                // Let the HUD "use booster" banner play, then point at the targets.
                steps.Add(new TutorialStep { advance = TutorialAdvance.BoosterTargeting, showHand = false, dim = false, timeout = 5f });
                steps.Add(new TutorialStep
                {
                    message = targetMessage, target = target, advance = TutorialAdvance.BoosterFinished,
                    dim = false, timeout = 30f,
                });
            }

            return new TutorialSequence { id = seqId, trigger = TutorialTrigger.BoosterIntro, booster = id, steps = steps };
        }

        private static TutorialStep Info(string msg, TutorialTargetKind target, bool pause = true) => new()
        {
            message = msg, target = target, advance = TutorialAdvance.TapAnywhere, showHand = target != TutorialTargetKind.Pond, pauseGame = pause,
        };

        private static TutorialStep Do(string msg, TutorialTargetKind target, TutorialAdvance advance) => new()
        {
            message = msg, target = target, advance = advance, timeout = 30f,
        };

        private static TutorialStep Anchor(string msg, string key) => new()
        {
            message = msg, target = TutorialTargetKind.UIAnchor, anchorKey = key, advance = TutorialAdvance.TapAnywhere, pauseGame = true,
        };

        private static TutorialStep Swipe(string msg, TutorialAdvance advance) => new()
        {
            message = msg, target = TutorialTargetKind.Pond, advance = advance, showHand = true, dim = false, pauseGame = false, timeout = 25f,
        };
    }
}
