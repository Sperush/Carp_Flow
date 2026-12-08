using System;
using System.Reflection;
using CarpFlow.Data;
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
    /// Builds and wires the Fish Collection (Sổ sưu tầm) Panel and Fish Unlock Popup
    /// inside CarpFlow_Main.unity following the game's UI design system.
    /// </summary>
    public static class FishCollectionBuilder
    {
        private const string ScenePath = "Assets/CarpFlow/Scenes/CarpFlow_Main.unity";
        private const string ArtUI = "Assets/CarpFlow/Art/UI/";
        private const string ArtPopups = "Assets/CarpFlow/Art/Popups/";
        private const string FontPath = "Assets/CarpFlow/Fonts/LilitaOne-Regular  SDF.asset";
        private const string FontOutlinePath = "Assets/CarpFlow/Fonts/LilitaOne-Regular Outline Atlas Material.mat";

        private static readonly Color TitleYellow = new Color(1f, 0.89f, 0.29f);
        private static readonly Color SoftBlue = new Color(0.78f, 0.85f, 1f);

        private static TMP_FontAsset _font;
        private static Material _outline;

        [MenuItem("CarpFlow/Build Fish Collection UI")]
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

            LoadFonts();

            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[FishCollectionBuilder] Main Canvas with UIRouter not found.");
                return;
            }

            var root = router.transform;

            // 1. Build FishUnlockPopup
            EnsureView<FishUnlockPopup>(root, "FishUnlockPopup");
            Run<FishUnlockPopup>(root, BuildFishUnlockPopup);

            // 2. Build FishCollectionPanel
            EnsureView<FishCollectionPanel>(root, "FishCollectionPanel");
            Run<FishCollectionPanel>(root, BuildFishCollectionPanel);

            // 3. Add Fish Collection button to HomeScreen
            Run<HomeScreen>(root, WireHomeScreenButton);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[FishCollectionBuilder] Successfully built Fish Collection UI in {scene.name}!");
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
            if (_outline != null && _font != null && _outline.HasProperty("_MainTex") &&
                _outline.GetTexture("_MainTex") != _font.atlasTexture)
            {
                _outline = null;
            }
        }

        private static UIRouter FindMainRouter(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
            foreach (var r in go.GetComponentsInChildren<UIRouter>(true))
                if (r.GetComponentsInChildren<UIView>(true).Length > 0)
                    return r;
            return null;
        }

        private static void EnsureView<T>(Transform root, string name) where T : UIView
        {
            if (root.GetComponentInChildren<T>(true) != null) return;
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.layer = root.gameObject.layer;
            go.transform.SetParent(root, false);
            go.AddComponent<T>();
        }

        private static int Run<T>(Transform root, Action<T> build) where T : Component
        {
            var view = root.GetComponentInChildren<T>(true);
            if (view == null)
            {
                Debug.LogWarning($"[FishCollectionBuilder] {typeof(T).Name} not found under {root.name}.");
                return 0;
            }
            build(view);
            EditorUtility.SetDirty(view);
            return 1;
        }

        // ───────────────────────────── Build FishUnlockPopup ─────────────────────────────
        private static void BuildFishUnlockPopup(FishUnlockPopup popup)
        {
            StretchRoot(popup);
            var dim = Stretch(Child(popup.transform, "Dim"));
            Get<Image>(dim.gameObject).raycastTarget = true;
            dim.SetAsFirstSibling();

            var panel = Place(Child(popup.transform, "Panel"), Vector2.zero, new Vector2(680, 880));
            Img(panel, "panel_big.png", null, true);

            // Header
            var header = Place(Child(panel, "Header"), new Vector2(0, 420), new Vector2(520, 134));
            Img(header, "panel_header.png", null, false, true);
            var titleText = Text(header, "Title", "MỞ KHÓA CÁ MỚI!", 52, new Vector2(0, 6), new Vector2(480, 96));

            // Close button
            var closeBtn = Btn(panel, "CloseBtn", "btn_close.png", new Vector2(300, 420), new Vector2(92, 100));

            // Fish container & glow
            var fishContainer = Place(Child(panel, "FishContainer"), new Vector2(0, 160), new Vector2(400, 240));

            // Light rays
            var ray = Place(Child(fishContainer, "LightRay"), Vector2.zero, new Vector2(360, 360));
            var rayImg = Img(ray, "spin_pointer.png", null, false, true);
            rayImg.color = new Color(1f, 0.9f, 0.5f, 0.35f);

            // Fish Image
            var fishImgRt = Place(Child(fishContainer, "FishImage"), Vector2.zero, new Vector2(380, 220));
            var fishImg = Img(fishImgRt, null);
            fishImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/Gameplay/Koi_Frame/frame_001.png");
            var fishVisual = Get<FishVisualUI>(fishImg.gameObject);

            // Fish Name & Gamut
            var nameLabel = Text(panel, "Name", "KOHAKU RED", 48, new Vector2(0, 15), new Vector2(600, 56), TitleYellow);
            var codeLabel = Text(panel, "Code", "Đơn Sắc 1", 28, new Vector2(-150, -30), new Vector2(300, 40), SoftBlue);
            var gamutLabel = Text(panel, "Gamut", "Gam màu: Đỏ (Red)", 28, new Vector2(150, -30), new Vector2(300, 40), SoftBlue);

            // Description box
            var descBox = Place(Child(panel, "DescBox"), new Vector2(0, -150), new Vector2(580, 170));
            Img(descBox, "panel_inner.png", null, true);
            var descLabel = Text(descBox, "Description", "Mô tả cá koi...", 26, new Vector2(0, 15), new Vector2(540, 110), Color.white, TextAlignmentOptions.Center);
            var levelLabel = Text(descBox, "LevelLabel", "Đạt được tại Level 1!", 24, new Vector2(0, -55), new Vector2(540, 36), TitleYellow, TextAlignmentOptions.Center);

            // Claim button
            var claimBtn = Btn(panel, "ClaimBtn", "btn_green.png", new Vector2(0, -320), new Vector2(340, 110), "NHẬN", 46);
            var claimBtnText = claimBtn.GetComponentInChildren<TMP_Text>();

            // Wire references
            Wire(popup,
                ("panel", panel),
                ("headerTitle", titleText),
                ("nameLabel", nameLabel),
                ("codeBadgeLabel", codeLabel),
                ("gamutLabel", gamutLabel),
                ("fishVisual", fishVisual),
                ("fishContainer", fishContainer),
                ("lightRay", ray),
                ("descBoxRt", descBox),
                ("descriptionLabel", descLabel),
                ("levelUnlockedLabel", levelLabel),
                ("claimButton", claimBtn),
                ("claimButtonText", claimBtnText));
        }

        // ───────────────────────────── Build FishCollectionPanel ─────────────────────────────
        private static void BuildFishCollectionPanel(FishCollectionPanel panelView)
        {
            StretchRoot(panelView);
            var dim = Stretch(Child(panelView.transform, "Dim"));
            Get<Image>(dim.gameObject).raycastTarget = true;
            dim.SetAsFirstSibling();

            var panel = Place(Child(panelView.transform, "Panel"), Vector2.zero, new Vector2(780, 1280));
            Img(panel, "panel_big.png", null, true);

            // Header
            var header = Place(Child(panel, "Header"), new Vector2(0, 620), new Vector2(520, 134));
            Img(header, "panel_header.png", null, false, true);
            Text(header, "Title", "SỔ SƯU TẦM", 56, new Vector2(0, 6), new Vector2(480, 96));

            // Close button
            var closeBtn = Btn(panel, "CloseBtn", "btn_close.png", new Vector2(350, 620), new Vector2(92, 100));

            // Counter label
            var counterLabel = Text(panel, "Counter", "1 / 28", 32, new Vector2(0, 535), new Vector2(240, 44), SoftBlue);

            // ── Carousel / Character Selection Area ──
            var carousel = Place(Child(panel, "CarouselArea"), new Vector2(0, 290), new Vector2(740, 380));

            // Center Glow
            var glow = Place(Child(carousel, "CenterGlow"), Vector2.zero, new Vector2(400, 400));
            var glowImg = Img(glow, "spin_pointer.png", null, false, true);
            glowImg.color = new Color(1f, 0.85f, 0.3f, 0.25f);

            var fallbackKoiSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/Gameplay/Koi_Frame/frame_001.png");
            var lockIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/icon_booster_locked.png")
                ?? AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/tab_icon_lock.png");

            // Left Slot (Pre)
            var slotLeftRt = Place(Child(carousel, "SlotLeft"), new Vector2(-250, 0), new Vector2(280, 170));
            slotLeftRt.localScale = new Vector3(0.68f, 0.68f, 1f);
            var slotLeftImg = Img(slotLeftRt, null);
            slotLeftImg.sprite = fallbackKoiSprite;
            var slotLeftVisual = Get<FishVisualUI>(slotLeftImg.gameObject);
            var slotLeftBtn = Get<Button>(slotLeftImg.gameObject);

            var leftLockOverlay = Place(Child(slotLeftRt, "LockOverlay"), Vector2.zero, new Vector2(280, 170));
            var leftLockIconRt = Place(Child(leftLockOverlay, "LockIcon"), new Vector2(0, 15), new Vector2(65, 65));
            var leftLockIconImg = Img(leftLockIconRt, null);
            leftLockIconImg.sprite = lockIconSprite;
            var leftLockLevelText = Text(leftLockOverlay, "LockLevelText", "Lv. 1", 28, new Vector2(0, -35), new Vector2(200, 36), TitleYellow);

            Wire(slotLeftVisual,
                ("fishImage", slotLeftImg),
                ("lockOverlay", leftLockOverlay.gameObject),
                ("lockIcon", leftLockIconImg),
                ("levelUnlockText", leftLockLevelText));

            var slotLeftView = Get<FishSlotView>(slotLeftRt.gameObject);
            Wire(slotLeftView,
                ("rectTransform", slotLeftRt),
                ("visual", slotLeftVisual),
                ("button", slotLeftBtn),
                ("lockOverlay", leftLockOverlay.gameObject),
                ("lockIcon", leftLockIconImg),
                ("levelUnlockText", leftLockLevelText));

            // Right Slot (Next)
            var slotRightRt = Place(Child(carousel, "SlotRight"), new Vector2(250, 0), new Vector2(280, 170));
            slotRightRt.localScale = new Vector3(0.68f, 0.68f, 1f);
            var slotRightImg = Img(slotRightRt, null);
            slotRightImg.sprite = fallbackKoiSprite;
            var slotRightVisual = Get<FishVisualUI>(slotRightImg.gameObject);
            var slotRightBtn = Get<Button>(slotRightImg.gameObject);

            var rightLockOverlay = Place(Child(slotRightRt, "LockOverlay"), Vector2.zero, new Vector2(280, 170));
            var rightLockIconRt = Place(Child(rightLockOverlay, "LockIcon"), new Vector2(0, 15), new Vector2(65, 65));
            var rightLockIconImg = Img(rightLockIconRt, null);
            rightLockIconImg.sprite = lockIconSprite;
            var rightLockLevelText = Text(rightLockOverlay, "LockLevelText", "Lv. 1", 28, new Vector2(0, -35), new Vector2(200, 36), TitleYellow);

            Wire(slotRightVisual,
                ("fishImage", slotRightImg),
                ("lockOverlay", rightLockOverlay.gameObject),
                ("lockIcon", rightLockIconImg),
                ("levelUnlockText", rightLockLevelText));

            var slotRightView = Get<FishSlotView>(slotRightRt.gameObject);
            Wire(slotRightView,
                ("rectTransform", slotRightRt),
                ("visual", slotRightVisual),
                ("button", slotRightBtn),
                ("lockOverlay", rightLockOverlay.gameObject),
                ("lockIcon", rightLockIconImg),
                ("levelUnlockText", rightLockLevelText));

            // Center Slot
            var slotCenterRt = Place(Child(carousel, "SlotCenter"), Vector2.zero, new Vector2(380, 230));
            slotCenterRt.localScale = new Vector3(1.05f, 1.05f, 1f);
            var slotCenterImg = Img(slotCenterRt, null);
            slotCenterImg.sprite = fallbackKoiSprite;
            var slotCenterVisual = Get<FishVisualUI>(slotCenterImg.gameObject);

            // Lock Overlay inside Center Slot
            var lockOverlay = Place(Child(slotCenterRt, "LockOverlay"), Vector2.zero, new Vector2(380, 230));
            var lockIconRt = Place(Child(lockOverlay, "LockIcon"), new Vector2(0, 22), new Vector2(90, 90));
            var lockIconImg = Img(lockIconRt, null);
            lockIconImg.sprite = lockIconSprite;
            var lockLevelText = Text(lockOverlay, "LockLevelText", "Lv. 1", 36, new Vector2(0, -48), new Vector2(260, 48), TitleYellow);

            Wire(slotCenterVisual,
                ("fishImage", slotCenterImg),
                ("lockOverlay", lockOverlay.gameObject),
                ("lockIcon", lockIconImg),
                ("levelUnlockText", lockLevelText));

            var slotCenterView = Get<FishSlotView>(slotCenterRt.gameObject);
            Wire(slotCenterView,
                ("rectTransform", slotCenterRt),
                ("visual", slotCenterVisual),
                ("lockOverlay", lockOverlay.gameObject),
                ("lockIcon", lockIconImg),
                ("levelUnlockText", lockLevelText));

            // Navigation Arrows (Next / Pre)
            var preBtn = Btn(carousel, "PreBtn", "btn_close.png", new Vector2(-330, 0), new Vector2(74, 80), "<", 52);
            var nextBtn = Btn(carousel, "NextBtn", "btn_close.png", new Vector2(330, 0), new Vector2(74, 80), ">", 52);

            // ── Fish Info Area ──
            var infoArea = Place(Child(panel, "InfoArea"), new Vector2(0, 50), new Vector2(700, 140));
            var codeBadgeLabel = Text(infoArea, "CodeBadge", "ĐƠN SẮC 1", 28, new Vector2(0, 36), new Vector2(500, 36), SoftBlue);
            var nameLabel = Text(infoArea, "Name", "KOHAKU RED", 50, new Vector2(0, -6), new Vector2(680, 58), TitleYellow);
            var gamutLabel = Text(infoArea, "Gamut", "Gam màu: Đỏ (Red)", 28, new Vector2(0, -48), new Vector2(600, 36), SoftBlue);

            // ── Khung mô tả (Description Box) ──
            var descBoxRt = Place(Child(panel, "DescBox"), new Vector2(0, -220), new Vector2(700, 360));
            Img(descBoxRt, "panel_inner.png", null, true);

            var descTitle = Text(descBoxRt, "Title", "THÔNG TIN CÁ KOI", 32, new Vector2(0, 140), new Vector2(500, 42), TitleYellow);
            var descLabel = Text(descBoxRt, "Description", "Mô tả cá koi...", 26, new Vector2(0, 40), new Vector2(640, 140), Color.white, TextAlignmentOptions.Center);
            var statusLabel = Text(descBoxRt, "StatusLabel", "✓ Đã mở khóa & Đã sở hữu", 28, new Vector2(0, -65), new Vector2(640, 44), new Color(0.3f, 0.85f, 0.4f));

            var claimBtn = Btn(descBoxRt, "ClaimBtn", "btn_green.png", new Vector2(0, -125), new Vector2(280, 76), "NHẬN +20 GEMS", 34);
            var claimBtnText = claimBtn.GetComponentInChildren<TMP_Text>();

            // Wire all fields to FishCollectionPanel
            Wire(panelView,
                ("slotLeftView", slotLeftView),
                ("slotCenterView", slotCenterView),
                ("slotRightView", slotRightView),
                ("slotLeft", slotLeftVisual),
                ("slotCenter", slotCenterVisual),
                ("slotRight", slotRightVisual),
                ("slotLeftRt", slotLeftRt),
                ("slotCenterRt", slotCenterRt),
                ("slotRightRt", slotRightRt),
                ("preButton", preBtn),
                ("nextButton", nextBtn),
                ("closeButton", closeBtn),
                ("nameLabel", nameLabel),
                ("counterLabel", counterLabel),
                ("descBoxRt", descBoxRt),
                ("descriptionLabel", descLabel),
                ("claimButton", claimBtn),
                ("claimButtonText", claimBtnText));
        }

        // ───────────────────────────── Wire HomeScreen Button ─────────────────────────────
        private static void WireHomeScreenButton(HomeScreen home)
        {
            var leftLayout = home.transform.Find("LeftLayout");
            if (leftLayout == null)
            {
                Debug.LogWarning("[FishCollectionBuilder] LeftLayout not found on HomeScreen.");
                return;
            }

            var btnRt = Place(Child(leftLayout, "FishCollectionButton"), Vector2.zero, new Vector2(130, 130));
            var btn = Get<Button>(btnRt.gameObject);
            var img = Get<Image>(btnRt.gameObject);
            img.color = new Color(1, 1, 1, 0); // invisible button hit area
            btn.targetGraphic = img;
            Get<UIButtonFx>(btnRt.gameObject);

            // Icon inside button
            var iconRt = Place(Child(btnRt, "Icon"), Vector2.zero, new Vector2(120, 120));
            var iconImg = Img(iconRt, null);
            var fishIconSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPopups + "noti_fish.png")
                ?? AssetDatabase.LoadAssetAtPath<Sprite>(ArtUI + "level_node_current.png");
            iconImg.sprite = fishIconSpr;

            // Red dot badge
            var badgeRt = Place(Child(btnRt, "Badge"), new Vector2(-16, -16), new Vector2(44, 45));
            badgeRt.anchorMin = badgeRt.anchorMax = Vector2.one;
            badgeRt.pivot = new Vector2(0.5f, 0.5f);
            Img(badgeRt, "badge_round.png");
            Get<RedDot>(badgeRt.gameObject);
            badgeRt.SetAsLastSibling();

            Wire(home,
                ("fishCollectionButton", btn),
                ("fishCollectionBadge", badgeRt.gameObject));
        }

        // ───────────────────────────── Primitives ─────────────────────────────

        private static RectTransform Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) return t as RectTransform;
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return go.transform as RectTransform;
        }

        private static RectTransform StretchRoot(UIView view) => Stretch(view.transform as RectTransform);

        private static RectTransform Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            rt.localScale = Vector3.one;
            return rt;
        }

        private static RectTransform Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Image Img(RectTransform rt, string spriteName, Color? color = null, bool sliced = false, bool preserveAspect = false)
        {
            var img = Get<Image>(rt.gameObject);
            if (!string.IsNullOrEmpty(spriteName)) img.sprite = Spr(spriteName);
            if (color.HasValue) img.color = color.Value;
            if (sliced) img.type = Image.Type.Sliced;
            if (preserveAspect) img.preserveAspect = true;
            return img;
        }

        private static Sprite Spr(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(ArtUI + name);
            if (s == null) s = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPopups + name);
            return s;
        }

        private static TMP_Text Text(RectTransform parent, string name, string text, float size, Vector2 pos, Vector2 box,
            Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = Place(Child(parent, name), pos, box);
            var t = Get<TextMeshProUGUI>(rt.gameObject);
            if (_font != null) t.font = _font;
            if (_outline != null) t.fontSharedMaterial = _outline;
            t.text = text;
            t.fontSize = size;
            t.color = color ?? Color.white;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private static Button Btn(RectTransform parent, string name, string sprite, Vector2 pos, Vector2 size, string label = null, float labelSize = 46)
        {
            var rt = Place(Child(parent, name), pos, size);
            var img = Img(rt, sprite, null, true);
            var b = Get<Button>(rt.gameObject);
            b.targetGraphic = img;
            Get<UIButtonFx>(rt.gameObject);
            if (!string.IsNullOrEmpty(label))
                Text(rt, "Label", label, labelSize, Vector2.zero, size);
            return b;
        }

        private static T Get<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static void Wire(object target, params (string field, object value)[] bindings)
        {
            var type = target.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (var (field, value) in bindings)
            {
                FieldInfo fi = null;
                for (var t = type; t != null && fi == null; t = t.BaseType)
                    fi = t.GetField(field, flags);
                if (fi == null)
                {
                    Debug.LogWarning($"[FishCollectionBuilder] field '{field}' not found on {type.Name}.");
                    continue;
                }
                fi.SetValue(target, value);
            }
        }
    }
}
