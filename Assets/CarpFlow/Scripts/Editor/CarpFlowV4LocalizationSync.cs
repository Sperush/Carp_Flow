using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.Localization;
using CarpFlow.Meta;
using CarpFlow.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Rebuilds LocalizationDatabase (with CJK dynamic atlas prewarming) and wires LocalizedText
    /// across all static UI labels in CarpFlow_Main_V4.unity and CarpFlow_Loading_V4.unity.
    /// Legacy scenes are left untouched.
    /// </summary>
    public static class CarpFlowV4LocalizationSync
    {
        private const string V4MainScenePath = "Assets/CarpFlow/Scenes/CarpFlow_Main_V4.unity";
        private const string V4LoadingScenePath = "Assets/CarpFlow/Scenes/CarpFlow_Loading_V4.unity";

        private static readonly string[] DynamicManagedPaths =
        {
            "Canvas/HomeScreen/HomeContent/TopBar/HeartPill/TimerSub/Label",
            "Canvas/CurrencyView/HeartPill/TimerSub/Label",
            "Canvas/HomeScreen/MapContent/ChapterBanner/ChapterTitle",
            "Canvas/HomeScreen/MapContent/DifficultyBadge/Label",
            "Canvas/HomeScreen/KoiSanctuaryContent/GridScroll/Viewport/GridContent/CardTemplate/ActionPill/ActionLabel",
            "Canvas/HomeScreen/KoiSanctuaryContent/SelectedInfoPanel/EffectRewardBox/Status",
            "Canvas/HomeScreen/KoiSanctuaryContent/SelectedInfoPanel/BlessBtn/Label",
            "Canvas/HomeScreen/KoiSanctuaryContent/SelectedInfoPanel/SummonRecallBtn/Label",
            "Canvas/HomeScreen/DragonLeagueContent/LeagueBanner/Title",
            "Canvas/HomeScreen/DragonLeagueContent/LeagueBanner/Subtitle",
            "Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/SpecialRow/DailyGiftCard/ClaimBtn/Label",
            "Canvas/DragonPassPopup/Panel/InstantBonusCard/NowPill/Label",
            "Canvas/DragonPassPopup/Panel/InstantBonusCard/Sub",
            "Canvas/StarterPackPopup/Panel/RewardRow/Reward_NoAds/Sub",
            "Canvas/RewardInfoPopup/Panel/Name",
            "Canvas/ChestInfoPopup/Panel/Header/Title",
            "Canvas/ChestInfoPopup/Panel/ConfirmBtn/Label",
            "Canvas/FishUnlockPopup/Panel/Header/Title",
            "Canvas/FishUnlockPopup/Panel/ClaimBtn/Label",
            "Canvas/GameHUD/TopLayout/DifficultBanner/DifficultyTag/Label",
            "Canvas/HomeScreen/MapContent/MapModeSwitcher/ChallengeTab/BxhTag/Label",
            "Canvas/HomeScreen/HomeContent/RightSideBadges/DailyBtn/LockOverlay/UnlockPill/Label",
            "Canvas/HomeScreen/HomeContent/RightSideBadges/SpinBtn/LockOverlay/UnlockPill/Label",
            "Canvas/HomeScreen/TabBar/TabsContainer/TabMap/LockOverlay/UnlockPill/Label",
            "Canvas/HomeScreen/TabBar/TabsContainer/TabKoiDex/LockOverlay/UnlockPill/Label",
            "Canvas/HomeScreen/TabBar/TabsContainer/TabLeague/LockOverlay/UnlockPill/Label",
            "Canvas/HomeScreen/FeatureLockedToast/Content/ToastText",
        };

        private static readonly (string path, string key, bool toUpper)[] MainV4StaticMappings =
        {
            // HomeScreen & TabBar
            ("Canvas/HomeScreen/HomeContent/PlayButton/Label", "ui.home.play", false),
            ("Canvas/HomeScreen/HomeContent/WinStreakBar/Title", "ui.daily.streak_title", false),
            ("Canvas/HomeScreen/HomeContent/LeftSideBadges/StarterBtn/SaleTag/Label", "ui.home.sale_80_off", false),
            ("Canvas/HomeScreen/HomeContent/LeftSideBadges/StarterBtn/LabelPill/Label", "ui.home.starter", false),
            ("Canvas/HomeScreen/HomeContent/LeftSideBadges/PassBtn/LabelPill/Label", "ui.home.pass", false),
            ("Canvas/HomeScreen/HomeContent/LeftSideBadges/NoAdsBtn/LabelPill/Label", "ui.home.noads", false),
            ("Canvas/HomeScreen/HomeContent/RightSideBadges/DailyBtn/LabelPill/Label", "ui.home.daily", false),
            ("Canvas/HomeScreen/HomeContent/RightSideBadges/SpinBtn/LabelPill/Label", "ui.home.spin", false),
            ("Canvas/HomeScreen/TabBar/TabsContainer/TabShop/Label", "ui.tab.shop", false),
            ("Canvas/HomeScreen/TabBar/TabsContainer/TabMap/Label", "ui.tab.map", false),
            ("Canvas/HomeScreen/TabBar/TabsContainer/TabHome/Label", "ui.tab.home", false),
            ("Canvas/HomeScreen/TabBar/TabsContainer/TabKoiDex/Label", "ui.tab.koidex", false),
            ("Canvas/HomeScreen/TabBar/TabsContainer/TabLeague/Label", "ui.tab.league", false),

            // AdBreaker & DifficultyBanner
            ("Canvas/AdBreaker/Panel/Title", "ui.ad.break", false),
            ("Canvas/DifficultyBanner/Banner/Content/Title", "ui.difficulty.hard", false),

            // MapContent
            ("Canvas/HomeScreen/MapContent/MapModeSwitcher/AdventureTab/Label", "ui.map.adventure", false),
            ("Canvas/HomeScreen/MapContent/MapModeSwitcher/ChallengeTab/ContentRow/Label", "ui.map.challenge", false),
            ("Canvas/HomeScreen/MapContent/BottomDock/PlayBtn/Label", "ui.home.play", false),
            ("Canvas/HomeScreen/MapContent/ChallengeSeasonBanner/Header", "ui.map.weekly_challenge", false),
            ("Canvas/HomeScreen/MapContent/ChallengeBottomDock/PlayChallengeBtn/ContentRow/Label", "ui.home.play", false),

            // KoiSanctuaryContent
            ("Canvas/HomeScreen/KoiSanctuaryContent/HeaderBar/Title", "ui.sanctuary.title", false),
            ("Canvas/HomeScreen/KoiSanctuaryContent/GridScroll/Viewport/GridContent/CardTemplate/MythicBadge/Label", "ui.sanctuary.mythic", false),
            ("Canvas/HomeScreen/KoiSanctuaryContent/SelectedInfoPanel/EffectRewardBox/Header", "ui.sanctuary.rewards", false),

            // DragonLeagueContent
            ("Canvas/HomeScreen/DragonLeagueContent/LeagueBanner/TierTrackGroup/TierLabel", "ui.league.max_tier", false),
            ("Canvas/HomeScreen/DragonLeagueContent/ModeSwitcher/LeagueBtn/Label", "ui.league.tab_league", false),
            ("Canvas/HomeScreen/DragonLeagueContent/ModeSwitcher/GlobalBtn/Label", "ui.league.tab_global", false),
            ("Canvas/HomeScreen/DragonLeagueContent/RankScrollView/Viewport/Content/RowTemplate/NameRow/YouBadge/Label", "ui.league.you", false),
            ("Canvas/HomeScreen/DragonLeagueContent/RankScrollView/Viewport/Content/Row_0/NameRow/YouBadge/Label", "ui.league.you", false),
            ("Canvas/HomeScreen/DragonLeagueContent/RankScrollView/Viewport/Content/Row_1/NameRow/YouBadge/Label", "ui.league.you", false),
            ("Canvas/HomeScreen/DragonLeagueContent/RankScrollView/Viewport/Content/Row_2/NameRow/YouBadge/Label", "ui.league.you", false),
            ("Canvas/HomeScreen/DragonLeagueContent/RankScrollView/Viewport/Content/Row_3/NameRow/YouBadge/Label", "ui.league.you", false),
            ("Canvas/HomeScreen/DragonLeagueContent/RankScrollView/Viewport/Content/Row_4/NameRow/YouBadge/Label", "ui.league.you", false),
            ("Canvas/HomeScreen/DragonLeagueContent/RankScrollView/Viewport/Content/Row_5/NameRow/YouBadge/Label", "ui.league.you", false),
            ("Canvas/HomeScreen/DragonLeagueContent/PinnedMyRankDock/MyRankCard_Outside/YouBadge/Label", "ui.league.you", false),
            ("Canvas/HomeScreen/DragonLeagueContent/PinnedMyRankDock/PlayChallengeDockBtn_Outside/ContentRow/Label", "ui.league.challenge_btn", false),
            ("Canvas/HomeScreen/DragonLeagueContent/PlayChallengeDockBtn/ContentRow/Label", "ui.league.challenge_btn", false),

            // ShopContent
            ("Canvas/HomeScreen/ShopContent/HeaderBar/Title", "ui.shop.market_title", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/SpecialsHeader/Label", "ui.shop.specials_upper", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/SpecialRow/DailyGiftCard/Title", "ui.shop.daily_free_gift", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/SpecialRow/RemoveAdsCard/Title", "ui.shop.remove_ads", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/ChestHeader/Label", "ui.shop.chests_upper", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/ChestRow/BronzeChestCard/Title", "ui.shop.bronze_chest", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/ChestRow/BronzeChestCard/BuyBtn/Label", "ui.shop.watch_ad", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/ChestRow/SilverChestCard/Badge/Label", "ui.shop.rare", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/ChestRow/SilverChestCard/Title", "ui.shop.silver_chest", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/ChestRow/SilverChestCard/Sub", "ui.shop.gems_and_boosters", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/BoosterHeader/Label", "ui.shop.boosters_upper", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/GemHeader/Label", "ui.shop.gem_treasures", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/GemRow/GemPack_1/Tag/Label", "ui.shop.popular", false),
            ("Canvas/HomeScreen/ShopContent/Scroll/Viewport/Content/GemRow/GemPack_2/Tag/Label", "ui.shop.best_value", false),
            ("Canvas/HomeScreen/OpenChest/ItemShow/Text (TMP)", "Gems", false),

            // LuckySpinPopup
            ("Canvas/LuckySpinPopup/Panel/Header/Title", "ui.spin.title", false),
            ("Canvas/LuckySpinPopup/Panel/BonusChestBox/Title", "ui.spin.bonus_chest", false),
            ("Canvas/LuckySpinPopup/Panel/WheelHub/Label", "ui.spin.spin_upper", false),
            ("Canvas/LuckySpinPopup/Panel/SpinFreeBtn/Label", "ui.spin.free_spin", false),
            ("Canvas/LuckySpinPopup/Panel/SpinAdBtn/Label", "ui.spin.spin_upper", false),
            ("Canvas/LuckySpinPopup/Panel/SpinGemBtn/Label", "ui.spin.spin_upper", false),

            // DragonPassPopup
            ("Canvas/DragonPassPopup/Panel/Header/Title", "ui.shop.dragon_pass", false),
            ("Canvas/DragonPassPopup/Panel/Benefit_FreeAds/Sub", "ui.pass.free_ads_sub", false),
            ("Canvas/DragonPassPopup/Panel/Benefit_FreeAds/ValueBadge/Label", "ui.pass.badge_noads", false),
            ("Canvas/DragonPassPopup/Panel/Perk_MaxHearts/Sub", "ui.pass.max_hearts_sub", false),
            ("Canvas/DragonPassPopup/Panel/Perk_PassAvatar/Title", "ui.pass.avatar_title", false),
            ("Canvas/DragonPassPopup/Panel/Perk_PassAvatar/Sub", "ui.pass.avatar_sub", false),
            ("Canvas/DragonPassPopup/Panel/Perk_PassAvatar/ValueBadge/Label", "ui.pass.badge_pass", false),
            ("Canvas/DragonPassPopup/Panel/ValueRow/BestValueChip/Label", "ui.shop.best_value", false),

            // StarterPackPopup
            ("Canvas/StarterPackPopup/Panel/Header/Title", "ui.starter.header", false),
            ("Canvas/StarterPackPopup/Panel/Title", "ui.starter.title", false),
            ("Canvas/StarterPackPopup/Panel/SectionLabel", "ui.starter.pack_includes", false),
            ("Canvas/StarterPackPopup/Panel/RewardRow/Reward_Gems/Sub", "ui.shop.gems", false),
            ("Canvas/StarterPackPopup/Panel/RewardRow/Reward_Boosters/Sub", "ui.shop.boosters", false),
            ("Canvas/StarterPackPopup/Panel/FooterNote", "ui.starter.footer_note", false),

            // EditProfilePopup
            ("Canvas/EditProfilePopup/Panel/Header/Title", "ui.profile.title", false),
            ("Canvas/EditProfilePopup/Panel/NameHdr", "ui.profile.player_name", false),
            ("Canvas/EditProfilePopup/Panel/NameInput/Text Area/Placeholder", "ui.profile.enter_name", false),
            ("Canvas/EditProfilePopup/Panel/AvHdr", "ui.profile.choose_avatar", false),
            ("Canvas/EditProfilePopup/Panel/AvatarGrid/Avatar_0/LockOverlay/UnlockPill/Label", "ui.common.locked", false),
            ("Canvas/EditProfilePopup/Panel/AvatarGrid/Avatar_7/LockOverlay/UnlockPill/Label", "ui.profile.pass_tag", false),
            ("Canvas/EditProfilePopup/Panel/CancelBtn/Label", "ui.common.cancel_upper", false),
            ("Canvas/EditProfilePopup/Panel/SaveBtn/Label", "ui.common.save_upper", false),

            // ConfirmPurchasePopup
            ("Canvas/ConfirmPurchasePopup/Panel/Header/Title", "ui.confirm.title", false),
            ("Canvas/ConfirmPurchasePopup/Panel/CancelBtn/Label", "ui.common.cancel_upper", false),
            ("Canvas/ConfirmPurchasePopup/Panel/BuyBtn/Label", "ui.common.buy_upper", false),

            // SettingsPopup
            ("Canvas/SettingsPopup/Panel/Header/Title", "ui.settings.title", false),
            ("Canvas/SettingsPopup/Panel/MusicRow/Title", "ui.settings.music", false),
            ("Canvas/SettingsPopup/Panel/SoundRow/Title", "ui.settings.sound_effects", false),
            ("Canvas/SettingsPopup/Panel/HapticRow/Title", "ui.settings.vibration", false),
            ("Canvas/SettingsPopup/Panel/LanguageRow/Label", "ui.settings.language", false),
            ("Canvas/SettingsPopup/Panel/ThemeRow/Label", "ui.settings.theme", false),
            ("Canvas/SettingsPopup/Panel/LinksRow/SupportBtn/Label", "ui.settings.support", false),
            ("Canvas/SettingsPopup/Panel/LinksRow/RateUsBtn/Label", "ui.settings.rate_us", false),
            ("Canvas/SettingsPopup/Panel/LinksRow/PrivacyBtn/Label", "ui.settings.privacy", false),
            ("Canvas/SettingsPopup/Panel/IngameButtons/ResumeBtn/Label", "ui.settings.resume", false),
            ("Canvas/SettingsPopup/Panel/IngameButtons/RestartBtn/Label", "ui.settings.restart", false),
            ("Canvas/SettingsPopup/Panel/IngameButtons/HomeBtn/Label", "ui.settings.home", false),

            // DailyTaskPopup
            ("Canvas/DailyTaskPopup/Panel/Header/Title", "ui.daily.title_v4", false),
            ("Canvas/DailyTaskPopup/Panel/Tab_SignIn/Label", "ui.daily.tab_signin", false),
            ("Canvas/DailyTaskPopup/Panel/Tab_Daily/Label", "ui.daily.tab_daily", false),
            ("Canvas/DailyTaskPopup/Panel/Tab_Weekly/Label", "ui.daily.tab_weekly", false),
            ("Canvas/DailyTaskPopup/Panel/Tab_Achieve/Label", "ui.daily.tab_achieve", false),
            ("Canvas/DailyTaskPopup/Panel/TaskList/Task_0/ClaimBtn/Label", "ui.common.claim", false),
            ("Canvas/DailyTaskPopup/Panel/TaskList/Task_0/GoBtn/Label", "ui.common.go", false),
            ("Canvas/DailyTaskPopup/Panel/TaskList/Task_1/ClaimBtn/Label", "ui.common.claim", false),
            ("Canvas/DailyTaskPopup/Panel/TaskList/Task_1/GoBtn/Label", "ui.common.go", false),
            ("Canvas/DailyTaskPopup/Panel/TaskList/Task_2/ClaimBtn/Label", "ui.common.claim", false),
            ("Canvas/DailyTaskPopup/Panel/TaskList/Task_2/GoBtn/Label", "ui.common.go", false),
            ("Canvas/DailyTaskPopup/Panel/TaskList/Task_3/ClaimBtn/Label", "ui.common.claim", false),
            ("Canvas/DailyTaskPopup/Panel/TaskList/Task_3/GoBtn/Label", "ui.common.go", false),
            ("Canvas/DailyTaskPopup/Panel/TaskList/Task_4/ClaimBtn/Label", "ui.common.claim", false),
            ("Canvas/DailyTaskPopup/Panel/TaskList/Task_4/GoBtn/Label", "ui.common.go", false),

            // Other Popups
            ("Canvas/FailedPopup/Panel/Header/Title", "ui.failed.pond_full", false),
            ("Canvas/FailedPopup/Panel/Message", "ui.failed.pond_full_msg", false),
            ("Canvas/FailedPopup/Panel/PlayOnBtn/Label", "Continue", true),
            ("Canvas/FailedPopup/Panel/AdReviveBtn/Label", "ui.failed.free_revive", false),
            ("Canvas/FailedPopup/Panel/RestartBtn/Label", "ui.settings.restart", true),
            ("Canvas/VictoryPopup/Panel/Header/Title", "ui.victory.title", false),
            ("Canvas/VictoryPopup/Panel/ContinueBtn/Label", "Continue", true),
            ("Canvas/NoAdsPopup/Panel/Header/Title", "ui.noads.title", false),
            ("Canvas/NoAdsPopup/Panel/Line1", "ui.noads.v4_line1", false),
            ("Canvas/NoAdsPopup/Panel/Line2", "ui.noads.v4_line2", false),
            ("Canvas/NoAdsPopup/Panel/RestoreBtn/Label", "ui.noads.restore", false),
            ("Canvas/RateUsPopup/Panel/Header/Title", "ui.rate.title", false),
            ("Canvas/RateUsPopup/Panel/Title", "ui.rate.enjoy_title", false),
            ("Canvas/RateUsPopup/Panel/Subtitle", "ui.rate.subtitle", false),
            ("Canvas/RateUsPopup/Panel/SubmitBtn/Label", "ui.rate.submit_rating", false),
            ("Canvas/RateUsPopup/Panel/LaterBtn/Label", "ui.rate.maybe_later", false),
            ("Canvas/RewardInfoPopup/Panel/Header/Title", "ui.reward.header_title", false),
            ("Canvas/RewardInfoPopup/Panel/ClaimBtn/Label", "ui.common.claim_upper", false),
            ("Canvas/BoosterUnlockPopup/Panel/Header/Title", "ui.booster_unlock.title", false),
            ("Canvas/BoosterUnlockPopup/Panel/ClaimBtn/Label", "ui.common.claim_upper", false),
            ("Canvas/ChestInfoPopup/Panel/Hint", "ui.chest_info.hint", false),
        };

        [MenuItem("CarpFlow/V4/Sync Localization Database & V4 Scenes", priority = 25)]
        public static void SyncAllV4Localization()
        {
            var db = LocalizationDatabaseCreator.CreateOrUpdateDatabase();
            if (db == null)
            {
                Debug.LogError("[CarpFlowV4LocalizationSync] Failed to load or create LocalizationDatabase.");
                return;
            }

            var validKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (db.Entries != null)
            {
                foreach (var entry in db.Entries)
                {
                    if (entry != null && !string.IsNullOrEmpty(entry.key))
                        validKeys.Add(entry.key);
                }
            }

            SyncLoadingScene(validKeys);
            SyncMainV4Scene(validKeys);

            AssetDatabase.SaveAssets();
            Debug.Log("[CarpFlowV4LocalizationSync] Completed database rebuild + V4 scene LocalizedText wiring.");
        }

        private static void SyncLoadingScene(HashSet<string> validKeys)
        {
            var scene = EditorSceneManager.OpenScene(V4LoadingScenePath, OpenSceneMode.Single);
            int attached = 0;
            var statusObj = GameObject.Find("Canvas/StatusText");
            if (statusObj != null)
            {
                WireLocalizedText(statusObj, "ui.loading.loading", toUpper: false, validKeys);
                attached++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CarpFlowV4LocalizationSync] Saved {V4LoadingScenePath}: wired {attached} LocalizedText node(s).");
        }

        private static void SyncMainV4Scene(HashSet<string> validKeys)
        {
            var scene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);

            // Patch updated scene default texts so English inspector defaults match rebalanced config / non-arrow wording.
            var seg7Amt = FindTransformByPath(scene, "Canvas/LuckySpinPopup/Panel/Wheel/Segments/Seg_7/Amount")?.GetComponent<TMP_Text>();
            if (seg7Amt != null && seg7Amt.text != "10m")
            {
                seg7Amt.text = "10m";
                EditorUtility.SetDirty(seg7Amt);
            }

            var maxHeartsTitle = FindTransformByPath(scene, "Canvas/DragonPassPopup/Panel/Perk_MaxHearts/Title")?.GetComponent<TMP_Text>();
            if (maxHeartsTitle != null && maxHeartsTitle.text != "Max Hearts 5 to 7")
            {
                maxHeartsTitle.text = "Max Hearts 5 to 7";
                EditorUtility.SetDirty(maxHeartsTitle);
            }

            // Ensure FTUE lock overlays & toast exist and are wired on HomeScreen & TabBarItems.
            var homeScreen = Object.FindFirstObjectByType<HomeScreen>(FindObjectsInactive.Include);
            if (homeScreen != null)
            {
                EnsureFtueLockOverlaysInHome(homeScreen);
            }

            int removed = 0;
            foreach (string dynPath in DynamicManagedPaths)
            {
                var tr = FindTransformByPath(scene, dynPath);
                if (tr == null) continue;
                var oldLoc = tr.GetComponent<LocalizedText>();
                if (oldLoc != null)
                {
                    UnityEngine.Object.DestroyImmediate(oldLoc);
                    removed++;
                }
            }

            int wired = 0;
            foreach (var (path, key, toUpper) in MainV4StaticMappings)
            {
                var tr = FindTransformByPath(scene, path);
                if (tr == null) continue;
                if (WireLocalizedText(tr.gameObject, key, toUpper, validKeys))
                    wired++;
            }

            // Ensure compact badge/pill labels auto-shrink cleanly for Vietnamese & CJK strings
            foreach (var compact in new[]
            {
                ("Canvas/HomeScreen/KoiSanctuaryContent/GridScroll/Viewport/GridContent/CardTemplate/MythicBadge/Label", 11f),
                ("Canvas/HomeScreen/HomeContent/TopBar/HeartPill/TimerSub/Label", 11f),
                ("Canvas/CurrencyView/HeartPill/TimerSub/Label", 11f),
                ("Canvas/DragonPassPopup/Panel/Perk_MaxHearts/ValueBadge/Label", 14f),
                ("Canvas/SettingsPopup/Panel/LinksRow/PrivacyBtn/Label", 14f),
                ("Canvas/HomeScreen/DragonLeagueContent/LeagueBanner/TimerPill/Label", 14f),
                ("Canvas/DragonPassPopup/Panel/Benefit_FreeAds/Title", 16f),
            })
            {
                var tmp = FindTransformByPath(scene, compact.Item1)?.GetComponent<TMP_Text>();
                if (tmp != null)
                {
                    tmp.enableAutoSizing = true;
                    if (tmp.fontSizeMax <= 0f || tmp.fontSizeMax < tmp.fontSize) tmp.fontSizeMax = tmp.fontSize;
                    tmp.fontSizeMin = Mathf.Min(tmp.fontSizeMin > 0f ? tmp.fontSizeMin : compact.Item2, compact.Item2);
                    EditorUtility.SetDirty(tmp);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CarpFlowV4LocalizationSync] Saved {V4MainScenePath}: wired {wired} LocalizedText node(s), removed {removed} dynamic-state component(s).");
        }

        private static bool WireLocalizedText(GameObject go, string key, bool toUpper, HashSet<string> validKeys)
        {
            var tmp = go.GetComponent<TMP_Text>();
            if (tmp == null) return false;

            if (!validKeys.Contains(key))
            {
                Debug.LogError($"[CarpFlowV4LocalizationSync] Key '{key}' missing from LocalizationDatabase (node '{go.name}')!");
                return false;
            }

            var loc = go.GetComponent<LocalizedText>();
            if (loc == null) loc = go.AddComponent<LocalizedText>();

            bool useOutline = tmp.fontSharedMaterial != null &&
                              tmp.fontSharedMaterial.name.IndexOf("outline", StringComparison.OrdinalIgnoreCase) >= 0;

            var so = new SerializedObject(loc);
            so.FindProperty("changeFont").boolValue = true;
            so.FindProperty("useOutline").boolValue = useOutline;
            so.FindProperty("key").stringValue = key;
            so.FindProperty("toUpper").boolValue = toUpper;
            if (so.FindProperty("defaultFont").objectReferenceValue == null && tmp.font != null)
                so.FindProperty("defaultFont").objectReferenceValue = tmp.font;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(loc);
            return true;
        }

        public static void EnsureFtueLockOverlaysInHome(HomeScreen home)
        {
            if (home == null) return;

            Sprite shimmerRingSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI_V4/Sanctuary/v4_sanctuary_gold_ring.png");
            Sprite lockIconSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI_V4/Boosters/v4_booster_lock_icon_3d.png");
            Sprite lockPillSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI_V4/Boosters/v4_booster_locked_pill.png");
            Sprite toastBgSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI_V4/Boosters/v4_booster_toast_bg.png");
            Sprite toastLockSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI_V4/Boosters/v4_booster_toast_lock.png");
            TMP_FontAsset baseFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/CarpFlow/Art/Fonts/LilitaOne-Regular  SDF.asset");
            if (baseFont == null) baseFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/CarpFlow/Fonts/LilitaOne-Regular SDF.asset");

            var hso = new SerializedObject(home);
            var dailyBtn = hso.FindProperty("dailyTaskButton")?.objectReferenceValue as UnityEngine.UI.Button;
            var spinBtn = hso.FindProperty("luckySpinButton")?.objectReferenceValue as UnityEngine.UI.Button;
            var tabBar = hso.FindProperty("tabBar")?.objectReferenceValue as TabBar;

            var metaCfg = AssetDatabase.LoadAssetAtPath<MetaProgressionConfig>("Assets/CarpFlow/Data/MetaProgressionConfig.asset");
            int mapLv = metaCfg != null ? metaCfg.GetUnlockLevel(FeatureId.Map) : 4;
            int dailyLv = metaCfg != null ? metaCfg.GetUnlockLevel(FeatureId.DailyTask) : 6;
            int spinLv = metaCfg != null ? metaCfg.GetUnlockLevel(FeatureId.LuckySpin) : 8;
            int koiLv = metaCfg != null ? metaCfg.GetUnlockLevel(FeatureId.KoiDex) : 12;
            int leagueLv = metaCfg != null ? metaCfg.GetUnlockLevel(FeatureId.League) : 16;

            GameObject dailyOverlay = null;
            TMP_Text dailyLvLbl = null;
            if (dailyBtn != null)
            {
                EnsureSideFeatureLockOverlay(dailyBtn.transform, shimmerRingSpr, lockIconSpr, lockPillSpr, baseFont, $"Lv. {dailyLv}", out dailyOverlay, out dailyLvLbl);
            }

            GameObject spinOverlay = null;
            TMP_Text spinLvLbl = null;
            if (spinBtn != null)
            {
                EnsureSideFeatureLockOverlay(spinBtn.transform, shimmerRingSpr, lockIconSpr, lockPillSpr, baseFont, $"Lv. {spinLv}", out spinOverlay, out spinLvLbl);
            }

            if (tabBar != null && tabBar.Tabs != null)
            {
                foreach (var tab in tabBar.Tabs)
                {
                    if (tab == null) continue;
                    int tabUnlock = tab.TabId switch
                    {
                        "Map" => mapLv,
                        "KoiDex" => koiLv,
                        "League" => leagueLv,
                        _ => 1
                    };
                    if (tabUnlock <= 1) continue;
                    EnsureTabLockOverlay(tab, shimmerRingSpr, lockIconSpr, lockPillSpr, baseFont, $"Lv. {tabUnlock}");
                }
            }

            EnsureFeatureLockedToast(home.transform, toastBgSpr, toastLockSpr, baseFont, out var toastRt, out var toastCg, out var toastTxt, out var toastLockIcon);

            hso.FindProperty("dailyLockOverlay").objectReferenceValue = dailyOverlay;
            hso.FindProperty("dailyLockLevelLabel").objectReferenceValue = dailyLvLbl;
            hso.FindProperty("spinLockOverlay").objectReferenceValue = spinOverlay;
            hso.FindProperty("spinLockLevelLabel").objectReferenceValue = spinLvLbl;
            hso.FindProperty("featureLockedToastRoot").objectReferenceValue = toastRt;
            hso.FindProperty("featureLockedToastCg").objectReferenceValue = toastCg;
            hso.FindProperty("featureLockedToastText").objectReferenceValue = toastTxt;
            hso.FindProperty("featureLockedToastLockIcon").objectReferenceValue = toastLockIcon;
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(home);
        }

        private static void EnsureSpriteImport(string assetPath)
        {
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) return;
            bool changed = false;
            if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; changed = true; }
            if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; changed = true; }
            if (!imp.sRGBTexture) { imp.sRGBTexture = true; changed = true; }
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect)
            {
                settings.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(settings);
                changed = true;
            }
            if (changed) imp.SaveAndReimport();
        }

        private static RectTransform EnsureUiChild(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing as RectTransform;
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void StretchRect(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            rt.localScale = Vector3.one;
        }

        private static T EnsureComp<T>(GameObject go) where T : Component
        {
            if (go == null) return null;
            var comp = go.GetComponent<T>();
            return comp != null ? comp : go.AddComponent<T>();
        }

        private static void EnsureSideFeatureLockOverlay(
            Transform badgeRoot,
            Sprite shimmerRingSpr,
            Sprite lockIconSpr,
            Sprite lockPillSpr,
            TMP_FontAsset font,
            string lvText,
            out GameObject overlayGo,
            out TMP_Text lvLabel)
        {
            var ovRt = EnsureUiChild(badgeRoot, "LockOverlay");
            StretchRect(ovRt);
            ovRt.SetAsLastSibling();
            var cg = EnsureComp<CanvasGroup>(ovRt.gameObject);
            cg.alpha = 1f;
            cg.blocksRaycasts = false;
            cg.interactable = false;

            var oldOrb = ovRt.Find("FrostedOrb");
            if (oldOrb != null) Object.DestroyImmediate(oldOrb.gameObject);

            var shimmerRt = EnsureUiChild(ovRt, "ShimmerRing");
            shimmerRt.anchorMin = shimmerRt.anchorMax = shimmerRt.pivot = new Vector2(0.5f, 0.5f);
            shimmerRt.anchoredPosition = new Vector2(0f, 8f);
            shimmerRt.sizeDelta = new Vector2(146f, 146f);
            var shimmerImg = EnsureComp<UnityEngine.UI.Image>(shimmerRt.gameObject);
            shimmerImg.sprite = shimmerRingSpr;
            shimmerImg.color = new Color(1f, 0.88f, 0.41f, 0f);
            shimmerImg.preserveAspect = true;
            shimmerImg.raycastTarget = false;
            shimmerRt.gameObject.SetActive(false);

            var iconRt = EnsureUiChild(ovRt, "LockIcon");
            iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(0f, 10f);
            iconRt.sizeDelta = new Vector2(60f, 68f);
            iconRt.localScale = Vector3.one;
            iconRt.localEulerAngles = Vector3.zero;
            var iconImg = EnsureComp<UnityEngine.UI.Image>(iconRt.gameObject);
            iconImg.sprite = lockIconSpr;
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var pillRt = EnsureUiChild(ovRt, "UnlockPill");
            pillRt.anchorMin = pillRt.anchorMax = new Vector2(0.5f, 0f);
            pillRt.pivot = new Vector2(0.5f, 0.5f);
            pillRt.anchoredPosition = new Vector2(0f, 18f);
            pillRt.sizeDelta = new Vector2(138f, 44f);
            var pillImg = EnsureComp<UnityEngine.UI.Image>(pillRt.gameObject);
            pillImg.sprite = lockPillSpr;
            pillImg.color = Color.white;
            pillImg.type = UnityEngine.UI.Image.Type.Simple;
            pillImg.preserveAspect = false;
            pillImg.raycastTarget = false;

            var lblRt = EnsureUiChild(pillRt, "Label");
            StretchRect(lblRt, 8f, 2f, 8f, 2f);
            lvLabel = EnsureComp<TextMeshProUGUI>(lblRt.gameObject);
            if (font != null && lvLabel.font == null) lvLabel.font = font;
            lvLabel.text = lvText;
            lvLabel.fontSize = 22f;
            lvLabel.enableAutoSizing = true;
            lvLabel.fontSizeMin = 13f;
            lvLabel.fontSizeMax = 22f;
            lvLabel.fontStyle = FontStyles.Bold;
            lvLabel.color = new Color32(220, 235, 255, 255);
            lvLabel.alignment = TextAlignmentOptions.Center;
            lvLabel.textWrappingMode = TextWrappingModes.NoWrap;
            lvLabel.raycastTarget = false;

            overlayGo = ovRt.gameObject;
            overlayGo.SetActive(false);
            EditorUtility.SetDirty(overlayGo);
        }

        private static void EnsureTabLockOverlay(
            TabBarItem tab,
            Sprite shimmerRingSpr,
            Sprite lockIconSpr,
            Sprite lockPillSpr,
            TMP_FontAsset font,
            string lvText)
        {
            var ovRt = EnsureUiChild(tab.transform, "LockOverlay");
            StretchRect(ovRt);
            ovRt.SetAsLastSibling();
            var cg = EnsureComp<CanvasGroup>(ovRt.gameObject);
            cg.alpha = 1f;
            cg.blocksRaycasts = false;
            cg.interactable = false;

            var oldBg = ovRt.Find("LockBackdrop");
            if (oldBg != null) Object.DestroyImmediate(oldBg.gameObject);

            var shimmerRt = EnsureUiChild(ovRt, "ShimmerRing");
            shimmerRt.anchorMin = shimmerRt.anchorMax = shimmerRt.pivot = new Vector2(0.5f, 0.5f);
            shimmerRt.anchoredPosition = new Vector2(0f, 14f);
            shimmerRt.sizeDelta = new Vector2(90f, 90f);
            var shimmerImg = EnsureComp<UnityEngine.UI.Image>(shimmerRt.gameObject);
            shimmerImg.sprite = shimmerRingSpr;
            shimmerImg.color = new Color(1f, 0.88f, 0.41f, 0f);
            shimmerImg.preserveAspect = true;
            shimmerImg.raycastTarget = false;
            shimmerRt.gameObject.SetActive(false);

            var iconRt = EnsureUiChild(ovRt, "LockIcon");
            iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(0f, 14f);
            iconRt.sizeDelta = new Vector2(48f, 54f);
            iconRt.localScale = Vector3.one;
            iconRt.localEulerAngles = Vector3.zero;
            var iconImg = EnsureComp<UnityEngine.UI.Image>(iconRt.gameObject);
            iconImg.sprite = lockIconSpr;
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var pillRt = EnsureUiChild(ovRt, "UnlockPill");
            pillRt.anchorMin = pillRt.anchorMax = pillRt.pivot = new Vector2(0.5f, 0.5f);
            pillRt.anchoredPosition = new Vector2(0f, -56f);
            pillRt.sizeDelta = new Vector2(116f, 40f);
            var pillImg = EnsureComp<UnityEngine.UI.Image>(pillRt.gameObject);
            pillImg.sprite = lockPillSpr;
            pillImg.color = Color.white;
            pillImg.type = UnityEngine.UI.Image.Type.Simple;
            pillImg.preserveAspect = false;
            pillImg.raycastTarget = false;

            var lblRt = EnsureUiChild(pillRt, "Label");
            StretchRect(lblRt, 8f, 2f, 8f, 2f);
            var lvLbl = EnsureComp<TextMeshProUGUI>(lblRt.gameObject);
            if (font != null && lvLbl.font == null) lvLbl.font = font;
            lvLbl.text = lvText;
            lvLbl.fontSize = 20f;
            lvLbl.enableAutoSizing = true;
            lvLbl.fontSizeMin = 12f;
            lvLbl.fontSizeMax = 20f;
            lvLbl.fontStyle = FontStyles.Bold;
            lvLbl.color = new Color32(220, 235, 255, 255);
            lvLbl.alignment = TextAlignmentOptions.Center;
            lvLbl.textWrappingMode = TextWrappingModes.NoWrap;
            lvLbl.raycastTarget = false;

            ovRt.gameObject.SetActive(false);

            var tso = new SerializedObject(tab);
            tso.FindProperty("lockIndicator").objectReferenceValue = ovRt.gameObject;
            tso.FindProperty("lockLevelLabel").objectReferenceValue = lvLbl;
            tso.FindProperty("lockIconTransform").objectReferenceValue = iconRt;
            tso.FindProperty("lockShimmerImage").objectReferenceValue = shimmerImg;
            tso.FindProperty("lockedIconAlpha").floatValue = 0.42f;
            tso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tab);
        }

        private static void EnsureFeatureLockedToast(
            Transform homeRoot,
            Sprite toastBgSpr,
            Sprite toastLockSpr,
            TMP_FontAsset font,
            out RectTransform toastRt,
            out CanvasGroup toastCg,
            out TMP_Text toastTxt,
            out GameObject toastLockIcon)
        {
            toastRt = EnsureUiChild(homeRoot, "FeatureLockedToast");
            toastRt.anchorMin = toastRt.anchorMax = toastRt.pivot = new Vector2(0.5f, 0.5f);
            toastRt.anchoredPosition = new Vector2(0f, -40f);
            toastRt.sizeDelta = new Vector2(592f, 116f);
            toastRt.localScale = Vector3.one;
            toastRt.SetAsLastSibling();

            toastCg = EnsureComp<CanvasGroup>(toastRt.gameObject);
            toastCg.blocksRaycasts = false;
            toastCg.interactable = false;
            toastCg.alpha = 0f;

            var bgRt = EnsureUiChild(toastRt, "Bg");
            StretchRect(bgRt);
            var bgImg = EnsureComp<UnityEngine.UI.Image>(bgRt.gameObject);
            bgImg.sprite = toastBgSpr;
            bgImg.color = Color.white;
            bgImg.type = UnityEngine.UI.Image.Type.Simple;
            bgImg.preserveAspect = true;
            bgImg.raycastTarget = false;

            var contentRt = EnsureUiChild(toastRt, "Content");
            contentRt.anchorMin = contentRt.anchorMax = contentRt.pivot = new Vector2(0.5f, 0.5f);
            contentRt.anchoredPosition = new Vector2(0f, 10f);
            contentRt.sizeDelta = new Vector2(536f, 68f);
            var hlg = EnsureComp<UnityEngine.UI.HorizontalLayoutGroup>(contentRt.gameObject);
            hlg.padding = new RectOffset(24, 24, 0, 0);
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var lockRt = EnsureUiChild(contentRt, "LockIcon");
            lockRt.sizeDelta = new Vector2(34f, 38f);
            var lockImg = EnsureComp<UnityEngine.UI.Image>(lockRt.gameObject);
            lockImg.sprite = toastLockSpr;
            lockImg.color = Color.white;
            lockImg.type = UnityEngine.UI.Image.Type.Simple;
            lockImg.preserveAspect = true;
            lockImg.raycastTarget = false;
            var lockLe = EnsureComp<UnityEngine.UI.LayoutElement>(lockRt.gameObject);
            lockLe.minWidth = 34f;
            lockLe.preferredWidth = 34f;
            lockLe.preferredHeight = 38f;
            toastLockIcon = lockRt.gameObject;

            var txtRt = EnsureUiChild(contentRt, "ToastText");
            txtRt.sizeDelta = new Vector2(310f, 56f);
            if (txtRt.TryGetComponent<UnityEngine.UI.ContentSizeFitter>(out var existingCsf))
                Object.DestroyImmediate(existingCsf);
            toastTxt = EnsureComp<TextMeshProUGUI>(txtRt.gameObject);
            if (font != null && toastTxt.font == null) toastTxt.font = font;
            toastTxt.text = "Map unlocks at Level 4!";
            toastTxt.fontSize = 27f;
            toastTxt.enableAutoSizing = true;
            toastTxt.fontSizeMin = 16f;
            toastTxt.fontSizeMax = 27f;
            toastTxt.fontStyle = FontStyles.Bold;
            toastTxt.color = new Color32(255, 232, 163, 255);
            toastTxt.alignment = TextAlignmentOptions.Center;
            toastTxt.textWrappingMode = TextWrappingModes.NoWrap;
            toastTxt.margin = Vector4.zero;
            toastTxt.raycastTarget = false;
            var txtLe = EnsureComp<UnityEngine.UI.LayoutElement>(txtRt.gameObject);
            txtLe.minWidth = 0f;
            txtLe.preferredWidth = 310f;
            txtLe.flexibleWidth = 0f;

            toastRt.gameObject.SetActive(false);
            EditorUtility.SetDirty(toastRt.gameObject);
        }

        private static Transform FindTransformByPath(Scene scene, string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string[] parts = path.Split('/');
            if (parts.Length == 0) return null;

            GameObject[] roots = scene.GetRootGameObjects();
            Transform current = null;
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == parts[0])
                {
                    current = roots[i].transform;
                    break;
                }
            }
            if (current == null) return null;

            for (int i = 1; i < parts.Length; i++)
            {
                current = current.Find(parts[i]);
                if (current == null) return null;
            }
            return current;
        }

        public static void RunSyncAndCapture(string outDir)
        {
            SyncAllV4Localization();
            Directory.CreateDirectory(outDir);

            var loc = LocalizationManager.Instance;
            var setAllInactiveMi = typeof(CarpFlowV4UIBuilder).GetMethod("SetAllViewsInactive", BindingFlags.Static | BindingFlags.NonPublic);
            var captureMi = typeof(CarpFlowV4UIBuilder).GetMethod("CaptureCanvas", BindingFlags.Static | BindingFlags.NonPublic);
            var findRouterMi = typeof(CarpFlowV4UIBuilder).GetMethod("FindMainRouter", BindingFlags.Static | BindingFlags.NonPublic);

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            var tempLevel = ScriptableObject.CreateInstance<LevelDefinition>();
            tempLevel.hideFlags = HideFlags.HideAndDontSave;
            HomeScreen home = null;

            try
            {
                var mainScene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
                var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CarpFlow/Data/GameConfig.asset");

                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 18;
                memData.gems = 2450;
                memData.walletInitialized = true;
                memData.languageCode = "en";
                memData.boosters = new[] { 3, 2, 1 };
                memData.boosterUnlocked = new[] { true, true, true };
                memData.spinDate = SaveService.Today;
                memData.freeSpinsUsed = 0;
                memData.adSpinsUsed = 0;
                memData.gemSpinsUsed = 0;
                memData.dailyDate = string.Empty;
                memData.dailyTaskIds = System.Array.Empty<int>();
                memData.dailyTaskRewards = System.Array.Empty<Reward>();
                memData.dailyProgress = System.Array.Empty<int>();
                memData.dailyClaimed = System.Array.Empty<bool>();
                memData.dailyMilestonesClaimed = new bool[5];

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                var syncLedgerMi = ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                syncLedgerMi?.Invoke(ledger, new object[] { memData });

                void SetTestLevel(int lv)
                {
                    memData.level = lv;
                    syncLedgerMi?.Invoke(ledger, new object[] { memData });
                }

                var eco = new CarpFlow.Core.EconomyService(save);
                var curve = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curve);
                var spinSvc = new LuckySpinService(save, cfg.luckySpin, eco);
                var shopSvc = new ShopService(save, cfg.shop, eco, null);
                var dailySvc = new DailyTaskService(save, cfg.dailyTasks, eco);
                var fishSvc = new FishCollectionService(save, cfg.fishCollection, eco);

                float[] sampleRatios = { 1f, 0.6f, 0.4f, 0.33f, 0.15f };
                for (int i = 0; i < dailySvc.Count && i < sampleRatios.Length; i++)
                {
                    int target = dailySvc.Get(i)?.target ?? 1;
                    int val = i == 0
                        ? target
                        : Mathf.Clamp(Mathf.RoundToInt(target * sampleRatios[i]), 1, Mathf.Max(1, target - 1));
                    memData.dailyProgress[i] = val;
                }
                syncLedgerMi?.Invoke(ledger, new object[] { memData });

                var router = (UIRouter)findRouterMi.Invoke(null, new object[] { mainScene });
                var canvas = router.GetComponent<Canvas>();

                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                Services.Register(save);
                Services.Register<CarpFlow.Core.EconomyService>(eco);
                Services.Register<CarpFlow.EconomyService>(eco);
                Services.Register(curve);
                Services.Register(prog);
                Services.Register(spinSvc);
                Services.Register(shopSvc);
                Services.Register(dailySvc);
                Services.Register(fishSvc);
                Services.Register(router);

                home = router.GetComponentInChildren<HomeScreen>(true);
                var spin = router.GetComponentInChildren<LuckySpinPopup>(true);
                var pass = router.GetComponentInChildren<DragonPassPopup>(true);
                var starter = router.GetComponentInChildren<StarterPackPopup>(true);
                var profile = router.GetComponentInChildren<EditProfilePopup>(true);
                var settings = router.GetComponentInChildren<SettingsPopup>(true);
                var daily = router.GetComponentInChildren<DailyTaskPopup>(true);
                var hud = router.GetComponentInChildren<GameHUD>(true);
                var overlayCv = router.transform.Find("CurrencyView")?.gameObject;

                var shop = home.GetComponentInChildren<ShopView>(true);
                var map = home.GetComponentInChildren<MapTabView>(true);
                var sanctuary = home.GetComponentInChildren<KoiSanctuaryTabView>(true);
                var league = home.GetComponentInChildren<DragonLeagueTabView>(true);

                void AwakeAndShow(Component comp, string onShowName = "OnShow")
                {
                    if (comp == null) return;
                    comp.gameObject.SetActive(true);
                    comp.transform.SetAsLastSibling();
                    var cg = comp.GetComponent<CanvasGroup>();
                    if (cg != null) cg.alpha = 1f;
                    var awakeMi = comp.GetType().GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance);
                    awakeMi?.Invoke(comp, null);
                    var showMi = comp.GetType().GetMethod(onShowName, BindingFlags.NonPublic | BindingFlags.Instance);
                    showMi?.Invoke(comp, null);
                }

                void SetLang(string code)
                {
                    loc.SetLanguage(code);
                    foreach (var lt in Object.FindObjectsByType<LocalizedText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        lt.Refresh();
                }

                void Snap(string fileName, bool uiOnly = true)
                {
                    captureMi.Invoke(null, new object[] { canvas, Path.Combine(outDir, fileName), uiOnly, 856, 1852, null });
                }

                void ShowOverlayCurrency(bool visible)
                {
                    if (overlayCv == null) return;
                    overlayCv.SetActive(visible);
                    if (visible)
                    {
                        if (overlayCv.TryGetComponent<CanvasGroup>(out var cg)) cg.alpha = 1f;
                        var cvComp = overlayCv.GetComponent<CurrencyView>();
                        cvComp?.SetShown(eco.Gems);
                        cvComp?.RefreshHearts();
                    }
                }

                SetLang("en");
                ShowOverlayCurrency(false);
                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                SetTestLevel(3);
                AwakeAndShow(home);
                home.GetComponentInChildren<TabBar>(true)?.RefreshTabs();
                home.SwitchTab("Home");
                home.Refresh();
                home.ShowFeatureLockedToast(FeatureId.LuckySpin, autoHide: false);
                Snap("en_home_ftue_lv3.png");

                SetLang("vi");
                home.Refresh();
                home.ShowFeatureLockedToast(FeatureId.LuckySpin, autoHide: false);
                Snap("vi_home_ftue_lv3.png");

                SetTestLevel(4);
                typeof(HomeScreen).GetMethod("KillFtueLockTweens", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(home, null);
                home.Refresh();
                home.SwitchTab("Map");
                map.SetMode(false);
                Snap("vi_map_adv_lv4_locked_chal.png");

                SetTestLevel(18);
                SetLang("en");
                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(spin);
                ShowOverlayCurrency(true);
                Snap("en_luckyspin.png");
                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(pass);
                ShowOverlayCurrency(true);
                Snap("en_dragonpass.png");

                SetLang("vi");
                ShowOverlayCurrency(false);
                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(home);
                home.GetComponentInChildren<TabBar>(true)?.RefreshTabs();
                home.SwitchTab("Home");
                home.Refresh();
                Snap("vi_home.png");

                home.SwitchTab("Map");
                map.SetMode(false);
                Snap("vi_map_adv.png");
                map.SetMode(true);
                Snap("vi_map_chal.png");

                home.SwitchTab("KoiDex");
                sanctuary.Refresh();
                Snap("vi_sanctuary.png");

                home.SwitchTab("League");
                league.SetMode(false);
                Snap("vi_league.png");
                league.SetMode(true);
                Snap("vi_league_global.png");

                home.SwitchTab("Shop");
                shop.Refresh();
                Snap("vi_shop.png");

                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(spin);
                ShowOverlayCurrency(true);
                Snap("vi_luckyspin.png");

                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(pass);
                ShowOverlayCurrency(true);
                Snap("vi_dragonpass.png");

                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(starter);
                ShowOverlayCurrency(true);
                Snap("vi_starterpack.png");

                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(profile);
                ShowOverlayCurrency(true);
                Snap("vi_editprofile.png");

                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(settings);
                ShowOverlayCurrency(true);
                Snap("vi_settings.png");

                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(daily);
                ShowOverlayCurrency(true);
                Snap("vi_dailytask.png");

                ShowOverlayCurrency(false);
                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                var ctrl = Object.FindFirstObjectByType<GameController>();
                Services.Register(ctrl);
                tempLevel.levelNumber = 12;
                tempLevel.difficulty = LevelDifficulty.Hard;
                typeof(GameController).GetProperty("State", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(ctrl, GameState.Playing);
                typeof(GameController).GetProperty("Level", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(ctrl, tempLevel);
                AwakeAndShow(hud);
                hud.ShowLockedBoosterToast(BoosterId.Vortex, 15, autoHide: false);
                Snap("vi_hud.png");

                SetLang("ko");
                ShowOverlayCurrency(false);
                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(home);
                home.SwitchTab("Home");
                home.Refresh();
                Snap("ko_home.png");
                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(pass);
                ShowOverlayCurrency(true);
                Snap("ko_dragonpass.png");

                SetLang("zh");
                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(pass);
                ShowOverlayCurrency(true);
                Snap("zh_dragonpass.png");
                setAllInactiveMi.Invoke(null, new object[] { router.transform });
                AwakeAndShow(settings);
                ShowOverlayCurrency(true);
                Snap("zh_settings.png");

                Debug.Log("[CarpFlowV4LocalizationSync] Captured 23 verification screenshots to " + outDir);
            }
            finally
            {
                if (home != null)
                {
                    typeof(HomeScreen).GetMethod("KillFtueLockTweens", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(home, null);
                }
                loc?.SetLanguage("en");
                Object.DestroyImmediate(memData);
                Object.DestroyImmediate(tempLevel);
                EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
            }
        }

        public static string VerifyDailyTaskPacing30Days()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CarpFlow/Data/GameConfig.asset");
            if (cfg == null || cfg.dailyTasks == null)
                throw new System.InvalidOperationException("Missing GameConfig/DailyTaskConfig");

            typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static)?.SetValue(null, cfg);

            var pickMi = typeof(DailyTaskService).GetMethod("PickBalancedDailyTaskIds", BindingFlags.NonPublic | BindingFlags.Instance);
            var effortMi = typeof(DailyTaskService).GetMethod("EstimateEffort", BindingFlags.NonPublic | BindingFlags.Static);
            if (pickMi == null || effortMi == null)
                throw new System.InvalidOperationException("Missing PickBalancedDailyTaskIds or EstimateEffort");

            int milestoneSum = 0;
            for (int i = 0; i < cfg.dailyTasks.milestoneChests.Length; i++)
                milestoneSum += cfg.dailyTasks.milestoneChests[i].reward.amount;
            if (milestoneSum != 60)
                throw new System.InvalidOperationException($"Expected milestone sum 60, got {milestoneSum}");
            if (cfg.dailyTasks.streakMaxGemReward != 25)
                throw new System.InvalidOperationException($"Expected streakMaxGemReward 25, got {cfg.dailyTasks.streakMaxGemReward}");

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            int spinCountLv6 = 0;
            int spinCountLv18 = 0;
            try
            {
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.dailyDate = SaveService.Today;
                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var eco = new CarpFlow.Core.EconomyService(save);
                var daily = new DailyTaskService(save, cfg.dailyTasks, eco);

                int[] testLevels = { 6, 18 };
                for (int li = 0; li < testLevels.Length; li++)
                {
                    int lv = testLevels[li];
                    memData.level = lv;
                    memData.boosterUnlocked = lv >= 8 ? new[] { true, true, true } : new[] { true, false, false };

                    for (int d = 1; d <= 30; d++)
                    {
                        var rng = new System.Random($"2026-12-{d:D2}".GetHashCode());
                        var ids = (int[])pickMi.Invoke(daily, new object[] { 5, rng });
                        if (ids == null || ids.Length != 5)
                            throw new System.InvalidOperationException($"Lv.{lv} day {d}: expected 5 tasks, got {ids?.Length ?? -1}");

                        var seenTypes = new System.Collections.Generic.HashSet<DailyTaskType>();
                        float[] eff = new float[5];
                        for (int s = 0; s < 5; s++)
                        {
                            var t = cfg.dailyTasks.pool[ids[s]];
                            if (!seenTypes.Add(t.type))
                                throw new System.InvalidOperationException($"Lv.{lv} day {d}: duplicate DailyTaskType {t.type}");
                            eff[s] = (float)effortMi.Invoke(null, new object[] { t });
                            if (t.type == DailyTaskType.SpinWheel)
                            {
                                if (lv < 8) spinCountLv6++;
                                else spinCountLv18++;
                            }
                        }

                        if (!(eff[0] <= eff[1] && eff[1] <= eff[2] && eff[2] <= eff[4]))
                        {
                            throw new System.InvalidOperationException(
                                $"Lv.{lv} day {d}: pacing curve violated ({eff[0]:F2}, {eff[1]:F2}, {eff[2]:F2}, capstone={eff[4]:F2})");
                        }
                    }
                }

                if (spinCountLv6 != 0)
                    throw new System.InvalidOperationException($"Expected 0 SpinWheel tasks at Lv.6, got {spinCountLv6}");
                if (spinCountLv18 <= 0)
                    throw new System.InvalidOperationException("Expected SpinWheel tasks to appear at Lv.18 across 30 days");

                return $"PASS 30d@Lv6&Lv18: spinLv6={spinCountLv6}, spinLv18={spinCountLv18}, distinctTypes=5/5, escalatingCurve=OK, milestoneSum={milestoneSum}, streakMax={cfg.dailyTasks.streakMaxGemReward}";
            }
            finally
            {
                Object.DestroyImmediate(memData);
            }
        }
    }
}
