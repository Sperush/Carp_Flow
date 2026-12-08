using System.Collections.Generic;
using CarpFlow.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Builds &amp; wires the feature popups (Settings, Daily Task, Lucky Spin, No Ads, Rate Us, Booster Unlock),
    /// the Shop tab and the Home red-dot badges inside CarpFlow_Main, following the Figma layout
    /// (reference 856x1852). Idempotent: objects are found by name and updated, never duplicated.
    /// Gameplay HUD / Victory / Failed / Difficulty / UseBooster UIs are NOT touched.
    /// </summary>
    public static class CarpFlowPopupBuilder
    {
        private const string ScenePath = "Assets/CarpFlow/Scenes/CarpFlow_Main.unity";
        private const string ArtUI = "Assets/CarpFlow/Art/UI/";
        private const string ArtPopups = "Assets/CarpFlow/Art/Popups/";
        private const string FontPath = "Assets/CarpFlow/Fonts/LilitaOne-Regular  SDF.asset";
        private const string FontOutlinePath = "Assets/CarpFlow/Fonts/LilitaOne-Regular Outline Atlas Material.mat";
        private const string BoosterConfigPath = "Assets/CarpFlow/Data/BoosterConfig.asset";
        private const string SpinConfigPath = "Assets/CarpFlow/Data/LuckySpinConfig.asset";

        private static readonly Color TitleYellow = new Color(1f, 0.89f, 0.29f);
        private static readonly Color SoftBlue = new Color(0.78f, 0.85f, 1f);

        private static TMP_FontAsset _font;
        private static Material _outline;

        [MenuItem("CarpFlow/Build Feature Popups")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow", "Exit Play Mode before building popups.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            PrepareSpriteBorders();
            LoadFonts();

            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[PopupBuilder] Main Canvas with UIRouter + views not found.");
                return;
            }

            var root = router.transform;
            int built = 0;
            built += Run<SettingsPopup>(root, BuildSettings);
            built += Run<DailyTaskPopup>(root, BuildDailyTask);
            built += Run<LuckySpinPopup>(root, BuildLuckySpin);
            built += Run<NoAdsPopup>(root, BuildNoAds);
            built += Run<RateUsPopup>(root, BuildRateUs);
            built += Run<BoosterUnlockPopup>(root, BuildBoosterUnlock);
            built += Run<HomeScreen>(root, BuildHome);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PopupBuilder] Built/updated {built} views in {scene.name}.");
        }

        /// <summary>
        /// Builds ONLY the chest info popup and wires the chest cards' buttons.
        /// Does not touch the Shop layout or any other popup.
        /// </summary>
        [MenuItem("CarpFlow/Build Chest Info Popup Only")]
        public static void BuildChestInfoOnly()
        {
            if (EditorApplication.isPlaying) return;
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            LoadFonts();
            var router = FindMainRouter(scene);
            if (router == null) return;

            EnsureView<ChestInfoPopup>(router.transform, "ChestInfoPopup");
            Run<ChestInfoPopup>(router.transform, BuildChestInfo);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[PopupBuilder] ChestInfoPopup built. Wire ShopView.bronzeChestCard / silverChestCard manually if needed.");
        }

        // ───────────────────────────── Setup ─────────────────────────────

        private static UIRouter FindMainRouter(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
            foreach (var r in go.GetComponentsInChildren<UIRouter>(true))
                if (r.GetComponentsInChildren<UIView>(true).Length > 0)
                    return r;
            return null;
        }

        private static int Run<T>(Transform root, System.Action<T> build) where T : Component
        {
            var view = root.GetComponentInChildren<T>(true);
            if (view == null)
            {
                Debug.LogWarning($"[PopupBuilder] {typeof(T).Name} not found under {root.name}, skipped.");
                return 0;
            }
            build(view);
            EditorUtility.SetDirty(view);
            return 1;
        }

        /// <summary>Creates the popup root (CanvasGroup + component) when the scene does not have it yet.</summary>
        private static void EnsureView<T>(Transform root, string name) where T : UIView
        {
            if (root.GetComponentInChildren<T>(true) != null) return;
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.layer = root.gameObject.layer;
            go.transform.SetParent(root, false);
            go.AddComponent<T>();
        }

        private static void LoadFonts()
        {
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (_font == null)
            {
                foreach (var guid in AssetDatabase.FindAssets("LilitaOne t:TMP_FontAsset"))
                {
                    _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                    if (_font != null) break;
                }
            }

            _outline = AssetDatabase.LoadAssetAtPath<Material>(FontOutlinePath);
            // Only use the preset if it was generated for this font's atlas.
            if (_outline != null && _font != null && _outline.HasProperty("_MainTex") &&
                _outline.GetTexture("_MainTex") != _font.atlasTexture)
                _outline = null;
        }

        /// <summary>Adds 9-slice borders to stretchable art that was imported without them.</summary>
        private static void PrepareSpriteBorders()
        {
            var borders = new Dictionary<string, Vector4>
            {
                // x=left, y=bottom, z=right, w=top (pixels)
                { "panel_inner.png", new Vector4(40, 40, 40, 40) },
                { "slider_bg.png", new Vector4(60, 60, 60, 60) },
                { "slider_fill.png", new Vector4(22, 22, 22, 22) },
                { "task_item_bg.png", new Vector4(40, 40, 40, 40) },
                { "shop_section_gems.png", new Vector4(36, 36, 36, 100) },
                { "shop_section_booster.png", new Vector4(36, 36, 36, 100) },
                { "shop_section_chest.png", new Vector4(36, 36, 36, 100) },
                { "shop_section_special.png", new Vector4(36, 36, 36, 100) },
                { "shop_card_gems.png", new Vector4(36, 36, 36, 36) },
                { "shop_card_booster.png", new Vector4(36, 36, 36, 36) },
                { "shop_card_chest.png", new Vector4(36, 36, 36, 36) },
                { "shop_card_pass.png", new Vector4(36, 36, 36, 36) },
                { "shop_card_gift.png", new Vector4(36, 36, 36, 36) },
                { "shop_btn_buy.png", new Vector4(30, 30, 30, 30) },
            };

            foreach (var kv in borders)
            {
                var importer = AssetImporter.GetAtPath(ArtUI + kv.Key) as TextureImporter;
                if (importer == null || importer.spriteBorder != Vector4.zero) continue;
                importer.spriteBorder = kv.Value;
                importer.SaveAndReimport();
            }
        }

        // ───────────────────────────── Settings ─────────────────────────────

        private static void BuildSettings(SettingsPopup p)
        {
            var panel = SetupPanel(p, new Vector2(0, -20), new Vector2(652, 700), "SETTING", out var close);

            var row = Place(Child(panel, "ToggleRow"), new Vector2(0, 120), new Vector2(540, 148));
            Img(row, "panel_inner.png", new Color(0.35f, 0.62f, 0.72f, 0.55f));
            var music = IconButton(row, "MusicBtn", "icon_music.png", new Vector2(-150, 0), out var musicIcon);
            var sound = IconButton(row, "SoundBtn", "icon_sound.png", new Vector2(0, 0), out var soundIcon);
            var haptic = IconButton(row, "HapticBtn", "icon_haptic_off.png", new Vector2(150, 0), out var hapticIcon);

            var rate = TextButton(panel, "RateUsBtn", "Rate Us", 50, new Vector2(0, -36), new Vector2(380, 90));
            var support = TextButton(panel, "SupportBtn", "Support", 50, new Vector2(0, -136), new Vector2(380, 90));
            var privacy = TextButton(panel, "PrivacyBtn", "Privacy", 50, new Vector2(0, -236), new Vector2(380, 90));
            var version = Text(panel, "Version", "v1.0", 26, new Vector2(0, -312), new Vector2(400, 40),
                new Color(1, 1, 1, 0.75f), TextAlignmentOptions.Center, false);

            var group = Place(Child(panel, "IngameButtons"), new Vector2(0, -400), new Vector2(600, 140));
            var home = Btn(group, "HomeBtn", "btn_blue.png", new Vector2(-150, 0), new Vector2(260, 120), "Home", 46);
            var restart = Btn(group, "RestartBtn", "btn_green.png", new Vector2(150, 0), new Vector2(260, 120), "Restart", 46);
            group.gameObject.SetActive(false);

            close.transform.SetAsLastSibling();
            Wire(p,
                ("musicButton", music), ("musicIcon", musicIcon),
                ("soundButton", sound), ("soundIcon", soundIcon),
                ("hapticButton", haptic), ("hapticIcon", hapticIcon),
                ("rateUsButton", rate), ("supportButton", support), ("privacyButton", privacy),
                ("versionLabel", version), ("ingameButtonsGroup", group.gameObject),
                ("homeButton", home), ("restartButton", restart), ("closeButton", close));
        }

        // ───────────────────────────── Chest Info ─────────────────────────────

        private static void BuildChestInfo(ChestInfoPopup p)
        {
            var panel = SetupPanel(p, new Vector2(0, -20), new Vector2(680, 900), "CHEST", out var close);
            var title = panel.Find("Header/Title").GetComponent<TMP_Text>();
            var hint = Text(panel, "Hint", "Open to get 1 of these rewards", 32, new Vector2(0, 340), new Vector2(580, 44), SoftBlue);

            const int cols = 3, rows = 3;
            var staticSlots = new Object[cols * rows];
            for (int i = 0; i < cols * rows; i++)
            {
                int c = i % cols, r = i / cols;
                var slot = Card(panel, $"Slot_{i}", "shop_card_booster.png",
                    new Vector2(-200 + 200 * c, 190 - 215 * r), new Vector2(188, 200));
                var icon = Img(Place(Child(slot, "Icon"), new Vector2(0, 34), new Vector2(104, 100)), null, Color.white, false, true);
                var amount = Text(slot, "Amount", "x1", 34, new Vector2(0, -40), new Vector2(170, 44), TitleYellow);
                var rateBg = Img(Place(Child(slot, "RateBg"), new Vector2(0, -80), new Vector2(120, 36)), "panel_inner.png",
                    new Color(0, 0, 0, 0.35f));
                var rate = Text(rateBg.transform, "Rate", "0%", 26, Vector2.zero, new Vector2(116, 34));

                var rewardSlot = Get<ChestRewardSlot>(slot.gameObject);
                Wire(rewardSlot, ("iconImage", icon), ("amountLabel", amount), ("rateLabel", rate));
                staticSlots[i] = rewardSlot;
            }

            var confirm = Btn(panel, "ConfirmBtn", "btn_green.png", new Vector2(0, -372), new Vector2(340, 132), "OPEN", 52);
            var confirmLabel = confirm.transform.Find("Label").GetComponent<TMP_Text>();

            var confirmIconTrans = confirm.transform.Find("icon") ?? confirm.transform.Find("Icon");
            if (confirmIconTrans == null)
            {
                var iconGo = new GameObject("icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
                iconGo.transform.SetParent(confirm.transform, false);
                iconGo.transform.SetAsFirstSibling();
                var rt = (RectTransform)iconGo.transform;
                rt.sizeDelta = new Vector2(64.54f, 64.54f);
                var le = iconGo.GetComponent<LayoutElement>();
                le.preferredWidth = 64.54f;
                le.preferredHeight = 64.54f;
                le.minWidth = 64.54f;
                le.minHeight = 64.54f;
                var img = iconGo.GetComponent<Image>();
                img.preserveAspect = true;
                confirmIconTrans = iconGo.transform;
            }

            var hlg = Get<HorizontalLayoutGroup>(confirm.gameObject);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            hlg.padding = new RectOffset(0, 0, 0, 18);

            var fitter = Get<ContentSizeFitter>(confirmLabel.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            close.transform.SetAsLastSibling();

            var prefab = AssetDatabase.LoadAssetAtPath<ChestRewardSlot>("Assets/CarpFlow/Prefabs/UI/ChestRewardSlot.prefab");
            var confirmIconImg = confirmIconTrans != null ? confirmIconTrans.GetComponent<Image>() : null;

            Wire(p, ("titleLabel", title), ("hintLabel", hint), ("confirmButton", confirm),
                ("confirmLabel", confirmLabel), ("closeButton", close),
                ("confirmIcon", confirmIconImg),
                ("adSprite", Spr("icon_ads.png")),
                ("coinSprite", Spr("coins.png")),
                ("gemSprite", Spr("coins1.png")),
                ("slotPrefab", prefab),
                ("slotContainer", panel));
            WireArray(p, "staticSlots", staticSlots);

            var so = new SerializedObject(p);
            var pause = so.FindProperty("pauseGame");
            if (pause != null) pause.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ───────────────────────────── Daily Task ─────────────────────────────

        private static void BuildDailyTask(DailyTaskPopup p)
        {
            var existingPanel = p.transform.Find("Panel") as RectTransform;
            if (existingPanel != null &&
                (existingPanel.Find("WinStreakBanner") != null || existingPanel.Find("BonusGiftBtn") != null))
            {
                WireExistingDailyTask(p, existingPanel);
                return;
            }

            var panel = SetupPanel(p, new Vector2(0, -22), new Vector2(648, 944), "DAILY TASK", out var close);

            Img(Place(Child(panel, "ClockIcon"), new Vector2(-160, 336), new Vector2(72, 72)), "icon_clock.png", null, false, true);
            var timer = Text(panel, "Timer", "23:59:59", 64, new Vector2(36, 338), new Vector2(330, 84));

            var overall = Bar(panel, "OverallBar", new Vector2(-40, 248), new Vector2(480, 46), true, out var overallLabel);
            var gift = Btn(panel, "BonusGiftBtn", "gift_icon.png", new Vector2(264, 258), new Vector2(96, 99));
            var giftImg = gift.GetComponent<Image>();
            giftImg.preserveAspect = true;
            var glow = Place(Child(gift.transform, "badge"), new Vector2(0, 0), new Vector2(34, 35));
            Img(glow, "button_!.png");
            Get<RedDot>(glow.gameObject);

            var list = Place(Child(panel, "TaskList"), new Vector2(0, -116), new Vector2(564, 616));
            Img(list, "panel_inner.png", new Color(0.35f, 0.65f, 0.8f, 0.6f));

            var so = new SerializedObject(p);
            var items = so.FindProperty("items");
            items.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                var item = Place(Child(list, $"Task_{i}"), new Vector2(0, 222 - 147 * i), new Vector2(524, 124));
                Img(item, "task_item_bg.png", new Color(0.72f, 0.88f, 0.95f));

                var box = Place(Child(item, "RewardBox"), new Vector2(-200, 0), new Vector2(100, 104));
                Img(box, "task_item_icon.png");
                var icon = Place(Child(box, "icon"), Vector2.zero, new Vector2(100, 100));
                var iconImg = Img(icon, "coins1.png", null, false, true);
                var reward = Text(box, "Amount", "+1", 34, new Vector2(0, -30), new Vector2(96, 42));

                var title = Text(item, "Title", $"Task {i + 1}", 36, new Vector2(-13, 30), new Vector2(250, 46),
                    Color.white, TextAlignmentOptions.Left);
                var slider = Bar(item, "Progress", new Vector2(-20, -20), new Vector2(234, 40), false, out var progressLabel);

                var go = Btn(item, "GoBtn", "btn_blue.png", new Vector2(184, 6), new Vector2(140, 76), "Go", 40);
                var claim = Btn(item, "ClaimBtn", "btn_green.png", new Vector2(184, 6), new Vector2(150, 76), "Claim", 36);
                var check = Place(Child(item, "Check"), new Vector2(184, 0), new Vector2(90, 100));
                Img(check, "icon_check.png", null, false, true);

                var e = items.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("root").objectReferenceValue = item.gameObject;
                e.FindPropertyRelative("titleLabel").objectReferenceValue = title;
                e.FindPropertyRelative("progressSlider").objectReferenceValue = slider;
                e.FindPropertyRelative("progressLabel").objectReferenceValue = progressLabel;
                e.FindPropertyRelative("rewardIcon").objectReferenceValue = iconImg;
                e.FindPropertyRelative("rewardLabel").objectReferenceValue = reward;
                e.FindPropertyRelative("goButton").objectReferenceValue = go;
                e.FindPropertyRelative("claimButton").objectReferenceValue = claim;
                e.FindPropertyRelative("checkmark").objectReferenceValue = check.gameObject;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            close.transform.SetAsLastSibling();
            Wire(p,
                ("timerLabel", timer), ("overallSlider", overall), ("overallProgressLabel", overallLabel),
                ("bonusGiftButton", gift), ("bonusGiftIcon", giftImg),
                ("bonusGiftClosedSprite", Spr("gift_icon.png")), ("bonusGiftOpenSprite", Spr("gift_icon_open.png")),
                ("bonusClaimableGlow", glow.gameObject), ("closeButton", close),
                ("gemSprite", Spr("coins1.png")));
        }

        private static void WireExistingDailyTask(DailyTaskPopup p, RectTransform panel)
        {
            var timer = (panel.Find("Timer") ?? panel.Find("GameObject/Timer"))?.GetComponent<TMP_Text>();
            var overall = panel.Find("OverallBar/fill")?.GetComponent<SlicedFilledImage>();
            var overallLabel = panel.Find("OverallBar/Label")?.GetComponent<TMP_Text>();
            var giftT = panel.Find("BonusGiftBtn");
            var giftBtn = giftT != null ? giftT.GetComponent<Button>() : null;
            var giftImg = giftT != null ? giftT.GetComponent<Image>() : null;
            var badgeObj = (giftT != null ? (giftT.Find("badge") ?? giftT.Find("Glow")) : null)?.gameObject;
            var close = panel.Find("CloseBtn")?.GetComponent<Button>();

            var pairs = new List<(string, Object)> { ("panel", panel) };
            if (timer != null) pairs.Add(("timerLabel", timer));
            if (overall != null) pairs.Add(("overallSlider", overall));
            if (overallLabel != null) pairs.Add(("overallProgressLabel", overallLabel));
            if (giftBtn != null) pairs.Add(("bonusGiftButton", giftBtn));
            if (giftImg != null) pairs.Add(("bonusGiftIcon", giftImg));
            if (badgeObj != null) pairs.Add(("bonusClaimableGlow", badgeObj));
            if (close != null) pairs.Add(("closeButton", close));

            var closedSpr = Spr("gift_icon.png");
            var openSpr = Spr("gift_icon_open.png");
            if (closedSpr != null) pairs.Add(("bonusGiftClosedSprite", closedSpr));
            if (openSpr != null) pairs.Add(("bonusGiftOpenSprite", openSpr));
            var m1Badge = panel.Find("WinStreakBanner/Milestone1Node/badge")?.gameObject;
            var m2Badge = panel.Find("WinStreakBanner/Milestone2Node/badge")?.gameObject;
            if (m1Badge != null) pairs.Add(("milestone1Badge", m1Badge));
            if (m2Badge != null) pairs.Add(("milestone2Badge", m2Badge));

            Wire(p, pairs.ToArray());

            var list = panel.Find("TaskList");
            if (list == null) return;
            var so = new SerializedObject(p);
            var items = so.FindProperty("items");
            items.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                var item = list.Find($"Task_{i}");
                if (item == null) continue;
                var e = items.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("root").objectReferenceValue = item.gameObject;
                var title = item.Find("Title")?.GetComponent<TMP_Text>();
                if (title != null) e.FindPropertyRelative("titleLabel").objectReferenceValue = title;
                var slider = item.Find("Progress/fill")?.GetComponent<SlicedFilledImage>();
                if (slider != null) e.FindPropertyRelative("progressSlider").objectReferenceValue = slider;
                var progLbl = item.Find("Progress/Label")?.GetComponent<TMP_Text>();
                if (progLbl != null) e.FindPropertyRelative("progressLabel").objectReferenceValue = progLbl;
                var rewLbl = item.Find("RewardBox/Amount")?.GetComponent<TMP_Text>();
                if (rewLbl != null) e.FindPropertyRelative("rewardLabel").objectReferenceValue = rewLbl;
                var go = item.Find("GoBtn")?.GetComponent<Button>();
                if (go != null) e.FindPropertyRelative("goButton").objectReferenceValue = go;
                var claim = item.Find("ClaimBtn")?.GetComponent<Button>();
                if (claim != null) e.FindPropertyRelative("claimButton").objectReferenceValue = claim;
                var check = item.Find("Check")?.gameObject;
                if (check != null) e.FindPropertyRelative("checkmark").objectReferenceValue = check;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ───────────────────────────── Lucky Spin ─────────────────────────────

        private static void BuildLuckySpin(LuckySpinPopup p)
        {
            StretchRoot(p);
            var panel = Place(Child(p.transform, "Panel"), Vector2.zero, new Vector2(760, 1320));
            var panelImg = Get<Image>(panel.gameObject);
            panelImg.enabled = false; // the wheel floats on the dim, no panel frame in Figma

            Ribbon(panel, "LUCKY SPIN", new Vector2(0, 550), new Vector2(600, 158), Color.white);
            var close = Btn(panel, "CloseBtn", "btn_close.png", new Vector2(344, 556), new Vector2(92, 100));

            var wheel = Place(Child(panel, "Wheel"), new Vector2(0, -4), new Vector2(680, 657));
            Img(wheel, "spin_wheel.png", null, false, true);
            var segRoot = Stretch(Child(wheel, "Segments"));

            var cfg = AssetDatabase.LoadAssetAtPath<LuckySpinConfig>(SpinConfigPath);
            var boosters = AssetDatabase.LoadAssetAtPath<BoosterConfig>(BoosterConfigPath);
            int count = cfg != null && cfg.segments.Length > 0 ? cfg.segments.Length : 8;
            float step = 360f / count;
            var icons = new Object[count];
            var amounts = new Object[count];
            for (int i = 0; i < count; i++)
            {
                // Segments clockwise from the top pointer (matches LuckySpinPopup landing math).
                var seg = Place(Child(segRoot, $"Seg_{i}"), Vector2.zero, new Vector2(10, 10));
                seg.localRotation = Quaternion.Euler(0, 0, -i * step);

                var icon = Img(Place(Child(seg, "Icon"), new Vector2(0, 205), new Vector2(84, 84)), null, Color.white, false, true);
                var amount = Text(seg, "Amount", "0", 44, new Vector2(0, 138), new Vector2(150, 56));

                if (cfg != null && i < cfg.segments.Length)
                {
                    var r = cfg.segments[i].reward;
                    amount.text = r.IsBooster ? $"x{r.amount}" : $"{r.amount}";
                    var def = r.IsBooster && boosters != null ? boosters.Get(r.Booster) : null;
                    icon.sprite = def != null ? def.icon : null;
                }
                icon.enabled = icon.sprite != null;
                icons[i] = icon;
                amounts[i] = amount;
            }

            var pointer = Place(Child(panel, "Pointer"), new Vector2(0, 302), new Vector2(130, 122));
            Img(pointer, "spin_pointer.png", null, false, true);

            var free = Btn(panel, "SpinFreeBtn", "btn_green.png", new Vector2(-170, -570), new Vector2(320, 132), "Spin", 60);
            var freeCount = Text(free.transform, "Count", "FREE", 32, new Vector2(0, -94), new Vector2(300, 44));
            var ad = Btn(panel, "SpinAdBtn", "btn_green.png", new Vector2(-170, -570), new Vector2(320, 132), "Spin", 60);
            Img(Place(Child(ad.transform, "AdIcon"), new Vector2(146, 60), new Vector2(70, 77)), "icon_ads.png", null, false, true);
            int adLimit = cfg != null ? cfg.adSpinsPerDay : 1;
            var adCount = Text(ad.transform, "Count", $"{adLimit}/{adLimit}", 32, new Vector2(0, -94), new Vector2(300, 44));
            ad.gameObject.SetActive(false);
            int gemCost = cfg != null ? cfg.gemSpinCost : 80;
            int gemLimit = cfg != null ? cfg.gemSpinsPerDay : 3;
            var gem = Btn(panel, "SpinGemBtn", "btn_green.png", new Vector2(170, -570), new Vector2(320, 132), $"{gemCost}", 60);
            Img(Place(Child(gem.transform, "GemIcon"), new Vector2(-48, 8.95f), new Vector2(68, 68)), "coins.png", null, false, true);
            var gemPriceRt = gem.transform.Find("Label") as RectTransform;
            if (gemPriceRt != null)
            {
                gemPriceRt.anchoredPosition = new Vector2(34, 8.95f);
                gemPriceRt.sizeDelta = new Vector2(160, 104.1f);
            }
            var gemPrice = gem.transform.Find("Label").GetComponent<TMP_Text>();
            var gemCount = Text(gem.transform, "Count", $"{gemLimit}/{gemLimit}", 32, new Vector2(0, -94), new Vector2(300, 44));

            pointer.SetAsLastSibling();
            close.transform.SetAsLastSibling();
            Wire(p,
                ("panel", panel), ("wheelTransform", wheel), ("pointerTransform", pointer),
                ("spinFreeButton", free), ("spinAdButton", ad), ("spinGemButton", gem),
                ("freeCountText", freeCount), ("adCountText", adCount),
                ("gemPriceText", gemPrice), ("gemCountText", gemCount), ("closeButton", close));
            WireArray(p, "segmentRewardIcons", icons);
            WireArray(p, "segmentRewardAmounts", amounts);
        }

        // ───────────────────────────── No Ads ─────────────────────────────

        private static void BuildNoAds(NoAdsPopup p)
        {
            StretchRoot(p);
            var dim = Stretch(Child(p.transform, "Dim"));
            var dimImg = Get<Image>(dim.gameObject);
            dimImg.color = new Color(0, 0, 0, 0.8f);
            dimImg.raycastTarget = true;
            dim.SetAsFirstSibling();

            var panel = Place(Child(p.transform, "Panel"), Vector2.zero, new Vector2(856, 1600));
            Get<Image>(panel.gameObject).enabled = false;

            Img(Place(Child(panel, "NoAdsIcon"), new Vector2(0, 330), new Vector2(420, 424)), "noads_big.png", null, false, true);

            Bullet(panel, "Line1", "btn_close.png", "Remove obligatory ads.", new Vector2(0, -150));
            Bullet(panel, "Line2", "icon_check.png", "Keep optional ads for rewards.", new Vector2(0, -226));

            var buy = Btn(panel, "BuyBtn", "btn_green.png", new Vector2(0, -520), new Vector2(340, 140));
            var price = Text(buy.transform, "Price", "$2.99", 60, new Vector2(0, 4), new Vector2(300, 110));
            var notNow = TextButton(panel, "NotNowBtn", "<u>Not now</u>", 42, new Vector2(0, -680), new Vector2(320, 76), SoftBlue);
            var restore = TextButton(panel, "RestoreBtn", "Restore Purchases", 28, new Vector2(0, -760), new Vector2(420, 56),
                new Color(1, 1, 1, 0.6f));

            // Figma has no X on this screen: "Not now" closes.
            var oldClose = panel.Find("CloseBtn");
            if (oldClose != null) oldClose.gameObject.SetActive(false);

            Wire(p, ("panel", panel), ("buyButton", buy), ("priceText", price),
                ("closeButton", notNow), ("restoreButton", restore));
        }

        // ───────────────────────────── Rate Us ─────────────────────────────

        private static void BuildRateUs(RateUsPopup p)
        {
            var panel = SetupPanel(p, new Vector2(0, -20), new Vector2(652, 700), "RATE US", out var close);

            Text(panel, "Message", "Take a moment\nto rate the game!", 46, new Vector2(0, 150), new Vector2(560, 140));

            var stars = new Object[5];
            var fills = new Object[5];
            for (int i = 0; i < 5; i++)
            {
                var star = Place(Child(panel, $"Star_{i}"), new Vector2(-208 + 104 * i, -30), new Vector2(100, 100));
                var bg = Img(star, "star_empty.png", null, true, true);
                var b = Get<Button>(star.gameObject);
                b.targetGraphic = bg;
                Get<UIButtonFx>(star.gameObject);
                var fill = Stretch(Child(star, "Fill"));
                Img(fill, "star_fill.png", null, false, true);
                stars[i] = b;
                fills[i] = fill.gameObject;
            }

            var submit = Btn(panel, "SubmitBtn", "btn_green.png", new Vector2(0, -200), new Vector2(320, 132), "Submit", 54);

            close.transform.SetAsLastSibling();
            Wire(p, ("submitButton", submit), ("laterButton", close));
            WireArray(p, "starButtons", stars);
            WireArray(p, "starFills", fills);
        }

        // ───────────────────────────── Booster Unlock ─────────────────────────────

        private static void BuildBoosterUnlock(BoosterUnlockPopup p)
        {
            StretchRoot(p);
            Stretch(Child(p.transform, "Dim")).SetAsFirstSibling();
            var panel = Place(Child(p.transform, "Panel"), Vector2.zero, new Vector2(652, 696));
            Img(panel, "panel_big.png", null, true);

            var header = Ribbon(panel, "Booster 1", new Vector2(0, 340), new Vector2(640, 168), TitleYellow);
            var icon = Img(Place(Child(panel, "Icon"), new Vector2(0, 110), new Vector2(300, 292)), null, Color.white, false, true);
            icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPopups + "booster_unlock_icon.png");
            var gift = Text(panel, "Gift", "+3", 66, new Vector2(100, 10), new Vector2(160, 84));
            var nameLabel = Text(panel, "Name", "Dragon Storm", 44, new Vector2(0, -92), new Vector2(560, 56), TitleYellow);
            var desc = Text(panel, "Description", "Describe", 32, new Vector2(0, -170), new Vector2(560, 90));
            var claim = Btn(panel, "ClaimBtn", "btn_green.png", new Vector2(0, -330), new Vector2(320, 132), "Claim", 58);

            // Reward must be claimed: no X button in the Figma flow.
            var oldClose = panel.Find("CloseBtn");
            if (oldClose != null) oldClose.gameObject.SetActive(false);

            Wire(p, ("panel", panel), ("headerLabel", header), ("boosterIcon", icon), ("nameLabel", nameLabel),
                ("descriptionLabel", desc), ("giftLabel", gift), ("claimButton", claim));
        }

        // ───────────────────────────── Home + Shop ─────────────────────────────

        private static void BuildHome(HomeScreen home)
        {
            var t = home.transform;
            var spinBadge = Badge(t.Find("LeftLayout/LuckySpinButton"));
            var dailyBadge = Badge(t.Find("LeftLayout/DailyTaskButton"));

            var shopSel = t.Find("TabBar/TabShop/selected");
            var homeSel = t.Find("TabBar/TabHome/selected");
            var challengeSel = t.Find("TabBar/TabChallenge/selected");
            if (challengeSel != null) challengeSel.gameObject.SetActive(false);

            Wire(home,
                ("dailyTaskBadge", dailyBadge != null ? dailyBadge.gameObject : null),
                ("spinBadge", spinBadge != null ? spinBadge.gameObject : null),
                ("tabShopSelected", shopSel != null ? shopSel.gameObject : null),
                ("tabHomeSelected", homeSel != null ? homeSel.gameObject : null));

            var shop = home.GetComponentInChildren<ShopView>(true);
            if (shop != null) BuildShop(shop, t.Find("TabBar"));
            else Debug.LogWarning("[PopupBuilder] ShopView not found under HomeScreen.");
        }

        private static RectTransform Badge(Transform button)
        {
            if (button == null) return null;
            var b = Child(button, "Badge");
            b.anchorMin = b.anchorMax = Vector2.one;
            b.pivot = new Vector2(0.5f, 0.5f);
            b.anchoredPosition = new Vector2(-16, -16);
            b.sizeDelta = new Vector2(44, 45);
            b.localScale = Vector3.one;
            Img(b, "badge_round.png");
            Get<RedDot>(b.gameObject);
            b.SetAsLastSibling();
            return b;
        }

        private static void BuildShop(ShopView shop, Transform tabBar)
        {
            if (shop.transform.Find("ShopPanel/Specials/DailyGift") != null)
            {
                WireExistingShop(shop);
                return;
            }

            var rootRt = shop.transform as RectTransform;
            if (rootRt == null) rootRt = shop.gameObject.AddComponent<RectTransform>(); // replaces a plain Transform
            var root = Stretch(rootRt);
            if (tabBar != null && tabBar.parent == root.parent)
            {
                // Above every home element (side buttons, play...) but below the tab bar.
                root.SetAsLastSibling();
                tabBar.SetAsLastSibling();
            }
            Img(root, null, new Color(0.02f, 0.08f, 0.12f, 0.65f), true);

            // Gem counter (top-right)
            var pill = Child(root, "Currency");
            pill.anchorMin = pill.anchorMax = Vector2.one;
            pill.pivot = new Vector2(0.5f, 0.5f);
            pill.anchoredPosition = new Vector2(-136, -72);
            pill.sizeDelta = new Vector2(210, 64);
            pill.localScale = Vector3.one;
            Img(pill, "currency_pill.png");
            var gems = Text(pill, "Amount", "0", 38, new Vector2(24, 0), new Vector2(140, 52));
            var currency = Get<CurrencyView>(pill.gameObject);
            Wire(currency, ("label", gems), ("icon", pill));

            var panel = Place(Child(root, "ShopPanel"), new Vector2(0, 26), new Vector2(804, 1320));
            Img(panel, "panel_big.png", null, true);
            var header = Place(Child(panel, "Header"), new Vector2(0, 660), new Vector2(456, 134));
            Img(header, "panel_header.png", null, false, true);
            Text(header, "Title", "SHOP", 66, new Vector2(0, 6), new Vector2(380, 100));

            var boosters = AssetDatabase.LoadAssetAtPath<BoosterConfig>(BoosterConfigPath);

            // Gems
            var gemSec = Section(panel, "Gems", "shop_section_gems.png", "Gems", new Vector2(0, 416), new Vector2(684, 310));
            var packBtns = new Object[3];
            var packAmounts = new Object[3];
            var packPrices = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                var card = Card(gemSec, $"Pack_{i}", "shop_card_gems.png", new Vector2(-222 + 222 * i, -30), new Vector2(210, 230));
                Text(card, "Title", $"Package {i + 1}", 32, new Vector2(0, 86), new Vector2(190, 42));
                packAmounts[i] = Text(card, "Amount", "+500", 40, new Vector2(0, 28), new Vector2(190, 54), TitleYellow);
                packPrices[i] = Text(card, "Price", "$0.99", 32, new Vector2(0, -36), new Vector2(190, 42));
                packBtns[i] = Btn(card, "BuyBtn", "shop_btn_buy.png", new Vector2(0, -82), new Vector2(150, 46), "BUY", 28);
            }

            // Boosters
            var boostSec = Section(panel, "Boosters", "shop_section_booster.png", "Boosters", new Vector2(0, 94), new Vector2(684, 308));
            var boostBtns = new Button[3];
            var boostCosts = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                var card = Card(boostSec, $"Booster_{i}", "shop_card_booster.png", new Vector2(-222 + 222 * i, -30), new Vector2(210, 230));
                var def = boosters != null ? boosters.Get((BoosterId)i) : null;
                Text(card, "Title", def != null ? def.displayName : $"Booster {i + 1}", 28, new Vector2(0, 86), new Vector2(194, 42));
                var icon = Img(Place(Child(card, "Icon"), new Vector2(0, 26), new Vector2(104, 100)), $"booster_{i + 1}.png", null, false, true);
                if (def != null && def.icon != null) icon.sprite = def.icon;
                boostCosts[i] = Text(card, "Cost", "100 Gems", 28, new Vector2(0, -38), new Vector2(190, 40));
                boostBtns[i] = Btn(card, "BuyBtn", "shop_btn_buy.png", new Vector2(0, -82), new Vector2(150, 46), "BUY", 28);
            }

            // Chests
            var chestSec = Section(panel, "Chests", "shop_section_chest.png", "Chests", new Vector2(0, -206), new Vector2(684, 266));
            var bronze = Card(chestSec, "Bronze", "shop_card_chest.png", new Vector2(-168, -26), new Vector2(324, 184));
            Text(bronze, "Title", "BRONZE CHEST", 30, new Vector2(10, 62), new Vector2(290, 40), Color.white, TextAlignmentOptions.Right);
            var bronzeCount = Text(bronze, "Count", "Count: 3", 24, new Vector2(10, 30), new Vector2(290, 32), Color.white, TextAlignmentOptions.Right);
            Text(bronze, "Info", "Free 3 per day", 22, new Vector2(10, 4), new Vector2(290, 30), Color.white, TextAlignmentOptions.Right);
            var watch = Btn(bronze, "WatchAdBtn", "shop_btn_buy.png", new Vector2(-40, -56), new Vector2(200, 50), "WATCH AD", 24);
            watch.transform.Find("Label").GetComponent<RectTransform>().anchoredPosition = new Vector2(16, 3);
            Img(Place(Child(watch.transform, "AdIcon"), new Vector2(-76, 0), new Vector2(36, 40)), "icon_ads.png", null, false, true);

            var silver = Card(chestSec, "Silver", "shop_card_chest.png", new Vector2(168, -26), new Vector2(324, 184));
            Text(silver, "Title", "SILVER CHEST", 30, new Vector2(10, 62), new Vector2(290, 40), Color.white, TextAlignmentOptions.Right);
            var silverCost = Text(silver, "Cost", "Cost: 300 Gems", 24, new Vector2(10, 30), new Vector2(290, 32), Color.white, TextAlignmentOptions.Right);
            var silverBtn = Btn(silver, "BuyBtn", "shop_btn_buy.png", new Vector2(0, -56), new Vector2(150, 50), "BUY", 28);
            var bronzeCard = CardButton(bronze);
            var silverCard = CardButton(silver);

            // Specials
            var specSec = Section(panel, "Specials", "shop_section_special.png", "Specials", new Vector2(0, -484), new Vector2(684, 262));
            var pass = Card(specSec, "DragonPass", "shop_card_pass.png", new Vector2(-106, -30), new Vector2(454, 192));
            Text(pass, "Title", "DRAGON'S PASS", 32, new Vector2(20, 66), new Vector2(400, 40));
            Text(pass, "Desc", "Monthly Package\nBenefits: 80 Gems per day,  Free 30 ADS", 20, new Vector2(10, 10), new Vector2(380, 76),
                Color.white, TextAlignmentOptions.Left);
            var passPrice = Text(pass, "Price", "$4.99", 28, new Vector2(-130, -58), new Vector2(160, 40), TitleYellow);
            var subscribe = Btn(pass, "SubscribeBtn", "shop_btn_buy.png", new Vector2(110, -58), new Vector2(190, 50), "SUBSCRIBE", 24);
            var passClaim = Btn(pass, "ClaimBtn", "shop_btn_buy.png", new Vector2(110, -58), new Vector2(190, 50), "CLAIM", 26);
            passClaim.gameObject.SetActive(false);

            var gift = Card(specSec, "DailyGift", "shop_card_gift.png", new Vector2(232, -30), new Vector2(202, 192));
            Text(gift, "Title", "DAILY FREE GIFT", 22, new Vector2(0, 72), new Vector2(190, 34));
            var giftIcon = Img(Place(Child(gift, "Icon"), new Vector2(0, 14), new Vector2(72, 74)), "gift_icon.png", null, false, true);
            var giftBtn = Btn(gift, "ClaimBtn", "shop_btn_buy.png", new Vector2(0, -58), new Vector2(150, 48), "CLAIM", 26);

            header.SetAsLastSibling();
            pill.SetAsLastSibling();

            Wire(shop,
                ("dailyGiftButton", giftBtn), ("dailyGiftStatus", giftBtn.transform.Find("Label").GetComponent<TMP_Text>()),
                ("dailyGiftIcon", giftIcon),
                ("dailyGiftClosedSprite", Spr("gift_icon.png")), ("dailyGiftOpenSprite", Spr("gift_icon_open.png")),
                ("dragonPassBuyButton", subscribe), ("dragonPassClaimButton", passClaim),
                ("dragonPassPrice", passPrice), ("dragonPassStatus", passClaim.transform.Find("Label").GetComponent<TMP_Text>()),
                ("buyStormButton", boostBtns[0]), ("buyRainbowButton", boostBtns[1]), ("buyVortexButton", boostBtns[2]),
                ("stormCostText", boostCosts[0]), ("rainbowCostText", boostCosts[1]), ("vortexCostText", boostCosts[2]),
                ("bronzeChestButton", watch), ("bronzeChestAdCount", bronzeCount),
                ("silverChestButton", silverBtn), ("silverChestCost", silverCost),
                ("bronzeChestCard", bronzeCard), ("silverChestCard", silverCard));
            WireArray(shop, "gemPackButtons", packBtns);
            WireArray(shop, "gemPackAmounts", packAmounts);
            WireArray(shop, "gemPackPrices", packPrices);
        }

        private static void WireExistingShop(ShopView shop)
        {
            var panel = shop.transform.Find("ShopPanel");
            if (panel == null) return;
            var giftT = panel.Find("Specials/DailyGift");
            if (giftT == null) return;

            var pairs = new List<(string, Object)>();
            var giftIcon = giftT.Find("Icon")?.GetComponent<Image>();
            if (giftIcon != null) pairs.Add(("dailyGiftIcon", giftIcon));
            var closedSpr = Spr("gift_icon.png");
            var openSpr = Spr("gift_icon_open.png");
            if (closedSpr != null) pairs.Add(("dailyGiftClosedSprite", closedSpr));
            if (openSpr != null) pairs.Add(("dailyGiftOpenSprite", openSpr));
            if (pairs.Count > 0) Wire(shop, pairs.ToArray());
        }

        // ───────────────────────────── Composite helpers ─────────────────────────────

        /// <summary>Standard Figma popup: dim + panel_big + panel_header title + red X.</summary>
        private static RectTransform SetupPanel(UIPopup popup, Vector2 pos, Vector2 size, string title, out Button close)
        {
            StretchRoot(popup);
            var dim = Stretch(Child(popup.transform, "Dim"));
            Get<Image>(dim.gameObject).raycastTarget = true;
            dim.SetAsFirstSibling();

            var panel = Place(Child(popup.transform, "Panel"), pos, size);
            Img(panel, "panel_big.png", null, true);

            float headerY = size.y * 0.5f - 10f;
            var header = Place(Child(panel, "Header"), new Vector2(0, headerY), new Vector2(456, 134));
            Img(header, "panel_header.png", null, false, true);
            Text(header, "Title", title, 60, new Vector2(0, 6), new Vector2(400, 96));

            close = Btn(panel, "CloseBtn", "btn_close.png", new Vector2(size.x * 0.5f - 22f, headerY), new Vector2(92, 100));
            Wire(popup, ("panel", panel));
            return panel;
        }

        private static TMP_Text Ribbon(RectTransform parent, string title, Vector2 pos, Vector2 size, Color color)
        {
            var header = Place(Child(parent, "Header"), pos, size);
            Img(header, "header_reward.png", null, false, true);
            return Text(header, "Title", title, 58, new Vector2(0, size.y * 0.09f), new Vector2(size.x * 0.66f, size.y * 0.55f), color);
        }

        private static RectTransform Section(RectTransform parent, string name, string sprite, string title, Vector2 pos, Vector2 size)
        {
            var rt = Place(Child(parent, name), pos, size);
            Img(rt, sprite).pixelsPerUnitMultiplier = 1.5f;
            Text(rt, "Title", title, 46, new Vector2(0, size.y * 0.5f - 32f), new Vector2(size.x - 40f, 58f));
            return rt;
        }

        private static RectTransform Card(RectTransform parent, string name, string sprite, Vector2 pos, Vector2 size)
        {
            var rt = Place(Child(parent, name), pos, size);
            Img(rt, sprite);
            return rt;
        }

        private static Button CardButton(RectTransform card)
        {
            var img = Get<Image>(card.gameObject);
            img.raycastTarget = true;
            var b = Get<Button>(card.gameObject);
            b.targetGraphic = img;
            Get<UIButtonFx>(card.gameObject);
            return b;
        }

        private static Button IconButton(RectTransform parent, string name, string icon, Vector2 pos, out Image iconImage)
        {
            var b = Btn(parent, name, null, pos, new Vector2(120, 120));
            b.GetComponent<Image>().color = new Color(1, 1, 1, 0); // invisible hit area
            iconImage = Img(Place(Child(b.transform, "Icon"), Vector2.zero, new Vector2(84, 84)), icon, null, false, true);
            return b;
        }

        private static Button TextButton(RectTransform parent, string name, string label, float size, Vector2 pos, Vector2 box, Color? color = null)
        {
            var b = Btn(parent, name, null, pos, box);
            b.GetComponent<Image>().color = new Color(1, 1, 1, 0);
            Text(b.transform, "Label", label, size, Vector2.zero, box, color ?? Color.white);
            return b;
        }

        private static void Bullet(RectTransform parent, string name, string icon, string text, Vector2 pos)
        {
            var line = Place(Child(parent, name), pos, new Vector2(660, 64));
            Img(Place(Child(line, "Icon"), new Vector2(-300, 0), new Vector2(50, 54)), icon, null, false, true);
            Text(line, "Text", text, 38, new Vector2(34, 0), new Vector2(580, 64), SoftBlue, TextAlignmentOptions.Left);
        }

        private static SlicedFilledImage Bar(RectTransform parent, string name, Vector2 pos, Vector2 size, bool green, out TMP_Text label)
        {
            var rt = Place(Child(parent, name), pos, size);
            var bg = Img(Stretch(Child(rt, "bgr")), "slider_bg.png");
            bg.pixelsPerUnitMultiplier = 2.5f;
            var fill = Stretch(Child(rt, "fill"), 4, 4, 4, 4);
            var sfi = Get<SlicedFilledImage>(fill.gameObject);
            sfi.sprite = Spr(green ? "btn_green.png" : "slider_fill.png");
            sfi.fillDirection = SlicedFilledImage.FillDirection.Right;
            sfi.fillAmount = 0.4f;

            label = Text(rt, "Label", "0/1", size.y * 0.72f, Vector2.zero, size);
            label.transform.SetAsLastSibling();
            return sfi;
        }

        private static Button Btn(Transform parent, string name, string sprite, Vector2 pos, Vector2 size, string label = null, float fontSize = 48)
        {
            var rt = Place(Child(parent, name), pos, size);
            var img = Img(rt, sprite, null, true);
            var b = Get<Button>(rt.gameObject);
            b.targetGraphic = img;
            Get<UIButtonFx>(rt.gameObject);
            if (label != null) Text(rt, "Label", label, fontSize, new Vector2(0, 4), size - new Vector2(24, 18));
            return b;
        }

        // ───────────────────────────── Primitive helpers ─────────────────────────────

        private static void StretchRoot(Component view)
        {
            if (view.transform is RectTransform rt) Stretch(rt);
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            GameObject go;
            if (t == null)
            {
                go = new GameObject(name, typeof(RectTransform));
                go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent, false);
            }
            else go = t.gameObject;

            var rt = go.GetComponent<RectTransform>();
            return rt != null ? rt : go.AddComponent<RectTransform>();
        }

        private static T Get<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static RectTransform Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            return rt;
        }

        private static RectTransform Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            return rt;
        }

        private static Sprite Spr(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(ArtUI + file);
            if (s == null) Debug.LogWarning($"[PopupBuilder] Sprite not found: {ArtUI + file}");
            return s;
        }

        private static Image Img(RectTransform rt, string sprite, Color? color = null, bool raycast = false, bool preserveAspect = false)
        {
            var img = Get<Image>(rt.gameObject);
            var s = Spr(sprite);
            img.sprite = s;
            img.type = s != null && s.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = preserveAspect && img.type == Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 1f;
            img.color = color ?? Color.white;
            img.raycastTarget = raycast;
            img.enabled = true;
            return img;
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Vector2 pos, Vector2 box,
            Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center, bool outline = true)
        {
            var rt = Place(Child(parent, name), pos, box);
            var t = Get<TextMeshProUGUI>(rt.gameObject);
            if (t == null)
            {
                Debug.LogWarning($"[PopupBuilder] Could not add text on {rt.name} (another Graphic exists).");
                return null;
            }

            if (_font != null)
            {
                t.font = _font;
                t.fontSharedMaterial = outline && _outline != null ? _outline : _font.material;
            }
            t.text = text;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = Mathf.Max(10f, size * 0.5f);
            t.color = color ?? Color.white;
            t.alignment = align;
            t.raycastTarget = false;
            t.richText = true;
            return t;
        }

        private static void Wire(Object target, params (string field, Object value)[] pairs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in pairs)
            {
                var prop = so.FindProperty(field);
                if (prop == null)
                {
                    Debug.LogWarning($"[PopupBuilder] {target.GetType().Name}.{field} not found.");
                    continue;
                }
                prop.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireArray(Object target, string field, IList<Object> values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null || !prop.isArray)
            {
                Debug.LogWarning($"[PopupBuilder] {target.GetType().Name}.{field} is not an array.");
                return;
            }
            prop.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
