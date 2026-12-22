using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Localization;
using CarpFlow.Meta;
using CarpFlow.UI;
using DG.Tweening;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Non-destructive builder for Carp Flow Figma v4 UI.
    /// Copies CarpFlow_Loading.unity -> CarpFlow_Loading_V4.unity and CarpFlow_Main.unity -> CarpFlow_Main_V4.unity,
    /// configures 9-slice borders on Assets/CarpFlow/Art/UI_V4, applies v4 layout & assets across all 14 screens
    /// (plus utility popups), wires all serialized fields, and adds the V4 scenes to EditorBuildSettings.
    /// Original scenes are NEVER modified.
    /// </summary>
    public static class CarpFlowV4UIBuilder
    {
        public const string OrigLoadingPath = "Assets/CarpFlow/Scenes/CarpFlow_Loading.unity";
        public const string OrigMainPath = "Assets/CarpFlow/Scenes/CarpFlow_Main.unity";
        public const string V4LoadingPath = "Assets/CarpFlow/Scenes/CarpFlow_Loading_V4.unity";
        public const string V4MainPath = "Assets/CarpFlow/Scenes/CarpFlow_Main_V4.unity";

        private const string ArtRoot = "Assets/CarpFlow/Art/UI_V4/";
        private const string FontPath = "Assets/CarpFlow/Fonts/LilitaOne-Regular  SDF.asset";
        private const string FontOutlinePath = "Assets/CarpFlow/Fonts/LilitaOne-Regular Outline Atlas Material.mat";
        private const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";
        private const string BoosterConfigPath = "Assets/CarpFlow/Data/BoosterConfig.asset";
        private const string SpinConfigPath = "Assets/CarpFlow/Data/LuckySpinConfig.asset";
        private const string FishCollectionConfigPath = "Assets/CarpFlow/Data/FishCollectionConfig.asset";
        private const string ShopCatalogPath = "Assets/CarpFlow/Data/ShopCatalog.asset";
        private const string EconomyConfigPath = "Assets/CarpFlow/Data/EconomyConfig.asset";
        private const string ProfileConfigPath = "Assets/CarpFlow/Data/ProfileConfig.asset";
        private const string MetaProgressionConfigPath = "Assets/CarpFlow/Data/MetaProgressionConfig.asset";
        private const string KoiTintUiMatPath = "Assets/CarpFlow/Shaders/CarpFlow_UI_KoiTintUI.mat";
        private const string QuestionMarkSpritePath = "Assets/Assets Dzung/Snake Loop 2/VFX/Materials/question_mark.png";
        private const string StreakGiftClosedPath = "Assets/CarpFlow/Art/UI/streak_gift_closed.png";
        private const string StreakGiftOpenPath = "Assets/CarpFlow/Art/UI/streak_gift_open.png";
        private const string MagicDustPrefabPath = "Assets/CarpFlow/Prefabs/UI/UI_MagicDust.prefab";

        // Figma v4 Palette Tokens
        private static readonly Color DarkBrown = new Color32(74, 42, 20, 255);      // #4A2A14
        private static readonly Color MidBrown = new Color32(120, 82, 51, 255);      // #785233
        private static readonly Color MutedBrown = new Color32(140, 102, 70, 255);   // #8C6646
        private static readonly Color CreamText = new Color32(255, 246, 224, 255);   // #FFF6E0
        private static readonly Color GoldText = new Color32(255, 213, 79, 255);     // #FFD54F
        private static readonly Color CyanText = new Color32(124, 232, 255, 255);    // #7CE8FF
        private static readonly Color GreenText = new Color32(82, 235, 114, 255);    // #52EB72
        private static readonly Color TabUnselectedTint = new Color32(197, 220, 255, 255);
        private static readonly Color DimColor = new Color(8f / 255f, 16f / 255f, 36f / 255f, 0.74f);
        private static readonly Color NavyBgColor = new Color32(10, 28, 68, 255);
        private static readonly Color SanctuaryBgColor = new Color32(6, 26, 52, 255);

        private static TMP_FontAsset _font;
        private static Material _outline;
        private static Material _koiUiMat;
        private static Sprite[] _avatars;
        private static Sprite[] _avatarFrames;

        [MenuItem("CarpFlow/Build V4 Figma UI (Copied Scenes)")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before running BuildAll.", "OK");
                return;
            }

            if (!File.Exists(OrigLoadingPath) || !File.Exists(OrigMainPath))
            {
                Debug.LogError("[V4Builder] Original scenes not found.");
                return;
            }

            ConfigureV4Sprites();
            LoadSharedAssets();
            CopyScenesAndRegisterBuildSettings();

            BuildLoadingScene();
            BuildMainScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[V4Builder] Successfully built CarpFlow_Loading_V4 and CarpFlow_Main_V4!");
        }

        [MenuItem("CarpFlow/Rebuild Shop + Sanctuary + League (In-Place)")]
        public static void RebuildMetaTabsInPlace()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before rebuilding.", "OK");
                return;
            }
            if (!File.Exists(V4MainPath))
            {
                Debug.LogError($"[V4Builder] {V4MainPath} not found.");
                return;
            }

            ConfigureV4Sprites();
            LoadSharedAssets();

            var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] UIRouter not found in CarpFlow_Main_V4.");
                return;
            }

            var shop = router.GetComponentInChildren<ShopView>(true);
            if (shop != null)
            {
                Stretch(shop.transform as RectTransform);
                BuildShopContent(shop);
                EditorUtility.SetDirty(shop);
            }

            var ks = router.GetComponentInChildren<KoiSanctuaryTabView>(true);
            if (ks != null)
            {
                Stretch(ks.transform as RectTransform);
                BuildKoiSanctuaryContent(ks);
                EditorUtility.SetDirty(ks);
            }

            var league = router.GetComponentInChildren<DragonLeagueTabView>(true);
            if (league != null)
            {
                Stretch(league.transform as RectTransform);
                BuildDragonLeagueContent(league);
                EditorUtility.SetDirty(league);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Successfully rebuilt Shop (13), Sanctuary (14), League (15) in-place!");
        }

        [MenuItem("CarpFlow/Rebuild Daily + Spin + Shop + StarterPack (In-Place)")]
        public static void RebuildDailySpinShopStarterInPlace()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before rebuilding.", "OK");
                return;
            }
            if (!File.Exists(V4MainPath))
            {
                Debug.LogError($"[V4Builder] {V4MainPath} not found.");
                return;
            }

            ConfigureV4Sprites();
            LoadSharedAssets();

            var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] UIRouter not found in CarpFlow_Main_V4.");
                return;
            }

            var root = router.transform as RectTransform;
            var shop = router.GetComponentInChildren<ShopView>(true);
            if (shop != null)
            {
                Stretch(shop.transform as RectTransform);
                BuildShopContent(shop);
                EditorUtility.SetDirty(shop);
            }

            BuildDailyTaskPopup(root);
            BuildLuckySpinPopup(root);
            BuildStarterPackPopup(root);
            ApplyMagicDustVfxToRoot(root);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Successfully rebuilt Daily (11), Spin (12), Shop (13), StarterPack (17) in-place!");
        }

        [MenuItem("CarpFlow/Fix Sliced Buttons in Open Scene (In-Place)")]
        public static void FixSlicedButtonsInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before fixing sliced buttons.", "OK");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }

            int updated = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var img in root.GetComponentsInChildren<Image>(true))
                {
                    var s = img.sprite;
                    if (s == null || s.border == Vector4.zero || img.type != Image.Type.Sliced) continue;
                    if (!IsHorizontalPillSprite(s.name)) continue;

                    float targetMult = ComputeSlicedPpuMultiplier(img.rectTransform, s);
                    if (!Mathf.Approximately(img.pixelsPerUnitMultiplier, targetMult))
                    {
                        img.pixelsPerUnitMultiplier = targetMult;
                        EditorUtility.SetDirty(img);
                        updated++;
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Fixed pixelsPerUnitMultiplier on {updated} sliced button/pill Image(s) in {scene.path}");
        }

        [MenuItem("CarpFlow/Patch Sanctuary & Map Fixes in Open Scene (In-Place)")]
        public static void PatchSanctuaryAndMapInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }

            LoadSharedAssets();
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] Main UIRouter not found in active scene.");
                return;
            }

            var ks = router.GetComponentInChildren<KoiSanctuaryTabView>(true);
            if (ks != null)
            {
                var ksRoot = ks.transform as RectTransform;

                // 1. SelectedInfoPanel/SummonRecallBtn HorizontalLayoutGroup & child layout elements
                var sumBtnTr = ksRoot.Find("SelectedInfoPanel/SummonRecallBtn") as RectTransform;
                if (sumBtnTr != null)
                {
                    var hlg = Get<HorizontalLayoutGroup>(sumBtnTr.gameObject);
                    hlg.enabled = true;
                    hlg.padding = new RectOffset(20, 20, 0, 0);
                    hlg.spacing = 10f;
                    hlg.childAlignment = TextAnchor.MiddleCenter;
                    hlg.childControlWidth = true;
                    hlg.childControlHeight = false;
                    hlg.childForceExpandWidth = false;
                    hlg.childForceExpandHeight = false;

                    var lockTr = sumBtnTr.Find("LockIcon") as RectTransform;
                    if (lockTr != null)
                    {
                        lockTr.sizeDelta = new Vector2(33f, 37f);
                        var le = Get<LayoutElement>(lockTr.gameObject);
                        le.preferredWidth = 33f;
                        le.minWidth = 33f;
                        le.preferredHeight = 37f;
                        EditorUtility.SetDirty(lockTr);
                    }

                    var lblTr = sumBtnTr.Find("Label") as RectTransform;
                    if (lblTr != null)
                    {
                        lblTr.sizeDelta = new Vector2(160f, 56f);
                        var tmp = lblTr.GetComponent<TextMeshProUGUI>();
                        if (tmp != null)
                        {
                            tmp.textWrappingMode = TextWrappingModes.NoWrap;
                            tmp.alignment = TextAlignmentOptions.Center;
                            EditorUtility.SetDirty(tmp);
                        }
                        EditorUtility.SetDirty(lblTr);
                    }

                    LayoutRebuilder.ForceRebuildLayoutImmediate(sumBtnTr);
                    EditorUtility.SetDirty(sumBtnTr.gameObject);
                }

                // 2. HeaderBar GemChip + button & UnlockedPill spacing
                var header = ksRoot.Find("HeaderBar") as RectTransform;
                if (header != null)
                {
                    var unlockedPill = header.Find("UnlockedPill") as RectTransform;
                    if (unlockedPill != null)
                    {
                        Place(unlockedPill, new Vector2(74f, 0f), new Vector2(146f, 57f));
                        var uImg = unlockedPill.GetComponent<Image>();
                        if (uImg != null && uImg.sprite != null && uImg.type == Image.Type.Sliced)
                            uImg.pixelsPerUnitMultiplier = ComputeSlicedPpuMultiplier(unlockedPill, uImg.sprite);
                        EditorUtility.SetDirty(unlockedPill.gameObject);
                    }

                    var gemChip = header.Find("GemChip") as RectTransform;
                    if (gemChip != null)
                    {
                        PlaceRight(gemChip, new Vector2(-116f, 0f), new Vector2(232f, 57f));
                        var chipImg = gemChip.GetComponent<Image>();
                        if (chipImg != null && chipImg.sprite != null && chipImg.type == Image.Type.Sliced)
                            chipImg.pixelsPerUnitMultiplier = ComputeSlicedPpuMultiplier(gemChip, chipImg.sprite);

                        var iconRt = gemChip.Find("Icon") as RectTransform;
                        if (iconRt != null)
                        {
                            PlaceLeft(iconRt, new Vector2(26f, 0f), new Vector2(34f, 38f));
                            EditorUtility.SetDirty(iconRt);
                        }

                        var amtRt = gemChip.Find("Amount") as RectTransform;
                        if (amtRt != null)
                        {
                            Place(amtRt, new Vector2(-4f, 0f), new Vector2(124f, 44f));
                            EditorUtility.SetDirty(amtRt);
                        }

                        var plusRt = PlaceRight(Child(gemChip, "PlusBtn"), new Vector2(-26f, 0f), new Vector2(42f, 42f));
                        var plusImg = Img(plusRt, "Icons/v4_btn_plus_green.png", Color.white, true, true);
                        plusImg.type = Image.Type.Simple;
                        plusImg.preserveAspect = true;
                        plusImg.raycastPadding = new Vector4(-8f, -8f, -8f, -8f);
                        var plusBtn = Get<Button>(plusRt.gameObject);
                        plusBtn.targetGraphic = plusImg;
                        Get<UIButtonFx>(plusRt.gameObject);

                        var kso = new SerializedObject(ks);
                        SetProp(kso, "gemPlusButton", plusBtn);
                        kso.ApplyModifiedPropertiesWithoutUndo();

                        EditorUtility.SetDirty(plusRt.gameObject);
                        EditorUtility.SetDirty(gemChip.gameObject);
                    }
                }

                EditorUtility.SetDirty(ks);
            }

            // 3. MapContent responsive river-bend normalized anchors
            var map = router.GetComponentInChildren<MapTabView>(true);
            if (map != null)
            {
                var mapRoot = map.transform as RectTransform;
                for (int i = 0; i < MapRiverNodeAnchors.Length; i++)
                {
                    var nodeRt = mapRoot.Find($"Node_{i}") as RectTransform;
                    if (nodeRt == null) continue;
                    Vector2 a = MapRiverNodeAnchors[i];
                    Anchor(nodeRt, a.x, a.y, 0.5f, 0.5f, Vector2.zero, nodeRt.sizeDelta);
                    EditorUtility.SetDirty(nodeRt);
                }

                var diffRt = mapRoot.Find("DifficultyBadge") as RectTransform;
                if (diffRt != null)
                {
                    Vector2 a2 = MapRiverNodeAnchors[2];
                    Anchor(diffRt, a2.x, a2.y, 0.5f, 0.5f, new Vector2(0f, -94f), diffRt.sizeDelta);
                    EditorUtility.SetDirty(diffRt);
                }
                EditorUtility.SetDirty(map);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Successfully patched SummonRecallBtn, GemChip (+), and responsive Map nodes in-place!");
        }

        [MenuItem("CarpFlow/Patch Map & Gameplay HUD V4 in Open Scene (In-Place)")]
        public static void PatchMapAndHudV4InOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] Main UIRouter not found in active scene.");
                return;
            }

            var home = router.GetComponentInChildren<HomeScreen>(true);
            var map = router.GetComponentInChildren<MapTabView>(true);
            if (map != null && home != null)
            {
                BuildMapContent(map, home);
                EditorUtility.SetDirty(map);
            }

            BuildGameHud(router.transform as RectTransform);

            // Upgrade Board/CapacitySlider cleanly so the gold border & dark navy track show around the fill
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Board") continue;
                var cap = root.transform.Find("CapacitySlider") as RectTransform;
                if (cap == null) continue;
                cap.sizeDelta = new Vector2(336f, 40f);
                var trackImg = cap.GetComponent<Image>();
                if (trackImg != null)
                {
                    trackImg.sprite = Spr("Common/v4_progress_track.png");
                    trackImg.type = Image.Type.Sliced;
                    trackImg.pixelsPerUnitMultiplier = 2.4f;
                    EditorUtility.SetDirty(trackImg);
                }

                var fillRt = cap.Find("Image") as RectTransform;
                if (fillRt != null)
                {
                    fillRt.anchorMin = Vector2.zero;
                    fillRt.anchorMax = Vector2.one;
                    fillRt.offsetMin = new Vector2(5f, 5f);
                    fillRt.offsetMax = new Vector2(-5f, -5f);
                    fillRt.localScale = Vector3.one;
                    var sfi = fillRt.GetComponent<SlicedFilledImage>();
                    if (sfi != null)
                    {
                        sfi.sprite = Spr("Common/v4_progress_fill_cyan.png");
                        sfi.pixelsPerUnitMultiplier = 2.4f;
                        sfi.color = Color.white;
                        EditorUtility.SetDirty(sfi);
                    }
                    EditorUtility.SetDirty(fillRt);
                }

                var capTmp = cap.Find("CapacityText")?.GetComponent<TMP_Text>();
                if (capTmp != null)
                {
                    Stretch(capTmp.rectTransform, 6f, 0f, 6f, 0f);
                    StyleText(capTmp, 24f, Color.white, true, TextAlignmentOptions.Center);
                    EditorUtility.SetDirty(capTmp);
                }
                EditorUtility.SetDirty(cap);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Successfully patched Map (03) & Gameplay HUD (05) in-place!");
        }

        [MenuItem("CarpFlow/Patch Sanctuary QuestionMark in Open Scene (In-Place)")]
        public static void PatchSanctuaryQuestionMarkInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] Main UIRouter not found in active scene.");
                return;
            }
            var ks = router.GetComponentInChildren<KoiSanctuaryTabView>(true);
            if (ks == null)
            {
                Debug.LogError("[V4Builder] KoiSanctuaryTabView not found in active scene.");
                return;
            }
            var infoPanel = ks.transform.Find("SelectedInfoPanel") as RectTransform;
            if (infoPanel == null)
            {
                Debug.LogError("[V4Builder] SelectedInfoPanel not found under KoiSanctuaryTabView.");
                return;
            }

            var qGo = EnsureSanctuaryQuestionIcon(infoPanel);
            var so = new SerializedObject(ks);
            SetProp(so, "selectedQuestionIcon", qGo);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ks);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched SelectedQuestionIcon (question_mark) in {scene.path}");
        }

        private static RectTransform ConfigureSanctuaryGridScroll(RectTransform gridScrollRt)
        {
            gridScrollRt.anchorMin = Vector2.zero;
            gridScrollRt.anchorMax = Vector2.one;
            gridScrollRt.pivot = new Vector2(0.5f, 0.5f);
            gridScrollRt.offsetMin = new Vector2(31f, 826f);
            gridScrollRt.offsetMax = new Vector2(-31f, -384f);
            gridScrollRt.localScale = Vector3.one;
            gridScrollRt.localRotation = Quaternion.identity;
            return gridScrollRt;
        }

        private static void ApplySanctuaryResponsiveLayout(KoiSanctuaryTabView ks)
        {
            if (ks == null) return;
            var root = ks.transform as RectTransform;
            if (root == null) return;

            static void SetStretchBand(RectTransform rt, float aMinY, float aMaxY, float pivY, Vector2 oMin, Vector2 oMax)
            {
                if (rt == null) return;
                rt.anchorMin = new Vector2(0f, aMinY);
                rt.anchorMax = new Vector2(1f, aMaxY);
                rt.pivot = new Vector2(0.5f, pivY);
                rt.offsetMin = oMin;
                rt.offsetMax = oMax;
                EditorUtility.SetDirty(rt);
            }

            var header = root.Find("HeaderBar") as RectTransform;
            if (header != null)
            {
                SetStretchBand(header, 1f, 1f, 1f, new Vector2(35f, -95f), new Vector2(-35f, -33f));
                var unlockedPill = header.Find("UnlockedPill") as RectTransform;
                if (unlockedPill != null)
                {
                    PlaceRight(unlockedPill, new Vector2(-319f, 0f), new Vector2(146f, 57f));
                    EditorUtility.SetDirty(unlockedPill);
                }
            }

            var tray = root.Find("SummonedTray") as RectTransform;
            if (tray != null)
            {
                SetStretchBand(tray, 1f, 1f, 1f, new Vector2(35f, -364f), new Vector2(-35f, -206f));
                var slotRow = tray.Find("SlotRow") as RectTransform;
                if (slotRow != null)
                {
                    SetStretchBand(slotRow, 0f, 0f, 0f, new Vector2(24f, 13f), new Vector2(-24f, 107f));
                    var hlg = slotRow.GetComponent<HorizontalLayoutGroup>();
                    if (hlg != null)
                    {
                        hlg.spacing = 14f;
                        hlg.childAlignment = TextAnchor.MiddleCenter;
                        hlg.childControlWidth = false;
                        hlg.childControlHeight = false;
                        hlg.childForceExpandWidth = true;
                        EditorUtility.SetDirty(hlg);
                    }
                }
            }

            var gridScrollRt = root.Find("GridScroll") as RectTransform;
            if (gridScrollRt != null)
            {
                ConfigureSanctuaryGridScroll(gridScrollRt);
                EditorUtility.SetDirty(gridScrollRt);

                var gridContent = gridScrollRt.Find("Viewport/GridContent") as RectTransform;
                if (gridContent != null)
                {
                    var glg = gridContent.GetComponent<GridLayoutGroup>();
                    if (glg != null)
                    {
                        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                        glg.constraintCount = 4;
                        glg.cellSize = new Vector2(186f, 298f);
                        glg.spacing = new Vector2(14f, 18f);
                        glg.padding = new RectOffset(4, 4, 4, 16);
                        glg.childAlignment = TextAnchor.UpperLeft;
                        EditorUtility.SetDirty(glg);
                    }

                    var tpl = gridContent.Find("CardTemplate") as RectTransform;
                    if (tpl != null)
                    {
                        SetStretchBand(tpl.Find("ProgressTrack") as RectTransform, 0.5f, 0.5f, 0.5f,
                            new Vector2(15f, -126.5f), new Vector2(-15f, -91.5f));
                        SetStretchBand(tpl.Find("ActionPill") as RectTransform, 0.5f, 0.5f, 0.5f,
                            new Vector2(13f, -132f), new Vector2(-13f, -88f));
                    }
                }
            }

            var infoPanel = root.Find("SelectedInfoPanel") as RectTransform;
            if (infoPanel != null)
            {
                SetStretchBand(infoPanel, 0f, 0f, 0f, new Vector2(35f, 210f), new Vector2(-35f, 816f));
                SetStretchBand(infoPanel.Find("SelectedName") as RectTransform, 1f, 1f, 1f,
                    new Vector2(276f, -82f), new Vector2(-26f, -26f));
                SetStretchBand(infoPanel.Find("SelectedLore") as RectTransform, 1f, 1f, 1f,
                    new Vector2(276f, -115f), new Vector2(-26f, -81f));
                SetStretchBand(infoPanel.Find("BlessDesc") as RectTransform, 1f, 1f, 1f,
                    new Vector2(276f, -191f), new Vector2(-26f, -121f));

                var rewBox = infoPanel.Find("EffectRewardBox") as RectTransform;
                if (rewBox != null)
                {
                    SetStretchBand(rewBox, 1f, 1f, 1f, new Vector2(276f, -451.5f), new Vector2(-26f, -214.5f));
                    SetStretchBand(rewBox.Find("Divider") as RectTransform, 1f, 1f, 1f,
                        new Vector2(23f, -137f), new Vector2(-23f, -135f));
                }

                var blessBtnRt = infoPanel.Find("BlessBtn") as RectTransform;
                if (blessBtnRt != null)
                {
                    blessBtnRt.anchorMin = new Vector2(0f, 0f);
                    blessBtnRt.anchorMax = new Vector2(0.60f, 0f);
                    blessBtnRt.pivot = new Vector2(0.5f, 0f);
                    blessBtnRt.offsetMin = new Vector2(26f, 25.5f);
                    blessBtnRt.offsetMax = new Vector2(-10.6f, 126.5f);
                    EditorUtility.SetDirty(blessBtnRt);
                }

                var summonBtnRt = infoPanel.Find("SummonRecallBtn") as RectTransform;
                if (summonBtnRt != null)
                {
                    summonBtnRt.anchorMin = new Vector2(0.60f, 0f);
                    summonBtnRt.anchorMax = new Vector2(1f, 0f);
                    summonBtnRt.pivot = new Vector2(0.5f, 0f);
                    summonBtnRt.offsetMin = new Vector2(6.9f, 25.5f);
                    summonBtnRt.offsetMax = new Vector2(-26.5f, 126.5f);
                    EditorUtility.SetDirty(summonBtnRt);
                }
            }
        }

        private static void ApplyLeagueResponsiveLayout(DragonLeagueTabView league)
        {
            if (league == null) return;
            var root = league.transform as RectTransform;
            if (root == null) return;

            var topHeaderRt = root.Find("TopNHeaderBar") as RectTransform;
            if (topHeaderRt != null)
            {
                topHeaderRt.anchorMin = new Vector2(0f, 1f);
                topHeaderRt.anchorMax = new Vector2(1f, 1f);
                topHeaderRt.pivot = new Vector2(0.5f, 1f);
                topHeaderRt.offsetMin = new Vector2(35f, -814f);
                topHeaderRt.offsetMax = new Vector2(-35f, -770f);
                EditorUtility.SetDirty(topHeaderRt);

                var titleRt = topHeaderRt.Find("Title") as RectTransform;
                if (titleRt != null)
                {
                    titleRt.anchorMin = new Vector2(0f, 0.5f);
                    titleRt.anchorMax = new Vector2(1f, 0.5f);
                    titleRt.pivot = new Vector2(0.5f, 0.5f);
                    titleRt.offsetMin = new Vector2(4f, -20f);
                    titleRt.offsetMax = new Vector2(-4f, 20f);
                    EditorUtility.SetDirty(titleRt);
                }
            }

            var myCardRt = root.Find("PinnedMyRankDock/MyRankCard_Outside") as RectTransform;
            if (myCardRt != null)
            {
                myCardRt.anchorMin = new Vector2(0f, 1f);
                myCardRt.anchorMax = new Vector2(1f, 1f);
                myCardRt.pivot = new Vector2(0.5f, 1f);
                myCardRt.offsetMin = new Vector2(35f, -166f);
                myCardRt.offsetMax = new Vector2(-35f, -26f);
                EditorUtility.SetDirty(myCardRt);
            }
        }

        [MenuItem("CarpFlow/Patch Map Challenge & League CTA in V4 Scene")]
        public static void PatchMapChallengeAndLeagueInV4Scene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }
            EnsureMapChallengeAndLeagueSprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            ConfigureV4Sprites();
            LoadSharedAssets();

            var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] Failed to open V4 Main scene.");
                return;
            }
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] Main UIRouter not found in V4 Main scene.");
                return;
            }
            var home = router.GetComponentInChildren<HomeScreen>(true);
            var map = router.GetComponentInChildren<MapTabView>(true);
            var league = router.GetComponentInChildren<DragonLeagueTabView>(true);
            if (home == null || map == null || league == null)
            {
                Debug.LogError("[V4Builder] Missing HomeScreen, MapTabView, or DragonLeagueTabView in V4 Main scene.");
                return;
            }

            BuildMapContent(map, home);
            BuildDragonLeagueContent(league);
            Get<HomeSafeAreaLayout>(home.gameObject);

            var metaCfg = AssetDatabase.LoadAssetAtPath<MetaProgressionConfig>(MetaProgressionConfigPath);
            if (metaCfg != null)
            {
                if (metaCfg.challengeStageCount <= 0) metaCfg.challengeStageCount = 5;
                if (metaCfg.challengeChestRewardGems <= 0) metaCfg.challengeChestRewardGems = 100;
                EditorUtility.SetDirty(metaCfg);
            }

            EditorUtility.SetDirty(home);
            EditorUtility.SetDirty(map);
            EditorUtility.SetDirty(league);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched Map Challenge (03) & Leaderboard Challenge CTA (15/20) in {scene.path} (isDirty={scene.isDirty})");
        }

        [MenuItem("CarpFlow/Patch Sanctuary GridScroll Stretch in V4 Scene")]
        public static void PatchSanctuaryGridScrollInV4Scene() => PatchWideScreenResponsiveLayoutsInV4Scene();

        [MenuItem("CarpFlow/Patch WideScreen Responsive Layouts in V4 Scene")]
        public static void PatchWideScreenResponsiveLayoutsInV4Scene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }
            var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] Failed to open V4 Main scene.");
                return;
            }
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] Main UIRouter not found in V4 Main scene.");
                return;
            }

            var ks = router.GetComponentInChildren<KoiSanctuaryTabView>(true);
            if (ks == null)
            {
                Debug.LogError("[V4Builder] KoiSanctuaryTabView not found in V4 Main scene.");
                return;
            }
            ApplySanctuaryResponsiveLayout(ks);

            var league = router.GetComponentInChildren<DragonLeagueTabView>(true);
            if (league == null)
            {
                Debug.LogError("[V4Builder] DragonLeagueTabView not found in V4 Main scene.");
                return;
            }
            ApplyLeagueResponsiveLayout(league);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            var gsRt = ks.transform.Find("GridScroll") as RectTransform;
            var myCardRt = league.transform.Find("PinnedMyRankDock/MyRankCard_Outside") as RectTransform;
            Debug.Log($"[V4Builder] Patched wide-screen responsive layouts in {scene.path}: Sanctuary.GridScroll=(aMin={gsRt?.anchorMin}, aMax={gsRt?.anchorMax}, oMin={gsRt?.offsetMin}, oMax={gsRt?.offsetMax}), League.MyRankCard_Outside=(aMin={myCardRt?.anchorMin}, aMax={myCardRt?.anchorMax}, oMin={myCardRt?.offsetMin}, oMax={myCardRt?.offsetMax}), isDirty={scene.isDirty}");
        }

        [MenuItem("CarpFlow/Patch Home SafeArea in V4 Scene")]
        public static void PatchHomeSafeAreaInV4Scene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }
            var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] Failed to open V4 Main scene.");
                return;
            }
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] Main UIRouter not found in V4 Main scene.");
                return;
            }
            var home = router.GetComponentInChildren<HomeScreen>(true);
            if (home == null)
            {
                Debug.LogError("[V4Builder] HomeScreen not found in V4 Main scene.");
                return;
            }

            var safe = Get<HomeSafeAreaLayout>(home.gameObject);
            EditorUtility.SetDirty(safe);
            EditorUtility.SetDirty(home.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched HomeSafeAreaLayout on HomeScreen in {scene.path} (isDirty={scene.isDirty})");
        }

        [MenuItem("CarpFlow/Patch Daily Task Popup V4 in Open Scene (In-Place)")]
        public static void PatchDailyTaskPopupInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }
            LoadSharedAssets();
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] Main UIRouter not found in active scene.");
                return;
            }

            BuildDailyTaskPopup(router.transform as RectTransform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched DailyTaskPopup V4 (Stars + 5 Missions + 5 Milestone Chests) in {scene.path}");
        }

        [MenuItem("CarpFlow/Patch HUD Booster Locked V4 in Open Scene (In-Place)")]
        public static void PatchHudBoosterLockedInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }
            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] Main UIRouter not found in active scene.");
                return;
            }
            BuildGameHud(router.transform as RectTransform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched GameHUD locked boosters (Booster=Generic) in {scene.path}");
        }

        [MenuItem("CarpFlow/Patch Booster Unlock Popup V4 in Open Scene (In-Place)")]
        public static void PatchBoosterUnlockPopupInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            BoosterUnlockPopup popup = null;
            foreach (var p in Object.FindObjectsByType<BoosterUnlockPopup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (p != null && p.gameObject.scene == scene)
                {
                    popup = p;
                    break;
                }
            }

            if (popup == null)
            {
                Debug.LogError("[V4Builder] BoosterUnlockPopup not found in active scene.");
                return;
            }

            BuildBoosterUnlockPopup(popup);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Successfully patched BoosterUnlockPopup (06) in-place!");
        }

        [MenuItem("CarpFlow/Patch Difficulty Noti Banner V4 in Open Scene (In-Place)")]
        public static void PatchDifficultyBannerInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            DifficultyBanner banner = null;
            foreach (var b in Object.FindObjectsByType<DifficultyBanner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (b != null && b.gameObject.scene == scene)
                {
                    banner = b;
                    break;
                }
            }

            if (banner == null)
            {
                Debug.LogError("[V4Builder] DifficultyBanner not found in active scene.");
                return;
            }

            BuildDifficultyBanner(banner);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Successfully patched DifficultyBanner (05b/05c) in-place!");
        }

        [MenuItem("CarpFlow/Patch Edit Profile Popup V4 in Open Scene (In-Place)")]
        public static void PatchEditProfilePopupInOpenScene()
        {
            PatchAvatarLockedAndConfirmPurchaseInOpenScene();
        }

        [MenuItem("CarpFlow/Patch Avatar Locked + Confirm Purchase (19) V4 in Open Scene")]
        public static void PatchAvatarLockedAndConfirmPurchaseInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            EditProfilePopup ep = null;
            foreach (var p in Object.FindObjectsByType<EditProfilePopup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (p != null && p.gameObject.scene == scene)
                {
                    ep = p;
                    break;
                }
            }

            if (ep == null)
            {
                Debug.LogError("[V4Builder] EditProfilePopup not found in active scene.");
                return;
            }

            BuildEditProfilePopup(ep);

            RectTransform mainCanvasRt = null;
            foreach (var r in Object.FindObjectsByType<UIRouter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r != null && r.gameObject.scene == scene && r.GetComponentInChildren<HomeScreen>(true) != null)
                {
                    mainCanvasRt = r.transform as RectTransform;
                    break;
                }
            }
            if (mainCanvasRt == null) mainCanvasRt = ep.transform.parent as RectTransform;
            if (mainCanvasRt != null)
            {
                BuildConfirmPurchasePopup(mainCanvasRt);
            }

            PatchProfileFrameBindingsInScene(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Successfully patched EditProfilePopup (Avatar Locked) & ConfirmPurchasePopup (19) in-place!");
        }

        [MenuItem("CarpFlow/V4/Sync Edit Profile Frames Tab (16b) Only")]
        public static void SyncEditProfileFramesTabOnly()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[V4Builder] Exit Play Mode before syncing Edit Profile Frames Tab.");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !string.Equals(scene.path, V4MainPath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }

            ConfigureV4Sprites();
            ConfigureThemedEditTabSpritesAndCatalog();
            var profCfg = AssetDatabase.LoadAssetAtPath<ProfileConfig>(ProfileConfigPath);
            if (profCfg != null)
            {
                profCfg.PopulateDefaults();
                EditorUtility.SetDirty(profCfg);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            EditProfilePopup ep = null;
            foreach (var p in Object.FindObjectsByType<EditProfilePopup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (p != null && p.gameObject.scene == scene)
                {
                    ep = p;
                    break;
                }
            }
            if (ep != null) BuildEditProfilePopup(ep);

            PatchProfileFrameBindingsInScene(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[V4Builder] Synced 16b Edit Profile (Frames Tab) cleanly across all 4 themes!");
        }

        private static void ConfigureThemedEditTabSpritesAndCatalog()
        {
            var cat = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CarpFlowV4ThemeBuilder.CatalogV4Path);
            Sprite defTabSpr = Spr("Common/v4_edit_tab_active.png");
            string[] themeFolders =
            {
                "Assets/CarpFlow/Art/Themes_V4/Tet",
                "Assets/CarpFlow/Art/Themes_V4/Christmas",
                "Assets/CarpFlow/Art/Themes_V4/Halloween",
            };
            foreach (var folder in themeFolders)
            {
                string p = $"{folder}/v4_edit_tab_active.png";
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp != null)
                {
                    bool dirty = false;
                    if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; dirty = true; }
                    if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                    if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
                    if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                    if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                    Vector4 targetBorder = new Vector4(26f, 0f, 26f, 0f);
                    if (imp.spriteBorder != targetBorder) { imp.spriteBorder = targetBorder; dirty = true; }
                    if (dirty) imp.SaveAndReimport();
                }
            }

            if (cat != null && cat.themes != null && defTabSpr != null)
            {
                foreach (var t in cat.themes)
                {
                    if (t == null) continue;
                    string p = t.themeId?.ToLowerInvariant() switch
                    {
                        "tet" => "Assets/CarpFlow/Art/Themes_V4/Tet/v4_edit_tab_active.png",
                        "christmas" => "Assets/CarpFlow/Art/Themes_V4/Christmas/v4_edit_tab_active.png",
                        "halloween" => "Assets/CarpFlow/Art/Themes_V4/Halloween/v4_edit_tab_active.png",
                        _ => ArtRoot + "Common/v4_edit_tab_active.png",
                    };
                    var themedSpr = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                    if (themedSpr != null)
                    {
                        t.SetSpriteOverride("v4_edit_tab_active", defTabSpr, themedSpr);
                        EditorUtility.SetDirty(t);
                    }
                }
                EditorUtility.SetDirty(cat);
            }
        }

        [MenuItem("CarpFlow/V4/Sync Dragon Pass Popup (18) Only")]
        public static void SyncDragonPassPopupOnly()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before syncing.", "OK");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            ConfigureV4Sprites();
            ConfigureThemedDragonPassPillAndLocalization();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !string.Equals(scene.path, V4MainPath, StringComparison.OrdinalIgnoreCase))
                scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);

            var router = FindMainRouter(scene);
            if (router == null) throw new Exception("[V4Builder] UIRouter not found.");

            BuildDragonPassPopup(router.transform as RectTransform);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[V4Builder] Synced 18 Dragon's Pass Popup cleanly across all 4 themes!");
        }

        private static void ConfigureThemedDragonPassPillAndLocalization()
        {
            string[] pillPaths =
            {
                ArtRoot + "Shop/v4_pass_pill_purple.png",
                "Assets/CarpFlow/Art/Themes_V4/Tet/v4_pass_pill_purple.png",
                "Assets/CarpFlow/Art/Themes_V4/Christmas/v4_pass_pill_purple.png",
                "Assets/CarpFlow/Art/Themes_V4/Halloween/v4_pass_pill_purple.png",
            };
            Vector4 pillBorder = new Vector4(34f, 20f, 34f, 20f);
            foreach (string p in pillPaths)
            {
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                bool dirty = false;
                if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; dirty = true; }
                if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (imp.spriteBorder != pillBorder) { imp.spriteBorder = pillBorder; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }

            var cat = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CarpFlowV4ThemeBuilder.CatalogV4Path);
            Sprite defPillSpr = Spr("Shop/v4_pass_pill_purple.png");
            if (cat != null && cat.themes != null && defPillSpr != null)
            {
                foreach (var t in cat.themes)
                {
                    if (t == null) continue;
                    string p = t.themeId?.ToLowerInvariant() switch
                    {
                        "tet" => "Assets/CarpFlow/Art/Themes_V4/Tet/v4_pass_pill_purple.png",
                        "christmas" => "Assets/CarpFlow/Art/Themes_V4/Christmas/v4_pass_pill_purple.png",
                        "halloween" => "Assets/CarpFlow/Art/Themes_V4/Halloween/v4_pass_pill_purple.png",
                        _ => ArtRoot + "Shop/v4_pass_pill_purple.png",
                    };
                    var themedSpr = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                    if (themedSpr != null)
                    {
                        t.SetSpriteOverride("v4_pass_pill_purple", defPillSpr, themedSpr);
                        EditorUtility.SetDirty(t);
                    }
                }
                EditorUtility.SetDirty(cat);
            }

            var locDb = AssetDatabase.LoadAssetAtPath<CarpFlow.Localization.LocalizationDatabase>("Assets/CarpFlow/Resources/Localization/LocalizationDatabase.asset");
            if (locDb != null)
            {
                var lso = new SerializedObject(locDb);
                var entriesProp = lso.FindProperty("entries");
                if (entriesProp != null && entriesProp.isArray)
                {
                    void SetLocTranslations(string targetKey, (string code, string text)[] pairs)
                    {
                        for (int i = 0; i < entriesProp.arraySize; i++)
                        {
                            var e = entriesProp.GetArrayElementAtIndex(i);
                            if (e.FindPropertyRelative("key")?.stringValue != targetKey) continue;
                            var tr = e.FindPropertyRelative("translations");
                            if (tr == null) continue;
                            for (int k = 0; k < tr.arraySize; k++)
                            {
                                var item = tr.GetArrayElementAtIndex(k);
                                string code = item.FindPropertyRelative("code")?.stringValue;
                                for (int p = 0; p < pairs.Length; p++)
                                {
                                    if (pairs[p].code == code)
                                    {
                                        item.FindPropertyRelative("text").stringValue = pairs[p].text;
                                        break;
                                    }
                                }
                            }
                            break;
                        }
                    }

                    SetLocTranslations("ui.pass.max_hearts_title", new[]
                    {
                        ("en", "Max Hearts {0} → {1}")
                    });
                    SetLocTranslations("ui.pass.avatar_title", new[]
                    {
                        ("en", "Pass Avatar & Frame"),
                        ("vi", "Avatar & Khung Thẻ Rồng"),
                        ("ko", "패스 아바타 & 프레임"),
                        ("ja", "パス限定アバター＆フレーム"),
                        ("zh", "通行证头像与头像框")
                    });
                    SetLocTranslations("ui.pass.avatar_sub", new[]
                    {
                        ("en", "Sakura Fairy + Dragon Sovereign"),
                        ("vi", "Tiên Hoa Anh Đào + Long Vương"),
                        ("ko", "사쿠라 요정 + 드래곤 소버린"),
                        ("ja", "桜の妖精＋龍帝フレーム"),
                        ("zh", "樱花仙子 + 龙皇头像框")
                    });

                    lso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(locDb);
                }
            }
        }

        private static void PatchProfileFrameBindingsInScene(Scene scene)
        {
            var router = FindMainRouter(scene);
            if (router == null) return;

            var home = router.GetComponentInChildren<HomeScreen>(true);
            if (home != null)
            {
                var avRt = home.transform.Find("HomeContent/TopBar/AvatarBtn") as RectTransform;
                if (avRt != null)
                {
                    PlaceTopLeft(avRt, new Vector2(94f, -90f), new Vector2(116f, 116f));
                    StyleHomePlayerAvatar(avRt, out var avatarImg, out var playerLvTxt);
                    var frameOverlayImg = avRt.Find("FrameOverlay")?.GetComponent<Image>();
                    var hso = new SerializedObject(home);
                    SetProp(hso, "playerAvatarImage", avatarImg);
                    SetProp(hso, "playerAvatarFrameImage", frameOverlayImg);
                    SetObjectArray(hso, "avatarFrameSprites", _avatarFrames);
                    SetProp(hso, "playerLevelText", playerLvTxt);
                    hso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(home);
                }
            }

            var league = router.GetComponentInChildren<DragonLeagueTabView>(true);
            if (league != null)
            {
                var myAvRt = league.transform.Find("PinnedMyRankDock/MyRankCard_Outside/MyAvatar") as RectTransform;
                Image pinnedFrameImg = null;
                if (myAvRt != null)
                {
                    var slotBg = myAvRt.GetComponent<Image>();
                    if (slotBg != null)
                    {
                        slotBg.sprite = Spr("Common/v4_edit_frame_slot_idle.png");
                        slotBg.color = Color.white;
                        slotBg.type = Image.Type.Simple;
                    }
                    var portRt = myAvRt.Find("Portrait") as RectTransform;
                    if (portRt != null) Stretch(portRt, 12f, 12f, 12f, 12f);
                    var frameOvRt = Stretch(Child(myAvRt, "FrameOverlay"));
                    pinnedFrameImg = Img(frameOvRt, "Frames/v4_avatar_frame_0_classic_gold.png", Color.white, false, true);
                }

                var lso = new SerializedObject(league);
                SetObjectArray(lso, "avatarFrameSprites", _avatarFrames);
                if (pinnedFrameImg != null) SetProp(lso, "pinnedAvatarFrameImage", pinnedFrameImg);
                lso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(league);
            }
        }

        [MenuItem("CarpFlow/Patch StarterPack (17) + DragonPass (18) V4 in Open Scene (In-Place)")]
        public static void PatchStarterAndDragonPassInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] UIRouter not found in active scene.");
                return;
            }

            var root = router.transform as RectTransform;
            BuildStarterPackPopup(root);
            BuildDragonPassPopup(root);
            ApplyMagicDustVfxToRoot(root);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Successfully patched StarterPack (17) & DragonPass (18) in-place!");
        }

        [MenuItem("CarpFlow/Patch Button Label Optical Centering (In-Place)")]
        public static void PatchButtonLabelOpticalCenteringInPlace()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != V4MainPath)
            {
                if (!File.Exists(V4MainPath))
                {
                    Debug.LogError($"[V4Builder] Scene not found: {V4MainPath}");
                    return;
                }
                scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }

            var buttons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int patched = 0;

            foreach (var btn in buttons)
            {
                if (btn == null) continue;
                var img = btn.GetComponent<Image>();
                string spName = img != null && img.sprite != null ? img.sprite.name : null;
                var btnRt = btn.transform as RectTransform;
                if (btnRt == null) continue;

                float h = Mathf.Abs(btnRt.anchorMin.y - btnRt.anchorMax.y) < 0.001f
                    ? btnRt.sizeDelta.y
                    : btnRt.rect.height;

                if (!TryGetButtonLabelVerticalInsets(spName, h, out float bottomInset, out float topInset, out _, out float minRatio))
                    continue;

                if (minRatio >= 0f && h <= 1f)
                {
                    Debug.LogWarning($"[V4Builder] Skipping layout-sized button with height={h:F1}: {btn.name} ({spName})");
                    continue;
                }

                Transform lblTr = btn.transform.Find("Label") ?? btn.transform.Find("Text (TMP)");
                if (lblTr == null || lblTr.GetComponent<TMP_Text>() == null) continue;
                var lblRt = lblTr as RectTransform;
                if (lblRt == null) continue;
                if (lblRt.anchorMin != Vector2.zero || lblRt.anchorMax != Vector2.one) continue;

                float curY = lblRt.anchoredPosition.y;
                bool needsPatch = minRatio < 0f
                    ? Mathf.Abs(curY) > 0.5f
                    : (curY < h * minRatio || curY > h * 0.11f);
                if (!needsPatch) continue;

                float left = lblRt.offsetMin.x;
                float right = -lblRt.offsetMax.x;
                lblRt.offsetMin = new Vector2(left, bottomInset);
                lblRt.offsetMax = new Vector2(-right, -topInset);
                EditorUtility.SetDirty(lblRt);

                string path = btn.name;
                for (Transform p = btn.transform.parent; p != null; p = p.parent)
                    path = p.name + "/" + path;
                Debug.Log($"[V4Builder] Button label optical center: {path} (sp={spName}, h={h:F1}) y: {curY:F2} -> {lblRt.anchoredPosition.y:F2}");
                patched++;
            }

            if (patched > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log($"[V4Builder] PatchButtonLabelOpticalCenteringInPlace finished: {patched} button labels updated.");
        }

        [MenuItem("CarpFlow/Patch LuckySpin + Remove Starter Badge in Open Scene (In-Place)")]
        public static void PatchLuckySpinAndStarterBadgeInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] UIRouter not found in active scene.");
                return;
            }

            var root = router.transform as RectTransform;
            BuildLuckySpinPopup(root);

            var home = router.GetComponentInChildren<HomeScreen>(true);
            if (home != null)
            {
                DestroyImmediateIfExists(home.transform.Find("HomeContent/RightSideBadges/StarterBtn/Orb/Badge"));
                EditorUtility.SetDirty(home);
            }

            var currencyOverlay = root.Find("CurrencyView")?.gameObject;
            if (currencyOverlay != null) currencyOverlay.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Successfully patched LuckySpin & removed Starter badge in-place!");
        }

        [MenuItem("CarpFlow/Patch Home Avatar + LuckySpin + CurrencyView V4 (In-Place)")]
        public static void PatchHomeAvatarLuckySpinCurrencyInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] UIRouter not found in active scene.");
                return;
            }
            var root = router.transform as RectTransform;

            // 1. Surgically update Home TopBar/AvatarBtn + HomeScreen bindings without altering other TopBar objects
            var home = router.GetComponentInChildren<HomeScreen>(true);
            if (home != null)
            {
                var avRt = home.transform.Find("HomeContent/TopBar/AvatarBtn") as RectTransform;
                if (avRt != null)
                {
                    PlaceTopLeft(avRt, new Vector2(94f, -90f), new Vector2(116f, 116f));
                    StyleHomePlayerAvatar(avRt, out var avatarImg, out var playerLvTxt);
                    var hso = new SerializedObject(home);
                    SetProp(hso, "playerAvatarImage", avatarImg);
                    SetProp(hso, "playerLevelText", playerLvTxt);
                    hso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(home);
                }
            }

            // 2. Rebuild Canvas/CurrencyView with GemPill(+) + HeartPill(+) matching Home TopBar
            StyleTopCurrencyOverlay(root);

            // 3. Ensure LuckySpinConfig.heartIcon, shift Panel below CurrencyView & rebuild LuckySpin wheel segments
            var lp = router.GetComponentInChildren<LuckySpinPopup>(true);
            if (lp != null)
            {
                ApplyLuckySpinPanelLayout(lp);
                SyncLuckySpinWheelSegments(lp);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched Home PlayerAvatar, CurrencyView (Gem+Heart), and LuckySpin rewards in {scene.path}");
        }

        [MenuItem("CarpFlow/Patch HUD TopBar + Scrim V4 in Open Scene (In-Place)")]
        public static void PatchHudTopBarInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[V4Builder] No valid active scene.");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] UIRouter not found in active scene.");
                return;
            }

            var hud = router.GetComponentInChildren<GameHUD>(true);
            if (hud == null)
            {
                Debug.LogError("[V4Builder] GameHUD not found in active scene.");
                return;
            }

            var hudRt = hud.transform as RectTransform;
            var topRt = hudRt.Find("TopLayout") as RectTransform;
            if (topRt == null)
            {
                Debug.LogError("[V4Builder] GameHUD/TopLayout not found in active scene.");
                return;
            }

            // 1. Reparent or create TopScrim directly under GameHUD at sibling index 0 (above safe-area inset)
            var scrimRt = hudRt.Find("TopScrim") as RectTransform ?? topRt.Find("TopScrim") as RectTransform;
            if (scrimRt == null) scrimRt = Child(hudRt, "TopScrim");
            if (scrimRt.parent != hudRt) scrimRt.SetParent(hudRt, false);
            scrimRt.SetAsFirstSibling();
            scrimRt.anchorMin = new Vector2(0f, 1f);
            scrimRt.anchorMax = new Vector2(1f, 1f);
            scrimRt.pivot = new Vector2(0.5f, 1f);
            scrimRt.anchoredPosition = Vector2.zero;
            scrimRt.sizeDelta = new Vector2(0f, 260f);
            scrimRt.localScale = Vector3.one;
            var scrimImg = Img(scrimRt, "Common/v4_map_scrim_top.png", Color.white, false, false);
            scrimImg.type = Image.Type.Simple;
            scrimImg.raycastTarget = false;

            // 2. Align KoiIcon inside FishCounterPill, center DifficultBanner, and align PauseBtn body with SpeedBtn
            var fishPill = topRt.Find("FishCounterPill") as RectTransform;
            if (fishPill != null)
            {
                var koiRt = fishPill.Find("KoiIcon") as RectTransform;
                if (koiRt != null)
                {
                    PlaceLeft(koiRt, new Vector2(42f, 2f), new Vector2(84f, 90f));
                    koiRt.localRotation = Quaternion.Euler(0f, 0f, -22f);
                }
                var cntRt = fishPill.Find("Count") as RectTransform;
                if (cntRt != null)
                {
                    cntRt.anchoredPosition = new Vector2(28f, 0f);
                    cntRt.sizeDelta = new Vector2(114f, 50f);
                }
            }

            var bannerRt = topRt.Find("DifficultBanner") as RectTransform;
            if (bannerRt != null)
                bannerRt.anchoredPosition = new Vector2(0f, -8f);

            var pauseRt = topRt.Find("PauseBtn") as RectTransform;
            if (pauseRt != null)
            {
                pauseRt.anchoredPosition = new Vector2(347f, -16f);
                pauseRt.sizeDelta = new Vector2(96f, 96f);
                var pauseImg = pauseRt.GetComponent<Image>();
                if (pauseImg != null) pauseImg.preserveAspect = true;
            }

            var hso = new SerializedObject(hud);
            SetProp(hso, "topScrimRect", scrimRt);
            hso.ApplyModifiedPropertiesWithoutUndo();
            hud.ApplyResponsiveLayout();
            EditorUtility.SetDirty(hud);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched GameHUD TopScrim + TopLayout alignment in {scene.path}");
        }

        [MenuItem("CarpFlow/Patch Capacity Red Fill V4 in Open Scene (In-Place)")]
        public static void PatchCapacityRedFillInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !string.Equals(scene.path, V4MainPath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }

            var hud = Object.FindFirstObjectByType<GameHUD>(FindObjectsInactive.Include);
            if (hud == null)
            {
                Debug.LogError("[V4Builder] GameHUD not found in open scene.");
                return;
            }

            var normalSpr = Spr("Common/v4_progress_fill_cyan.png");
            var warningSpr = Spr("Common/v4_progress_fill_red.png");
            if (normalSpr == null || warningSpr == null)
            {
                throw new Exception($"[V4Builder] Missing capacity fill sprite(s): normal={normalSpr != null}, warning={warningSpr != null}");
            }

            var hso = new SerializedObject(hud);
            var capSlider = hso.FindProperty("capacitySlider")?.objectReferenceValue as SlicedFilledImage;
            if (capSlider == null)
            {
                foreach (var rootGo in scene.GetRootGameObjects())
                {
                    if (rootGo.name != "Board") continue;
                    capSlider = rootGo.transform.Find("CapacitySlider/Image")?.GetComponent<SlicedFilledImage>();
                    if (capSlider != null) break;
                }
            }
            if (capSlider == null)
            {
                throw new Exception("[V4Builder] Board/CapacitySlider/Image (SlicedFilledImage) not found in open scene.");
            }

            capSlider.sprite = normalSpr;
            capSlider.color = Color.white;
            capSlider.pixelsPerUnitMultiplier = 2.4f;
            capSlider.transform.localScale = Vector3.one;
            EditorUtility.SetDirty(capSlider.transform);
            EditorUtility.SetDirty(capSlider);

            SetProp(hso, "capacitySlider", capSlider);
            SetProp(hso, "normalCapacitySprite", normalSpr);
            SetProp(hso, "warningCapacitySprite", warningSpr);
            var normColProp = hso.FindProperty("normalCapacityColor");
            if (normColProp != null) normColProp.colorValue = Color.white;
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched Capacity Red Fill in {scene.path} (normal={normalSpr.name}, warning={warningSpr.name}, fillSprite={capSlider.sprite.name}, fillColor={capSlider.color}, isDirty={scene.isDirty})");
        }

        [MenuItem("CarpFlow/Patch Dragon League (15 & 20) V4 in Open Scene (In-Place)")]
        public static void PatchDragonLeagueV4InOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            EnsureLeagueOutsidePillSprites();
            EnsureLeagueBackdropAndSpotSprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            ConfigureV4Sprites();
            LoadSharedAssets();

            var metaCfg = AssetDatabase.LoadAssetAtPath<MetaProgressionConfig>("Assets/CarpFlow/Data/MetaProgressionConfig.asset");
            if (metaCfg != null)
            {
                metaCfg.PopulateDefaults();
                EditorUtility.SetDirty(metaCfg);
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !string.Equals(scene.path, V4MainPath, StringComparison.OrdinalIgnoreCase))
                scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);

            var router = FindMainRouter(scene);
            var league = router != null ? router.GetComponentInChildren<DragonLeagueTabView>(true) : null;
            if (league == null)
                throw new Exception("[V4Builder] DragonLeagueTabView not found in open scene.");

            Stretch(league.transform as RectTransform);
            BuildDragonLeagueContent(league);
            EditorUtility.SetDirty(league);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched Dragon League (15 & 20) in {scene.path} (isDirty={scene.isDirty})");
        }

        [MenuItem("CarpFlow/Patch Dragon Pass (18) & League Effects V4 in Open Scene (In-Place)")]
        public static void PatchDragonPassAndLeagueEffectsV4InOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            EnsureLeagueOutsidePillSprites();
            EnsureLeagueBackdropAndSpotSprites();
            EnsureDragonPassPerkSprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            ConfigureV4Sprites();
            LoadSharedAssets();

            var metaCfg = AssetDatabase.LoadAssetAtPath<MetaProgressionConfig>("Assets/CarpFlow/Data/MetaProgressionConfig.asset");
            if (metaCfg != null)
            {
                metaCfg.PopulateDefaults();
                EditorUtility.SetDirty(metaCfg);
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !string.Equals(scene.path, V4MainPath, StringComparison.OrdinalIgnoreCase))
                scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);

            var router = FindMainRouter(scene);
            if (router == null)
                throw new Exception("[V4Builder] UIRouter not found in open scene.");

            var league = router.GetComponentInChildren<DragonLeagueTabView>(true);
            if (league == null)
                throw new Exception("[V4Builder] DragonLeagueTabView not found in open scene.");

            Stretch(league.transform as RectTransform);
            BuildDragonLeagueContent(league);
            EditorUtility.SetDirty(league);

            BuildDragonPassPopup(router.transform as RectTransform);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched Dragon Pass (18) & League Effects in {scene.path} (isDirty={scene.isDirty})");
        }

        // ─────────────────────────── Sprite Import & 9-Slice ───────────────────────────

        public static void ConfigureV4Sprites()
        {
            var borders = new Dictionary<string, Vector4>(StringComparer.OrdinalIgnoreCase)
            {
                { "Common/v4_parchment_modal.png", new Vector4(96, 96, 96, 128) },
                { "Common/v4_cream_row.png", new Vector4(46, 46, 46, 46) },
                { "Common/v4_cream_tray.png", new Vector4(46, 46, 46, 46) },
                { "Common/v4_navy_card.png", new Vector4(52, 52, 52, 52) },
                { "Common/v4_navy_pill.png", new Vector4(48, 42, 48, 42) },
                { "Common/v4_navy_hud_bar.png", new Vector4(12, 24, 12, 12) },
                { "Common/v4_level_header_normal.png", new Vector4(56, 36, 56, 36) },
                { "Common/v4_level_header_hard.png", new Vector4(56, 36, 56, 36) },
                { "Common/v4_level_header_superhard.png", new Vector4(56, 36, 56, 36) },
                { "Common/v4_map_chapter_banner.png", new Vector4(56, 34, 56, 34) },
                { "Common/v4_map_mode_track.png", new Vector4(36, 32, 36, 32) },
                { "Common/v4_map_bxh_tag.png", new Vector4(16, 12, 16, 12) },
                { "Common/v4_map_challenge_banner.png", new Vector4(48, 44, 48, 44) },
                { "Common/v4_map_challenge_dock.png", new Vector4(42, 42, 42, 42) },
                { "Common/v4_map_league_chip.png", new Vector4(24, 24, 24, 24) },
                { "Common/v4_map_challenge_prog_track.png", new Vector4(24, 20, 24, 20) },
                { "Buttons/v4_btn_challenge_pill.png", new Vector4(62, 56, 62, 56) },
                { "Common/v4_hud_top_bar.png", new Vector4(54, 46, 54, 46) },
                { "Common/v4_hud_fish_pill.png", new Vector4(52, 42, 52, 42) },
                { "Common/v4_hud_timestar_normal.png", new Vector4(26, 18, 26, 18) },
                { "Common/v4_hud_timestar_hard.png", new Vector4(26, 18, 26, 18) },
                { "Common/v4_hud_timestar_superhard.png", new Vector4(26, 18, 26, 18) },
                { "Common/v4_pill_blue_badge.png", new Vector4(42, 34, 42, 34) },
                { "Common/v4_pill_gold_ad.png", new Vector4(42, 34, 42, 34) },
                { "Common/v4_diff_tag_hard.png", new Vector4(26, 24, 26, 24) },
                { "Common/v4_diff_tag_superhard.png", new Vector4(26, 24, 26, 24) },
                { "Common/v4_pill_red.png", new Vector4(26, 24, 26, 24) },
                { "Common/v4_pill_blue.png", new Vector4(26, 24, 26, 24) },
                { "Common/v4_pill_green.png", new Vector4(26, 24, 26, 24) },
                { "Common/v4_ribbon_blue.png", new Vector4(180, 30, 180, 30) },
                { "Common/v4_ribbon_gold.png", new Vector4(180, 30, 180, 30) },
                { "Common/v4_ribbon_crimson.png", new Vector4(180, 30, 180, 30) },
                { "Common/v4_progress_track.png", new Vector4(38, 16, 38, 16) },
                { "Common/v4_progress_fill_green.png", new Vector4(28, 12, 28, 12) },
                { "Common/v4_progress_fill_gold.png", new Vector4(28, 12, 28, 12) },
                { "Common/v4_progress_fill_cyan.png", new Vector4(28, 12, 28, 12) },
                { "Common/v4_progress_fill_red.png", new Vector4(28, 12, 28, 12) },
                { "Common/v4_daily_top_bar_bg.png", new Vector4(46, 46, 46, 46) },
                { "Common/v4_daily_tab_active.png", new Vector4(36, 36, 36, 4) },
                { "Common/v4_daily_tab_inactive.png", new Vector4(34, 34, 34, 4) },
                { "Common/v4_daily_row_left_strip.png", new Vector4(36, 36, 4, 36) },
                { "Common/v4_daily_prog_track.png", new Vector4(22, 12, 22, 12) },
                { "Common/v4_daily_milestone_track.png", new Vector4(16, 10, 16, 10) },
                { "Common/v4_input_field.png", new Vector4(42, 36, 42, 36) },
                { "Common/v4_league_banner.png", new Vector4(48, 48, 48, 48) },
                { "Common/v4_league_timer_pill.png", new Vector4(30, 28, 30, 28) },
                { "Common/v4_league_prize_tray_1.png", new Vector4(32, 32, 32, 32) },
                { "Common/v4_league_prize_tray_2.png", new Vector4(32, 32, 32, 32) },
                { "Common/v4_league_prize_tray_3.png", new Vector4(32, 32, 32, 32) },
                { "Common/v4_league_row.png", new Vector4(44, 44, 44, 44) },
                { "Common/v4_league_row_dim.png", new Vector4(44, 44, 44, 44) },
                { "Common/v4_league_row_you.png", new Vector4(46, 46, 46, 46) },
                { "Common/v4_league_avatar_rival.png", new Vector4(38, 38, 38, 38) },
                { "Common/v4_league_score_pill.png", new Vector4(34, 32, 34, 32) },
                { "Common/v4_league_score_pill_you.png", new Vector4(34, 32, 34, 32) },
                { "Common/v4_league_you_badge.png", new Vector4(18, 18, 18, 18) },
                { "Common/v4_league_promoting_pill.png", new Vector4(22, 20, 22, 20) },
                { "Common/v4_league_rank_badge.png", new Vector4(28, 28, 28, 28) },
                { "Common/v4_league_gap_pill.png", new Vector4(28, 18, 28, 18) },
                { "Common/v4_solid_rounded.png", new Vector4(36, 36, 36, 36) },
                { "Common/v4_splash_status_pill_bg.png", new Vector4(32, 0, 32, 0) },
                { "Common/v4_splash_status_pill_border.png", new Vector4(32, 0, 32, 0) },
                { "Common/v4_edit_profile_modal.png", new Vector4(80, 80, 80, 80) },
                { "Common/v4_edit_preview_card.png", new Vector4(40, 40, 40, 40) },
                { "Common/v4_edit_league_pill.png", new Vector4(44, 20, 44, 20) },
                { "Common/v4_edit_tab_track.png", new Vector4(32, 0, 32, 0) },
                { "Common/v4_edit_tab_active.png", new Vector4(26, 0, 26, 0) },
                { "Common/v4_avatar_locked_pill_gem.png", new Vector4(36, 16, 36, 16) },
                { "Buttons/v4_btn_gold.png", new Vector4(72, 74, 64, 52) },
                { "Buttons/v4_btn_green.png", new Vector4(64, 74, 64, 52) },
                { "Buttons/v4_btn_blue.png", new Vector4(88, 74, 64, 52) },
                { "Buttons/v4_btn_purple.png", new Vector4(88, 74, 64, 52) },
                { "Buttons/v4_btn_red.png", new Vector4(88, 74, 64, 52) },
                { "Buttons/v4_btn_speed_hud.png", new Vector4(34, 34, 34, 34) },
                { "Buttons/v4_btn_cancel_grey.png", new Vector4(46, 46, 46, 42) },
                { "Icons/v4_side_badge_pill.png", new Vector4(32, 18, 32, 18) },
                { "Icons/v4_tab_dock_bg.png", new Vector4(60, 40, 60, 60) },
                { "Icons/v4_hud_bottom_dock.png", new Vector4(60, 40, 60, 60) },
                { "Icons/v4_tab_active_arch.png", new Vector4(60, 30, 60, 72) },
                { "Shop/v4_shop_starter_bg.png", new Vector4(64, 64, 64, 64) },
                { "Shop/v4_shop_bronze_card.png", new Vector4(48, 48, 48, 48) },
                { "Shop/v4_shop_silver_card.png", new Vector4(48, 48, 48, 48) },
                { "Shop/v4_shop_badge_bronze.png", new Vector4(24, 16, 24, 16) },
                { "Shop/v4_shop_badge_silver.png", new Vector4(24, 16, 24, 16) },
                { "Shop/v4_starter_modal_frame.png", new Vector4(76, 76, 76, 76) },
                { "Shop/v4_starter_reward_card_purple.png", new Vector4(44, 44, 44, 44) },
                { "Shop/v4_starter_reward_card_gold.png", new Vector4(44, 44, 44, 44) },
                { "Shop/v4_starter_timer_pill.png", new Vector4(28, 18, 28, 18) },
                { "Shop/v4_starter_badge_80off.png", new Vector4(28, 18, 28, 18) },
                { "Shop/v4_starter_save_chip.png", new Vector4(18, 14, 18, 14) },
                { "Shop/v4_shop_blue_card.png", new Vector4(58, 58, 58, 58) },
                { "Shop/v4_shop_gold_card.png", new Vector4(58, 58, 58, 58) },
                { "Shop/v4_shop_item_card.png", new Vector4(44, 44, 44, 44) },
                { "Shop/v4_shop_gem_card_blue.png", new Vector4(52, 52, 52, 52) },
                { "Shop/v4_shop_gem_card_gold.png", new Vector4(52, 52, 52, 52) },
                { "Shop/v4_shop_booster_card.png", new Vector4(52, 52, 52, 52) },
                { "Shop/v4_shop_tag_red.png", new Vector4(24, 22, 24, 22) },
                { "Spin/v4_spin_bonus_card.png", new Vector4(44, 44, 44, 44) },
                { "Spin/v4_spin_booster_frame.png", new Vector4(26, 26, 26, 26) },
                { "Sanctuary/v4_sanctuary_counter_pill.png", new Vector4(34, 32, 34, 32) },
                { "Sanctuary/v4_sanctuary_gem_chip.png", new Vector4(34, 32, 34, 32) },
                { "Sanctuary/v4_sanctuary_tab_track.png", new Vector4(38, 36, 38, 36) },
                { "Sanctuary/v4_tab_active_orange.png", new Vector4(30, 28, 30, 28) },
                { "Sanctuary/v4_sanctuary_tray.png", new Vector4(44, 44, 44, 44) },
                { "Sanctuary/v4_sanctuary_bonus_pill.png", new Vector4(24, 22, 24, 22) },
                { "Sanctuary/v4_sanctuary_card_locked.png", new Vector4(42, 42, 42, 42) },
                { "Sanctuary/v4_sanctuary_card_shard.png", new Vector4(42, 42, 42, 42) },
                { "Sanctuary/v4_sanctuary_card_unlocked.png", new Vector4(42, 42, 42, 42) },
                { "Sanctuary/v4_sanctuary_card_summoned.png", new Vector4(42, 42, 42, 42) },
                { "Sanctuary/v4_sanctuary_card_selected.png", new Vector4(42, 42, 42, 42) },
                { "Sanctuary/v4_sanctuary_card_mythic.png", new Vector4(42, 42, 42, 42) },
                { "Sanctuary/v4_sanctuary_btn_recall.png", new Vector4(26, 24, 26, 24) },
                { "Sanctuary/v4_sanctuary_btn_summon.png", new Vector4(26, 24, 26, 24) },
                { "Sanctuary/v4_sanctuary_btn_locked.png", new Vector4(26, 24, 26, 24) },
                { "Sanctuary/v4_sanctuary_btn_mythic.png", new Vector4(26, 24, 26, 24) },
                { "Sanctuary/v4_sanctuary_mythic_badge.png", new Vector4(22, 20, 22, 20) },
                { "Sanctuary/v4_sanctuary_prog_track.png", new Vector4(20, 18, 20, 18) },
                { "Sanctuary/v4_sanctuary_prog_orange.png", new Vector4(18, 16, 18, 16) },
                { "Sanctuary/v4_sanctuary_prog_cyan.png", new Vector4(18, 16, 18, 16) },
                { "Sanctuary/v4_sanctuary_info_panel.png", new Vector4(52, 52, 52, 52) },
                { "Sanctuary/v4_sanctuary_pedestal_box.png", new Vector4(40, 40, 40, 40) },
                { "Sanctuary/v4_sanctuary_reward_box.png", new Vector4(36, 36, 36, 36) },
                { "Sanctuary/v4_sanctuary_btn_bless.png", new Vector4(34, 34, 34, 34) },
                { "Sanctuary/v4_sanctuary_cost_pill.png", new Vector4(22, 20, 22, 20) },
                { "Sanctuary/v4_sanctuary_btn_disabled.png", new Vector4(34, 34, 34, 34) },
                { "Sanctuary/v4_sanctuary_btn_summon_lg.png", new Vector4(34, 34, 34, 34) },
                { "Sanctuary/v4_sanctuary_btn_recall_lg.png", new Vector4(34, 34, 34, 34) },
                { "Shop/v4_pass_perk_card_pass.png", new Vector4(42, 42, 42, 42) },
                { "Shop/v4_pass_pill_gold.png", new Vector4(34, 20, 34, 20) },
                { "Shop/v4_pass_pill_green.png", new Vector4(34, 20, 34, 20) },
                { "Shop/v4_pass_pill_rose.png", new Vector4(34, 20, 34, 20) },
                { "Shop/v4_pass_pill_purple.png", new Vector4(34, 20, 34, 20) },
            };

            string absRoot = Path.GetFullPath(ArtRoot);
            if (!Directory.Exists(absRoot)) return;
            var pngs = Directory.GetFiles(absRoot, "*.png", SearchOption.AllDirectories);

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var file in pngs)
                {
                    string rel = file.Substring(absRoot.Length).Replace('\\', '/');
                    if (rel.StartsWith("VFX/", StringComparison.OrdinalIgnoreCase)) continue;
                    string assetPath = ArtRoot + rel;
                    var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (imp == null) continue;

                    bool dirty = false;
                    if (imp.textureType != TextureImporterType.Sprite)
                    {
                        imp.textureType = TextureImporterType.Sprite;
                        dirty = true;
                    }
                    if (imp.spriteImportMode != SpriteImportMode.Single)
                    {
                        imp.spriteImportMode = SpriteImportMode.Single;
                        dirty = true;
                    }
                    if (imp.mipmapEnabled)
                    {
                        imp.mipmapEnabled = false;
                        dirty = true;
                    }
                    if (!imp.alphaIsTransparency)
                    {
                        imp.alphaIsTransparency = true;
                        dirty = true;
                    }
                    if (imp.maxTextureSize < 2048)
                    {
                        imp.maxTextureSize = 2048;
                        dirty = true;
                    }
                    bool forceUncompressed =
                        rel == "Backdrops/v4_bg_spin_starburst.png" ||
                        rel == "Spin/v4_spin_outer_glow.png" ||
                        rel == "Spin/v4_spin_pedestal_shadow.png" ||
                        rel == "Spin/v4_spin_chest_glow.png" ||
                        rel == "Shop/v4_starter_hero_glow.png" ||
                        rel == "Shop/v4_starter_celebration_glow.png" ||
                        rel == "Boosters/v4_booster_unlock_card_blue.png" ||
                        rel == "Boosters/v4_booster_unlock_card_purple.png" ||
                        rel == "Boosters/v4_booster_unlock_card_green.png" ||
                        rel == "Boosters/v4_booster_locked_shell.png" ||
                        rel == "Boosters/v4_booster_locked_face.png" ||
                        rel == "Boosters/v4_booster_lock_icon_3d.png" ||
                        rel == "Boosters/v4_booster_locked_pill.png" ||
                        rel == "Boosters/v4_booster_locked_face_blue.png" ||
                        rel == "Boosters/v4_booster_locked_face_purple.png" ||
                        rel == "Boosters/v4_booster_locked_face_green.png" ||
                        rel == "Boosters/v4_booster_toast_bg.png" ||
                        rel == "Boosters/v4_booster_toast_lock.png" ||
                        rel == "Boosters/v4_booster_toast_pointer.png" ||
                        rel == "Common/v4_diff_noti_backglow_hard.png" ||
                        rel == "Common/v4_diff_noti_backglow_superhard.png" ||
                        rel == "Common/v4_diff_noti_pulse_sheen.png" ||
                        rel == "Common/v4_diff_noti_aura_gold.png" ||
                        rel == "Common/v4_diff_noti_aura_magenta.png" ||
                        rel == "Common/v4_edit_input_field.png" ||
                        rel == "Common/v4_edit_tab_track.png" ||
                        rel == "Common/v4_edit_tab_active.png" ||
                        rel == "Common/v4_edit_frame_slot_idle.png" ||
                        rel == "Common/v4_edit_frame_slot_selected.png" ||
                        rel == "Common/v4_edit_frame_portrait_mask.png" ||
                        rel.StartsWith("Frames/", StringComparison.OrdinalIgnoreCase) ||
                        rel == "Common/v4_edit_avatar_frame_selected.png" ||
                        rel == "Common/v4_edit_avatar_frame_idle.png" ||
                        rel == "Common/v4_home_avatar_lv_pill.png" ||
                        rel == "Common/v4_home_avatar_gloss.png" ||
                        rel == "Common/v4_avatar_locked_overlay.png" ||
                        rel == "Common/v4_avatar_locked_frame_gem.png" ||
                        rel == "Common/v4_avatar_locked_inner_gem.png" ||
                        rel == "Common/v4_avatar_locked_frame_pass.png" ||
                        rel == "Common/v4_avatar_locked_inner_pass.png" ||
                        rel == "Common/v4_avatar_locked_veil_gem.png" ||
                        rel == "Common/v4_avatar_locked_veil_pass.png" ||
                        rel == "Common/v4_avatar_locked_gloss.png" ||
                        rel == "Common/v4_avatar_locked_mystery_bg.png" ||
                        rel == "Common/v4_avatar_locked_mystery_glow.png" ||
                        rel == "Common/v4_avatar_locked_pill_gem.png" ||
                        rel == "Common/v4_confirm_avatar_glow.png" ||
                        rel == "Icons/v4_avatar_lock_silver.png" ||
                        rel == "Icons/v4_avatar_lock_gold.png" ||
                        rel == "Icons/v4_confirm_sparkle.png" ||
                        rel == "Common/v4_league_rank_badge.png" ||
                        rel == "Common/v4_league_gap_pill.png" ||
                        rel == "Common/v4_league_up_arrow.png" ||
                        rel == "Common/v4_league_dock_divider.png" ||
                        rel == "Common/v4_league_scroll_fade.png" ||
                        rel == "Shop/v4_pass_hero_glow.png" ||
                        rel == "Shop/v4_pass_hero_medallion.png" ||
                        rel == "Shop/v4_pass_check_badge.png" ||
                        rel == "Shop/v4_pass_perk_card_pass.png" ||
                        rel == "Shop/v4_pass_pill_gold.png" ||
                        rel == "Shop/v4_pass_pill_green.png" ||
                        rel == "Shop/v4_pass_pill_rose.png" ||
                        rel == "Shop/v4_pass_pill_purple.png" ||
                        rel == "Common/v4_league_spot_gold.png" ||
                        rel == "Common/v4_league_spot_silver.png" ||
                        rel == "Common/v4_league_spot_bronze.png" ||
                        rel == "Common/v4_league_sparkle.png" ||
                        rel == "Backdrops/v4_bg_league_arena.png" ||
                        rel == "Backdrops/v4_map_challenge_tint.png" ||
                        rel == "Common/v4_map_mode_track.png" ||
                        rel == "Common/v4_map_bxh_tag.png" ||
                        rel == "Common/v4_map_challenge_banner.png" ||
                        rel == "Common/v4_map_challenge_dock.png" ||
                        rel == "Common/v4_map_league_chip.png" ||
                        rel == "Common/v4_map_challenge_prog_track.png" ||
                        rel == "Buttons/v4_btn_challenge_pill.png" ||
                        rel == "Common/v4_map_challenge_node_done.png" ||
                        rel == "Common/v4_map_challenge_node_current.png" ||
                        rel == "Common/v4_map_challenge_node_upcoming.png" ||
                        rel == "Common/v4_map_challenge_node_boss.png" ||
                        rel == "Icons/v4_icon_trophy_gold_flat.png" ||
                        rel == "Icons/v4_icon_trophy_btn.png" ||
                        rel == "Icons/v4_icon_arrow_right_gold.png" ||
                        rel == "Icons/v4_icon_chevron_right.png" ||
                        rel == "Icons/v4_splash_koi_rider.png" ||
                        rel == "Common/v4_white_pixel.png" ||
                        rel == "Common/v4_splash_bottom_scrim.png" ||
                        rel == "Common/v4_splash_status_pill_bg.png" ||
                        rel == "Common/v4_splash_status_pill_border.png" ||
                        rel == "Common/v4_splash_droplet.png" ||
                        rel == "Common/v4_splash_crest_arcs.png" ||
                        rel == "Common/v4_splash_crest_accent.png";
                    if (forceUncompressed && imp.textureCompression != TextureImporterCompression.Uncompressed)
                    {
                        imp.textureCompression = TextureImporterCompression.Uncompressed;
                        dirty = true;
                    }

                    Vector4 targetBorder = borders.TryGetValue(rel, out var b)
                        ? b
                        : (rel.StartsWith("Meta/", StringComparison.OrdinalIgnoreCase) && imp.spriteBorder != Vector4.zero
                            ? imp.spriteBorder
                            : Vector4.zero);
                    if (imp.spriteBorder != targetBorder)
                    {
                        imp.spriteBorder = targetBorder;
                        dirty = true;
                    }

                    if (dirty) imp.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.Refresh();
        }

        private static void LoadSharedAssets()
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

            _koiUiMat = AssetDatabase.LoadAssetAtPath<Material>(KoiTintUiMatPath);

            _avatars = new Sprite[8];
            for (int i = 0; i < 8; i++)
            {
                _avatars[i] = Spr($"Avatars/v4_avatar_{i}.png");
            }
            _avatarFrames = new[]
            {
                Spr("Frames/v4_avatar_frame_0_classic_gold.png"),
                Spr("Frames/v4_avatar_frame_1_jade_lotus.png"),
                Spr("Frames/v4_avatar_frame_2_sakura.png"),
                Spr("Frames/v4_avatar_frame_3_azure_wave.png"),
                Spr("Frames/v4_avatar_frame_4_halloween.png"),
                Spr("Frames/v4_avatar_frame_5_christmas.png"),
                Spr("Frames/v4_avatar_frame_6_tet.png"),
                Spr("Frames/v4_avatar_frame_7_dragon.png"),
            };
        }

        private static void CopyScenesAndRegisterBuildSettings()
        {
            // Open original loading scene transiently so overwriting V4 copies doesn't conflict with open scene handles
            EditorSceneManager.OpenScene(OrigLoadingPath, OpenSceneMode.Single);

            if (File.Exists(V4LoadingPath)) AssetDatabase.DeleteAsset(V4LoadingPath);
            if (File.Exists(V4MainPath)) AssetDatabase.DeleteAsset(V4MainPath);

            if (!AssetDatabase.CopyAsset(OrigLoadingPath, V4LoadingPath))
                throw new InvalidOperationException($"Failed to copy {OrigLoadingPath} to {V4LoadingPath}");
            if (!AssetDatabase.CopyAsset(OrigMainPath, V4MainPath))
                throw new InvalidOperationException($"Failed to copy {OrigMainPath} to {V4MainPath}");

            AssetDatabase.Refresh();

            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            EnsureBuildScene(list, V4LoadingPath);
            EnsureBuildScene(list, V4MainPath);
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void EnsureBuildScene(List<EditorBuildSettingsScene> list, string path)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].path, path, StringComparison.OrdinalIgnoreCase))
                {
                    list[i] = new EditorBuildSettingsScene(path, true);
                    return;
                }
            }
            list.Add(new EditorBuildSettingsScene(path, true));
        }

        // ─────────────────────────── Loading Scene V4 ───────────────────────────

        [MenuItem("CarpFlow/Rebuild Loading V4 Scene")]
        public static void RebuildLoadingSceneV4()
        {
            if (EditorApplication.isPlaying) return;
            ConfigureV4Sprites();
            LoadSharedAssets();
            BuildLoadingScene();
            AssetDatabase.SaveAssets();
        }

        private static Material EnsureKoiWaveMaterial()
        {
            const string matPath = "Assets/CarpFlow/Art/UI_V4/Common/Mat_KoiWaveSlider.mat";
            var shader = Shader.Find("CarpFlow/UI/KoiWaveSliderFill");
            if (shader == null)
            {
                Debug.LogError("[V4Builder] Shader 'CarpFlow/UI/KoiWaveSliderFill' not found.");
                return null;
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.SetVector("_RectSize", new Vector4(658.35f, 70.22f, 0f, 0f));
            mat.SetFloat("_PadPx", 14f);
            mat.SetFloat("_RimWidthPx", 4.4f);
            mat.SetFloat("_FillAmount", 0.78f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildLoadingScene()
        {
            if (_font == null) LoadSharedAssets();

            var scene = string.Equals(SceneManager.GetActiveScene().path.Replace('\\', '/'), V4LoadingPath, StringComparison.OrdinalIgnoreCase)
                ? SceneManager.GetActiveScene()
                : EditorSceneManager.OpenScene(V4LoadingPath, OpenSceneMode.Single);

            var loading = Object.FindFirstObjectByType<LoadingScreen>(FindObjectsInactive.Include);
            var canvasGo = loading != null ? loading.gameObject : GameObject.Find("Canvas");
            if (canvasGo == null)
            {
                Debug.LogError("[V4Builder] Canvas not found in CarpFlow_Loading_V4.");
                return;
            }

            // Ensure Canvas receives V4 Seasonal Theme updates cleanly
            var optOut = canvasGo.GetComponent<ThemeOverrideOptOut>();
            if (optOut != null) Object.DestroyImmediate(optOut);

            var canvasRt = canvasGo.transform as RectTransform;
            EnsureCanvasScaler(canvasGo);

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            ClearChildren(canvasRt);

            // 1. Fullscreen LoadingSkyBg (EnvelopeParent aspect fitter prevents distortion across phone/tablet screens)
            var bg = Stretch(Child(canvasRt, "Bg"));
            var bgImg = Img(bg, "Backdrops/v4_bg_loading.png", Color.white, raycast: false, preserveAspect: false);
            var bgArf = Get<AspectRatioFitter>(bg.gameObject);
            bgArf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            bgArf.aspectRatio = (bgImg.sprite != null && bgImg.sprite.rect.height > 0f)
                ? (bgImg.sprite.rect.width / bgImg.sprite.rect.height)
                : (780f / 1688f);

            // 2. Bottom readability scrim (Figma BottomReadabilityScrim h=284 -> 624)
            var scrimRt = PlaceBottom(Child(canvasRt, "BottomReadabilityScrim"), Vector2.zero, Vector2.zero);
            scrimRt.anchorMin = new Vector2(0f, 0f);
            scrimRt.anchorMax = new Vector2(1f, 0f);
            scrimRt.pivot = new Vector2(0.5f, 0f);
            scrimRt.anchoredPosition = Vector2.zero;
            scrimRt.sizeDelta = new Vector2(0f, 624f);
            var scrimImg = Img(scrimRt, "Common/v4_splash_bottom_scrim.png", new Color32(2, 18, 34, 255), false, false);

            // 3. Top Logo Group (LogoGlow + Logo_CarpFlow matching Figma 812:2041 / 812:2042)
            var logoGroup = Child(canvasRt, "LogoGroup");
            logoGroup.anchorMin = new Vector2(0f, 1f);
            logoGroup.anchorMax = new Vector2(1f, 1f);
            logoGroup.pivot = new Vector2(0.5f, 1f);
            logoGroup.anchoredPosition = Vector2.zero;
            logoGroup.sizeDelta = new Vector2(0f, 820f);

            var glow = PlaceTop(Child(logoGroup, "LogoGlow"), new Vector2(0f, -145f), new Vector2(658f, 650f));
            Img(glow, "Backdrops/v4_glow_logo.png", Color.white, false, true);

            var logo = PlaceTop(Child(logoGroup, "Logo"), new Vector2(0f, -145f), new Vector2(738f, 650f));
            Img(logo, "Backdrops/v4_logo_carpflow.png", Color.white, false, true);
            var eff = Get<EffectManager>(logo.gameObject);
            eff.activeEffect = EffectType.Respiration;

            // 4. Bottom Cluster (StatusPill + Animated Koi Wave Slider + VersionText)
            var bottomCluster = PlaceBottom(Child(canvasRt, "BottomCluster"), Vector2.zero, new Vector2(856f, 520f));
            bottomCluster.anchorMin = new Vector2(0f, 0f);
            bottomCluster.anchorMax = new Vector2(1f, 0f);
            bottomCluster.pivot = new Vector2(0.5f, 0f);
            bottomCluster.anchoredPosition = Vector2.zero;
            bottomCluster.sizeDelta = new Vector2(0f, 520f);

            // 4a. StatusPill (Figma top=658, h=31 -> bottom center y=374)
            var statusPill = PlaceBottom(Child(bottomCluster, "StatusPill"), new Vector2(0f, 374f), new Vector2(238f, 68f));
            var statusBgImg = Img(Stretch(Child(statusPill, "Bg")), "Common/v4_splash_status_pill_bg.png",
                new Color(3f / 255f, 29f / 255f, 54f / 255f, 0.58f), false, false);
            statusBgImg.type = Image.Type.Sliced;
            var statusBorderImg = Img(Stretch(Child(statusPill, "Border")), "Common/v4_splash_status_pill_border.png",
                new Color(107f / 255f, 227f / 255f, 255f / 255f, 0.34f), false, false);
            statusBorderImg.type = Image.Type.Sliced;

            var statusTxt = TextStretch(statusPill, "StatusText", "Loading...", 31f,
                Color.white, TextAlignmentOptions.Center, outline: true);
            var dotFx = Get<LoadingDotEffect>(statusTxt.gameObject);
            dotFx.textComponent = statusTxt;
            dotFx.baseText = "Loading";
            dotFx.speed = 0.3f;

            // 4b. Animated Koi Wave Slider (Figma 316x66 @ bottom center y=287.5 -> 693.5x144.8)
            var sliderRt = PlaceBottom(Child(bottomCluster, "KoiWaveSlider"), new Vector2(0f, 287.5f), new Vector2(693.5f, 144.8f));
            var waveCanvasRt = PlaceBottomLeft(Child(sliderRt, "WaveCanvas"), new Vector2(346.75f, 61.44f), new Vector2(686.35f, 98.22f));
            var waveImg = Img(waveCanvasRt, "Common/v4_white_pixel.png", Color.white, false, false);
            waveImg.material = EnsureKoiWaveMaterial();

            // Pooled wake particles (behind crest & koi)
            var wakePoolRt = Stretch(Child(sliderRt, "WakePool"));
            var wakeList = new List<Object>(6);
            for (int i = 0; i < 6; i++)
            {
                var wRt = PlaceBottomLeft(Child(wakePoolRt, $"Wake_{i}"), Vector2.zero, new Vector2(12f, 12f));
                var wImg = Img(wRt, "Common/v4_splash_droplet.png", new Color(1f, 1f, 1f, 0f), false, true);
                wakeList.Add(wImg);
            }

            // SplashCrest (Figma 84x54 -> 184.34x118.50)
            var crestRt = PlaceBottomLeft(Child(sliderRt, "SplashCrest"), new Vector2(526.68f, 72.42f), new Vector2(184.34f, 118.50f));
            var crestAccentImg = Img(Stretch(Child(crestRt, "AccentArc")), "Common/v4_splash_crest_accent.png",
                new Color(111f / 255f, 244f / 255f, 1f, 0.90f), false, false);
            var crestWhiteImg = Img(Stretch(Child(crestRt, "WhiteArc")), "Common/v4_splash_crest_arcs.png",
                new Color(1f, 1f, 1f, 0.92f), false, false);

            var dropSpecs = new (Vector2 pos, float size, bool isWhite, float alpha)[]
            {
                (new Vector2(147.03f, 98.75f), 10.1f, true, 0.95f),
                (new Vector2(168.98f, 89.97f), 8.3f, false, 0.92f),
                (new Vector2(175.56f, 72.42f), 9.2f, true, 0.90f),
                (new Vector2(125.09f, 96.56f), 7.0f, false, 0.88f),
                (new Vector2(164.59f, 43.89f), 7.0f, true, 0.82f),
            };
            var dropImgs = new List<Object>(5);
            for (int i = 0; i < dropSpecs.Length; i++)
            {
                var ds = dropSpecs[i];
                var dRt = PlaceBottomLeft(Child(crestRt, $"Drop_{i}"), ds.pos, new Vector2(ds.size, ds.size));
                Color dc = ds.isWhite ? Color.white : new Color32(111, 244, 255, 255);
                dc.a = ds.alpha;
                dropImgs.Add(Img(dRt, "Common/v4_splash_droplet.png", dc, false, true));
            }

            // KoiRider (Figma 67x32 @ center 502.98, 75.07, rotated +7° in Unity)
            var koiRt = PlaceBottomLeft(Child(sliderRt, "KoiRider"), new Vector2(502.98f, 75.07f), new Vector2(147.03f, 70.22f));
            Img(koiRt, "Icons/v4_splash_koi_rider.png", Color.white, false, true);
            koiRt.localEulerAngles = new Vector3(0f, 0f, 7f);
            var koiShadow = Get<Shadow>(koiRt.gameObject);
            koiShadow.effectColor = new Color(3f / 255f, 15f / 255f, 36f / 255f, 0.55f);
            koiShadow.effectDistance = new Vector2(0f, -6f);

            // PercentText (Figma 168x22 -> 368.7x48.3 inside water fill)
            var pctTxt = TextBottomLeft(sliderRt, "PercentText", "78%", 34f,
                new Vector2(223.84f, 57.06f), new Vector2(368.7f, 48.3f), Color.white, outline: true);
            pctTxt.alignment = TextAlignmentOptions.Center;

            // Wire KoiWaveSlider
            var waveSlider = Get<KoiWaveSlider>(sliderRt.gameObject);
            var wso = new SerializedObject(waveSlider);
            SetProp(wso, "waveCanvasImage", waveImg);
            SetProp(wso, "koiRider", koiRt);
            SetProp(wso, "splashCrestRoot", crestRt);
            SetProp(wso, "splashCrestWhiteArc", crestWhiteImg);
            SetProp(wso, "splashCrestAccentArc", crestAccentImg);
            SetObjectArray(wso, "splashDrops", dropImgs);
            SetObjectArray(wso, "wakeParticles", wakeList);
            SetProp(wso, "percentText", pctTxt);
            wso.ApplyModifiedPropertiesWithoutUndo();

            // 4c. Version label (clean v1.x.x matching Figma 812:2108)
            var verStr = cfg != null && !string.IsNullOrEmpty(cfg.appVersion) ? cfg.appVersion : "v1.0.0";
            var verTxt = TextBottom(bottomCluster, "VersionText", verStr, 26f,
                new Vector2(0f, 72.4f), new Vector2(658f, 48f), new Color(220f / 255f, 240f / 255f, 255f / 255f, 0.96f),
                TextAlignmentOptions.Center, outline: true);
            verTxt.characterSpacing = 1.6f;

            if (loading == null) loading = canvasGo.AddComponent<LoadingScreen>();
            var so = new SerializedObject(loading);
            SetProp(so, "koiWaveSlider", waveSlider);
            SetProp(so, "bottomReadabilityScrim", scrimImg);
            SetProp(so, "statusPillBg", statusBgImg);
            SetProp(so, "statusPillBorder", statusBorderImg);
            SetProp(so, "logoGroupTop", logoGroup);
            SetProp(so, "bottomCluster", bottomCluster);
            SetProp(so, "statusText", statusTxt);
            SetProp(so, "versionText", verTxt);
            SetProp(so, "progressSlider", null);
            SetProp(so, "progressText", null);
            var nextProp = so.FindProperty("nextSceneName");
            if (nextProp != null) nextProp.stringValue = "CarpFlow_Main_V4";
            if (cfg != null) SetProp(so, "config", cfg);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Sync with active ThemeCatalog_V4 default theme if available
            var v4Cat = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CarpFlowV4ThemeBuilder.CatalogV4Path);
            var activeTheme = v4Cat != null ? v4Cat.Get(v4Cat.defaultThemeId) : null;
            if (activeTheme != null)
            {
                loading.ApplyV4Theme(activeTheme);
            }
            waveSlider.SetPreviewState(0.78f, 0f);

            EditorUtility.SetDirty(loading);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ─────────────────────────── Main Scene V4 ───────────────────────────

        private static void BuildMainScene()
        {
            var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] Main Canvas with UIRouter not found.");
                return;
            }

            var root = router.transform as RectTransform;
            EnsureCanvasScaler(root.gameObject);
            Get<ThemeOverrideOptOut>(root.gameObject);

            var noti = GameObject.Find("Noti");
            if (noti != null) Get<ThemeOverrideOptOut>(noti);
            var darkPanel = GameObject.Find("DarkPanel");
            if (darkPanel != null) Get<ThemeOverrideOptOut>(darkPanel);

            StyleBoardCapacitySlider();
            StyleTopCurrencyOverlay(root);

            BuildHomeAndTabs(root);
            BuildGameHud(root);
            BuildDifficultyBanner(root);
            BuildBoosterUnlockPopup(root);
            BuildSettingsPopup(root);
            BuildVictoryPopup(root);
            BuildFailedPopup(root);
            BuildRateUsPopup(root);
            BuildDailyTaskPopup(root);
            BuildLuckySpinPopup(root);
            BuildEditProfilePopup(root);
            BuildConfirmPurchasePopup(root);
            BuildStarterPackPopup(root);
            BuildDragonPassPopup(root);

            // Utility popups
            BuildNoAdsPopup(root);
            BuildRewardInfoPopup(root);
            BuildChestInfoPopup(root);
            BuildFishUnlockPopup(root);
            BuildAdBreaker(root);

            ApplyMagicDustVfxToRoot(root);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void StyleBoardCapacitySlider()
        {
            var capGo = GameObject.Find("Board/CapacitySlider");
            if (capGo == null) return;
            var bgImg = capGo.GetComponent<Image>();
            if (bgImg != null)
            {
                bgImg.sprite = Spr("Common/v4_progress_track.png");
                bgImg.type = Image.Type.Sliced;
                bgImg.pixelsPerUnitMultiplier = 1.85f;
                bgImg.color = Color.white;
            }
            var fillGo = capGo.transform.Find("Image");
            if (fillGo != null)
            {
                fillGo.localScale = Vector3.one;
                var sfi = fillGo.GetComponent<SlicedFilledImage>();
                if (sfi != null)
                {
                    sfi.sprite = Spr("Common/v4_progress_fill_cyan.png");
                    sfi.pixelsPerUnitMultiplier = 1.85f;
                    sfi.color = Color.white;
                }
            }
            var txt = capGo.transform.Find("CapacityText")?.GetComponent<TMP_Text>();
            if (txt != null) StyleText(txt, 28f, Color.white, outline: true, TextAlignmentOptions.Center);
        }

        private static void StyleTopCurrencyOverlay(RectTransform root)
        {
            var cv = root.Find("CurrencyView")?.GetComponent<CurrencyView>();
            if (cv == null) return;
            var rt = cv.transform as RectTransform;
            PlaceTop(rt, new Vector2(0f, -88f), new Vector2(540f, 96f));
            var oldBg = cv.GetComponent<Image>();
            if (oldBg != null) Object.DestroyImmediate(oldBg);
            ClearChildren(rt);

            var cg = Get<CanvasGroup>(rt.gameObject);
            cg.alpha = 1f;
            cg.blocksRaycasts = true;
            cg.interactable = true;
            Get<GraphicRaycaster>(rt.gameObject);

            // Gems Pill (matches Home TopBar/GemPill + green +)
            var gemPill = Place(Child(rt, "GemPill"), new Vector2(-128f, 0f), new Vector2(246f, 76f));
            Img(gemPill, "Common/v4_navy_pill.png", Color.white, false, false);
            var gemIconRt = PlaceLeft(Child(gemPill, "Icon"), new Vector2(36f, 0f), new Vector2(56f, 56f));
            Img(gemIconRt, "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var gemsTxt = Text(gemPill, "Amount", "12450", 30f, new Vector2(-2f, 1f), new Vector2(128f, 48f), Color.white, TextAlignmentOptions.Center, true);
            var gemsPlusBtn = Btn(gemPill, "PlusBtn", "Icons/v4_btn_plus_green.png", new Vector2(95f, 0f), new Vector2(52f, 52f));

            // Hearts Pill (matches Home TopBar/HeartPill + TimerSub + green +)
            var heartPill = Place(Child(rt, "HeartPill"), new Vector2(126f, 0f), new Vector2(218f, 76f));
            Img(heartPill, "Common/v4_navy_pill.png", Color.white, false, false);
            var heartIconRt = Place(Child(heartPill, "HeartIcon"), new Vector2(-72f, 0f), new Vector2(56f, 56f));
            Img(heartIconRt, "Icons/v4_icon_heart.png", Color.white, false, true);
            var heartsTxt = Text(heartPill, "Count", "5", 32f, new Vector2(-4f, 1f), new Vector2(96f, 52f), Color.white, TextAlignmentOptions.Center, true);
            var heartsPlusBtn = Btn(heartPill, "PlusBtn", "Icons/v4_btn_plus_green.png", new Vector2(76f, 0f), new Vector2(52f, 52f));
            var htSub = PlaceBottom(Child(heartPill, "TimerSub"), new Vector2(0f, -20f), new Vector2(98f, 30f));
            Img(htSub, "Common/v4_navy_pill.png", Color.white, false, false);
            var heartsTimerTxt = TextStretch(htSub, "Label", "FULL", 18f, CyanText, TextAlignmentOptions.Center, true);

            Wire(cv,
                ("label", gemsTxt),
                ("icon", gemIconRt),
                ("gemsPlusButton", gemsPlusBtn),
                ("heartsLabel", heartsTxt),
                ("heartsTimerLabel", heartsTimerTxt),
                ("heartsPlusButton", heartsPlusBtn),
                ("heartIcon", heartIconRt));
            EditorUtility.SetDirty(cv);
            rt.gameObject.SetActive(false);
        }

        private static void StyleHomePlayerAvatar(RectTransform avRt, out Image avatarImg, out TMP_Text playerLvTxt)
        {
            Sprite existingPortrait = avRt.Find("PortraitMask/Portrait")?.GetComponent<Image>()?.sprite
                ?? avRt.Find("Portrait")?.GetComponent<Image>()?.sprite;
            ClearChildren(avRt);

            var hitBg = Get<Image>(avRt.gameObject);
            hitBg.sprite = null;
            hitBg.color = new Color(1f, 1f, 1f, 0f);
            hitBg.raycastTarget = true;

            var maskRt = Place(Child(avRt, "PortraitMask"), new Vector2(0f, -1.5f), new Vector2(88f, 86f));
            var maskImg = Img(maskRt, "Common/v4_edit_frame_portrait_mask.png", Color.white, false, false);
            maskImg.type = Image.Type.Simple;
            Get<Mask>(maskRt.gameObject).showMaskGraphic = false;

            avatarImg = Img(Stretch(Child(maskRt, "Portrait")), "Avatars/v4_avatar_0.png", Color.white, false, true);
            if (existingPortrait != null) avatarImg.sprite = existingPortrait;

            var frameOverlayRt = Stretch(Child(avRt, "FrameOverlay"), -8f, -8f, -8f, -8f);
            var avFrame = Img(frameOverlayRt, "Frames/v4_avatar_frame_0_classic_gold.png", Color.white, false, true);

            var btn = Get<Button>(avRt.gameObject);
            btn.targetGraphic = avFrame;
            Get<UIButtonFx>(avRt.gameObject);

            var lvPill = PlaceBottom(Child(avRt, "LvPill"), new Vector2(0f, -6f), new Vector2(92f, 40f));
            var lvBg = Img(lvPill, "Common/v4_home_avatar_lv_pill.png", Color.white, false, true);
            lvBg.type = Image.Type.Simple;
            lvPill.SetAsLastSibling();

            var lblRt = Stretch(Child(lvPill, "Label"), 8f, 10f, 8f, 4f);
            playerLvTxt = CreateStyledTmp(lblRt, "Lv.1", 22f, Color.white, TextAlignmentOptions.Center, false);
            playerLvTxt.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // ─────────────────────────── Home + 5 Tabs ───────────────────────────

        private static void BuildHomeAndTabs(RectTransform root)
        {
            var home = root.GetComponentInChildren<HomeScreen>(true);
            if (home == null) return;
            var homeRt = Stretch(home.transform as RectTransform);

            // Preserve InteractiveZenPond and OpenChest before cleaning HomeScreen visual children
            var existingZenPond = homeRt.Find("InteractiveZenPond") as RectTransform;
            var existingOpenChest = homeRt.Find("OpenChest") as RectTransform;
            var existingSwimmers = existingZenPond != null
                ? existingZenPond.GetComponentsInChildren<FishVisualUI>(true)
                : Array.Empty<FishVisualUI>();

            var preservedPetals = new SerializedObject(home).FindProperty("ambientPetalFx")?.objectReferenceValue;
            if (existingZenPond != null) existingZenPond.SetParent(root, false);
            if (existingOpenChest != null) existingOpenChest.SetParent(root, false);

            ClearChildren(homeRt);

            // Create the 5 tab content containers first (bottom-most siblings on HomeScreen)
            // Keep all 5 full-screen (leaveBottomDockGap: false) so tab backgrounds fill seamlessly behind the TabBar dock.
            var shopContent = CreateTabContentRoot<ShopView>(homeRt, "ShopContent", leaveBottomDockGap: false);
            var mapContent = CreateTabContentRoot<MapTabView>(homeRt, "MapContent", leaveBottomDockGap: false);
            var lobbyContent = CreateTabContentRoot(homeRt, "HomeContent", leaveBottomDockGap: false);
            var sanctuaryContent = CreateTabContentRoot<KoiSanctuaryTabView>(homeRt, "KoiSanctuaryContent", leaveBottomDockGap: false);
            var leagueContent = CreateTabContentRoot<DragonLeagueTabView>(homeRt, "DragonLeagueContent", leaveBottomDockGap: false);

            // Build each tab
            BuildLobbyContent(home, lobbyContent, existingZenPond, existingSwimmers,
                out var playBtn, out var avatarBtn, out var avatarImg, out var playerLvTxt,
                out var gemsPlusBtn, out var heartsTxt, out var heartsTimerTxt, out var heartsPlusBtn,
                out var settingsBtn, out var streakFill, out var streakTxt, out var streakChestBtn,
                out var noAdsBtn, out var dailyBtn, out var dailyBadge, out var spinBtn, out var spinBadge,
                out var starterBtn, out var passBtn, out var streakBadgeBtn, out var streakBadgeLbl,
                out var diffPillBg, out var diffPillTxt);

            BuildShopContent(shopContent.GetComponent<ShopView>());
            BuildMapContent(mapContent.GetComponent<MapTabView>(), home);
            BuildKoiSanctuaryContent(sanctuaryContent.GetComponent<KoiSanctuaryTabView>());
            BuildDragonLeagueContent(leagueContent.GetComponent<DragonLeagueTabView>());

            // Re-parent OpenChest back onto HomeScreen (always inactive until opened)
            if (existingOpenChest != null)
            {
                existingOpenChest.SetParent(homeRt, false);
                existingOpenChest.gameObject.SetActive(false);
            }

            // Build 5-Tab Bottom Bar (renders above all 5 tab views)
            var tabBar = BuildFiveTabBar(homeRt, shopContent.gameObject, mapContent.gameObject,
                lobbyContent.gameObject, sanctuaryContent.gameObject, leagueContent.gameObject);

            // Set default visible tab in editor so Home lobby shows cleanly
            shopContent.gameObject.SetActive(false);
            mapContent.gameObject.SetActive(false);
            lobbyContent.gameObject.SetActive(true);
            sanctuaryContent.gameObject.SetActive(false);
            leagueContent.gameObject.SetActive(false);

            var so = new SerializedObject(home);
            SetProp(so, "playButton", playBtn);
            SetProp(so, "levelLabel", null);
            var nodesProp = so.FindProperty("nodeTexts");
            if (nodesProp != null) nodesProp.arraySize = 0;

            SetProp(so, "luckySpinButton", spinBtn);
            SetProp(so, "dailyTaskButton", dailyBtn);
            SetProp(so, "noAdsButton", noAdsBtn);
            SetProp(so, "settingsButton", settingsBtn);
            SetProp(so, "fishCollectionButton", null);
            var autoTheme = so.FindProperty("autoCreateThemeToggle");
            if (autoTheme != null) autoTheme.boolValue = false;
            SetProp(so, "dailyTaskBadge", dailyBadge);
            SetProp(so, "spinBadge", spinBadge);
            SetProp(so, "fishCollectionBadge", null);

            SetProp(so, "playerAvatarButton", avatarBtn);
            SetProp(so, "playerAvatarImage", avatarImg);
            SetProp(so, "playerAvatarFrameImage", avatarBtn != null ? avatarBtn.transform.Find("FrameOverlay")?.GetComponent<Image>() : null);
            SetObjectArray(so, "avatarSprites", _avatars);
            SetObjectArray(so, "avatarFrameSprites", _avatarFrames);
            SetProp(so, "playerLevelText", playerLvTxt);
            SetProp(so, "gemsPlusButton", gemsPlusBtn);
            SetProp(so, "heartsText", heartsTxt);
            SetProp(so, "heartsTimerText", heartsTimerTxt);
            SetProp(so, "heartsPlusButton", heartsPlusBtn);
            SetProp(so, "winStreakFill", streakFill);
            SetProp(so, "winStreakText", streakTxt);
            SetProp(so, "winStreakChestButton", streakChestBtn);
            SetProp(so, "starterPackButton", starterBtn);
            SetProp(so, "dragonPassButton", passBtn);
            SetProp(so, "streakBadgeButton", streakBadgeBtn);
            SetProp(so, "streakBadgeLabel", streakBadgeLbl);
            SetProp(so, "levelDifficultyPillBg", diffPillBg);
            SetProp(so, "levelDifficultyPillText", diffPillTxt);
            SetProp(so, "pillNormalSprite", Spr("Common/v4_pill_blue.png"));
            SetProp(so, "pillHardSprite", Spr("Common/v4_pill_red.png"));
            SetProp(so, "pillSuperHardSprite", Spr("Common/v4_diff_tag_superhard.png"));
            SetProp(so, "mapTabView", mapContent.GetComponent<MapTabView>());
            SetProp(so, "koiSanctuaryTabView", sanctuaryContent.GetComponent<KoiSanctuaryTabView>());
            SetProp(so, "dragonLeagueTabView", leagueContent.GetComponent<DragonLeagueTabView>());

            SetProp(so, "tabBar", tabBar);
            SetProp(so, "shopContent", shopContent.gameObject);
            SetProp(so, "homeContent", lobbyContent.gameObject);
            SetProp(so, "zenPondContainer", existingZenPond);
            SetObjectArray(so, "zenSwimmerSlots", existingSwimmers);
            if (preservedPetals != null) SetProp(so, "ambientPetalFx", preservedPetals);
            so.ApplyModifiedPropertiesWithoutUndo();

            CarpFlowV4LocalizationSync.EnsureFtueLockOverlaysInHome(home);
            Get<HomeSafeAreaLayout>(home.gameObject);
            EditorUtility.SetDirty(home);
        }

        private static RectTransform CreateTabContentRoot(RectTransform parent, string name, bool leaveBottomDockGap)
        {
            var rt = Child(parent, name);
            Stretch(rt, 0f, leaveBottomDockGap ? 184f : 0f, 0f, 0f);
            return rt;
        }

        private static RectTransform CreateTabContentRoot<T>(RectTransform parent, string name, bool leaveBottomDockGap) where T : Component
        {
            var rt = CreateTabContentRoot(parent, name, leaveBottomDockGap);
            Get<T>(rt.gameObject);
            return rt;
        }

        private static void BuildLobbyContent(
            HomeScreen home,
            RectTransform lobby,
            RectTransform zenPond,
            FishVisualUI[] swimmers,
            out Button playBtn,
            out Button avatarBtn,
            out Image avatarImg,
            out TMP_Text playerLvTxt,
            out Button gemsPlusBtn,
            out TMP_Text heartsTxt,
            out TMP_Text heartsTimerTxt,
            out Button heartsPlusBtn,
            out Button settingsBtn,
            out SlicedFilledImage streakFill,
            out TMP_Text streakTxt,
            out Button streakChestBtn,
            out Button noAdsBtn,
            out Button dailyBtn,
            out GameObject dailyBadge,
            out Button spinBtn,
            out GameObject spinBadge,
            out Button starterBtn,
            out Button passBtn,
            out Button streakBadgeBtn,
            out TMP_Text streakBadgeLbl,
            out Image diffPillBg,
            out TMP_Text diffPillTxt)
        {
            var bg = Stretch(Child(lobby, "Bg"));
            var bgImg = Img(bg, "Backdrops/v4_bg_home.png", Color.white, false, false);
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/CarpFlow/Shaders/WaterRippleMat.mat");
            if (waterMat != null) bgImg.material = waterMat;

            // Re-parent live zen swimmers over pond center
            if (zenPond != null)
            {
                zenPond.SetParent(lobby, false);
                zenPond.anchorMin = new Vector2(0.14f, 0.24f);
                zenPond.anchorMax = new Vector2(0.86f, 0.78f);
                zenPond.offsetMin = Vector2.zero;
                zenPond.offsetMax = Vector2.zero;
                zenPond.localScale = Vector3.one;
                zenPond.gameObject.SetActive(true);
            }

            // Top header bar
            var topBar = PlaceTop(Child(lobby, "TopBar"), new Vector2(0f, -80f), new Vector2(812f, 128f));

            // Player avatar + Lv badge (top-left)
            var avRt = PlaceTopLeft(Child(topBar, "AvatarBtn"), new Vector2(94f, -90f), new Vector2(116f, 116f));
            StyleHomePlayerAvatar(avRt, out avatarImg, out playerLvTxt);
            avatarBtn = Get<Button>(avRt.gameObject);

            // Gems pill (with CurrencyView + green +)
            var gemPill = CreateGemCurrencyPill(topBar, "GemPill", new Vector2(-128f, 6f), new Vector2(246f, 76f), out gemsPlusBtn);

            // Hearts pill
            var heartPill = Place(Child(topBar, "HeartPill"), new Vector2(126f, 6f), new Vector2(218f, 76f));
            Img(heartPill, "Common/v4_navy_pill.png", Color.white, false, false);
            Img(Place(Child(heartPill, "HeartIcon"), new Vector2(-72f, 0f), new Vector2(56f, 56f)), "Icons/v4_icon_heart.png", Color.white, false, true);
            heartsTxt = Text(heartPill, "Count", "5", 32f, new Vector2(-4f, 1f), new Vector2(96f, 52f), Color.white, TextAlignmentOptions.Center, true);
            heartsPlusBtn = Btn(heartPill, "PlusBtn", "Icons/v4_btn_plus_green.png", new Vector2(76f, 0f), new Vector2(52f, 52f));
            var htSub = PlaceBottom(Child(heartPill, "TimerSub"), new Vector2(0f, -20f), new Vector2(98f, 30f));
            Img(htSub, "Common/v4_navy_pill.png", Color.white, false, false);
            heartsTimerTxt = TextStretch(htSub, "Label", "FULL", 18f, CyanText, TextAlignmentOptions.Center, true);

            // Settings button
            settingsBtn = Btn(topBar, "SettingsBtn", "Icons/v4_btn_settings_square.png", new Vector2(342f, 4f), new Vector2(100f, 100f));

            // Win Streak bar below TopBar
            var streakRow = PlaceTop(Child(lobby, "WinStreakBar"), new Vector2(0f, -214f), new Vector2(580f, 110f));
            Text(streakRow, "Title", "WIN STREAK", 24f, new Vector2(-32f, 32f), new Vector2(360f, 36f), GoldText, TextAlignmentOptions.Center, true);
            var stTrack = Place(Child(streakRow, "Track"), new Vector2(-36f, -6f), new Vector2(448f, 52f));
            Img(stTrack, "Common/v4_progress_track.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.85f;
            var stFillRt = Stretch(Child(stTrack, "Fill"), 8f, 8f, 8f, 8f);
            streakFill = Get<SlicedFilledImage>(stFillRt.gameObject);
            streakFill.sprite = Spr("Common/v4_progress_fill_green.png");
            streakFill.pixelsPerUnitMultiplier = 1.85f;
            streakFill.fillDirection = SlicedFilledImage.FillDirection.Right;
            streakFill.fillAmount = 0.8f;
            streakTxt = TextStretch(stTrack, "Label", "4 / 5", 26f, Color.white, TextAlignmentOptions.Center, true);
            streakChestBtn = Btn(streakRow, "ChestBtn", "Icons/v4_chest_gold.png", new Vector2(236f, -4f), new Vector2(110f, 114f));
            streakChestBtn.GetComponent<Image>().preserveAspect = true;

            // Left Event Badges (No Ads, Daily, Spin)
            var leftCol = PlaceLeft(Child(lobby, "LeftSideBadges"), new Vector2(102f, 80f), new Vector2(150f, 540f));
            var lVlg = Get<VerticalLayoutGroup>(leftCol.gameObject);
            lVlg.spacing = 30f;
            lVlg.childAlignment = TextAnchor.MiddleCenter;
            lVlg.childControlWidth = lVlg.childControlHeight = false;
            lVlg.childForceExpandWidth = lVlg.childForceExpandHeight = false;

            noAdsBtn = BuildSideBadge(leftCol, "NoAdsBtn", "Icons/v4_icon_noads.png", "No Ads", out var noAdsBadge, out _);
            noAdsBadge.SetActive(false);
            dailyBtn = BuildSideBadge(leftCol, "DailyBtn", "Icons/v4_badge_daily.png", "Daily", out dailyBadge, out _);
            spinBtn = BuildSideBadge(leftCol, "SpinBtn", "Icons/v4_icon_luckywheel.png", "Spin", out spinBadge, out _);

            // Right Event Badges (Starter, Pass, Streak)
            var rightCol = PlaceRight(Child(lobby, "RightSideBadges"), new Vector2(-102f, 80f), new Vector2(150f, 540f));
            var rVlg = Get<VerticalLayoutGroup>(rightCol.gameObject);
            rVlg.spacing = 30f;
            rVlg.childAlignment = TextAnchor.MiddleCenter;
            rVlg.childControlWidth = rVlg.childControlHeight = false;
            rVlg.childForceExpandWidth = rVlg.childForceExpandHeight = false;

            starterBtn = BuildSideBadge(rightCol, "StarterBtn", "Icons/v4_badge_starter.png", "Starter", out var starterBadge, out _);
            DestroyImmediateIfExists(starterBadge != null ? starterBadge.transform : null);
            var saleTag = Place(Child(starterBtn.transform, "SaleTag"), new Vector2(0f, 66f), new Vector2(124f, 36f));
            Img(saleTag, "Common/v4_pill_red.png", Color.white, false, false);
            TextStretch(saleTag, "Label", "-75% OFF", 19f, Color.white, TextAlignmentOptions.Center, true);
            passBtn = BuildSideBadge(rightCol, "PassBtn", "Icons/v4_icon_pass.png", "Pass", out var passBadge, out _);
            passBadge.SetActive(false);
            streakBadgeBtn = BuildSideBadge(rightCol, "StreakBtn", "Icons/v4_icon_flame.png", "Streak 0", out var streakBadgeAlert, out streakBadgeLbl);
            streakBadgeAlert.SetActive(false);

            // Bottom Play CTA & Level Pill
            var pillRt = PlaceBottom(Child(lobby, "LevelDifficultyPill"), new Vector2(0f, 444f), new Vector2(300f, 56f));
            diffPillBg = Img(pillRt, "Common/v4_pill_blue.png", Color.white, false, false);
            diffPillTxt = TextStretch(pillRt, "Label", "Lv.1 - NORMAL", 26f, Color.white, TextAlignmentOptions.Center, true);

            playBtn = Btn(lobby, "PlayButton", "Buttons/v4_btn_gold.png", new Vector2(0f, 326f), new Vector2(430f, 152f), "PLAY", 62f);
            PlaceBottom(playBtn.transform as RectTransform, new Vector2(0f, 326f), new Vector2(430f, 152f));
        }

        private static Button BuildSideBadge(Transform parent, string name, string iconPath, string labelText, out GameObject alertObj, out TMP_Text label)
        {
            var rt = Place(Child(parent, name), Vector2.zero, new Vector2(144f, 150f));
            var orb = Place(Child(rt, "Orb"), new Vector2(0f, 8f), new Vector2(134f, 134f));
            var orbImg = Img(orb, "Icons/v4_side_badge_orb.png", Color.white, true, true);
            var btn = Get<Button>(rt.gameObject);
            btn.targetGraphic = orbImg;
            Get<UIButtonFx>(rt.gameObject);

            var iconRt = Place(Child(orb, "Icon"), new Vector2(0f, 2f), new Vector2(88f, 88f));
            Img(iconRt, iconPath, Color.white, false, true);

            var pillRt = PlaceBottom(Child(rt, "LabelPill"), new Vector2(0f, 18f), new Vector2(134f, 44f));
            Img(pillRt, "Icons/v4_side_badge_pill.png", Color.white, false, false);
            label = TextStretch(pillRt, "Label", labelText, 22f, Color.white, TextAlignmentOptions.Center, true);

            var alertRt = PlaceTopRight(Child(orb, "Badge"), new Vector2(-10f, -10f), new Vector2(44f, 44f));
            Img(alertRt, "Icons/v4_alert_badge_red.png", Color.white, false, true);
            Get<RedDot>(alertRt.gameObject);
            alertObj = alertRt.gameObject;
            return btn;
        }

        private static CurrencyView CreateGemCurrencyPill(Transform parent, string name, Vector2 pos, Vector2 size, out Button plusBtn)
        {
            var pill = Place(Child(parent, name), pos, size);
            Img(pill, "Common/v4_navy_pill.png", Color.white, false, false);
            var iconRt = PlaceLeft(Child(pill, "Icon"), new Vector2(36f, 0f), new Vector2(56f, 56f));
            Img(iconRt, "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var amtTxt = Text(pill, "Amount", "12450", 30f, new Vector2(-2f, 1f), new Vector2(128f, 48f), Color.white, TextAlignmentOptions.Center, true);
            plusBtn = Btn(pill, "PlusBtn", "Icons/v4_btn_plus_green.png", new Vector2(size.x * 0.5f - 28f, 0f), new Vector2(52f, 52f));
            var cv = Get<CurrencyView>(pill.gameObject);
            Wire(cv, ("label", amtTxt), ("icon", iconRt));
            return cv;
        }

        // ─────────────────────────── Tab 1: Dragon Market (Shop) ───────────────────────────

        private static void BuildShopContent(ShopView shop)
        {
            var root = shop.transform as RectTransform;
            ClearChildren(root);

            var bg = Stretch(Child(root, "Bg"));
            var bgImg = Img(bg, "Backdrops/v4_bg_shop_grad.png", Color.white, true, false);
            bgImg.type = Image.Type.Simple;

            // Top header bar (Figma: DRAGON MARKET left in gold + 12,450 pill right)
            var header = PlaceTop(Child(root, "HeaderBar"), new Vector2(0f, -79f), new Vector2(856f, 84f));
            TextLeft(header, "Title", "DRAGON MARKET", 44f, new Vector2(215f, 0f), new Vector2(368f, 70f), new Color32(255, 225, 77, 255), true);
            CreateGemCurrencyPill(header, "Currency", new Vector2(262f, 0f), new Vector2(288f, 80f), out _);
            var curAmt = header.Find("Currency/Amount")?.GetComponent<TMP_Text>();
            if (curAmt != null) curAmt.text = "12,450";

            // ScrollRect body filling cleanly between header and bottom TabBar
            var scrollRt = Stretch(Child(root, "Scroll"), 0f, 184f, 0f, 128f);
            var sr = Get<ScrollRect>(scrollRt.gameObject);
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;

            var viewport = Stretch(Child(scrollRt, "Viewport"));
            Get<RectMask2D>(viewport.gameObject);
            sr.viewport = viewport;

            var content = PlaceTop(Child(viewport, "Content"), Vector2.zero, new Vector2(856f, 1520f));
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, 1520f);
            sr.content = content;

            var vlg = Get<VerticalLayoutGroup>(content.gameObject);
            vlg.padding = new RectOffset(31, 31, 4, 16);
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = Get<ContentSizeFitter>(content.gameObject);
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 1. Chests (GOLD header, Bronze Chest Watch Ad + Silver Chest 130 Gems)
            var chestHdr = LayoutSectionHeader(content, "ChestHeader", "CHESTS");
            StyleText(chestHdr, 33f, new Color32(255, 225, 77, 255), true, TextAlignmentOptions.Left);
            var chestRow = LayoutRow(content, "ChestRow", 292f, 24f);

            var bronzeCard = CardFlex(chestRow, "BronzeChestCard", "Shop/v4_shop_bronze_card.png");
            var bronzeCardImg = bronzeCard.GetComponent<Image>();
            bronzeCardImg.raycastTarget = true;
            var bronzeCardBtn = Get<Button>(bronzeCard.gameObject);
            bronzeCardBtn.targetGraphic = bronzeCardImg;
            Get<UIButtonFx>(bronzeCard.gameObject);
            Img(Place(Child(bronzeCard, "Glow"), new Vector2(0f, 68f), new Vector2(152f, 96f)), "Shop/v4_shop_bronze_glow.png", Color.white, false, false);
            Img(Place(Child(bronzeCard, "Icon"), new Vector2(0f, 76f), new Vector2(134f, 120f)), "Shop/v4_shop_bronze_chest_art.png", Color.white, false, true);
            var bronzeBadge = PlaceTopRight(Child(bronzeCard, "Badge"), new Vector2(-62f, -32f), new Vector2(96f, 38f));
            Img(bronzeBadge, "Shop/v4_shop_badge_bronze.png", Color.white, false, false);
            var bronzeAdCntTxt = TextStretch(bronzeBadge, "Label", "2/2", 22f, new Color32(255, 225, 77, 255), TextAlignmentOptions.Center, false);
            Text(bronzeCard, "Title", "BRONZE CHEST", 28f, new Vector2(0f, -2f), new Vector2(340f, 40f), new Color32(255, 232, 189, 255), TextAlignmentOptions.Center, true);
            var bronzeSubTxt = Text(bronzeCard, "Sub", "Free 2 per day", 22f, new Vector2(0f, -34f), new Vector2(340f, 32f), new Color32(255, 215, 168, 255), TextAlignmentOptions.Center, false);
            var bronzeBtn = Btn(bronzeCard, "BuyBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -92f), new Vector2(264f, 82f));
            Img(Place(Child(bronzeBtn.transform, "AdIcon"), new Vector2(-84f, 6f), new Vector2(40f, 40f)), "Icons/v4_icon_advideo.png", Color.white, false, true);
            Text(bronzeBtn.transform, "Label", "WATCH AD", 26f, new Vector2(24f, 6f), new Vector2(168f, 54f), Color.white, TextAlignmentOptions.Center, true);

            var silverCard = CardFlex(chestRow, "SilverChestCard", "Shop/v4_shop_silver_card.png");
            var silverCardImg = silverCard.GetComponent<Image>();
            silverCardImg.raycastTarget = true;
            var silverCardBtn = Get<Button>(silverCard.gameObject);
            silverCardBtn.targetGraphic = silverCardImg;
            Get<UIButtonFx>(silverCard.gameObject);
            Img(Place(Child(silverCard, "Glow"), new Vector2(0f, 68f), new Vector2(152f, 96f)), "Shop/v4_shop_silver_glow.png", Color.white, false, false);
            Img(Place(Child(silverCard, "Icon"), new Vector2(0f, 76f), new Vector2(134f, 124f)), "Shop/v4_shop_silver_chest_art.png", Color.white, false, true);
            var silverBadge = PlaceTopRight(Child(silverCard, "Badge"), new Vector2(-64f, -32f), new Vector2(100f, 38f));
            Img(silverBadge, "Shop/v4_shop_badge_silver.png", Color.white, false, false);
            TextStretch(silverBadge, "Label", "RARE", 21f, new Color32(184, 236, 255, 255), TextAlignmentOptions.Center, false);
            Text(silverCard, "Title", "SILVER CHEST", 28f, new Vector2(0f, -2f), new Vector2(340f, 40f), new Color32(240, 247, 255, 255), TextAlignmentOptions.Center, true);
            Text(silverCard, "Sub", "Gems & Boosters", 22f, new Vector2(0f, -34f), new Vector2(340f, 32f), new Color32(191, 226, 255, 255), TextAlignmentOptions.Center, false);
            var silverBtn = Btn(silverCard, "BuyBtn", "Buttons/v4_btn_gold.png", new Vector2(0f, -92f), new Vector2(264f, 82f), "130 Gems", 28f);
            var silverCostTxt = silverBtn.transform.Find("Label").GetComponent<TMP_Text>();

            // 2. Specials (SKY BLUE header, Remove Ads + Daily Free Gift row)
            var specHdr = LayoutSectionHeader(content, "SpecialsHeader", "SPECIALS");
            StyleText(specHdr, 33f, new Color32(154, 216, 255, 255), true, TextAlignmentOptions.Left);
            var twoRow = LayoutRow(content, "SpecialRow", 240f, 24f);
            var noAdsCard = CardFlex(twoRow, "RemoveAdsCard", "Shop/v4_shop_blue_card.png");
            Img(PlaceTop(Child(noAdsCard, "Icon"), new Vector2(0f, -54f), new Vector2(92f, 92f)), "Icons/v4_icon_noads.png", Color.white, false, true);
            Text(noAdsCard, "Title", "Remove Ads", 28f, new Vector2(0f, -4f), new Vector2(340f, 38f), Color.white, TextAlignmentOptions.Center, false);
            var noAdsBtn = Btn(noAdsCard, "BuyBtn", "Buttons/v4_btn_blue.png", new Vector2(0f, -70f), new Vector2(194f, 80f), "$2.99", 29f);
            var noAdsPriceTxt = noAdsBtn.transform.Find("Label").GetComponent<TMP_Text>();

            var giftCard = CardFlex(twoRow, "DailyGiftCard", "Shop/v4_shop_gold_card.png");
            var giftIcon = Img(PlaceTop(Child(giftCard, "Icon"), new Vector2(0f, -54f), new Vector2(88f, 98f)), "Shop/v4_shop_free_gift.png", Color.white, false, true);
            Text(giftCard, "Title", "Daily Free Gift", 28f, new Vector2(0f, -4f), new Vector2(340f, 38f), Color.white, TextAlignmentOptions.Center, true);
            var giftBtn = Btn(giftCard, "ClaimBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -70f), new Vector2(194f, 80f), "CLAIM", 29f);
            var giftStatusTxt = giftBtn.transform.Find("Label").GetComponent<TMP_Text>();

            // 3. Gem Treasures (GOLD header, card 0 blue border, cards 1 & 2 gold border + red tags, WHITE amounts)
            var gemHdr = LayoutSectionHeader(content, "GemHeader", "GEM TREASURES");
            StyleText(gemHdr, 33f, new Color32(255, 225, 77, 255), true, TextAlignmentOptions.Left);
            var gemRow = LayoutRow(content, "GemRow", 342f, 22f);
            var gemBtns = new Object[3];
            var gemAmts = new Object[3];
            var gemPrices = new Object[3];
            string[] gemArt = { "Shop/v4_shop_gems_sm.png", "Shop/v4_shop_gems_md.png", "Shop/v4_shop_gems_lg.png" };
            string[] gemDefAmt = { "180 Gems", "1,000 Gems", "3,400 Gems" };
            string[] gemDefPrice = { "$0.99", "$4.99", "$14.99" };
            string[] gemTag = { null, "POPULAR", "BEST VALUE" };

            for (int i = 0; i < 3; i++)
            {
                string cardSpr = i == 0 ? "Shop/v4_shop_gem_card_blue.png" : "Shop/v4_shop_gem_card_gold.png";
                var card = CardFlex(gemRow, $"GemPack_{i}", cardSpr);
                if (gemTag[i] != null)
                {
                    var tag = PlaceTop(Child(card, "Tag"), new Vector2(0f, -12f), new Vector2(192f, 38f));
                    Img(tag, "Shop/v4_shop_tag_red.png", Color.white, false, false);
                    TextStretch(tag, "Label", gemTag[i], 19.5f, Color.white, TextAlignmentOptions.Center, false);
                }
                Img(Place(Child(card, "Icon"), new Vector2(0f, 48f), new Vector2(144f, 144f)), gemArt[i], Color.white, false, true);
                gemAmts[i] = Text(card, "Amount", gemDefAmt[i], 26f, new Vector2(0f, -44f), new Vector2(232f, 40f), Color.white, TextAlignmentOptions.Center, false);
                var gBtn = Btn(card, "BuyBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -112f), new Vector2(194f, 80f), gemDefPrice[i], 29f);
                gemBtns[i] = gBtn;
                gemPrices[i] = gBtn.transform.Find("Label").GetComponent<TMP_Text>();
            }

            // 4. Boosters (CYAN header, teal-cyan cards, white titles, gold "XXX Gems" buttons)
            var bstHdr = LayoutSectionHeader(content, "BoosterHeader", "BOOSTERS");
            StyleText(bstHdr, 33f, new Color32(89, 202, 255, 255), true, TextAlignmentOptions.Left);
            var boostRow = LayoutRow(content, "BoosterRow", 332f, 22f);
            string[] boostArt = { "Boosters/v4_booster_art_ascend.png", "Boosters/v4_booster_art_rainbow.png", "Boosters/v4_booster_art_shuffle.png" };
            string[] boostNames = { "Ascend ×3", "Rainbow ×3", "Shuffle ×3" };
            string[] boostCosts = { "200 Gems", "250 Gems", "290 Gems" };
            var boostBtns = new Button[3];
            var boostCostTxts = new TMP_Text[3];

            for (int i = 0; i < 3; i++)
            {
                var card = CardFlex(boostRow, $"Booster_{i}", "Shop/v4_shop_booster_card.png");
                Img(Place(Child(card, "Icon"), new Vector2(0f, 64f), new Vector2(138f, 138f)), boostArt[i], Color.white, false, true);
                Text(card, "Title", boostNames[i], 26f, new Vector2(0f, -26f), new Vector2(232f, 40f), Color.white, TextAlignmentOptions.Center, false);

                var bBtn = Btn(card, "BuyBtn", "Buttons/v4_btn_gold.png", new Vector2(0f, -102f), new Vector2(194f, 80f), boostCosts[i], 26f);
                boostCostTxts[i] = bBtn.transform.Find("Label").GetComponent<TMP_Text>();
                boostBtns[i] = bBtn;
            }

            Wire(shop,
                ("dailyGiftButton", giftBtn),
                ("dailyGiftStatus", giftStatusTxt),
                ("dailyGiftIcon", giftIcon),
                ("dailyGiftClosedSprite", Spr("Shop/v4_shop_free_gift.png")),
                ("dailyGiftOpenSprite", Spr("Shop/v4_shop_free_gift_open.png")),
                ("buyStormButton", boostBtns[0]),
                ("buyRainbowButton", boostBtns[1]),
                ("buyVortexButton", boostBtns[2]),
                ("stormCostText", boostCostTxts[0]),
                ("rainbowCostText", boostCostTxts[1]),
                ("vortexCostText", boostCostTxts[2]),
                ("stormCountText", null),
                ("rainbowCountText", null),
                ("vortexCountText", null),
                ("bronzeChestButton", bronzeBtn),
                ("bronzeChestAdCount", bronzeAdCntTxt),
                ("bronzeChestSubtitleText", bronzeSubTxt),
                ("bronzeChestCard", bronzeCardBtn),
                ("silverChestButton", silverBtn),
                ("silverChestCost", silverCostTxt),
                ("silverChestCard", silverCardBtn),
                ("removeAdsButton", noAdsBtn),
                ("removeAdsPriceText", noAdsPriceTxt),
                ("starterPackButton", null),
                ("starterPackPriceText", null));
            var sso = new SerializedObject(shop);
            var fmtProp = sso.FindProperty("formatV4ShopLabels");
            if (fmtProp != null) fmtProp.boolValue = true;
            sso.ApplyModifiedPropertiesWithoutUndo();
            WireArray(shop, "gemPackButtons", gemBtns);
            WireArray(shop, "gemPackAmounts", gemAmts);
            WireArray(shop, "gemPackPrices", gemPrices);
        }

        private static RectTransform LayoutCard(RectTransform parent, string name, string sprite, float height)
        {
            var rt = Child(parent, name);
            rt.sizeDelta = new Vector2(0f, height);
            var le = Get<LayoutElement>(rt.gameObject);
            le.preferredHeight = height;
            le.minHeight = height;
            Img(rt, sprite, Color.white, false, false);
            return rt;
        }

        private static RectTransform LayoutRow(RectTransform parent, string name, float height, float spacing)
        {
            var rt = Child(parent, name);
            rt.sizeDelta = new Vector2(0f, height);
            var le = Get<LayoutElement>(rt.gameObject);
            le.preferredHeight = height;
            le.minHeight = height;
            var hlg = Get<HorizontalLayoutGroup>(rt.gameObject);
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return rt;
        }

        private static RectTransform CardFlex(RectTransform parent, string name, string sprite)
        {
            var rt = Child(parent, name);
            var le = Get<LayoutElement>(rt.gameObject);
            le.flexibleWidth = 1f;
            Img(rt, sprite, Color.white, false, false);
            return rt;
        }

        private static TextMeshProUGUI LayoutSectionHeader(RectTransform parent, string name, string title)
        {
            var rt = Child(parent, name);
            rt.sizeDelta = new Vector2(0f, 44f);
            var le = Get<LayoutElement>(rt.gameObject);
            le.preferredHeight = 44f;
            return TextStretch(rt, "Label", title, 28f, CyanText, TextAlignmentOptions.Left, true);
        }

        // ─────────────────────────── Tab 2: Map Progression ───────────────────────────

        private static readonly Vector2[] MapRiverNodeAnchors =
        {
            new Vector2(0.464f, 0.312f), // Node_0: foreground wide merge bowl
            new Vector2(0.614f, 0.398f), // Node_1: lower-right bend
            new Vector2(0.402f, 0.492f), // Node_2: middle-left bend
            new Vector2(0.518f, 0.564f), // Node_3: upper-right bend
            new Vector2(0.500f, 0.635f), // Node_4: farthest river mouth below Dragon Gate
        };

        private static void BuildMapContent(MapTabView map, HomeScreen home)
        {
            var root = map.transform as RectTransform;
            ClearChildren(root);

            var bgRt = Stretch(Child(root, "Bg"));
            var bgImg = Img(bgRt, "Backdrops/v4_bg_map.png", Color.white, false, false);

            var twilightTint = Stretch(Child(root, "ChallengeTwilightTint"));
            var tintImg = Img(twilightTint, "Backdrops/v4_map_challenge_tint.png", Color.white, false, false);
            tintImg.type = Image.Type.Simple;
            twilightTint.gameObject.SetActive(false);

            var topScrim = Anchor(Child(root, "TopScrim"), 0f, 1f, 0.5f, 1f, Vector2.zero, new Vector2(0f, 264f));
            topScrim.anchorMax = new Vector2(1f, 1f);
            Img(topScrim, "Common/v4_map_scrim_top.png", Color.white, false, false).type = Image.Type.Simple;

            var botScrim = Anchor(Child(root, "BottomScrim"), 0f, 0f, 0.5f, 0f, Vector2.zero, new Vector2(0f, 514f));
            botScrim.anchorMax = new Vector2(1f, 0f);
            Img(botScrim, "Common/v4_map_scrim_bottom.png", Color.white, false, false).type = Image.Type.Simple;

            // Top bar: Chapter header + Weekly Challenge Season banner + gem counter (Figma 812:2593 / 1076:4609)
            var chapBanner = PlaceTopLeft(Child(root, "ChapterBanner"), new Vector2(272f, -84f), new Vector2(483f, 97f));
            var chapBannerBg = Img(chapBanner, "Common/v4_map_chapter_banner.png", Color.white, true, false);
            var chapBannerBtn = Get<Button>(chapBanner.gameObject);
            chapBannerBtn.targetGraphic = chapBannerBg;
            Get<UIButtonFx>(chapBanner.gameObject);
            var chapNumTxt = Text(chapBanner, "ChapterNum", "CHAPTER 1", 22f, new Vector2(-14f, 21f), new Vector2(360f, 30f), new Color32(255, 228, 107, 255), TextAlignmentOptions.Center, true);
            var chapTitleTxt = Text(chapBanner, "ChapterTitle", "Jade Waterfall", 31f, new Vector2(-14f, -11f), new Vector2(360f, 40f), Color.white, TextAlignmentOptions.Center, true);
            var chapChevronRt = PlaceRight(Child(chapBanner, "RoadmapDropdownChevron"), new Vector2(-42f, 0f), new Vector2(44f, 44f));
            Img(chapChevronRt, "Meta/v4_meta_roadmap_chevron_badge.png", Color.white, false, true).type = Image.Type.Simple;

            var seasonBanner = PlaceTopLeft(Child(root, "ChallengeSeasonBanner"), new Vector2(272f, -84f), new Vector2(492f, 97f));
            Img(seasonBanner, "Common/v4_map_challenge_banner.png", Color.white, false, false);
            Text(seasonBanner, "Header", "WEEKLY CHALLENGE", 21f, new Vector2(0f, 21f), new Vector2(440f, 30f), new Color32(255, 228, 107, 255), TextAlignmentOptions.Center, false);
            var seasonRow = Place(Child(seasonBanner, "SeasonRow"), new Vector2(0f, -14f), new Vector2(420f, 38f));
            var srHlg = Get<HorizontalLayoutGroup>(seasonRow.gameObject);
            srHlg.spacing = 10f;
            srHlg.childAlignment = TextAnchor.MiddleCenter;
            srHlg.childControlWidth = false;
            srHlg.childControlHeight = false;
            srHlg.childForceExpandWidth = false;
            srHlg.childForceExpandHeight = false;
            var liveDotRt = Child(seasonRow, "LiveDot");
            liveDotRt.sizeDelta = new Vector2(15f, 15f);
            Img(liveDotRt, "Common/v4_solid_white_circle.png", new Color32(52, 232, 138, 255), false, true).type = Image.Type.Simple;
            var seasonTxt = Text(seasonRow, "SeasonText", "Season 4  (3d 14h)", 27f, Vector2.zero, new Vector2(280f, 36f), Color.white, TextAlignmentOptions.Left, false);
            seasonTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var stCsf = Get<ContentSizeFitter>(seasonTxt.gameObject);
            stCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            seasonBanner.gameObject.SetActive(false);

            CreateGemCurrencyPill(root, "Currency", Vector2.zero, new Vector2(290f, 79f), out _);
            var currRt = root.Find("Currency") as RectTransform;
            PlaceTopRight(currRt, new Vector2(-171f, -84f), new Vector2(290f, 79f));

            // Map Mode Switcher (Adventure <-> Challenge BXH)
            var switcherRt = PlaceTop(Child(root, "MapModeSwitcher"), new Vector2(0f, -184f), new Vector2(536f, 70f));
            Img(switcherRt, "Common/v4_map_mode_track.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.4f;
            Sprite activeMapModeSpr = Spr("Sanctuary/v4_tab_active_orange.png");

            var advBtn = Btn(switcherRt, "AdventureTab", "Sanctuary/v4_tab_active_orange.png", Vector2.zero, Vector2.zero, "Adventure", 26f);
            PlaceLeft(advBtn.transform as RectTransform, new Vector2(136f, 0f), new Vector2(258f, 57f));
            var advBg = advBtn.GetComponent<Image>();
            advBg.color = Color.white;
            advBg.pixelsPerUnitMultiplier = 1.6f;
            var advLbl = advBtn.transform.Find("Label").GetComponent<TMP_Text>();
            StyleText(advLbl, 26f, Color.white, outline: false, TextAlignmentOptions.Center);

            var chalTabRt = PlaceRight(Child(switcherRt, "ChallengeTab"), new Vector2(-136f, 0f), new Vector2(258f, 57f));
            var chalBg = Img(chalTabRt, "Sanctuary/v4_tab_active_orange.png", new Color(1f, 1f, 1f, 0f), true, false);
            chalBg.pixelsPerUnitMultiplier = 1.6f;
            var chalBtn = Get<Button>(chalTabRt.gameObject);
            chalBtn.targetGraphic = chalBg;
            Get<UIButtonFx>(chalTabRt.gameObject);

            var chalRow = Stretch(Child(chalTabRt, "ContentRow"), 8f, 0f, 8f, 0f);
            var chalHlg = Get<HorizontalLayoutGroup>(chalRow.gameObject);
            chalHlg.spacing = 10f;
            chalHlg.childAlignment = TextAnchor.MiddleCenter;
            chalHlg.childControlWidth = false;
            chalHlg.childControlHeight = false;
            chalHlg.childForceExpandWidth = false;
            chalHlg.childForceExpandHeight = false;
            var chalTrophyRt = Child(chalRow, "TrophyIcon");
            chalTrophyRt.sizeDelta = new Vector2(31f, 31f);
            var chalTrophyImg = Img(chalTrophyRt, "Icons/v4_icon_trophy_gold_flat.png", Color.white, false, true);
            chalTrophyImg.type = Image.Type.Simple;
            var chalLbl = Text(chalRow, "Label", "Challenge", 26f, Vector2.zero, new Vector2(138f, 44f), new Color32(255, 228, 158, 255), TextAlignmentOptions.Left, false);
            chalLbl.textWrappingMode = TextWrappingModes.NoWrap;
            var clCsf = Get<ContentSizeFitter>(chalLbl.gameObject);
            clCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var bxhTagRt = PlaceTopRight(Child(chalTabRt, "BxhTag"), new Vector2(-20f, 5f), new Vector2(62f, 29f));
            Img(bxhTagRt, "Common/v4_map_bxh_tag.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.4f;
            TextStretch(bxhTagRt, "Label", "BXH", 16.5f, Color.white, TextAlignmentOptions.Center, false);

            // 5 Winding Level Nodes (bottom -> top normalized onto v4_bg_map.png river bends)
            Sprite doneSpr = Spr("Common/v4_map_node_done.png");
            Sprite curNormalSpr = Spr("Common/v4_map_node_current_normal.png");
            Sprite curHardSpr = Spr("Common/v4_map_node_current_hard.png");
            Sprite curSuperHardSpr = Spr("Common/v4_map_node_current.png");
            Sprite upNormalSpr = Spr("Common/v4_map_node_upcoming.png");
            Sprite upHardSpr = Spr("Common/v4_map_node_upcoming_hard.png");
            Sprite upSuperHardSpr = Spr("Common/v4_map_node_upcoming_superhard.png");
            Sprite hardTagSpr = Spr("Common/v4_diff_tag_hard.png");
            Sprite superHardTagSpr = Spr("Common/v4_diff_tag_superhard.png");
            Sprite starSpr = Spr("Icons/v4_star_gold.png");

            var nodeBtns = new Object[5];
            var nodeImgs = new Object[5];
            var nodeTxts = new Object[5];
            var nodeStars = new Object[5];

            for (int i = 0; i < 5; i++)
            {
                Vector2 a = MapRiverNodeAnchors[i];
                var nRt = Anchor(Child(root, $"Node_{i}"), a.x, a.y, 0.5f, 0.5f, Vector2.zero, new Vector2(162f, 162f));
                var spr = i < 2 ? doneSpr : (i == 2 ? curNormalSpr : upNormalSpr);
                var img = Get<Image>(nRt.gameObject);
                img.sprite = spr;
                img.preserveAspect = true;
                img.raycastTarget = true;
                var btn = Get<Button>(nRt.gameObject);
                btn.targetGraphic = img;
                Get<UIButtonFx>(nRt.gameObject);

                var numTxt = Text(nRt, "Number", (i + 1).ToString(), 46f, new Vector2(0f, i < 2 ? 14f : 2f), new Vector2(118f, 64f), Color.white, TextAlignmentOptions.Center, true);

                var sGroup = Place(Child(nRt, "Stars"), new Vector2(0f, -34f), new Vector2(108f, 36f));
                var hlg = Get<HorizontalLayoutGroup>(sGroup.gameObject);
                hlg.spacing = 0f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = hlg.childControlHeight = false;
                hlg.childForceExpandWidth = hlg.childForceExpandHeight = false;
                for (int s = 0; s < 3; s++)
                {
                    var st = Place(Child(sGroup, $"Star_{s}"), Vector2.zero, new Vector2(34f, 34f));
                    var sImg = Get<Image>(st.gameObject);
                    sImg.sprite = starSpr;
                    sImg.preserveAspect = true;
                    sImg.raycastTarget = false;
                }
                sGroup.gameObject.SetActive(i < 2);

                nodeBtns[i] = btn;
                nodeImgs[i] = img;
                nodeTxts[i] = numTxt;
                nodeStars[i] = sGroup.gameObject;
            }

            // Dynamic Difficulty tag beneath current node
            var diffAnchor = MapRiverNodeAnchors[2];
            var diffBadge = Anchor(Child(root, "DifficultyBadge"), diffAnchor.x, diffAnchor.y, 0.5f, 0.5f, new Vector2(0f, -72f), new Vector2(193f, 48f));
            var diffBadgeImg = Img(diffBadge, "Common/v4_diff_tag_hard.png", Color.white, false, false);
            var diffTxt = TextStretch(diffBadge, "Label", "Hard", 22f, Color.white, TextAlignmentOptions.Center, true);
            diffBadge.gameObject.SetActive(false);

            // Bottom chapter progress + Play dock
            var dock = PlaceBottom(Child(root, "BottomDock"), new Vector2(0f, 355f), new Vector2(777f, 270f));
            Img(dock, "Common/v4_navy_card.png", Color.white, false, false);

            var cTrack = Place(Child(dock, "ProgressTrack"), new Vector2(-48f, 76f), new Vector2(454f, 52f));
            Img(cTrack, "Common/v4_progress_track.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.85f;
            var cFillRt = Stretch(Child(cTrack, "Fill"), 7f, 7f, 7f, 7f);
            var cFill = Get<SlicedFilledImage>(cFillRt.gameObject);
            cFill.sprite = Spr("Common/v4_progress_fill_green.png");
            cFill.pixelsPerUnitMultiplier = 1.85f;
            cFill.fillDirection = SlicedFilledImage.FillDirection.Right;
            cFill.fillAmount = 0.8f;
            var cProgTxt = TextStretch(cTrack, "Label", "0 / 15", 26f, Color.white, TextAlignmentOptions.Center, true);

            var chestBtn = Btn(dock, "ChestBtn", "Icons/v4_chest_gold.png", new Vector2(232f, 78f), new Vector2(92f, 100f));
            chestBtn.GetComponent<Image>().preserveAspect = true;

            var playBtn = Btn(dock, "PlayBtn", "Buttons/v4_btn_gold.png", new Vector2(0f, -44f), new Vector2(400f, 132f), "PLAY", 50f);

            // Challenge Bottom Dock (hidden by default; shown in Challenge BXH mode)
            var chalDock = PlaceBottom(Child(root, "ChallengeBottomDock"), new Vector2(0f, 355f), new Vector2(777f, 283f));
            Img(chalDock, "Common/v4_map_challenge_dock.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.4f;

            var leagueChip = PlaceTopLeft(Child(chalDock, "MyLeagueMiniChip"), new Vector2(201f, -65f), new Vector2(360f, 79f));
            var leagueChipImg = Img(leagueChip, "Common/v4_map_league_chip.png", Color.white, true, false);
            leagueChipImg.pixelsPerUnitMultiplier = 1.4f;
            var leagueChipBtn = Get<Button>(leagueChip.gameObject);
            leagueChipBtn.targetGraphic = leagueChipImg;
            Get<UIButtonFx>(leagueChip.gameObject);

            Img(PlaceLeft(Child(leagueChip, "TrophyIcon"), new Vector2(40f, 0f), new Vector2(44f, 44f)),
                "Icons/v4_icon_trophy_gold_flat.png", Color.white, false, true).type = Image.Type.Simple;
            var tierRankTxt = TextTopLeft(leagueChip, "TierRankText", "Legend I - #5", 21f,
                new Vector2(190f, -24f), new Vector2(236f, 30f), new Color32(255, 228, 122, 255), false);
            Img(PlaceBottomLeft(Child(leagueChip, "ScoreStar"), new Vector2(82f, 24f), new Vector2(24f, 24f)),
                "Icons/v4_star_gold.png", Color.white, false, true).type = Image.Type.Simple;
            var myScoreTxt = TextBottomLeft(leagueChip, "ScoreText", "4,120", 25f,
                new Vector2(204f, 24f), new Vector2(204f, 34f), Color.white, false);
            Img(PlaceRight(Child(leagueChip, "Chevron"), new Vector2(-24f, 0f), new Vector2(14f, 22f)),
                "Icons/v4_icon_chevron_right.png", Color.white, false, true).type = Image.Type.Simple;

            var cpTrack = PlaceTopLeft(Child(chalDock, "ChallengeProgressTrack"), new Vector2(530f, -65f), new Vector2(255f, 48f));
            Img(cpTrack, "Common/v4_map_challenge_prog_track.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.4f;
            var cpFillRt = Stretch(Child(cpTrack, "Fill"), 5f, 5f, 5f, 5f);
            var cpFill = Get<SlicedFilledImage>(cpFillRt.gameObject);
            cpFill.sprite = Spr("Common/v4_progress_fill_green.png");
            cpFill.pixelsPerUnitMultiplier = 2.4f;
            cpFill.fillDirection = SlicedFilledImage.FillDirection.Right;
            cpFill.fillAmount = 0.4f;
            var cpTxt = TextStretch(cpTrack, "Label", "2 / 5", 24f, Color.white, TextAlignmentOptions.Center, true);

            var chalChestBtn = Btn(chalDock, "ChallengeRewardChest", "Icons/v4_chest_gold.png", Vector2.zero, new Vector2(79f, 88f));
            PlaceTopRight(chalChestBtn.transform as RectTransform, new Vector2(-62f, -65f), new Vector2(79f, 88f));
            chalChestBtn.GetComponent<Image>().preserveAspect = true;

            var playChalBtn = CreateChallengeGoldPillButton(chalDock, "PlayChallengeBtn",
                new Vector2(0f, 84f), new Vector2(356f, 118f), "PLAY", 38.5f, showArrowIcon: false);
            chalDock.gameObject.SetActive(false);

            var so = new SerializedObject(map);
            SetProp(so, "mapBgRect", bgRt);
            SetProp(so, "mapBgImage", bgImg);
            SetProp(so, "chapterBannerButton", chapBannerBtn);
            SetProp(so, "chapterNumberText", chapNumTxt);
            SetProp(so, "chapterTitleText", chapTitleTxt);
            SetProp(so, "chapterProgressFill", cFill);
            SetProp(so, "chapterProgressText", cProgTxt);
            SetProp(so, "chapterChestButton", chestBtn);
            SetObjectArray(so, "nodeButtons", nodeBtns);
            SetObjectArray(so, "nodeBgImages", nodeImgs);
            SetObjectArray(so, "nodeNumberTexts", nodeTxts);
            SetObjectArray(so, "nodeStarGroups", nodeStars);
            SetProp(so, "nodeDifficultyBadge", diffBadge);
            SetProp(so, "nodeDifficultyText", diffTxt);
            SetProp(so, "nodeDifficultyBadgeBg", diffBadgeImg);
            SetProp(so, "doneNodeSprite", doneSpr);
            SetProp(so, "currentNodeSprite", curSuperHardSpr);
            SetProp(so, "upcomingNodeSprite", upNormalSpr);
            SetProp(so, "currentNormalNodeSprite", curNormalSpr);
            SetProp(so, "currentHardNodeSprite", curHardSpr);
            SetProp(so, "currentSuperHardNodeSprite", curSuperHardSpr);
            SetProp(so, "upcomingHardNodeSprite", upHardSpr);
            SetProp(so, "upcomingSuperHardNodeSprite", upSuperHardSpr);
            SetProp(so, "hardDiffTagSprite", hardTagSpr);
            SetProp(so, "superHardDiffTagSprite", superHardTagSpr);
            SetProp(so, "starFilledSprite", starSpr);
            SetProp(so, "starEmptySprite", Spr("Icons/v4_star_empty.png"));
            SetProp(so, "playButton", playBtn);
            SetProp(so, "homeScreen", home);
            SetProp(so, "adventureTabBtn", advBtn);
            SetProp(so, "challengeTabBtn", chalBtn);
            SetProp(so, "adventureTabBg", advBg);
            SetProp(so, "challengeTabBg", chalBg);
            SetProp(so, "adventureTabLabel", advLbl);
            SetProp(so, "challengeTabLabel", chalLbl);
            SetProp(so, "activeModeTabSprite", activeMapModeSpr);
            SetProp(so, "chapterBannerRoot", chapBanner.gameObject);
            SetProp(so, "adventureBottomDockRoot", dock.gameObject);
            SetProp(so, "challengeTwilightTint", twilightTint.gameObject);
            SetProp(so, "challengeSeasonBannerRoot", seasonBanner.gameObject);
            SetProp(so, "challengeSeasonText", seasonTxt);
            SetProp(so, "challengeBottomDockRoot", chalDock.gameObject);
            SetProp(so, "myLeagueChipButton", leagueChipBtn);
            SetProp(so, "myLeagueTierRankText", tierRankTxt);
            SetProp(so, "myLeagueScoreText", myScoreTxt);
            SetProp(so, "challengeProgressFill", cpFill);
            SetProp(so, "challengeProgressText", cpTxt);
            SetProp(so, "challengeChestButton", chalChestBtn);
            SetProp(so, "playChallengeButton", playChalBtn);
            SetProp(so, "challengeDoneNodeSprite", Spr("Common/v4_map_challenge_node_done.png"));
            SetProp(so, "challengeCurrentNodeSprite", Spr("Common/v4_map_challenge_node_current.png"));
            SetProp(so, "challengeUpcomingNodeSprite", Spr("Common/v4_map_challenge_node_upcoming.png"));
            SetProp(so, "challengeBossNodeSprite", Spr("Common/v4_map_challenge_node_boss.png"));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ─────────────────────────── Tab 4: Koi Sanctuary (Collection) ───────────────────────────

        // ─────────────────────────── Tab 4: Koi Sanctuary (Collection) ───────────────────────────

        private static void BuildKoiSanctuaryContent(KoiSanctuaryTabView ks)
        {
            var root = ks.transform as RectTransform;
            ClearChildren(root);

            var bg = Stretch(Child(root, "Bg"));
            var bgImg = Img(bg, "Backdrops/v4_bg_sanctuary.png", Color.white, true, false);
            bgImg.type = Image.Type.Simple;

            // Header bar (KOI SANCTUARY white + mint 12/29 pill + gold 4,850 chip with green + button)
            var header = PlaceTop(Child(root, "HeaderBar"), new Vector2(0f, -64f), new Vector2(786f, 62f));
            TextLeft(header, "Title", "KOI SANCTUARY", 44f, new Vector2(180f, 0f), new Vector2(360f, 56f), Color.white, true);

            var cntPill = Place(Child(header, "UnlockedPill"), new Vector2(74f, 0f), new Vector2(146f, 57f));
            Img(cntPill, "Sanctuary/v4_sanctuary_counter_pill.png", Color.white, false, false);
            var unlockedTxt = TextStretch(cntPill, "Label", "12 / 29", 26f, new Color32(132, 255, 214, 255), TextAlignmentOptions.Center, false);

            var gemChip = PlaceRight(Child(header, "GemChip"), new Vector2(-116f, 0f), new Vector2(232f, 57f));
            Img(gemChip, "Sanctuary/v4_sanctuary_gem_chip.png", Color.white, false, false);
            var gemChipIcon = PlaceLeft(Child(gemChip, "Icon"), new Vector2(26f, 0f), new Vector2(34f, 38f));
            Img(gemChipIcon, "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var gemChipTxt = Text(gemChip, "Amount", "4,850", 26f, new Vector2(-4f, 0f), new Vector2(124f, 44f), new Color32(255, 224, 102, 255), TextAlignmentOptions.Center, false);
            var gemPlusRt = PlaceRight(Child(gemChip, "PlusBtn"), new Vector2(-26f, 0f), new Vector2(42f, 42f));
            var gemPlusImg = Img(gemPlusRt, "Icons/v4_btn_plus_green.png", Color.white, true, true);
            gemPlusImg.type = Image.Type.Simple;
            gemPlusImg.preserveAspect = true;
            gemPlusImg.raycastPadding = new Vector4(-8f, -8f, -8f, -8f);
            var gemPlusBtn = Get<Button>(gemPlusRt.gameObject);
            gemPlusBtn.targetGraphic = gemPlusImg;
            Get<UIButtonFx>(gemPlusRt.gameObject);
            Wire(Get<CurrencyView>(gemChip.gameObject), ("label", gemChipTxt), ("icon", gemChipIcon));

            // Category Switcher (centered dark track + orange-gold active pill)
            var switcher = PlaceTop(Child(root, "CategoryTabs"), new Vector2(0f, -149f), new Vector2(530f, 66f));
            Img(switcher, "Sanctuary/v4_sanctuary_tab_track.png", Color.white, false, false);
            var swHlg = Get<HorizontalLayoutGroup>(switcher.gameObject);
            swHlg.padding = new RectOffset(8, 8, 6, 6);
            swHlg.spacing = 8f;
            swHlg.childControlWidth = swHlg.childControlHeight = true;
            swHlg.childForceExpandWidth = swHlg.childForceExpandHeight = true;

            Sprite activeTabSpr = Spr("Sanctuary/v4_tab_active_orange.png");
            var sTabBtn = Btn(switcher, "SingleTabBtn", "Sanctuary/v4_tab_active_orange.png", Vector2.zero, Vector2.zero, "Single (7)", 25f);
            var sTabBg = sTabBtn.GetComponent<Image>();
            sTabBg.color = Color.white;
            sTabBg.pixelsPerUnitMultiplier = 1.6f;
            var sTabLbl = sTabBtn.transform.Find("Label").GetComponent<TMP_Text>();
            StyleText(sTabLbl, 25f, Color.white, outline: false, TextAlignmentOptions.Center);

            var bTabBtn = Btn(switcher, "BiColorTabBtn", "Sanctuary/v4_tab_active_orange.png", Vector2.zero, Vector2.zero, "Bi-Color (21)", 25f);
            var bTabBg = bTabBtn.GetComponent<Image>();
            bTabBg.color = new Color(1f, 1f, 1f, 0f);
            bTabBg.pixelsPerUnitMultiplier = 1.6f;
            var bTabLbl = bTabBtn.transform.Find("Label").GetComponent<TMP_Text>();
            StyleText(bTabLbl, 25f, new Color32(174, 215, 247, 255), outline: false, TextAlignmentOptions.Center);

            // Summoned Tray (7 slots)
            var tray = PlaceTop(Child(root, "SummonedTray"), new Vector2(0f, -285f), new Vector2(786f, 158f));
            Img(tray, "Sanctuary/v4_sanctuary_tray.png", Color.white, false, false);
            var sumCountTxt = TextTopLeft(tray, "SummonedCount", "SUMMONED (4/7)", 23f, new Vector2(200f, -26f), new Vector2(352f, 34f), new Color32(255, 227, 140, 255), false);

            var bonusPill = PlaceTopRight(Child(tray, "BonusPill"), new Vector2(-136f, -26f), new Vector2(224f, 38f));
            Img(bonusPill, "Sanctuary/v4_sanctuary_bonus_pill.png", Color.white, false, false);
            var totBonusTxt = TextStretch(bonusPill, "TotalBonus", "Total +30% Gems", 21.5f, new Color32(82, 255, 168, 255), TextAlignmentOptions.Center, false);

            var slotRow = PlaceBottom(Child(tray, "SlotRow"), new Vector2(0f, 60f), new Vector2(738f, 94f));
            var slotHlg = Get<HorizontalLayoutGroup>(slotRow.gameObject);
            slotHlg.spacing = 14f;
            slotHlg.childAlignment = TextAnchor.MiddleCenter;
            slotHlg.childControlWidth = slotHlg.childControlHeight = false;

            var sumBtns = new Object[7];
            var sumVis = new Object[7];
            var sumEmpty = new Object[7];
            var sumBgs = new Object[7];
            var sumAuras = new Object[7];
            var sumAuraGlows = new Object[7];
            var sumDots = new Object[7];
            Sprite slotFilledSpr = Spr("Sanctuary/v4_sanctuary_slot_filled.png");
            Sprite slotEmptySpr = Spr("Sanctuary/v4_sanctuary_slot_empty.png");

            for (int i = 0; i < 7; i++)
            {
                var sl = Place(Child(slotRow, $"Slot_{i}"), Vector2.zero, new Vector2(92f, 92f));
                var slImg = Img(sl, "Sanctuary/v4_sanctuary_slot_empty.png", Color.white, true, true);
                var slBtn = Get<Button>(sl.gameObject);
                slBtn.targetGraphic = slImg;
                Get<UIButtonFx>(sl.gameObject);

                var aura = Place(Child(sl, "BlessingAura"), Vector2.zero, new Vector2(82f, 82f));
                var auraGlow = Img(Stretch(Child(aura, "Glow")), "Sanctuary/v4_sanctuary_aura_glow.png", new Color(1f, 0.85f, 0.4f, 0.55f), false, true);
                Img(Stretch(Child(aura, "Ring")), "Sanctuary/v4_sanctuary_aura_ring.png", Color.white, false, true);
                aura.gameObject.SetActive(false);

                var emptyTxt = TextStretch(sl, "EmptyPlus", "+", 31f, new Color32(75, 127, 168, 255), TextAlignmentOptions.Center, false);
                var fRt = Place(Child(sl, "FishVisual"), Vector2.zero, new Vector2(76f, 76f));
                var fVis = CreateFishVisual(fRt, animated: false, rotationAngle: 72f);
                fRt.gameObject.SetActive(false);

                var rDot = PlaceTopRight(Child(sl, "RecallDot"), new Vector2(-10f, -10f), new Vector2(26f, 26f));
                var rDotImg = Img(rDot, "Sanctuary/v4_sanctuary_recall_dot.png", Color.white, true, true);
                rDotImg.raycastPadding = new Vector4(-10f, -10f, -10f, -10f);
                var rDotBtn = Get<Button>(rDot.gameObject);
                rDotBtn.targetGraphic = rDotImg;
                Get<UIButtonFx>(rDot.gameObject);
                rDot.gameObject.SetActive(false);

                sumBtns[i] = slBtn;
                sumVis[i] = fVis;
                sumEmpty[i] = emptyTxt.gameObject;
                sumBgs[i] = slImg;
                sumAuras[i] = aura.gameObject;
                sumAuraGlows[i] = auraGlow;
                sumDots[i] = rDot.gameObject;
            }

            // Middle Grid ScrollRect (horizontally centered 794px wide, stretches vertically between SummonedTray and SelectedInfoPanel)
            var gridScrollRt = ConfigureSanctuaryGridScroll(Child(root, "GridScroll"));
            var gSr = Get<ScrollRect>(gridScrollRt.gameObject);
            gSr.horizontal = false;
            gSr.vertical = true;
            var gVp = Stretch(Child(gridScrollRt, "Viewport"));
            Get<RectMask2D>(gVp.gameObject);
            gSr.viewport = gVp;

            var gridContainer = PlaceTop(Child(gVp, "GridContent"), Vector2.zero, new Vector2(0f, 632f));
            gridContainer.anchorMin = new Vector2(0f, 1f);
            gridContainer.anchorMax = new Vector2(1f, 1f);
            gridContainer.pivot = new Vector2(0.5f, 1f);
            gridContainer.sizeDelta = new Vector2(0f, 632f);
            gSr.content = gridContainer;

            var glg = Get<GridLayoutGroup>(gridContainer.gameObject);
            glg.cellSize = new Vector2(186f, 298f);
            glg.spacing = new Vector2(14f, 18f);
            glg.padding = new RectOffset(0, 0, 4, 16);
            glg.childAlignment = TextAnchor.UpperCenter;
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 4;
            var gCsf = Get<ContentSizeFitter>(gridContainer.gameObject);
            gCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // CardTemplate supporting all 6 Figma states
            var tpl = Place(Child(gridContainer, "CardTemplate"), Vector2.zero, new Vector2(186f, 298f));
            var tplBg = Img(tpl, "Sanctuary/v4_sanctuary_card_unlocked.png", Color.white, true, false);
            var tplBtn = Get<Button>(tpl.gameObject);
            tplBtn.targetGraphic = tplBg;
            Get<UIButtonFx>(tpl.gameObject);

            var cAura = Place(Child(tpl, "BlessingAura"), new Vector2(0f, 43f), new Vector2(163.88f, 163.88f));
            Img(Stretch(Child(cAura, "Glow")), "Sanctuary/v4_sanctuary_aura_glow.png", new Color(1f, 0.45f, 0.25f, 0.55f), false, true);
            Img(Stretch(Child(cAura, "Ring")), "Sanctuary/v4_sanctuary_aura_ring.png", Color.white, false, true);

            var cFishRt = Place(Child(tpl, "FishVisual"), new Vector2(0f, 40.36f), new Vector2(166.53f, 166.53f));
            CreateFishVisual(cFishRt, animated: false, rotationAngle: 76f);

            var cPuzzle = Place(Child(tpl, "PuzzleRoot"), new Vector2(7.99f, 40.36f), new Vector2(158.02f, 194.5f));
            cPuzzle.localRotation = Quaternion.Euler(0f, 0f, 13f);
            Img(Stretch(Child(cPuzzle, "PuzzleTile")), "Sanctuary/v4_sanctuary_puzzle_tile.png", Color.white, false, true);
            var koiCartoonIconSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/Gameplay/KoiCartoon3D_UI/KoiCartoon_Icon.png");
            var cardShardKoiRt = Place(Child(cPuzzle, "ShardKoi"), new Vector2(-10f, -8f), new Vector2(130f, 130f));
            cardShardKoiRt.localRotation = Quaternion.Euler(0f, 0f, 70f);
            var cardShardKoiImg = Img(cardShardKoiRt, koiCartoonIconSpr != null ? null : "Sanctuary/v4_sanctuary_shard_koi.png", new Color32(28, 212, 255, 255), false, true);
            if (koiCartoonIconSpr != null) cardShardKoiImg.sprite = koiCartoonIconSpr;
            cPuzzle.gameObject.SetActive(false);

            var cSil = Place(Child(tpl, "LockedSilhouette"), new Vector2(0f, 56f), new Vector2(101f, 119f));
            Img(Stretch(Child(cSil, "Silhouette")), "Sanctuary/v4_sanctuary_locked_koi.png", Color.white, false, true);
            Img(Place(Child(cSil, "LockIcon"), new Vector2(0f, -2f), new Vector2(42f, 48f)), "Icons/v4_icon_lock.png", Color.white, false, true);
            cSil.gameObject.SetActive(false);

            var cRainbow = Place(Child(tpl, "RainbowArt"), new Vector2(0f, 56f), new Vector2(120f, 120f));
            var cRainbowImg = Get<Image>(cRainbow.gameObject);
            cRainbowImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/icon_fish.png");
            cRainbowImg.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/CarpFlow/Shaders/KoiTintUI_Rainbow.mat");
            cRainbowImg.color = Color.white;
            cRainbowImg.raycastTarget = false;
            cRainbowImg.preserveAspect = true;
            cRainbow.gameObject.SetActive(false);

            var cLock = Place(Child(tpl, "LockOverlay"), new Vector2(0f, 56f), new Vector2(44f, 48f));
            Img(cLock, "Icons/v4_icon_lock.png", Color.white, false, true);
            cLock.gameObject.SetActive(false);

            var cLockLbl = Text(tpl, "LockLabel", "Lv.1", 20f, new Vector2(0f, -18f), new Vector2(160f, 28f), CreamText, TextAlignmentOptions.Center, false);
            cLockLbl.gameObject.SetActive(false);

            var mythicBadge = PlaceTopRight(Child(tpl, "MythicBadge"), new Vector2(-48f, -22f), new Vector2(77f, 29f));
            Img(mythicBadge, "Sanctuary/v4_sanctuary_mythic_badge.png", Color.white, false, false);
            TextStretch(mythicBadge, "Label", "MYTHIC", 16.5f, Color.white, TextAlignmentOptions.Center, false);
            mythicBadge.gameObject.SetActive(false);

            Text(tpl, "Title", "Red", 25f, new Vector2(0f, -45f), new Vector2(170f, 35f), Color.white, TextAlignmentOptions.Center, false);
            Text(tpl, "SubLabel", "+5% Gems", 20f, new Vector2(0f, -72f), new Vector2(170f, 28f), new Color32(115, 247, 181, 255), TextAlignmentOptions.Center, false);

            var barRoot = Place(Child(tpl, "ProgressTrack"), new Vector2(0f, -109f), new Vector2(156f, 35f));
            Img(barRoot, "Sanctuary/v4_sanctuary_prog_track.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.6f;
            var barFillRt = Stretch(Child(barRoot, "ProgressFill"), 2f, 2f, 2f, 2f);
            var barFill = Get<SlicedFilledImage>(barFillRt.gameObject);
            barFill.sprite = Spr("Sanctuary/v4_sanctuary_prog_orange.png");
            barFill.pixelsPerUnitMultiplier = 1.6f;
            barFill.fillDirection = SlicedFilledImage.FillDirection.Right;
            barFill.fillAmount = 2f / 3f;
            TextStretch(barRoot, "ProgressText", "2/3", 21f, Color.white, TextAlignmentOptions.Center, true);
            barRoot.gameObject.SetActive(false);

            var actPill = Place(Child(tpl, "ActionPill"), new Vector2(0f, -110f), new Vector2(160f, 44f));
            var actPillImg = Img(actPill, "Sanctuary/v4_sanctuary_btn_summon.png", Color.white, true, false);
            actPillImg.pixelsPerUnitMultiplier = 1.6f;
            var actPillBtn = Get<Button>(actPill.gameObject);
            actPillBtn.targetGraphic = actPillImg;
            Get<UIButtonFx>(actPill.gameObject);
            TextStretch(actPill, "ActionLabel", "SUMMON", 20.5f, Color.white, TextAlignmentOptions.Center, false);

            tpl.gameObject.SetActive(false);

            // Selected Info Panel (bottom 210..816 above TabBar dock)
            var infoPanel = PlaceBottom(Child(root, "SelectedInfoPanel"), new Vector2(0f, 513f), new Vector2(786f, 606f));
            Img(infoPanel, "Sanctuary/v4_sanctuary_info_panel.png", Color.white, false, false);

            // Left MysteryPedestal (228 x 426)
            var pedestal = PlaceTopLeft(Child(infoPanel, "MysteryPedestal"), new Vector2(140f, -239f), new Vector2(228f, 426f));
            Img(pedestal, "Sanctuary/v4_sanctuary_pedestal_box.png", Color.white, false, false);
            Img(Place(Child(pedestal, "ShrineDisc"), new Vector2(0f, -67f), new Vector2(150f, 35f)), "Sanctuary/v4_sanctuary_pedestal_disc.png", Color.white, false, true);

            var selAura = Place(Child(pedestal, "BlessingAura"), new Vector2(0f, 44f), new Vector2(245.39f, 245.39f));
            var selAuraGlow = Img(Stretch(Child(selAura, "Glow")), "Sanctuary/v4_sanctuary_aura_glow.png", new Color(0.11f, 0.83f, 1f, 0.55f), false, true);
            Img(Stretch(Child(selAura, "Ring")), "Sanctuary/v4_sanctuary_aura_ring.png", Color.white, false, true);
            selAura.gameObject.SetActive(false);

            var selFishRt = Place(Child(pedestal, "SelectedFish"), new Vector2(0f, 44f), new Vector2(239.81f, 239.81f));
            var selFishVis = CreateFishVisual(selFishRt, animated: true, rotationAngle: 74f);
            selFishRt.gameObject.SetActive(false);

            var selPuzzle = Place(Child(pedestal, "PuzzleRoot"), new Vector2(0f, 42f), new Vector2(171f, 200f));
            selPuzzle.localRotation = Quaternion.Euler(0f, 0f, 13f);
            var selTileRt = Stretch(Child(selPuzzle, "PuzzleTile"));
            selTileRt.anchoredPosition = new Vector2(0f, 3.42f);
            selTileRt.sizeDelta = new Vector2(43.07f, 50.37f);
            Img(selTileRt, "Sanctuary/v4_sanctuary_puzzle_tile.png", Color.white, false, true);
            var selShardKoiRt = Place(Child(selPuzzle, "ShardKoi"), new Vector2(-10f, -8f), new Vector2(180f, 180f));
            selShardKoiRt.localRotation = Quaternion.Euler(0f, 0f, 70f);
            var selShardKoiImg = Img(selShardKoiRt, koiCartoonIconSpr != null ? null : "Sanctuary/v4_sanctuary_shard_koi.png", new Color32(28, 212, 255, 255), false, true);
            if (koiCartoonIconSpr != null) selShardKoiImg.sprite = koiCartoonIconSpr;

            var selLocked = Place(Child(pedestal, "LockedSilhouette"), new Vector2(0f, 42f), new Vector2(140f, 164f));
            Img(Stretch(Child(selLocked, "Silhouette")), "Sanctuary/v4_sanctuary_locked_koi.png", Color.white, false, true);
            Img(Place(Child(selLocked, "LockIcon"), new Vector2(0f, -2f), new Vector2(54f, 62f)), "Icons/v4_icon_lock.png", Color.white, false, true);
            selLocked.gameObject.SetActive(false);

            var selTrack = Place(Child(pedestal, "ShardBar"), new Vector2(0f, -146f), new Vector2(184f, 40f));
            Img(selTrack, "Sanctuary/v4_sanctuary_prog_track.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.6f;
            var selFillRt = Stretch(Child(selTrack, "Fill"), 2f, 2f, 2f, 2f);
            var selFill = Get<SlicedFilledImage>(selFillRt.gameObject);
            selFill.sprite = Spr("Sanctuary/v4_sanctuary_prog_orange.png");
            selFill.pixelsPerUnitMultiplier = 1.6f;
            selFill.fillDirection = SlicedFilledImage.FillDirection.Right;
            selFill.fillAmount = 2f / 3f;
            var selShardTxt = TextStretch(selTrack, "Label", "2/3", 22f, Color.white, TextAlignmentOptions.Center, true);

            // Right Info text & EffectRewardBox
            var selNameTxt = TextTopLeft(infoPanel, "SelectedName", "CYAN KOI", 40f, new Vector2(518f, -54f), new Vector2(484f, 56f), Color.white, true);
            var selLoreTxt = TextTopLeft(infoPanel, "SelectedLore", "\"Still waters carry the purest tide.\"", 24f, new Vector2(518f, -98f), new Vector2(484f, 34f), new Color32(255, 232, 158, 255), false);
            selLoreTxt.fontStyle = FontStyles.Italic;
            var selBlessDescTxt = TextTopLeft(infoPanel, "BlessDesc", "Bless 3x to awaken Cyan Koi's true form, aqua aura VFX, and win bonus.", 22.5f, new Vector2(518f, -156f), new Vector2(484f, 70f), new Color32(212, 238, 255, 255), false);
            var selQuestionGo = EnsureSanctuaryQuestionIcon(infoPanel);

            var rewBox = PlaceTopLeft(Child(infoPanel, "EffectRewardBox"), new Vector2(518f, -333f), new Vector2(484f, 237f));
            Img(rewBox, "Sanctuary/v4_sanctuary_reward_box.png", Color.white, false, false);
            var selRewHeaderTxt = TextTopLeft(rewBox, "Header", "REWARDS", 22f, new Vector2(242f, -31f), new Vector2(440f, 31f), new Color32(255, 227, 140, 255), false);
            Img(PlaceTopLeft(Child(rewBox, "Gem"), new Vector2(42f, -86f), new Vector2(44f, 50f)), "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var selRewGemTxt = TextTopLeft(rewBox, "GemAmt", "+150 Gems", 31f, new Vector2(190f, -86f), new Vector2(220f, 44f), new Color32(255, 217, 77, 255), false);
            var selRewStatusTxt = TextTopRight(rewBox, "Status", "Unlock", 23f, new Vector2(-106f, -86f), new Vector2(168f, 34f), new Color32(158, 214, 245, 255), false);
            var divImg = Get<Image>(PlaceTop(Child(rewBox, "Divider"), new Vector2(0f, -136f), new Vector2(438f, 2f)).gameObject);
            divImg.color = new Color(1f, 1f, 1f, 0.14f);
            divImg.raycastTarget = false;

            Img(PlaceBottomLeft(Child(rewBox, "Star"), new Vector2(44f, 54f), new Vector2(48f, 48f)), "Sanctuary/v4_sanctuary_passive_badge.png", Color.white, false, true);
            var selPassiveTxt = TextBottomLeft(rewBox, "Bonus", "+8% Gems on Win", 28.5f, new Vector2(276f, 54f), new Vector2(382f, 52f), new Color32(82, 255, 168, 255), false);

            // Asymmetric Bottom CTA Row: BlessBtn (435x101) + SummonBtn (281x101)
            Sprite blessSpr = Spr("Sanctuary/v4_sanctuary_btn_bless.png");
            Sprite disSpr = Spr("Sanctuary/v4_sanctuary_btn_disabled.png");
            Sprite sumLgSpr = Spr("Sanctuary/v4_sanctuary_btn_summon_lg.png");
            Sprite recLgSpr = Spr("Sanctuary/v4_sanctuary_btn_recall_lg.png");

            var blessBtn = Btn(infoPanel, "BlessBtn", "Sanctuary/v4_sanctuary_btn_bless.png", new Vector2(-149.5f, -227f), new Vector2(435f, 101f));
            var blessLbl = Text(blessBtn.transform, "Label", "BLESS", 34f, new Vector2(0f, 21f), new Vector2(380f, 42f), Color.white, TextAlignmentOptions.Center, true);
            var costPill = Place(Child(blessBtn.transform, "CostPill"), new Vector2(0f, -22f), new Vector2(142f, 40f));
            Img(costPill, "Sanctuary/v4_sanctuary_cost_pill.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.6f;
            Img(PlaceLeft(Child(costPill, "GemIcon"), new Vector2(40f, 0f), new Vector2(28f, 33f)), "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var blessCostTxt = Text(costPill, "Cost", "100", 28f, new Vector2(22f, 0f), new Vector2(68f, 38f), new Color32(255, 232, 120, 255), TextAlignmentOptions.Center, false);

            var sumBtn = Btn(infoPanel, "SummonRecallBtn", "Sanctuary/v4_sanctuary_btn_disabled.png", new Vector2(226f, -227f), new Vector2(281f, 101f));
            var sumBg = sumBtn.GetComponent<Image>();
            var sumHlg = Get<HorizontalLayoutGroup>(sumBtn.gameObject);
            sumHlg.enabled = true;
            sumHlg.padding = new RectOffset(20, 20, 0, 0);
            sumHlg.spacing = 10f;
            sumHlg.childAlignment = TextAnchor.MiddleCenter;
            sumHlg.childControlWidth = true;
            sumHlg.childControlHeight = false;
            sumHlg.childForceExpandWidth = false;
            sumHlg.childForceExpandHeight = false;
            var sumLock = PlaceLeft(Child(sumBtn.transform, "LockIcon"), new Vector2(72f, 0f), new Vector2(33f, 37f));
            Img(sumLock, "Icons/v4_icon_lock.png", Color.white, false, true);
            var sumLockLe = Get<LayoutElement>(sumLock.gameObject);
            sumLockLe.preferredWidth = 33f;
            sumLockLe.minWidth = 33f;
            var sumLbl = Text(sumBtn.transform, "Label", "SUMMON", 28.5f, Vector2.zero, new Vector2(160f, 56f), new Color32(154, 184, 217, 255), TextAlignmentOptions.Center, false);
            sumLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var rewardPill = Place(Child(sumBtn.transform, "RewardPill"), new Vector2(0f, -21f), new Vector2(146f, 40f));
            var rewardPillImg = Img(rewardPill, "Sanctuary/v4_sanctuary_bonus_pill.png", Color.white, false, false);
            rewardPillImg.type = Image.Type.Sliced;
            rewardPillImg.pixelsPerUnitMultiplier = 1.4f;
            Get<LayoutElement>(rewardPill.gameObject).ignoreLayout = true;
            var rpHlg = Get<HorizontalLayoutGroup>(rewardPill.gameObject);
            rpHlg.childAlignment = TextAnchor.MiddleCenter;
            rpHlg.spacing = 6f;
            rpHlg.padding = new RectOffset(16, 16, 0, 0);
            rpHlg.childControlWidth = true;
            rpHlg.childControlHeight = false;
            rpHlg.childForceExpandWidth = false;
            rpHlg.childForceExpandHeight = false;
            var rpGem = Place(Child(rewardPill, "GemIcon"), Vector2.zero, new Vector2(26f, 31f));
            Img(rpGem, "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var rpGemLe = Get<LayoutElement>(rpGem.gameObject);
            rpGemLe.minWidth = 26f;
            rpGemLe.preferredWidth = 26f;
            rpGemLe.preferredHeight = 31f;
            var claimRewardAmtTxt = Text(rewardPill, "Amount", "+20", 27f, Vector2.zero, new Vector2(72f, 36f), new Color32(255, 232, 120, 255), TextAlignmentOptions.Center, false);
            claimRewardAmtTxt.enableAutoSizing = false;
            claimRewardAmtTxt.textWrappingMode = TextWrappingModes.NoWrap;
            rewardPill.gameObject.SetActive(false);

            var so = new SerializedObject(ks);
            SetProp(so, "unlockedCounterText", unlockedTxt);
            SetProp(so, "gemPlusButton", gemPlusBtn);
            SetProp(so, "singleTabBtn", sTabBtn);
            SetProp(so, "biColorTabBtn", bTabBtn);
            SetProp(so, "singleTabBg", sTabBg);
            SetProp(so, "biColorTabBg", bTabBg);
            SetProp(so, "singleTabLabel", sTabLbl);
            SetProp(so, "biColorTabLabel", bTabLbl);
            SetProp(so, "summonedCountText", sumCountTxt);
            SetProp(so, "totalBonusText", totBonusTxt);
            SetObjectArray(so, "summonedSlotVisuals", sumVis);
            SetObjectArray(so, "summonedSlotEmptyIcons", sumEmpty);
            SetObjectArray(so, "summonedSlotButtons", sumBtns);
            SetObjectArray(so, "summonedSlotBgs", sumBgs);
            SetObjectArray(so, "summonedSlotAuras", sumAuras);
            SetObjectArray(so, "summonedSlotAuraGlows", sumAuraGlows);
            SetObjectArray(so, "summonedSlotRecallDots", sumDots);
            SetProp(so, "slotFilledSprite", slotFilledSpr);
            SetProp(so, "slotEmptySprite", slotEmptySpr);
            SetProp(so, "activeCategoryTabSprite", activeTabSpr);
            SetProp(so, "gridContainer", gridContainer);
            SetProp(so, "cardTemplate", tpl.gameObject);
            SetProp(so, "cardLockedBg", Spr("Sanctuary/v4_sanctuary_card_locked.png"));
            SetProp(so, "cardShardBg", Spr("Sanctuary/v4_sanctuary_card_shard.png"));
            SetProp(so, "cardUnlockedBg", Spr("Sanctuary/v4_sanctuary_card_unlocked.png"));
            SetProp(so, "cardSummonedBg", Spr("Sanctuary/v4_sanctuary_card_summoned.png"));
            SetProp(so, "cardSelectedBg", Spr("Sanctuary/v4_sanctuary_card_selected.png"));
            SetProp(so, "cardMythicBg", Spr("Sanctuary/v4_sanctuary_card_mythic.png"));
            SetProp(so, "cardBtnRecallSprite", Spr("Sanctuary/v4_sanctuary_btn_recall.png"));
            SetProp(so, "cardBtnSummonSprite", Spr("Sanctuary/v4_sanctuary_btn_summon.png"));
            SetProp(so, "cardBtnLockedSprite", Spr("Sanctuary/v4_sanctuary_btn_locked.png"));
            SetProp(so, "cardBtnMythicSprite", Spr("Sanctuary/v4_sanctuary_btn_mythic.png"));
            SetProp(so, "progressFillOrangeSprite", Spr("Sanctuary/v4_sanctuary_prog_orange.png"));
            SetProp(so, "progressFillCyanSprite", Spr("Sanctuary/v4_sanctuary_prog_cyan.png"));
            SetProp(so, "rainbowKoiSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/icon_fish.png"));
            SetProp(so, "rainbowKoiMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/CarpFlow/Shaders/KoiTintUI_Rainbow.mat"));
            SetProp(so, "selectedNameText", selNameTxt);
            SetProp(so, "selectedLoreText", selLoreTxt);
            SetProp(so, "selectedBlessDescText", selBlessDescTxt);
            SetProp(so, "selectedQuestionIcon", selQuestionGo);
            SetProp(so, "selectedRewardsHeaderText", selRewHeaderTxt);
            SetProp(so, "selectedPuzzleRoot", selPuzzle.gameObject);
            SetProp(so, "selectedShardKoiImage", selShardKoiImg);
            SetProp(so, "selectedLockedRoot", selLocked.gameObject);
            SetProp(so, "selectedAuraRoot", selAura.gameObject);
            SetProp(so, "selectedAuraGlow", selAuraGlow);
            SetProp(so, "selectedFishVisual", selFishVis);
            SetProp(so, "selectedShardFill", selFill);
            SetProp(so, "selectedShardText", selShardTxt);
            SetProp(so, "selectedRewardGemText", selRewGemTxt);
            SetProp(so, "selectedRewardStatusText", selRewStatusTxt);
            SetProp(so, "selectedPassiveBonusText", selPassiveTxt);
            SetProp(so, "blessButton", blessBtn);
            SetProp(so, "blessCostText", blessCostTxt);
            SetProp(so, "blessButtonLabel", blessLbl);
            SetProp(so, "summonRecallButton", sumBtn);
            SetProp(so, "summonRecallLabel", sumLbl);
            SetProp(so, "summonRecallBg", sumBg);
            SetProp(so, "summonLockIcon", sumLock.gameObject);
            SetProp(so, "claimRewardPill", rewardPill.gameObject);
            SetProp(so, "claimRewardGemText", claimRewardAmtTxt);
            SetProp(so, "btnGreenSprite", Spr("Buttons/v4_btn_green.png"));
            SetProp(so, "btnBlueSprite", Spr("Buttons/v4_btn_blue.png"));
            SetProp(so, "btnPurpleSprite", Spr("Buttons/v4_btn_purple.png"));
            SetProp(so, "btnDisabledSprite", disSpr);
            SetProp(so, "btnSummonLargeSprite", sumLgSpr);
            SetProp(so, "btnRecallLargeSprite", recLgSpr);
            SetProp(so, "btnBlessLargeSprite", blessSpr);
            so.ApplyModifiedPropertiesWithoutUndo();
            ApplySanctuaryResponsiveLayout(ks);
        }

        private static GameObject EnsureSanctuaryQuestionIcon(RectTransform infoPanel)
        {
            var qRt = PlaceTopLeft(Child(infoPanel, "SelectedQuestionIcon"), new Vector2(299f, -148f), new Vector2(46f, 68f));
            var img = Get<Image>(qRt.gameObject);
            var spr = AssetDatabase.LoadAssetAtPath<Sprite>(QuestionMarkSpritePath);
            if (spr == null) Debug.LogWarning($"[V4Builder] Missing question mark sprite: {QuestionMarkSpritePath}");
            img.sprite = spr;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = new Color32(212, 238, 255, 255);
            img.raycastTarget = false;
            img.enabled = true;
            var blessDesc = infoPanel.Find("BlessDesc");
            if (blessDesc != null)
                qRt.SetSiblingIndex(blessDesc.GetSiblingIndex() + 1);
            qRt.gameObject.SetActive(false);
            EditorUtility.SetDirty(img);
            EditorUtility.SetDirty(qRt);
            return qRt.gameObject;
        }

        private static FishVisualUI CreateFishVisual(RectTransform rt, bool animated, float rotationAngle = 90f)
        {
            var img = Get<Image>(rt.gameObject);
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (_koiUiMat != null) img.material = _koiUiMat;
            var cfg = AssetDatabase.LoadAssetAtPath<FishCollectionConfig>(FishCollectionConfigPath);
            if (cfg != null && cfg.defaultFishSprite != null) img.sprite = cfg.defaultFishSprite;
            rt.localRotation = Quaternion.Euler(0f, 0f, rotationAngle);

            var vis = Get<FishVisualUI>(rt.gameObject);
            vis.IsAnimated = animated;
            vis.RotationAngle = rotationAngle;
            var so = new SerializedObject(vis);
            SetProp(so, "fishImage", img);
            if (_koiUiMat != null) SetProp(so, "koiUIMaterial", _koiUiMat);
            so.ApplyModifiedPropertiesWithoutUndo();
            return vis;
        }

        // ─────────────────────────── Tab 5: Dragon League ───────────────────────────

        private static void EnsureLeagueOutsidePillSprites()
        {
            WriteRoundedPillPng(ArtRoot + "Common/v4_league_rank_badge.png", 144, 90, 27f, 3f,
                new Color32(74, 30, 0, 230), new Color32(255, 232, 133, 140));
            WriteRoundedPillPng(ArtRoot + "Common/v4_league_gap_pill.png", 240, 57, 28.5f, 3f,
                new Color32(74, 30, 0, 220), new Color32(255, 232, 133, 90));
        }

        private static void WriteRoundedPillPng(string assetPath, int w, int h, float radius, float strokeW, Color32 fill, Color32 stroke)
            => WriteGradientRoundedPillPng(assetPath, w, h, radius, strokeW, fill, fill, stroke);

        private static void WriteGradientRoundedPillPng(
            string assetPath, int w, int h, float radius, float strokeW,
            Color32 fillTop, Color32 fillBot, Color32 stroke)
        {
            var pixels = new Color[w * h];
            float halfW = w * 0.5f - strokeW;
            float halfH = h * 0.5f - strokeW;
            float innerR = Mathf.Max(1f, radius - strokeW);

            for (int y = 0; y < h; y++)
            {
                float py = y + 0.5f - h * 0.5f;
                float gradT = h > 1 ? 1f - (float)y / (h - 1) : 0f;
                Color cFill = Color.Lerp(fillTop, fillBot, gradT);
                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f - w * 0.5f;
                    float qx = Mathf.Abs(px) - (halfW - innerR);
                    float qy = Mathf.Abs(py) - (halfH - innerR);
                    float sd = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                               + Mathf.Min(Mathf.Max(qx, qy), 0f) - innerR;

                    float outerA = 1f - Mathf.Clamp01((sd - strokeW + 0.75f) / 1.5f);
                    if (outerA <= 0.001f)
                    {
                        pixels[y * w + x] = Color.clear;
                        continue;
                    }
                    float fillT = 1f - Mathf.Clamp01((sd + 0.75f) / 1.5f);
                    Color cStroke = stroke;
                    Color blended = Color.Lerp(cStroke, cFill, fillT);
                    blended.a *= outerA;
                    pixels[y * w + x] = blended;
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void EnsureDragonPassPerkSprites()
        {
            WriteGradientRoundedPillPng(ArtRoot + "Shop/v4_pass_perk_card_pass.png", 924, 138, 39f, 3.3f,
                new Color32(36, 35, 110, 255), new Color32(20, 25, 74, 255), new Color32(255, 216, 89, 166));
            WriteRoundedPillPng(ArtRoot + "Shop/v4_pass_pill_gold.png", 198, 66, 33f, 3.3f,
                new Color32(27, 49, 102, 255), new Color32(255, 216, 89, 191));
            WriteRoundedPillPng(ArtRoot + "Shop/v4_pass_pill_green.png", 198, 66, 33f, 3.3f,
                new Color32(14, 74, 58, 255), new Color32(69, 237, 153, 191));
            WriteRoundedPillPng(ArtRoot + "Shop/v4_pass_pill_rose.png", 198, 66, 33f, 3.3f,
                new Color32(87, 22, 54, 255), new Color32(255, 122, 158, 191));
            WriteGradientRoundedPillPng(ArtRoot + "Shop/v4_pass_pill_purple.png", 198, 66, 33f, 3.3f,
                new Color32(75, 34, 153, 255), new Color32(30, 24, 84, 255), new Color32(255, 216, 89, 230));
        }

        private static void EnsureMapChallengeAndLeagueSprites()
        {
            WriteRoundedPillPng(ArtRoot + "Common/v4_map_mode_track.png", 536, 70, 35f, 2.6f,
                new Color32(11, 27, 54, 235), new Color32(94, 139, 199, 255));
            WriteGradientRoundedPillPng(ArtRoot + "Common/v4_map_bxh_tag.png", 62, 29, 14.5f, 2.2f,
                new Color32(255, 90, 78, 255), new Color32(214, 31, 51, 255), new Color32(255, 226, 122, 255));
            WriteGradientRoundedPillPng(ArtRoot + "Common/v4_map_challenge_banner.png", 492, 97, 48.5f, 3.3f,
                new Color32(78, 36, 145, 255), new Color32(35, 18, 84, 255), new Color32(255, 213, 90, 255));
            WriteGradientRoundedPillPng(ArtRoot + "Common/v4_map_challenge_dock.png", 777, 283, 40f, 3.3f,
                new Color32(22, 35, 86, 255), new Color32(10, 19, 48, 255), new Color32(244, 184, 68, 255));
            WriteRoundedPillPng(ArtRoot + "Common/v4_map_league_chip.png", 360, 79, 22f, 2.2f,
                new Color32(30, 47, 110, 255), new Color32(108, 146, 219, 255));
            WriteRoundedPillPng(ArtRoot + "Common/v4_map_challenge_prog_track.png", 255, 48, 24f, 2.6f,
                new Color32(10, 19, 43, 255), new Color32(74, 108, 168, 255));

            // Vertical twilight tint for Challenge Map
            {
                const int tw = 64;
                const int th = 512;
                var px = new Color[tw * th];
                Color tCol = new Color32(20, 14, 61, 143);
                Color bCol = new Color32(8, 20, 48, 184);
                for (int y = 0; y < th; y++)
                {
                    float u = 1f - (float)y / (th - 1);
                    Color row = Color.Lerp(tCol, bCol, u);
                    int s = y * tw;
                    for (int x = 0; x < tw; x++) px[s + x] = row;
                }
                var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
                tex.SetPixels(px);
                tex.Apply(false, false);
                File.WriteAllBytes(ArtRoot + "Backdrops/v4_map_challenge_tint.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }

            // 3D Glossy Gold Pill Button (420x120) matching ChallengeTab PLAY & League CHALLENGE ->
            {
                const int bw = 420;
                const int bh = 120;
                var px = new Color[bw * bh];
                float SdfRoundBox(float px0, float py0, float hw, float hh, float rad)
                {
                    float r = Mathf.Min(rad, Mathf.Min(hw, hh));
                    float qx = Mathf.Abs(px0) - (hw - r);
                    float qy = Mathf.Abs(py0) - (hh - r);
                    return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                           + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                }

                Color shellTop = new Color32(109, 156, 208, 255);
                Color shellBot = new Color32(74, 111, 160, 255);
                Color bevelTop = new Color32(227, 236, 250, 255);
                Color bevelBot = new Color32(199, 226, 250, 255);
                Color midTop = new Color32(255, 230, 102, 255);
                Color midBot = new Color32(255, 160, 0, 255);
                Color faceTop = new Color32(255, 224, 71, 255);
                Color faceBot = new Color32(242, 133, 0, 255);
                Color hiCol = new Color32(255, 246, 186, 240);
                Color shCol = new Color32(181, 87, 0, 220);

                for (int y = 0; y < bh; y++)
                {
                    float py0 = y + 0.5f - bh * 0.5f;
                    float gradT = 1f - (float)y / (bh - 1);
                    for (int x = 0; x < bw; x++)
                    {
                        float px0 = x + 0.5f - bw * 0.5f;
                        float sdShell = SdfRoundBox(px0, py0, bw * 0.5f - 1f, bh * 0.5f - 1f, 59f);
                        float a = 1f - Mathf.Clamp01((sdShell + 0.75f) / 1.5f);
                        if (a <= 0.001f) { px[y * bw + x] = Color.clear; continue; }

                        Color c = Color.Lerp(shellTop, shellBot, gradT);

                        // Bevel rim (shifted 2px up, inset 3px left/right, 5px bottom / 3px top)
                        float sdBevel = SdfRoundBox(px0, py0 - 2f, bw * 0.5f - 3f, bh * 0.5f - 6f, 54f);
                        float tBevel = 1f - Mathf.Clamp01((sdBevel + 0.75f) / 1.5f);
                        if (tBevel > 0f)
                        {
                            Color bc = Color.Lerp(bevelTop, bevelBot, gradT);
                            if (py0 > 38f) bc = Color.Lerp(bc, Color.white, 0.35f * Mathf.Clamp01((py0 - 38f) / 16f));
                            c = Color.Lerp(c, bc, tBevel);
                        }

                        // Gold MidBase
                        float sdMid = SdfRoundBox(px0, py0 - 2f, bw * 0.5f - 7f, bh * 0.5f - 10f, 49f);
                        float tMid = 1f - Mathf.Clamp01((sdMid + 0.75f) / 1.5f);
                        if (tMid > 0f)
                            c = Color.Lerp(c, Color.Lerp(midTop, midBot, gradT), tMid);

                        // Glossy Face with inner top highlight & bottom warm shadow
                        float sdFace = SdfRoundBox(px0, py0 - 2f, bw * 0.5f - 10f, bh * 0.5f - 14f, 45f);
                        float tFace = 1f - Mathf.Clamp01((sdFace + 0.75f) / 1.5f);
                        if (tFace > 0f)
                        {
                            Color fc = Color.Lerp(faceTop, faceBot, gradT);
                            if (py0 > 24f)
                                fc = Color.Lerp(fc, hiCol, 0.55f * Smooth01(24f, 44f, py0));
                            else if (py0 < -22f)
                                fc = Color.Lerp(fc, shCol, 0.55f * Smooth01(-22f, -44f, py0));
                            c = Color.Lerp(c, fc, tFace);
                        }

                        c.a *= a;
                        px[y * bw + x] = c;
                    }
                }
                var tex = new Texture2D(bw, bh, TextureFormat.RGBA32, false);
                tex.SetPixels(px);
                tex.Apply(false, false);
                File.WriteAllBytes(ArtRoot + "Buttons/v4_btn_challenge_pill.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }

            static float Smooth01(float e0, float e1, float v)
            {
                float t = Mathf.Clamp01((v - e0) / (e1 - e0));
                return t * t * (3f - 2f * t);
            }

            // 4 Circular Challenge Node Sprites (256x256)
            void WriteChallengeNode(string fileName, Color rimCol, Color faceTop, Color faceBot, Color faceStroke,
                float rimNormR, float faceNormR, bool hasHalo, Color haloFill, Color haloStroke)
            {
                const int sz = 256;
                var px = new Color[sz * sz];
                float half = sz * 0.5f;
                for (int y = 0; y < sz; y++)
                {
                    float ny = (y + 0.5f - half) / half;
                    float gradT = 1f - (float)y / (sz - 1);
                    for (int x = 0; x < sz; x++)
                    {
                        float nx = (x + 0.5f - half) / half;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        Color outCol = Color.clear;

                        if (hasHalo && r <= 1.0f)
                        {
                            float ha = 1f - Smooth01(0.985f, 1.0f, r);
                            float ringT = Smooth01(0.945f, 0.962f, r);
                            Color hc = Color.Lerp(haloFill, haloStroke, ringT);
                            hc.a *= ha;
                            outCol = hc;
                        }

                        if (r <= rimNormR)
                        {
                            float ra = 1f - Smooth01(rimNormR - 0.015f, rimNormR, r);
                            Color rc = rimCol;
                            float outA = Mathf.Clamp01(outCol.a * (1f - ra) + rc.a * ra);
                            outCol = outCol.a <= 0.001f
                                ? new Color(rc.r, rc.g, rc.b, ra * rc.a)
                                : new Color(
                                    (outCol.r * outCol.a * (1f - ra) + rc.r * rc.a * ra) / Mathf.Max(0.0001f, outA),
                                    (outCol.g * outCol.a * (1f - ra) + rc.g * rc.a * ra) / Mathf.Max(0.0001f, outA),
                                    (outCol.b * outCol.a * (1f - ra) + rc.b * rc.a * ra) / Mathf.Max(0.0001f, outA),
                                    outA);
                        }

                        if (r <= faceNormR)
                        {
                            float fa = 1f - Smooth01(faceNormR - 0.015f, faceNormR, r);
                            float strokeT = Smooth01(faceNormR - 0.052f, faceNormR - 0.036f, r);
                            float faceGradT = Mathf.Clamp01((gradT - (0.5f - faceNormR * 0.5f)) / faceNormR);
                            Color fc = Color.Lerp(faceTop, faceBot, faceGradT);
                            fc = Color.Lerp(fc, faceStroke, strokeT * faceStroke.a);
                            fc.a = 1f;
                            outCol = Color.Lerp(outCol, fc, fa);
                        }

                        px[y * sz + x] = outCol;
                    }
                }
                var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                tex.SetPixels(px);
                tex.Apply(false, false);
                File.WriteAllBytes(ArtRoot + "Common/" + fileName, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }

            WriteChallengeNode("v4_map_challenge_node_done.png",
                new Color32(197, 255, 212, 217), new Color32(70, 223, 123, 255), new Color32(27, 156, 76, 255),
                new Color(1f, 1f, 1f, 0.55f), 0.96f, 0.79f, false, Color.clear, Color.clear);

            WriteChallengeNode("v4_map_challenge_node_current.png",
                new Color32(255, 242, 178, 217), new Color32(255, 102, 71, 255), new Color32(198, 29, 58, 255),
                new Color(1f, 0.824f, 0.298f, 0.55f), 0.865f, 0.725f, true,
                new Color(1f, 0.722f, 0.180f, 0.28f), new Color(1f, 0.878f, 0.400f, 1f));

            WriteChallengeNode("v4_map_challenge_node_upcoming.png",
                new Color32(143, 169, 217, 217), new Color32(59, 85, 140, 255), new Color32(33, 51, 94, 255),
                new Color(1f, 1f, 1f, 0.55f), 0.96f, 0.78f, false, Color.clear, Color.clear);

            WriteChallengeNode("v4_map_challenge_node_boss.png",
                new Color32(143, 169, 217, 217), new Color32(126, 74, 232, 255), new Color32(72, 33, 153, 255),
                new Color(1f, 1f, 1f, 0.55f), 0.96f, 0.785f, false, Color.clear, Color.clear);

            // Crisp 96x96 Trophy icons matching Figma SVG 5bc79 / 3c101
            static float SdfSegment(Vector2 p, Vector2 a, Vector2 b)
            {
                Vector2 pa = p - a, ba = b - a;
                float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.00001f, Vector2.Dot(ba, ba)));
                return (pa - ba * h).magnitude;
            }
            static float SdfBox(Vector2 p, Vector2 center, Vector2 halfSize)
            {
                Vector2 d = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - halfSize;
                return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
            }

            void WriteTrophyIcon(string fileName, float strokePx)
            {
                const int sz = 96;
                var px = new Color[sz * sz];
                Color fillTop = new Color32(255, 228, 94, 255);
                Color fillBot = new Color32(245, 158, 11, 255);
                Color strokeCol = new Color32(94, 50, 8, 255);

                for (int y = 0; y < sz; y++)
                {
                    float uY = 1f - (y + 0.5f) / sz; // 0 top .. 1 bottom in normalized 22-unit space
                    float gy = Mathf.Clamp01((uY - 0.04f) / 0.92f);
                    for (int x = 0; x < sz; x++)
                    {
                        float uX = (x + 0.5f) / sz;
                        Vector2 p = new Vector2(uX, uY);

                        // Cup bowl: x 0.175..0.825, y 0.06..0.71, tapering toward bottom
                        float cupT = Mathf.Clamp01((uY - 0.36f) / 0.35f);
                        float cupHalfW = Mathf.Lerp(0.325f, 0.155f, cupT * cupT);
                        float dCup = SdfBox(p, new Vector2(0.5f, 0.385f), new Vector2(cupHalfW, 0.325f));
                        // Round bottom of cup
                        if (uY > 0.56f)
                        {
                            float dRound = (p - new Vector2(0.5f, 0.50f)).magnitude - 0.21f;
                            dCup = Mathf.Max(dCup, dRound * 0.5f + dCup * 0.5f);
                        }

                        // Handles (hollow rings on left & right)
                        float dHL = Mathf.Abs(SdfBox(p, new Vector2(0.145f, 0.255f), new Vector2(0.085f, 0.115f))) - 0.025f;
                        float dHR = Mathf.Abs(SdfBox(p, new Vector2(0.855f, 0.255f), new Vector2(0.085f, 0.115f))) - 0.025f;

                        // Stem & Base
                        float dStem = SdfBox(p, new Vector2(0.5f, 0.775f), new Vector2(0.085f, 0.085f));
                        float dBase = SdfBox(p, new Vector2(0.5f, 0.895f), new Vector2(0.245f, 0.055f));

                        float d = Mathf.Min(Mathf.Min(dCup, Mathf.Min(dHL, dHR)), Mathf.Min(dStem, dBase)) * sz;
                        float outerA = 1f - Mathf.Clamp01((d - strokePx + 0.75f) / 1.5f);
                        if (outerA <= 0.001f) { px[y * sz + x] = Color.clear; continue; }

                        float fillT = 1f - Mathf.Clamp01((d + 0.75f) / 1.5f);
                        Color fc = Color.Lerp(fillTop, fillBot, gy);
                        Color c = Color.Lerp(strokeCol, fc, fillT);
                        c.a *= outerA;
                        px[y * sz + x] = c;
                    }
                }
                var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                tex.SetPixels(px);
                tex.Apply(false, false);
                File.WriteAllBytes(ArtRoot + "Icons/" + fileName, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }

            WriteTrophyIcon("v4_icon_trophy_gold_flat.png", 3.6f);
            WriteTrophyIcon("v4_icon_trophy_btn.png", 4.6f);

            // Crisp 64x64 Right Arrow (#FFE885)
            {
                const int sz = 64;
                var px = new Color[sz * sz];
                Color col = new Color32(255, 232, 133, 255);
                for (int y = 0; y < sz; y++)
                {
                    float py = (y + 0.5f) / sz;
                    for (int x = 0; x < sz; x++)
                    {
                        float px0 = (x + 0.5f) / sz;
                        Vector2 p = new Vector2(px0, py);
                        float d1 = SdfSegment(p, new Vector2(0.14f, 0.5f), new Vector2(0.84f, 0.5f)) - 0.075f;
                        float d2 = SdfSegment(p, new Vector2(0.56f, 0.22f), new Vector2(0.84f, 0.5f)) - 0.075f;
                        float d3 = SdfSegment(p, new Vector2(0.56f, 0.78f), new Vector2(0.84f, 0.5f)) - 0.075f;
                        float d = Mathf.Min(d1, Mathf.Min(d2, d3)) * sz;
                        float a = 1f - Mathf.Clamp01((d + 0.75f) / 1.5f);
                        px[y * sz + x] = new Color(col.r, col.g, col.b, a);
                    }
                }
                var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                tex.SetPixels(px);
                tex.Apply(false, false);
                File.WriteAllBytes(ArtRoot + "Icons/v4_icon_arrow_right_gold.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }

            // Crisp 64x64 Chevron Right (#B8DAFF)
            {
                const int sz = 64;
                var px = new Color[sz * sz];
                Color col = new Color32(184, 218, 255, 255);
                for (int y = 0; y < sz; y++)
                {
                    float py = (y + 0.5f) / sz;
                    for (int x = 0; x < sz; x++)
                    {
                        float px0 = (x + 0.5f) / sz;
                        Vector2 p = new Vector2(px0, py);
                        float d1 = SdfSegment(p, new Vector2(0.32f, 0.16f), new Vector2(0.68f, 0.5f)) - 0.09f;
                        float d2 = SdfSegment(p, new Vector2(0.32f, 0.84f), new Vector2(0.68f, 0.5f)) - 0.09f;
                        float d = Mathf.Min(d1, d2) * sz;
                        float a = 1f - Mathf.Clamp01((d + 0.75f) / 1.5f);
                        px[y * sz + x] = new Color(col.r, col.g, col.b, a);
                    }
                }
                var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                tex.SetPixels(px);
                tex.Apply(false, false);
                File.WriteAllBytes(ArtRoot + "Icons/v4_icon_chevron_right.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
        }

        private static Button CreateChallengeGoldPillButton(
            RectTransform parent,
            string name,
            Vector2 bottomAnchoredPos,
            Vector2 size,
            string labelText,
            float labelFontSize,
            bool showArrowIcon)
        {
            var rt = PlaceBottom(Child(parent, name), bottomAnchoredPos, size);
            var bg = Img(rt, "Buttons/v4_btn_challenge_pill.png", Color.white, true, false);
            bg.pixelsPerUnitMultiplier = 1.6f;
            var btn = Get<Button>(rt.gameObject);
            btn.targetGraphic = bg;
            Get<UIButtonFx>(rt.gameObject);

            var dotLg = PlaceTopLeft(Child(rt, "DotLg"), new Vector2(34f, -22f), new Vector2(24f, 12f));
            var dotLgImg = Img(dotLg, "Common/v4_solid_white_circle.png", new Color(1f, 1f, 1f, 0.85f), false, false);
            dotLgImg.type = Image.Type.Simple;
            dotLg.localRotation = Quaternion.Euler(0f, 0f, 22f);

            var dotSm = PlaceTopLeft(Child(rt, "DotSm"), new Vector2(26f, -38f), new Vector2(8f, 8f));
            Img(dotSm, "Common/v4_solid_white_circle.png", new Color(1f, 1f, 1f, 0.78f), false, false).type = Image.Type.Simple;

            var row = Stretch(Child(rt, "ContentRow"), 18f, 4f, 18f, 4f);
            var hlg = Get<HorizontalLayoutGroup>(row.gameObject);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var tIcon = Child(row, "TrophyIcon");
            tIcon.sizeDelta = new Vector2(46f, 46f);
            Img(tIcon, "Icons/v4_icon_trophy_btn.png", Color.white, false, true).type = Image.Type.Simple;

            var lbl = Text(row, "Label", labelText, labelFontSize, Vector2.zero, new Vector2(showArrowIcon ? 210f : 120f, 58f),
                Color.white, TextAlignmentOptions.Center, outline: true);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            var lCsf = Get<ContentSizeFitter>(lbl.gameObject);
            lCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            if (showArrowIcon)
            {
                var arrRt = Child(row, "ArrowIcon");
                arrRt.sizeDelta = new Vector2(34f, 34f);
                Img(arrRt, "Icons/v4_icon_arrow_right_gold.png", Color.white, false, true).type = Image.Type.Simple;
            }

            return btn;
        }

        private static void EnsureLeagueBackdropAndSpotSprites()
        {
            // Clean vertical gradient backdrop with zero baked podium spotlights/sparkles so wide screens don't distort/shift effects.
            const int bw = 856;
            const int bh = 1852;
            var bgPixels = new Color[bw * bh];
            Color topCol = new Color32(7, 26, 51, 255);
            Color botCol = new Color32(13, 44, 82, 255);
            Color fadeTarget = new Color32(5, 19, 38, 255);

            for (int y = 0; y < bh; y++)
            {
                float yFromTop = bh - 1 - y;
                float baseT = bh > 1 ? yFromTop / (bh - 1) : 0f;
                Color rowCol = Color.Lerp(topCol, botCol, baseT);
                if (yFromTop >= 834f)
                {
                    float fadeT = Mathf.Clamp01((yFromTop - 834f) / (bh - 1f - 834f));
                    rowCol = Color.Lerp(rowCol, fadeTarget, 0.85f * fadeT);
                }
                rowCol.a = 1f;
                int rowStart = y * bw;
                for (int x = 0; x < bw; x++)
                    bgPixels[rowStart + x] = rowCol;
            }
            var bgTex = new Texture2D(bw, bh, TextureFormat.RGBA32, false);
            bgTex.SetPixels(bgPixels);
            bgTex.Apply(false, false);
            File.WriteAllBytes(ArtRoot + "Backdrops/v4_bg_league_arena.png", bgTex.EncodeToPNG());
            Object.DestroyImmediate(bgTex);

            WriteRadialSpotlightPng(ArtRoot + "Common/v4_league_spot_gold.png", 512, new Color32(255, 184, 48, 255), 0.36f);
            WriteRadialSpotlightPng(ArtRoot + "Common/v4_league_spot_silver.png", 512, new Color32(62, 200, 255, 255), 0.26f);
            WriteRadialSpotlightPng(ArtRoot + "Common/v4_league_spot_bronze.png", 512, new Color32(255, 136, 77, 255), 0.24f);
            WriteSparkleStarPng(ArtRoot + "Common/v4_league_sparkle.png", 64);
        }

        private static void WriteRadialSpotlightPng(string assetPath, int size, Color32 rgb, float peakAlpha)
        {
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            float rScale = 1f / half;
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f - half) * rScale;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) * rScale;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f)
                    {
                        pixels[y * size + x] = Color.clear;
                        continue;
                    }
                    float edge = Mathf.SmoothStep(1f, 0.72f, r);
                    float a = peakAlpha * Mathf.Exp(-r * r * 5.2f) * edge;
                    pixels[y * size + x] = new Color(rgb.r / 255f, rgb.g / 255f, rgb.b / 255f, a);
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteSparkleStarPng(string assetPath, int size)
        {
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            float inv = 1f / (half * 0.9f);
            for (int y = 0; y < size; y++)
            {
                float ny = Mathf.Abs((y + 0.5f - half) * inv);
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f - half) * inv);
                    float starVal = Mathf.Pow(nx + 0.0001f, 0.55f) + Mathf.Pow(ny + 0.0001f, 0.55f);
                    float coreA = 1f - Mathf.SmoothStep(0.76f, 0.92f, starVal);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float haloA = 0.28f * Mathf.Exp(-r * r * 4.5f) * Mathf.SmoothStep(1.1f, 0.55f, r);
                    float a = Mathf.Clamp01(Mathf.Max(coreA, haloA));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void BuildDragonLeagueContent(DragonLeagueTabView league)
        {
            var root = league.transform as RectTransform;
            ClearChildren(root);

            var bg = Stretch(Child(root, "Bg"));
            var bgImg = Img(bg, "Backdrops/v4_bg_league_arena.png", Color.white, true, false);
            bgImg.type = Image.Type.Simple;

            // Hero League Banner header (purple gradient + gold border, crest circle, tier dots OR Global status pill, countdown, i button)
            var banner = PlaceTop(Child(root, "LeagueBanner"), new Vector2(0f, -132f), new Vector2(786f, 202f));
            Img(banner, "Common/v4_league_banner.png", Color.white, false, false);

            var crest = PlaceLeft(Child(banner, "LeagueCrest"), new Vector2(92f, 0f), new Vector2(124f, 124f));
            Img(crest, "Common/v4_league_crest_circle.png", Color.white, false, true).type = Image.Type.Simple;
            Img(Place(Child(crest, "Trophy"), Vector2.zero, new Vector2(88f, 88f)), "Icons/v4_icon_trophy.png", Color.white, false, true);

            var titleTxt = TextTopLeft(banner, "Title", "LEGEND I", 46f, new Vector2(372f, -57f), new Vector2(384f, 64f), new Color32(255, 243, 190, 255), true);
            var subTxt = TextTopLeft(banner, "Subtitle", "Dragon Ascent League", 24f, new Vector2(372f, -103f), new Vector2(384f, 34f), new Color32(204, 201, 255, 255), false);

            var tierGroup = Stretch(Child(banner, "TierTrackGroup"));
            Img(PlaceBottomLeft(Child(tierGroup, "TierTrack"), new Vector2(304f, 44f), new Vector2(246f, 36f)), "Common/v4_league_tier_track.png", Color.white, false, true).type = Image.Type.Simple;
            TextBottomLeft(tierGroup, "TierLabel", "MAX TIER", 20f, new Vector2(506f, 44f), new Vector2(140f, 33f), new Color32(255, 227, 140, 255), false);

            var globalStatusPill = PlaceBottomLeft(Child(banner, "MyGlobalStatusPill"), new Vector2(349f, 46f), new Vector2(338f, 44f));
            Img(globalStatusPill, "Common/v4_league_timer_pill.png", Color.white, false, false);
            var globalStatusTxt = TextStretch(globalStatusPill, "StatusText", "Legend I  -  Rank #142", 22f, new Color32(255, 227, 140, 255), TextAlignmentOptions.Center, false);
            globalStatusPill.gameObject.SetActive(false);

            var timerPill = PlaceTopRight(Child(banner, "TimerPill"), new Vector2(-119f, -57f), new Vector2(176f, 53f));
            Img(timerPill, "Common/v4_league_timer_pill.png", Color.white, false, false);
            var dotImg = Img(PlaceLeft(Child(timerPill, "Dot"), new Vector2(26f, 0f), new Vector2(14f, 14f)), "Common/v4_solid_white_circle.png", new Color32(52, 232, 138, 255), false, true);
            dotImg.type = Image.Type.Simple;
            var timerTxt = Text(timerPill, "Label", "3d 14h", 24f, new Vector2(12f, 0f), new Vector2(118f, 48f), new Color32(255, 227, 140, 255), TextAlignmentOptions.Center, false);

            var infoBtn = Btn(banner, "InfoBtn", "Common/v4_league_info_btn.png", Vector2.zero, new Vector2(48f, 48f), "i", 25f);
            PlaceBottomRight(infoBtn.transform as RectTransform, new Vector2(-55f, 50f), new Vector2(48f, 48f));
            infoBtn.GetComponent<Image>().type = Image.Type.Simple;
            StyleText(infoBtn.transform.Find("Label").GetComponent<TMP_Text>(), 25f, new Color32(235, 242, 255, 255), false, TextAlignmentOptions.Center);

            // Mode switcher (centered dark track + orange-gold active tab)
            var modeRow = PlaceTop(Child(root, "ModeSwitcher"), new Vector2(0f, -281f), new Vector2(527f, 62f));
            Img(modeRow, "Sanctuary/v4_sanctuary_tab_track.png", Color.white, false, false);
            var mHlg = Get<HorizontalLayoutGroup>(modeRow.gameObject);
            mHlg.padding = new RectOffset(7, 7, 6, 6);
            mHlg.spacing = 7f;
            mHlg.childControlWidth = mHlg.childControlHeight = true;
            mHlg.childForceExpandWidth = mHlg.childForceExpandHeight = true;

            Sprite activeModeSpr = Spr("Sanctuary/v4_tab_active_orange.png");
            var lBtn = Btn(modeRow, "LeagueBtn", "Sanctuary/v4_tab_active_orange.png", Vector2.zero, Vector2.zero, "League", 25f);
            var lBg = lBtn.GetComponent<Image>();
            lBg.color = Color.white;
            lBg.pixelsPerUnitMultiplier = 1.6f;
            var lLbl = lBtn.transform.Find("Label").GetComponent<TMP_Text>();
            StyleText(lLbl, 25f, Color.white, outline: false, TextAlignmentOptions.Center);

            var gBtn = Btn(modeRow, "GlobalBtn", "Sanctuary/v4_tab_active_orange.png", Vector2.zero, Vector2.zero, "Global", 25f);
            var gBg = gBtn.GetComponent<Image>();
            gBg.color = new Color(1f, 1f, 1f, 0f);
            gBg.pixelsPerUnitMultiplier = 1.6f;
            var gLbl = gBtn.transform.Find("Label").GetComponent<TMP_Text>();
            StyleText(gLbl, 25f, new Color32(174, 215, 247, 255), outline: false, TextAlignmentOptions.Center);

            // Top 3 Stepped Podiums + Circular Metallic Medallions (bottom baseline at y=760 from top)
            var podiumRow = PlaceTop(Child(root, "PodiumGroup"), new Vector2(0f, -540f), new Vector2(856f, 440f));

            // Podium spotlight glows & sparkles anchored inside PodiumGroup (independent of stretched Arena Bg)
            var podiumEffects = Stretch(Child(podiumRow, "PodiumEffects"));
            void AddSpot(string sName, Vector2 sPos, Vector2 sSize, string sPath)
            {
                var sImg = Img(Place(Child(podiumEffects, sName), sPos, sSize), sPath, Color.white, false, false);
                sImg.type = Image.Type.Simple;
                sImg.preserveAspect = true;
                sImg.raycastTarget = false;
            }
            AddSpot("SpotSilver_2", new Vector2(-270f, 48f), new Vector2(483f, 461f), "Common/v4_league_spot_silver.png");
            AddSpot("SpotBronze_3", new Vector2(270f, 31f), new Vector2(483f, 461f), "Common/v4_league_spot_bronze.png");
            AddSpot("SpotGold_1", new Vector2(0f, 101f), new Vector2(626f, 604f), "Common/v4_league_spot_gold.png");

            (Vector2 pos, float sz, Color32 col)[] sparkSpecs =
            {
                (new Vector2(-346f, 190f), 18f, new Color32(255, 232, 158, 230)),
                (new Vector2(-164f, 205f), 14f, new Color32(140, 231, 255, 199)),
                (new Vector2(-92f, 178f), 16f, new Color32(255, 227, 128, 220)),
                (new Vector2(101f, 187f), 16f, new Color32(255, 227, 128, 220)),
                (new Vector2(188f, 210f), 14f, new Color32(255, 232, 158, 220)),
                (new Vector2(361f, 172f), 18f, new Color32(255, 196, 148, 199)),
            };
            for (int si = 0; si < sparkSpecs.Length; si++)
            {
                var sp = sparkSpecs[si];
                var spImg = Img(Place(Child(podiumEffects, $"ArenaSpark_{si}"), sp.pos, new Vector2(sp.sz, sp.sz)),
                    "Common/v4_league_sparkle.png", sp.col, false, true);
                spImg.type = Image.Type.Simple;
                spImg.raycastTarget = false;
            }

            var podNames = new Object[3];
            var podScores = new Object[3];
            var podPrizes = new Object[3];
            var podAvatars = new Object[3];

            BuildPodiumCard(podiumRow, "Podium_2", new Vector2(-270f, 112f), new Vector2(246f, 224f),
                "Common/v4_league_podium_2.png", "Common/v4_league_medallion_2.png", "Common/v4_league_medal_2.png",
                "Common/v4_league_prize_tray_2.png", "Shop/v4_shop_gems_md.png",
                new Color32(184, 227, 255, 255), "2", false, _avatars[2], "MinhKoi", "4,820", "800",
                out var n2, out var s2, out var p2, out var a2);
            BuildPodiumCard(podiumRow, "Podium_3", new Vector2(270f, 103f), new Vector2(246f, 206f),
                "Common/v4_league_podium_3.png", "Common/v4_league_medallion_3.png", "Common/v4_league_medal_3.png",
                "Common/v4_league_prize_tray_3.png", "Shop/v4_shop_gems_sm.png",
                new Color32(255, 215, 178, 255), "3", false, _avatars[3], "AquaZen", "4,590", "500",
                out var n3, out var s3, out var p3, out var a3);
            BuildPodiumCard(podiumRow, "Podium_1", new Vector2(0f, 129.5f), new Vector2(268f, 259f),
                "Common/v4_league_podium_1.png", "Common/v4_league_medallion_1.png", "Common/v4_league_medal_1.png",
                "Common/v4_league_prize_tray_1.png", "Shop/v4_shop_gems_lg.png",
                new Color32(255, 228, 122, 255), "1", true, _avatars[1], "DragonMaster", "5,410", "1,500",
                out var n1, out var s1, out var p1, out var a1);

            podNames[0] = n1; podNames[1] = n2; podNames[2] = n3;
            podScores[0] = s1; podScores[1] = s2; podScores[2] = s3;
            podPrizes[0] = p1; podPrizes[1] = p2; podPrizes[2] = p3;
            podAvatars[0] = a1; podAvatars[1] = a2; podAvatars[2] = a3;

            // Section Header ("TOP 50 PLAYERS" / "TOP 100 GLOBAL")
            var topHeaderRt = PlaceTop(Child(root, "TopNHeaderBar"), new Vector2(0f, -792f), new Vector2(786f, 44f));
            var topNHeaderTxt = Text(topHeaderRt, "Title", "TOP 50 PLAYERS", 24f, new Vector2(4f, 0f), new Vector2(778f, 40f),
                new Color32(140, 203, 255, 255), TextAlignmentOptions.Left, false);

            // Scrollable Rank List (#4 .. #50 or #4 .. #100) — NO PromotionDivider, NO PromotingBadge
            var scrollRt = Stretch(Child(root, "RankScrollView"), 0f, 184f, 0f, 824f);
            var scrollRect = Get<ScrollRect>(scrollRt.gameObject);
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.inertia = true;
            scrollRect.scrollSensitivity = 35f;

            var viewportRt = Stretch(Child(scrollRt, "Viewport"));
            Get<RectMask2D>(viewportRt.gameObject);
            var vpImg = Get<Image>(viewportRt.gameObject);
            vpImg.color = new Color(1f, 1f, 1f, 0f);
            vpImg.raycastTarget = true;
            scrollRect.viewport = viewportRt;

            var contentRt = Child(viewportRt, "Content");
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);
            scrollRect.content = contentRt;

            var vlg = Get<VerticalLayoutGroup>(contentRt.gameObject);
            vlg.padding = new RectOffset(35, 35, 0, 160);
            vlg.spacing = 13f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = Get<ContentSizeFitter>(contentRt.gameObject);
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Sprite regSpr = Spr("Common/v4_league_row.png");
            Sprite dimSpr = Spr("Common/v4_league_row_dim.png");
            Sprite youSpr = Spr("Common/v4_league_row_you.png");
            Sprite pillNormSpr = Spr("Common/v4_league_score_pill.png");
            Sprite pillYouSpr = Spr("Common/v4_league_score_pill_you.png");
            Sprite rivalAvFrameSpr = Spr("Common/v4_league_avatar_rival.png");
            Sprite youAvFrameSpr = Spr("Common/v4_avatar_frame_gold.png");

            RectTransform CreateLeaderboardRow(string goName, bool isYou, bool isDim, int rankNum, string pName, string prizeStr, string scoreStr, int avIdx)
            {
                float rowH = isYou ? 140f : 132f;
                var rowRt = Child(contentRt, goName);
                rowRt.sizeDelta = new Vector2(0f, rowH);
                var rLe = Get<LayoutElement>(rowRt.gameObject);
                rLe.preferredHeight = rowH;

                var rowBg = Get<Image>(rowRt.gameObject);
                rowBg.sprite = isYou ? youSpr : (isDim ? dimSpr : regSpr);
                rowBg.type = Image.Type.Sliced;
                rowBg.pixelsPerUnitMultiplier = 1.55f;

                Color rankCol = isYou
                    ? new Color32(69, 28, 0, 255)
                    : (isDim ? new Color32(127, 162, 199, 255) : new Color32(174, 224, 255, 255));
                Color nameCol = isYou
                    ? new Color32(43, 16, 0, 255)
                    : (isDim ? new Color32(206, 226, 247, 255) : Color.white);
                Color prizeCol = isYou ? new Color32(74, 30, 0, 255) : new Color32(255, 217, 89, 255);
                Color scoreCol = isYou
                    ? new Color32(255, 245, 196, 255)
                    : (isDim ? new Color32(190, 214, 240, 255) : Color.white);

                var rk = TextLeft(rowRt, "Rank", rankNum.ToString(), isYou ? 40f : 35f, new Vector2(52f, 0f), new Vector2(64f, 64f), rankCol, false);
                StyleText(rk, isYou ? 40f : 35f, rankCol, false, TextAlignmentOptions.Center);

                float avSz = isYou ? 97f : 88f;
                var avFrame = PlaceLeft(Child(rowRt, "AvatarFrame"), new Vector2(142f, 0f), new Vector2(avSz, avSz));
                Img(avFrame, isYou ? "Common/v4_avatar_frame_gold.png" : "Common/v4_league_avatar_rival.png", Color.white, false, false);
                Img(Stretch(Child(avFrame, "Portrait"), 8f, 8f, 8f, 8f), $"Avatars/v4_avatar_{avIdx}.png", Color.white, false, true);

                var nameRow = PlaceLeft(Child(rowRt, "NameRow"), new Vector2(362f, 24f), new Vector2(340f, 40f));
                var nrHlg = Get<HorizontalLayoutGroup>(nameRow.gameObject);
                nrHlg.spacing = 10f;
                nrHlg.childAlignment = TextAnchor.MiddleLeft;
                nrHlg.childControlWidth = false;
                nrHlg.childControlHeight = false;

                var youBdg = Place(Child(nameRow, "YouBadge"), Vector2.zero, new Vector2(70f, 35f));
                Img(youBdg, "Common/v4_league_you_badge.png", Color.white, false, false);
                TextStretch(youBdg, "Label", "YOU", 20f, new Color32(255, 232, 133, 255), TextAlignmentOptions.Center, false);
                youBdg.gameObject.SetActive(isYou);

                Text(nameRow, "Name", pName, isYou ? 31f : 30f, Vector2.zero, new Vector2(260f, 40f), nameCol, TextAlignmentOptions.Left, false);

                Img(PlaceLeft(Child(rowRt, "RowGemIcon"), new Vector2(216f, -26f), new Vector2(26f, 30f)), "Icons/v4_icon_gem_coin.png", Color.white, false, true);
                TextLeft(rowRt, "Prize", prizeStr, 24.5f, new Vector2(280f, -26f), new Vector2(96f, 34f), prizeCol, false);

                var scorePill = PlaceRight(Child(rowRt, "ScorePill"), new Vector2(-120f, 0f), new Vector2(isYou ? 184f : 180f, isYou ? 61f : 57f));
                Img(scorePill, isYou ? "Common/v4_league_score_pill_you.png" : "Common/v4_league_score_pill.png", Color.white, false, false);
                Img(PlaceLeft(Child(scorePill, "Star"), new Vector2(28f, 0f), new Vector2(26f, 26f)), "Icons/v4_star_gold.png", Color.white, false, true);
                Text(scorePill, "Score", scoreStr, isYou ? 27f : 26f, new Vector2(15f, 0f), new Vector2(118f, 44f), scoreCol, TextAlignmentOptions.Center, false);

                return rowRt;
            }

            // Pooled RowTemplate (inactive)
            var rowTemplateRt = CreateLeaderboardRow("RowTemplate", false, false, 4, "Player", "+100", "4,000", 1);
            rowTemplateRt.gameObject.SetActive(false);

            // Preview rows (#4 .. #9 matching Figma 15)
            string[] defNames = { "KoiWhisperer", "Sperush_VN", "LotusBlade", "RiverSpirit", "GemKeeper", "StarFin" };
            string[] defPrizes = { "+350", "+300", "+150", "+100", "+100", "+100" };
            string[] defScores = { "4,340", "4,120", "3,980", "3,750", "3,510", "3,390" };
            int[] defAvatarIdx = { 4, 0, 5, 6, 1, 2 };
            for (int i = 0; i < defNames.Length; i++)
            {
                bool isYou = i == 1;
                bool isDim = i >= 2;
                CreateLeaderboardRow($"Row_{i}", isYou, isDim, i + 4, defNames[i], defPrizes[i], defScores[i], defAvatarIdx[i]);
            }

            // Bottom scroll fade overlay (sits right above TabBar or PinnedMyRankDock)
            var fadeRt = PlaceBottom(Child(root, "ListBottomScrollFade"), new Vector2(0f, 184f), new Vector2(856f, 228f));
            fadeRt.anchorMin = new Vector2(0f, 0f);
            fadeRt.anchorMax = new Vector2(1f, 0f);
            fadeRt.pivot = new Vector2(0.5f, 0f);
            fadeRt.anchoredPosition = new Vector2(0f, 184f);
            fadeRt.sizeDelta = new Vector2(0f, 228f);
            var fadeImg = Img(fadeRt, "Common/v4_league_scroll_fade.png", Color.white, false, false);
            fadeImg.type = Image.Type.Simple;
            fadeImg.raycastTarget = false;

            // Floating CHALLENGE -> CTA over bottom fade (hidden when PinnedMyRankDock is shown)
            var playChalFloatingBtn = CreateChallengeGoldPillButton(root, "PlayChallengeDockBtn",
                new Vector2(0f, 259f), new Vector2(419f, 114f), "CHALLENGE", 37f, showArrowIcon: true);

            // Pinned Outside-Top-100 Player Dock (Figma 20: 316px tall with MyRankCard + CHALLENGE -> CTA)
            var dockRt = PlaceBottom(Child(root, "PinnedMyRankDock"), new Vector2(0f, 184f), new Vector2(856f, 316f));
            dockRt.anchorMin = new Vector2(0f, 0f);
            dockRt.anchorMax = new Vector2(1f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = new Vector2(0f, 184f);
            dockRt.sizeDelta = new Vector2(0f, 316f);

            var dockBgTray = Stretch(Child(dockRt, "DockBgTray"));
            var dockTrayImg = Img(dockBgTray, null, new Color32(6, 21, 43, 245), false, false);
            dockTrayImg.raycastTarget = true;

            var dockDivRt = PlaceTop(Child(dockRt, "DockTopDivider"), Vector2.zero, new Vector2(856f, 5f));
            dockDivRt.anchorMin = new Vector2(0f, 1f);
            dockDivRt.anchorMax = new Vector2(1f, 1f);
            dockDivRt.pivot = new Vector2(0.5f, 1f);
            dockDivRt.anchoredPosition = Vector2.zero;
            dockDivRt.sizeDelta = new Vector2(0f, 5f);
            Img(dockDivRt, "Common/v4_league_dock_divider.png", Color.white, false, false).type = Image.Type.Simple;

            var myCardRt = PlaceTop(Child(dockRt, "MyRankCard_Outside"), new Vector2(0f, -96f), new Vector2(786f, 140f));
            var myCardBg = Img(myCardRt, "Common/v4_league_row_you.png", Color.white, false, false);
            myCardBg.pixelsPerUnitMultiplier = 1.55f;

            var rankBadgeRt = PlaceLeft(Child(myCardRt, "MyRankBadge"), new Vector2(74.6f, 0f), new Vector2(106f, 66f));
            Img(rankBadgeRt, "Common/v4_league_rank_badge.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.5f;
            var pinnedRankTxt = TextStretch(rankBadgeRt, "RankBadgeText", "#142", 33f, new Color32(255, 242, 178, 255), TextAlignmentOptions.Center, false);

            var myAvRt = PlaceLeft(Child(myCardRt, "MyAvatar"), new Vector2(186.5f, 0f), new Vector2(92f, 92f));
            Img(myAvRt, "Common/v4_edit_frame_slot_idle.png", Color.white, false, false).type = Image.Type.Simple;
            var pinnedAvImg = Img(Stretch(Child(myAvRt, "Portrait"), 12f, 12f, 12f, 12f), "Avatars/v4_avatar_0.png", Color.white, false, true);
            var pinnedAvFrame = Img(Stretch(Child(myAvRt, "FrameOverlay")), "Frames/v4_avatar_frame_0_classic_gold.png", Color.white, false, true);

            var pYouBdg = PlaceLeft(Child(myCardRt, "YouBadge"), new Vector2(285f, 26f), new Vector2(70f, 33f));
            Img(pYouBdg, "Common/v4_league_you_badge.png", Color.white, false, false);
            TextStretch(pYouBdg, "Label", "YOU", 20f, new Color32(255, 232, 133, 255), TextAlignmentOptions.Center, false);

            var pinnedNameTxt = TextLeft(myCardRt, "MyName", "Sperush_VN", 30f, new Vector2(447f, 26f), new Vector2(236f, 42f), new Color32(43, 16, 0, 255), false);

            var gapPillRt = PlaceLeft(Child(myCardRt, "GapHintPill"), new Vector2(395f, -25f), new Vector2(290f, 42f));
            Img(gapPillRt, "Common/v4_league_gap_pill.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.5f;
            var gapHlg = Get<HorizontalLayoutGroup>(gapPillRt.gameObject);
            gapHlg.padding = new RectOffset(14, 14, 0, 0);
            gapHlg.spacing = 7f;
            gapHlg.childAlignment = TextAnchor.MiddleCenter;
            gapHlg.childControlWidth = false;
            gapHlg.childControlHeight = false;

            var upArrowRt = Child(gapPillRt, "UpArrowIcon");
            upArrowRt.sizeDelta = new Vector2(20f, 20f);
            Img(upArrowRt, "Common/v4_league_up_arrow.png", Color.white, false, true).type = Image.Type.Simple;

            var gapDeltaTxt = Text(gapPillRt, "GapDeltaText", "+480", 23f, Vector2.zero, new Vector2(56f, 36f), Color.white, TextAlignmentOptions.Center, false);
            gapDeltaTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var dCsf = Get<ContentSizeFitter>(gapDeltaTxt.gameObject);
            dCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var gapStarRt = Child(gapPillRt, "GapStarIcon");
            gapStarRt.sizeDelta = new Vector2(24f, 24f);
            Img(gapStarRt, "Icons/v4_star_gold.png", Color.white, false, true).type = Image.Type.Simple;

            var gapTargetTxt = Text(gapPillRt, "GapTargetText", "to Top 100", 22f, Vector2.zero, new Vector2(110f, 36f), new Color32(255, 232, 163, 255), TextAlignmentOptions.Left, false);
            gapTargetTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var tCsf = Get<ContentSizeFitter>(gapTargetTxt.gameObject);
            tCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var myScorePill = PlaceRight(Child(myCardRt, "MyScorePill"), new Vector2(-117.4f, 0f), new Vector2(184f, 61f));
            Img(myScorePill, "Common/v4_league_score_pill_you.png", Color.white, false, false);
            Img(PlaceLeft(Child(myScorePill, "Star"), new Vector2(28f, 0f), new Vector2(26f, 26f)), "Icons/v4_star_gold.png", Color.white, false, true);
            var pinnedScoreTxt = Text(myScorePill, "MyScoreVal", "2,640", 27f, new Vector2(15f, 0f), new Vector2(118f, 44f), new Color32(255, 245, 196, 255), TextAlignmentOptions.Center, false);

            var playChalPinnedBtn = CreateChallengeGoldPillButton(dockRt, "PlayChallengeDockBtn_Outside",
                new Vector2(0f, 68f), new Vector2(419f, 114f), "CHALLENGE", 37f, showArrowIcon: true);

            dockRt.gameObject.SetActive(false);

            var so = new SerializedObject(league);
            SetProp(so, "leagueTitleText", titleTxt);
            SetProp(so, "leagueSubtitleText", subTxt);
            SetProp(so, "seasonTimerText", timerTxt);
            SetProp(so, "infoButton", infoBtn);
            SetProp(so, "tierTrackGroup", tierGroup.gameObject);
            SetProp(so, "globalStatusPill", globalStatusPill.gameObject);
            SetProp(so, "globalStatusText", globalStatusTxt);
            SetProp(so, "leagueModeBtn", lBtn);
            SetProp(so, "globalModeBtn", gBtn);
            SetProp(so, "leagueModeBg", lBg);
            SetProp(so, "globalModeBg", gBg);
            SetProp(so, "leagueModeLabel", lLbl);
            SetProp(so, "globalModeLabel", gLbl);
            SetProp(so, "activeModeTabSprite", activeModeSpr);
            SetObjectArray(so, "podiumNames", podNames);
            SetObjectArray(so, "podiumScores", podScores);
            SetObjectArray(so, "podiumPrizes", podPrizes);
            SetObjectArray(so, "podiumAvatars", podAvatars);
            SetProp(so, "topNHeaderText", topNHeaderTxt);
            SetProp(so, "rankScrollRect", scrollRect);
            SetProp(so, "rankScrollViewport", viewportRt);
            SetProp(so, "rankListContent", contentRt);
            SetProp(so, "rowTemplate", rowTemplateRt.gameObject);
            SetProp(so, "listBottomScrollFade", fadeRt);
            SetProp(so, "pinnedMyRankDock", dockRt.gameObject);
            SetProp(so, "pinnedRankBadgeText", pinnedRankTxt);
            SetProp(so, "pinnedAvatarImage", pinnedAvImg);
            SetProp(so, "pinnedNameText", pinnedNameTxt);
            SetProp(so, "pinnedScoreText", pinnedScoreTxt);
            SetProp(so, "pinnedGapDeltaText", gapDeltaTxt);
            SetProp(so, "pinnedGapTargetText", gapTargetTxt);
            SetProp(so, "playChallengeFloatingBtn", playChalFloatingBtn);
            SetProp(so, "playChallengePinnedBtn", playChalPinnedBtn);
            SetProp(so, "homeScreen", league.GetComponentInParent<HomeScreen>(true));
            SetObjectArray(so, "avatarSprites", _avatars);
            SetProp(so, "regularRowSprite", regSpr);
            SetProp(so, "dimRowSprite", dimSpr);
            SetProp(so, "youRowSprite", youSpr);
            SetProp(so, "scorePillNormalSprite", pillNormSpr);
            SetProp(so, "scorePillYouSprite", pillYouSpr);
            SetProp(so, "rivalAvatarFrameSprite", rivalAvFrameSpr);
            SetProp(so, "youAvatarFrameSprite", youAvFrameSpr);
            SetObjectArray(so, "avatarFrameSprites", _avatarFrames);
            SetProp(so, "pinnedAvatarFrameImage", pinnedAvFrame);
            so.ApplyModifiedPropertiesWithoutUndo();
            ApplyLeagueResponsiveLayout(league);
        }

        private static void BuildPodiumCard(
            RectTransform parent,
            string name,
            Vector2 pos,
            Vector2 size,
            string bgSprite,
            string medRingSprite,
            string rankMedalSprite,
            string prizeTraySprite,
            string prizeArtSprite,
            Color scoreColor,
            string rankText,
            bool hasCrown,
            Sprite avatarSpr,
            string playerName,
            string scoreStr,
            string prizeStr,
            out TMP_Text nameTxt,
            out TMP_Text scoreTxt,
            out TMP_Text prizeTxt,
            out Image avatarImg)
        {
            var rt = PlaceBottom(Child(parent, name), pos, size);
            var podBg = Img(rt, bgSprite, Color.white, false, false);
            podBg.type = Image.Type.Simple;

            // Floating circular metallic medallion overlapping pillar top seam
            float medSize = hasCrown ? 128f : 110f;
            var avMed = PlaceTop(Child(rt, "AvatarMedallion"), new Vector2(0f, medSize * 0.44f), new Vector2(medSize, medSize));
            float inset = hasCrown ? 12f : 10f;
            var maskRt = Stretch(Child(avMed, "Mask"), inset, inset, inset, inset);
            var maskImg = Img(maskRt, "Common/v4_solid_white_circle.png", Color.white, false, false);
            maskImg.type = Image.Type.Simple;
            var mask = Get<Mask>(maskRt.gameObject);
            mask.showMaskGraphic = false;
            avatarImg = Img(Stretch(Child(maskRt, "Portrait")), null, Color.white, false, true);
            avatarImg.sprite = avatarSpr;

            Img(Stretch(Child(avMed, "Rim")), medRingSprite, Color.white, false, true).type = Image.Type.Simple;

            var rkMedalSize = hasCrown ? 48f : 44f;
            var rkMedal = PlaceBottom(Child(avMed, "RankMedal"), new Vector2(0f, -2f), new Vector2(rkMedalSize, rkMedalSize));
            Img(rkMedal, rankMedalSprite, Color.white, false, true).type = Image.Type.Simple;
            TextStretch(rkMedal, "Label", rankText, hasCrown ? 26f : 24f, new Color32(38, 20, 0, 255), TextAlignmentOptions.Center, false);

            if (hasCrown)
            {
                Img(PlaceTop(Child(avMed, "Crown"), new Vector2(0f, 22f), new Vector2(62f, 62f)), "Icons/v4_icon_crown.png", Color.white, false, true);
            }

            float nameY = hasCrown ? -56f : -50f;
            float scoreY = hasCrown ? -96f : -88f;
            float trayY = hasCrown ? 62f : 50f;
            float trayH = hasCrown ? 96f : (rankText == "2" ? 81f : 75f);

            nameTxt = TextTop(rt, "Name", playerName, hasCrown ? 26f : 24.5f, new Vector2(0f, nameY), new Vector2(size.x - 16f, 36f), Color.white, TextAlignmentOptions.Center, false);
            Img(PlaceTop(Child(rt, "Star"), new Vector2(-46f, scoreY), new Vector2(26f, 26f)), "Icons/v4_star_gold.png", Color.white, false, true);
            scoreTxt = TextTop(rt, "Score", scoreStr, hasCrown ? 27f : 25f, new Vector2(18f, scoreY), new Vector2(130f, 34f), scoreColor, TextAlignmentOptions.Center, false);

            var tray = PlaceBottom(Child(rt, "PrizeTray"), new Vector2(0f, trayY), new Vector2(size.x - 42f, trayH));
            Img(tray, prizeTraySprite, Color.white, false, false);
            float iconSz = hasCrown ? 62f : 54f;
            Img(PlaceLeft(Child(tray, "PrizeIcon"), new Vector2(iconSz * 0.5f + 16f, 0f), new Vector2(iconSz, iconSz)), prizeArtSprite, Color.white, false, true);
            prizeTxt = TextRight(tray, "Prize", prizeStr, hasCrown ? 28.5f : 25f, new Vector2(-72f, 0f), new Vector2(114f, trayH), new Color32(255, 224, 102, 255), false);
        }

        // ─────────────────────────── 5-Tab Bottom Bar ───────────────────────────

        private static TabBar BuildFiveTabBar(
            RectTransform homeRt,
            GameObject shopObj,
            GameObject mapObj,
            GameObject lobbyObj,
            GameObject sanctuaryObj,
            GameObject leagueObj)
        {
            var barRt = PlaceBottom(Child(homeRt, "TabBar"), Vector2.zero, new Vector2(856f, 184f));
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.anchoredPosition = Vector2.zero;
            barRt.sizeDelta = new Vector2(0f, 184f);

            // Dock background with 22px bleed for top/side shadow margin in v4_tab_dock_bg.png
            var dockBg = Stretch(Child(barRt, "DockBg"), -22f, -22f, -22f, 0f);
            Img(dockBg, "Icons/v4_tab_dock_bg.png", Color.white, true, false).pixelsPerUnitMultiplier = 1.35f;

            var divImgs = BuildOrUpdateTabDividers(barRt);

            var tabsContainer = Stretch(Child(barRt, "TabsContainer"), 12f, 0f, 12f, 0f);
            var hlg = Get<HorizontalLayoutGroup>(tabsContainer.gameObject);
            hlg.childAlignment = TextAnchor.LowerCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            var specs = new (string id, string goName, string label, string icon, GameObject content)[]
            {
                ("Shop", "TabShop", "Shop", "Icons/v4_icon_shop.png", shopObj),
                ("Map", "TabMap", "Map", "Icons/v4_icon_map.png", mapObj),
                ("Home", "TabHome", "Home", "Icons/v4_icon_home_house.png", lobbyObj),
                ("KoiDex", "TabKoiDex", "Collection", "Icons/v4_icon_koidex.png", sanctuaryObj),
                ("League", "TabLeague", "League", "Icons/v4_icon_trophy.png", leagueObj),
            };

            var items = new List<Object>();
            foreach (var sp in specs)
            {
                var tRt = Child(tabsContainer, sp.goName);
                var hit = Get<Image>(tRt.gameObject);
                hit.color = new Color(1f, 1f, 1f, 0f);
                hit.raycastTarget = true;
                var btn = Get<Button>(tRt.gameObject);
                btn.targetGraphic = hit;
                Get<UIButtonFx>(tRt.gameObject);

                var arch = Child(tRt, "Selected");
                arch.anchorMin = new Vector2(0f, 0f);
                arch.anchorMax = new Vector2(1f, 0f);
                arch.pivot = new Vector2(0.5f, 0.5f);
                arch.offsetMin = new Vector2(-16.55f, -148.85f);
                arch.offsetMax = new Vector2(16.55f, 215.01f);
                var archImg = Img(arch, "Icons/v4_tab_active_arch.png", Color.white, false, false);
                archImg.type = Image.Type.Sliced;
                archImg.pixelsPerUnitMultiplier = 1.45f;

                var iconRt = Place(Child(tRt, "Icon"), new Vector2(0f, 14f), new Vector2(96f, 96f));
                Img(iconRt, sp.icon, Color.white, false, true);

                var badgeRt = PlaceTopRight(Child(iconRt, "Badge"), new Vector2(-6f, -6f), new Vector2(40f, 40f));
                Img(badgeRt, "Icons/v4_alert_badge_red.png", Color.white, false, true);
                Get<RedDot>(badgeRt.gameObject);
                badgeRt.gameObject.SetActive(false);

                var lbl = Text(tRt, "Label", sp.label, 24f, new Vector2(0f, -56f), new Vector2(150f, 36f), Color.white, TextAlignmentOptions.Center, true);

                var item = Get<TabBarItem>(tRt.gameObject);
                var iso = new SerializedObject(item);
                iso.FindProperty("tabId").stringValue = sp.id;
                SetProp(iso, "button", btn);
                SetProp(iso, "iconTransform", iconRt);
                SetProp(iso, "textTransform", lbl.rectTransform);
                SetProp(iso, "textLabel", lbl);
                SetProp(iso, "selectedIndicator", arch.gameObject);
                SetProp(iso, "content", sp.content);
                iso.FindProperty("isLocked").boolValue = false;
                SetProp(iso, "badge", badgeRt.gameObject);
                iso.FindProperty("selectedIconScale").vector3Value = new Vector3(1.16f, 1.16f, 1f);
                iso.FindProperty("selectedIconPosY").floatValue = 26f;
                iso.FindProperty("unselectedIconScale").vector3Value = Vector3.one * 0.94f;
                iso.FindProperty("unselectedIconPosY").floatValue = 14f;
                iso.FindProperty("selectedTextScale").vector3Value = new Vector3(1.06f, 1.06f, 1f);
                iso.FindProperty("selectedTextPosY").floatValue = -56f;
                iso.FindProperty("unselectedTextScale").vector3Value = Vector3.one;
                iso.FindProperty("unselectedTextPosY").floatValue = -56f;
                iso.FindProperty("changeTextColor").boolValue = true;
                iso.FindProperty("selectedTextColor").colorValue = Color.white;
                iso.FindProperty("unselectedTextColor").colorValue = TabUnselectedTint;
                iso.ApplyModifiedPropertiesWithoutUndo();

                item.SetSelected(sp.id == "Home", instant: true);
                items.Add(item);
            }

            var bar = Get<TabBar>(barRt.gameObject);
            var bso = new SerializedObject(bar);
            SetObjectArray(bso, "tabs", items);
            SetObjectArray(bso, "tabDividers", divImgs);
            bso.FindProperty("defaultTabId").stringValue = "Home";
            bso.FindProperty("autoFindTabs").boolValue = false;
            bso.ApplyModifiedPropertiesWithoutUndo();
            bar.SyncDividersForActiveTab(2);
            return bar;
        }

        private static List<Object> BuildOrUpdateTabDividers(RectTransform barRt)
        {
            var divRoot = Stretch(Child(barRt, "Dividers"), 12f, 0f, 12f, 0f);
            divRoot.SetSiblingIndex(1); // Directly above DockBg, behind ActiveArch / TabsContainer

            var divColor = new Color(1f, 1f, 1f, 0.14f);
            var list = new List<Object>(4);
            for (int i = 1; i <= 4; i++)
            {
                float xAnchor = i * 0.2f;
                var dRt = Child(divRoot, $"Divider_{i}");
                dRt.anchorMin = new Vector2(xAnchor, 0f);
                dRt.anchorMax = new Vector2(xAnchor, 0f);
                dRt.pivot = new Vector2(0.5f, 0f);
                dRt.anchoredPosition = new Vector2(0f, 30f);
                dRt.sizeDelta = new Vector2(2.5f, 100f);

                var dImg = Img(dRt, "Common/v4_white_pixel.png", divColor, false, false);
                dImg.type = Image.Type.Simple;
                list.Add(dImg);
            }
            return list;
        }

        [MenuItem("CarpFlow/Patch 5-Tab Dividers in Main V4 Scene")]
        public static void PatchFiveTabDividersInMainScene()
        {
            if (EditorApplication.isPlaying) return;
            var scene = string.Equals(SceneManager.GetActiveScene().path.Replace('\\', '/'), V4MainPath, StringComparison.OrdinalIgnoreCase)
                ? SceneManager.GetActiveScene()
                : EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);

            var home = Object.FindFirstObjectByType<HomeScreen>(FindObjectsInactive.Include);
            var tabBar = home != null ? home.GetComponentInChildren<TabBar>(true) : null;
            if (tabBar == null)
            {
                Debug.LogError("[V4Builder] TabBar not found in CarpFlow_Main_V4.");
                return;
            }

            var barRt = tabBar.transform as RectTransform;
            var divImgs = BuildOrUpdateTabDividers(barRt);

            var bso = new SerializedObject(tabBar);
            SetObjectArray(bso, "tabDividers", divImgs);
            bso.ApplyModifiedPropertiesWithoutUndo();

            tabBar.SyncDividersForActiveTab();
            EditorUtility.SetDirty(tabBar);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[V4Builder] Patched TabBar/Dividers (Divider_1..Divider_4) in CarpFlow_Main_V4.");
        }

        // ─────────────────────────── GameHUD V4 ───────────────────────────

        private static void BuildGameHud(RectTransform root)
        {
            var hud = root.GetComponentInChildren<GameHUD>(true);
            if (hud == null) return;
            var hudRt = Stretch(hud.transform as RectTransform);

            // Preserve external/VFX references
            var hso = new SerializedObject(hud);
            var capSlider = hso.FindProperty("capacitySlider")?.objectReferenceValue;
            var capText = hso.FindProperty("capacityText")?.objectReferenceValue;
            var boosterOverlay = hso.FindProperty("boosterOverlay")?.objectReferenceValue;
            var comboFx = hso.FindProperty("comboChainFx")?.objectReferenceValue as DragonComboChainFx;
            var notiObj = hso.FindProperty("_boosterNotiObj")?.objectReferenceValue;
            var notiImg = hso.FindProperty("_boosterNotiImage")?.objectReferenceValue;
            var notiCg = hso.FindProperty("_boosterNotiCg")?.objectReferenceValue;

            var oldPanelsProp = hso.FindProperty("useBoosterPanels");
            var preservedPanels = new Sprite[oldPanelsProp != null ? oldPanelsProp.arraySize : 0];
            for (int i = 0; i < preservedPanels.Length; i++)
                preservedPanels[i] = oldPanelsProp.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;

            // Remove only TopScrim, TopLayout, Image (bottom dock), BottomLayout so DragonComboChainFx & anything else remains intact
            DestroyImmediateIfExists(hudRt.Find("TopScrim"));
            DestroyImmediateIfExists(hudRt.Find("TopLayout"));
            DestroyImmediateIfExists(hudRt.Find("Image"));
            DestroyImmediateIfExists(hudRt.Find("BottomLayout"));

            // 1. TopScrim full-bleed under GameHUD (never shifted by SafeArea inset) + TopLayout nav bar
            var hudScrim = Anchor(Child(hudRt, "TopScrim"), 0f, 1f, 0.5f, 1f, Vector2.zero, new Vector2(0f, 260f));
            hudScrim.anchorMax = new Vector2(1f, 1f);
            var scrimImg = Img(hudScrim, "Common/v4_map_scrim_top.png", Color.white, false, false);
            scrimImg.type = Image.Type.Simple;
            scrimImg.raycastTarget = false;
            hudScrim.SetAsFirstSibling();

            var topRt = PlaceTop(Child(hudRt, "TopLayout"), new Vector2(0f, -12f), new Vector2(0f, 146f));
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -12f);
            topRt.sizeDelta = new Vector2(0f, 146f);

            var topNav = Place(Child(topRt, "BarBg"), new Vector2(0f, -8f), new Vector2(812f, 114f));
            Img(topNav, "Common/v4_hud_top_bar.png", Color.white, false, false);

            var fishPill = Place(Child(topRt, "FishCounterPill"), new Vector2(-291f, -8f), new Vector2(196f, 80f));
            Img(fishPill, "Common/v4_hud_fish_pill.png", Color.white, false, false);
            var koiIconRt = PlaceLeft(Child(fishPill, "KoiIcon"), new Vector2(42f, 2f), new Vector2(84f, 90f));
            koiIconRt.localRotation = Quaternion.Euler(0f, 0f, -22f);
            Img(koiIconRt, "Icons/v4_koi_orange.png", Color.white, false, true);
            var fishCntTxt = Text(fishPill, "Count", "0/0", 29f, new Vector2(28f, 0f), new Vector2(114f, 50f), Color.white, TextAlignmentOptions.Center, true);

            // Center Level Banner (Figma 889:4072)
            var bannerRt = Place(Child(topRt, "DifficultBanner"), new Vector2(0f, -8f), new Vector2(326f, 102f));
            var levelPanelImg = Img(bannerRt, "Common/v4_level_header_normal.png", Color.white, false, false);

            Sprite hardTagSpr = Spr("Common/v4_diff_tag_hard.png");
            Sprite superHardTagSpr = Spr("Common/v4_diff_tag_superhard.png");
            var tagRt = PlaceTop(Child(bannerRt, "DifficultyTag"), new Vector2(0f, 5f), new Vector2(110f, 32f));
            var tagBgImg = Img(tagRt, "Common/v4_diff_tag_hard.png", Color.white, false, false);
            var tagTxt = TextStretch(tagRt, "Label", "HARD", 18f, new Color32(255, 245, 194, 255), TextAlignmentOptions.Center, true);
            tagRt.gameObject.SetActive(false);

            var lvlTxt = Text(bannerRt, "HUDLevel", "LEVEL 1", 30f, new Vector2(0f, 21f), new Vector2(296f, 38f), Color.white, TextAlignmentOptions.Center, true);
            lvlTxt.fontStyle |= FontStyles.UpperCase;

            var tsBarRt = PlaceBottom(Child(bannerRt, "TimeStarBar"), new Vector2(0f, 26f), new Vector2(274f, 38f));
            Sprite tsNormSpr = Spr("Common/v4_hud_timestar_normal.png");
            Sprite tsHardSpr = Spr("Common/v4_hud_timestar_hard.png");
            Sprite tsSuperSpr = Spr("Common/v4_hud_timestar_superhard.png");
            var tsBarBg = Img(tsBarRt, "Common/v4_hud_timestar_normal.png", Color.white, false, false);

            var timerIconImg = Img(PlaceLeft(Child(tsBarRt, "TimerIcon"), new Vector2(28f, 0f), new Vector2(24f, 24f)), "Icons/v4_icon_stopwatch.png", new Color32(140, 230, 255, 255), false, true);
            var timerTxt = Text(tsBarRt, "TimerText", "00:00", 22f, new Vector2(-46f, 0f), new Vector2(88f, 32f), Color.white, TextAlignmentOptions.Left, true);
            Img(Place(Child(tsBarRt, "Divider"), new Vector2(2f, 0f), new Vector2(2f, 22f)), null, new Color(1f, 1f, 1f, 0.28f), false, false);

            var starsArr = new Object[3];
            Sprite filledStar = Spr("Icons/v4_star_gold.png");
            Sprite emptyStar = Spr("Icons/v4_star_empty.png");
            for (int s = 0; s < 3; s++)
            {
                var st = PlaceRight(Child(tsBarRt, $"Star_{s}"), new Vector2(-86f + s * 32f, 0f), new Vector2(28f, 28f));
                starsArr[s] = Img(st, "Icons/v4_star_gold.png", Color.white, false, true);
            }

            var spdBtn = Btn(topRt, "SpeedBtn", "Buttons/v4_btn_speed_hud.png", new Vector2(241f, -8f), new Vector2(94f, 76f), "1x", 32f);
            var spdTxt = spdBtn.transform.Find("Label").GetComponent<TMP_Text>();
            Stretch(spdTxt.rectTransform, 6f, 4f, 6f, 4f);
            var pauseBtn = Btn(topRt, "PauseBtn", "Icons/v4_btn_settings_square.png", new Vector2(347f, -16f), new Vector2(96f, 96f));
            pauseBtn.GetComponent<Image>().preserveAspect = true;

            // 2. Bottom dock background ("Image" preserved name!)
            var bottomDockRt = PlaceBottom(Child(hudRt, "Image"), Vector2.zero, new Vector2(0f, 158f));
            bottomDockRt.anchorMin = new Vector2(0f, 0f);
            bottomDockRt.anchorMax = new Vector2(1f, 0f);
            bottomDockRt.pivot = new Vector2(0.5f, 0f);
            bottomDockRt.anchoredPosition = Vector2.zero;
            bottomDockRt.sizeDelta = new Vector2(0f, 158f);
            var dockArt = Stretch(Child(bottomDockRt, "DockArt"), -22f, -22f, -22f, 0f);
            Img(dockArt, "Icons/v4_hud_bottom_dock.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.35f;
            var bgImg = Get<Image>(bottomDockRt.gameObject);
            bgImg.color = new Color(1f, 1f, 1f, 0f);
            bgImg.raycastTarget = true;

            // 3. BottomLayout with 3 glossy Booster cards straddling top rim of blue bottom dock (Figma 812:3646)
            var bottomRt = PlaceBottom(Child(hudRt, "BottomLayout"), new Vector2(0f, 54f), new Vector2(0f, 186f));
            bottomRt.anchorMin = new Vector2(0f, 0f);
            bottomRt.anchorMax = new Vector2(1f, 0f);
            bottomRt.pivot = new Vector2(0.5f, 0f);
            bottomRt.anchoredPosition = new Vector2(0f, 54f);
            bottomRt.sizeDelta = new Vector2(0f, 186f);
            var bHlg = Get<HorizontalLayoutGroup>(bottomRt.gameObject);
            bHlg.spacing = 63f;
            bHlg.childAlignment = TextAnchor.MiddleCenter;
            bHlg.childControlWidth = bHlg.childControlHeight = false;
            bHlg.childForceExpandWidth = bHlg.childForceExpandHeight = false;

            string[] facePaths = { "Boosters/v4_booster_face_blue.png", "Boosters/v4_booster_face_purple.png", "Boosters/v4_booster_face_green.png" };
            string[] lockedFacePaths = { "Boosters/v4_booster_locked_face_blue.png", "Boosters/v4_booster_locked_face_purple.png", "Boosters/v4_booster_locked_face_green.png" };
            string[] artPaths = { "Boosters/v4_booster_art_ascend.png", "Boosters/v4_booster_art_rainbow.png", "Boosters/v4_booster_art_shuffle.png" };

            hso.FindProperty("boosterButtons").arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                var cardRt = Place(Child(bottomRt, $"Booster_{i}"), Vector2.zero, new Vector2(174f, 186f));
                var shellRt = Place(Child(cardRt, "Shell"), new Vector2(-4f, -6f), new Vector2(178f, 182.4f));
                var shellImg = Img(shellRt, "Boosters/v4_booster_shell.png", Color.white, true, true);
                var bBtn = Get<Button>(cardRt.gameObject);
                bBtn.targetGraphic = shellImg;
                var hitImg = Get<Image>(cardRt.gameObject);
                hitImg.color = new Color(1f, 1f, 1f, 0f);
                hitImg.raycastTarget = true;
                Get<UIButtonFx>(cardRt.gameObject);

                Img(Place(Child(cardRt, "Face"), new Vector2(-4f, 5.94f), new Vector2(147.6f, 145.4f)), facePaths[i], Color.white, false, true);
                Img(Place(Child(cardRt, "Art"), new Vector2(-4f, 4.9f), new Vector2(122f, 118f)), artPaths[i], Color.white, false, true);

                var cntBdg = PlaceTopRight(Child(cardRt, "Badge"), new Vector2(-39f, -19f), new Vector2(66f, 48f));
                Img(cntBdg, "Common/v4_pill_blue_badge.png", Color.white, false, false);
                var cntLbl = TextStretch(cntBdg, "Count", "3", 24f, Color.white, TextAlignmentOptions.Center, true);

                var adBdg = PlaceTopRight(Child(cardRt, "Ads"), new Vector2(-39f, -19f), new Vector2(66f, 48f));
                Img(adBdg, "Common/v4_pill_gold_ad.png", Color.white, false, false);
                Img(Place(Child(adBdg, "AdIcon"), Vector2.zero, new Vector2(40f, 40f)), "Boosters/v4_booster_ad_badge.png", Color.white, false, true);
                adBdg.gameObject.SetActive(false);

                var lockOv = Place(Child(cardRt, "Lock"), new Vector2(-4f, -6f), new Vector2(178f, 182.4f));
                ClearChildren(lockOv);
                var lockShellImg = Img(Stretch(Child(lockOv, "LockShell")), "Boosters/v4_booster_locked_shell.png", Color.white, false, true);
                lockShellImg.type = Image.Type.Simple;
                var lockFaceImg = Img(Place(Child(lockOv, "LockFace"), new Vector2(0f, 11.94f), new Vector2(147.6f, 145.4f)), lockedFacePaths[i], Color.white, false, true);
                lockFaceImg.type = Image.Type.Simple;
                var lockIconImg = Img(Place(Child(lockOv, "LockIcon"), new Vector2(0f, 18f), new Vector2(78f, 94f)), "Boosters/v4_booster_lock_icon_3d.png", Color.white, false, true);
                lockIconImg.type = Image.Type.Simple;
                var unlockPill = Place(Child(lockOv, "UnlockPill"), new Vector2(0f, -51f), new Vector2(116f, 54f));
                var unlockPillImg = Img(unlockPill, "Boosters/v4_booster_locked_pill.png", Color.white, false, true);
                unlockPillImg.type = Image.Type.Simple;
                var unlockLbl = CreateStyledTmp(Stretch(Child(unlockPill, "UnlockLabel"), 8f, 11f, 8f, 3f), $"Lv. {5 + i * 5}", 21f, new Color32(220, 235, 255, 255), TextAlignmentOptions.Center, false);
                unlockLbl.textWrappingMode = TextWrappingModes.NoWrap;
                lockOv.gameObject.SetActive(false);

                var elem = hso.FindProperty("boosterButtons").GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("id").enumValueIndex = i;
                elem.FindPropertyRelative("button").objectReferenceValue = bBtn;
                elem.FindPropertyRelative("countBadge").objectReferenceValue = cntBdg.gameObject;
                elem.FindPropertyRelative("countLabel").objectReferenceValue = cntLbl;
                elem.FindPropertyRelative("adBadge").objectReferenceValue = adBdg.gameObject;
                elem.FindPropertyRelative("lockOverlay").objectReferenceValue = lockOv.gameObject;
                elem.FindPropertyRelative("UnlockLabel").objectReferenceValue = unlockLbl;
            }

            // Locked booster tooltip banner (Figma 05d 966:5406 + pointer 966:5413)
            var toastRt = Place(Child(bottomRt, "BoosterLockedToast"), new Vector2(0f, 166f), new Vector2(592f, 116f));
            Get<LayoutElement>(toastRt.gameObject).ignoreLayout = true;
            var toastCg = Get<CanvasGroup>(toastRt.gameObject);
            toastCg.blocksRaycasts = false;
            toastCg.interactable = false;
            var toastBgImg = Img(Stretch(Child(toastRt, "Bg")), "Boosters/v4_booster_toast_bg.png", Color.white, false, true);
            toastBgImg.type = Image.Type.Simple;

            var contentRt = Place(Child(toastRt, "Content"), new Vector2(0f, 10f), new Vector2(536f, 68f));
            var tHlg = Get<HorizontalLayoutGroup>(contentRt.gameObject);
            tHlg.padding = new RectOffset(24, 24, 0, 0);
            tHlg.spacing = 14f;
            tHlg.childAlignment = TextAnchor.MiddleCenter;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = false;
            tHlg.childForceExpandWidth = false;
            tHlg.childForceExpandHeight = false;

            var tLockRt = Place(Child(contentRt, "LockIcon"), Vector2.zero, new Vector2(34f, 38f));
            var tLockImg = Img(tLockRt, "Boosters/v4_booster_toast_lock.png", Color.white, false, true);
            tLockImg.type = Image.Type.Simple;
            var tLockLe = Get<LayoutElement>(tLockRt.gameObject);
            tLockLe.minWidth = 34f;
            tLockLe.preferredWidth = 34f;
            tLockLe.preferredHeight = 38f;

            var toastTxtRt = Place(Child(contentRt, "ToastText"), Vector2.zero, new Vector2(336f, 56f));
            if (toastTxtRt.TryGetComponent<ContentSizeFitter>(out var existingToastCsf))
                Object.DestroyImmediate(existingToastCsf);
            var toastTxt = CreateStyledTmp(toastTxtRt,
                "Rainbow unlocks at Level 10!", 27f, new Color32(255, 232, 163, 255), TextAlignmentOptions.Center, false);
            toastTxt.textWrappingMode = TextWrappingModes.NoWrap;
            toastTxt.enableAutoSizing = true;
            toastTxt.fontSizeMin = 16f;
            toastTxt.fontSizeMax = 27f;
            toastTxt.margin = Vector4.zero;
            var toastTxtLe = Get<LayoutElement>(toastTxt.gameObject);
            toastTxtLe.minWidth = 0f;
            toastTxtLe.preferredWidth = 336f;
            toastTxtLe.flexibleWidth = 0f;

            var pointerRt = Place(Child(toastRt, "Pointer"), new Vector2(0f, -40f), new Vector2(36f, 20f));
            var ptrImg = Img(pointerRt, "Boosters/v4_booster_toast_pointer.png", Color.white, false, true);
            ptrImg.type = Image.Type.Simple;
            pointerRt.SetAsLastSibling();

            toastRt.gameObject.SetActive(false);

            if (comboFx != null) comboFx.transform.SetAsLastSibling();

            SetProp(hso, "levelPanel", levelPanelImg);
            SetObjectArray(hso, "spLevel", new Object[]
            {
                Spr("Common/v4_level_header_normal.png"),
                Spr("Common/v4_level_header_hard.png"),
                Spr("Common/v4_level_header_superhard.png")
            });
            SetProp(hso, "levelLabel", lvlTxt);
            SetProp(hso, "speedButton", spdBtn);
            SetProp(hso, "speedText", spdTxt);
            SetProp(hso, "settingsButton", pauseBtn);
            SetProp(hso, "capacitySlider", capSlider);
            SetProp(hso, "capacityText", capText);
            var normalCapSpr = Spr("Common/v4_progress_fill_cyan.png");
            var warningCapSpr = Spr("Common/v4_progress_fill_red.png");
            SetProp(hso, "normalCapacitySprite", normalCapSpr);
            SetProp(hso, "warningCapacitySprite", warningCapSpr);
            if (capSlider is SlicedFilledImage capSfi && normalCapSpr != null)
            {
                capSfi.sprite = normalCapSpr;
                capSfi.color = Color.white;
                capSfi.transform.localScale = Vector3.one;
                EditorUtility.SetDirty(capSfi.transform);
                EditorUtility.SetDirty(capSfi);
            }
            var normCapProp = hso.FindProperty("normalCapacityColor");
            if (normCapProp != null) normCapProp.colorValue = Color.white;
            SetProp(hso, "boosterOverlay", boosterOverlay);
            SetProp(hso, "comboChainFx", comboFx);
            SetProp(hso, "fishCounterText", fishCntTxt);
            SetProp(hso, "levelDifficultyTagObj", tagRt.gameObject);
            SetProp(hso, "levelDifficultyTagText", tagTxt);
            SetProp(hso, "levelDifficultyTagBg", tagBgImg);
            SetProp(hso, "diffTagHardSprite", hardTagSpr);
            SetProp(hso, "diffTagSuperHardSprite", superHardTagSpr);
            SetProp(hso, "timeStarBarBg", tsBarBg);
            SetObjectArray(hso, "spTimeStarBar", new Object[] { tsNormSpr, tsHardSpr, tsSuperSpr });
            SetProp(hso, "timerIconImage", timerIconImg);
            SetProp(hso, "timerText", timerTxt);
            SetObjectArray(hso, "hudStars", starsArr);
            SetProp(hso, "starFilledSprite", filledStar);
            SetProp(hso, "starEmptySprite", emptyStar);
            SetProp(hso, "topScrimRect", hudScrim);
            SetProp(hso, "topLayoutRect", topRt);
            SetProp(hso, "bottomLayoutRect", bottomRt);
            SetProp(hso, "bottomBarBgRect", bottomDockRt);
            hso.FindProperty("topBarHeight").floatValue = 146f;
            hso.FindProperty("topBarOffsetY").floatValue = -12f;
            hso.FindProperty("bottomBarHeight").floatValue = 186f;
            hso.FindProperty("bottomBarOffsetY").floatValue = 54f;
            hso.FindProperty("bottomBarBgHeight").floatValue = 158f;
            SetObjectArray(hso, "useBoosterPanels", preservedPanels);
            SetProp(hso, "_boosterNotiObj", notiObj);
            SetProp(hso, "_boosterNotiImage", notiImg);
            SetProp(hso, "_boosterNotiCg", notiCg);
            SetProp(hso, "lockedToastRoot", toastRt);
            SetProp(hso, "lockedToastCg", toastCg);
            SetProp(hso, "lockedToastText", toastTxt);
            SetProp(hso, "lockedToastPointer", pointerRt);
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
        }

        private static void BuildDifficultyBanner(RectTransform root)
        {
            if (root == null) return;
            BuildDifficultyBanner(root.GetComponentInChildren<DifficultyBanner>(true));
        }

        private static void BuildDifficultyBanner(DifficultyBanner banner)
        {
            if (banner == null) return;
            var bRt = Stretch(banner.transform as RectTransform);

            // Preserve existing animated FishDifficult object (has working 30-frame Animator controller)
            Transform existingFish = bRt.Find("Image/FishDifficult") ?? bRt.Find("Banner/Content/FishDifficult");
            if (existingFish == null)
            {
                var anim = banner.GetComponentInChildren<Animator>(true);
                if (anim != null) existingFish = anim.transform;
            }
            if (existingFish != null)
            {
                existingFish.SetParent(bRt.parent, false);
                ClearChildren(existingFish);
            }

            ClearChildren(bRt);

            var cg = Get<CanvasGroup>(bRt.gameObject);
            cg.alpha = 1f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            // 1. EntryDimScrim (Figma 943:4598: rgba(4, 14, 36, 0.58))
            var dim = Stretch(Child(bRt, "Dim"));
            var dimImg = Get<Image>(dim.gameObject);
            dimImg.sprite = null;
            dimImg.color = new Color(4f / 255f, 14f / 255f, 36f / 255f, 0.58f);
            dimImg.raycastTarget = false;

            // 2. Full-width Banner container (Figma 943:4599: top 346, h 124 -> cy=+31, h=272 at 2.195x)
            var bannerRt = Child(bRt, "Banner");
            bannerRt.anchorMin = new Vector2(0f, 0.5f);
            bannerRt.anchorMax = new Vector2(1f, 0.5f);
            bannerRt.pivot = new Vector2(0.5f, 0.5f);
            bannerRt.anchoredPosition = new Vector2(0f, 31f);
            bannerRt.sizeDelta = new Vector2(0f, 272f);
            bannerRt.localScale = Vector3.one;
            bannerRt.localRotation = Quaternion.identity;

            var sprGlowHard = Spr("Common/v4_diff_noti_backglow_hard.png");
            var sprGlowSuper = Spr("Common/v4_diff_noti_backglow_superhard.png");
            var sprPlateHard = Spr("Common/v4_diff_noti_plate_hard.png");
            var sprPlateSuper = Spr("Common/v4_diff_noti_plate_superhard.png");
            var sprEmblemGlowGold = Spr("Common/v4_diff_noti_aura_gold.png");
            var sprEmblemGlowMag = Spr("Common/v4_diff_noti_aura_magenta.png");
            var sprFlame = Spr("Icons/v4_icon_flame.png");
            var sprBolt = Spr("Common/v4_diff_noti_icon_bolt.png");
            var sprRaysHard = Spr("Common/v4_diff_noti_rays_hard.png");
            var sprRaysSuper = Spr("Common/v4_diff_noti_rays_superhard.png");

            var backGlowRt = Child(bannerRt, "BackGlow");
            backGlowRt.anchorMin = new Vector2(-0.087f, -0.08f);
            backGlowRt.anchorMax = new Vector2(1.087f, 1.08f);
            backGlowRt.pivot = new Vector2(0.5f, 0.5f);
            backGlowRt.offsetMin = Vector2.zero;
            backGlowRt.offsetMax = Vector2.zero;
            var backGlowImg = Img(backGlowRt, "Common/v4_diff_noti_backglow_hard.png", Color.white, false, false);

            var plateImg = Img(Stretch(Child(bannerRt, "Plate")), "Common/v4_diff_noti_plate_hard.png", Color.white, false, false);
            plateImg.type = Image.Type.Simple;

            var pulseRt = Child(bannerRt, "PulseOverlay");
            pulseRt.anchorMin = new Vector2(0f, 23f / 124f);
            pulseRt.anchorMax = new Vector2(1f, 103f / 124f);
            pulseRt.pivot = new Vector2(0.5f, 0.5f);
            pulseRt.offsetMin = Vector2.zero;
            pulseRt.offsetMax = Vector2.zero;
            var pulseImg = Img(pulseRt, "Common/v4_diff_noti_pulse_sheen.png", new Color(1f, 0.92f, 0.65f, 0f), false, false);

            // 3. Centered 856x272 content band inside full-width banner
            var contentRt = Place(Child(bannerRt, "Content"), Vector2.zero, new Vector2(856f, 272f));

            var emblemGlowImg = Img(Place(Child(contentRt, "EmblemGlow"), new Vector2(-340f, 0f), new Vector2(167f, 158f)),
                "Common/v4_diff_noti_aura_gold.png", Color.white, false, false);
            var emblemIconImg = Img(Place(Child(contentRt, "EmblemIcon"), new Vector2(-340f, 2f), new Vector2(114f, 114f)),
                "Icons/v4_icon_flame.png", Color.white, false, true);

            var titleTmp = Text(contentRt, "Title", "HARD LEVEL", 66f, new Vector2(-37f, 7f), new Vector2(500f, 92f),
                Color.white, TextAlignmentOptions.Center, true);
            titleTmp.fontSizeMax = 66f;
            titleTmp.fontSizeMin = 34f;
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;

            var fishAuraImg = Img(Place(Child(contentRt, "FishAura"), new Vector2(312f, 9f), new Vector2(259f, 228f)),
                "Common/v4_diff_noti_aura_gold.png", Color.white, false, false);
            var raysImg = Img(Place(Child(contentRt, "ImpactRays"), new Vector2(307f, 114f), new Vector2(162f, 53f)),
                "Common/v4_diff_noti_rays_hard.png", Color.white, false, true);

            RectTransform fishRt;
            if (existingFish != null)
            {
                existingFish.SetParent(contentRt, false);
                existingFish.name = "FishDifficult";
                fishRt = existingFish as RectTransform ?? Get<RectTransform>(existingFish.gameObject);
            }
            else
            {
                fishRt = Child(contentRt, "FishDifficult");
                var anim = Get<Animator>(fishRt.gameObject);
                var ctrlAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/CarpFlow/Animation/FishDifficult/FishDifficult.controller");
                if (ctrlAsset != null) anim.runtimeAnimatorController = ctrlAsset;
            }
            Place(fishRt, new Vector2(312f, 7f), new Vector2(212f, 184f));
            var fishImg = Get<Image>(fishRt.gameObject);
            var fishFirstSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/Popups/FishDifficult/Style1/ezgif-frame-001.png");
            if (fishFirstSpr != null) fishImg.sprite = fishFirstSpr;
            fishImg.type = Image.Type.Simple;
            fishImg.preserveAspect = true;
            fishImg.color = Color.white;
            fishImg.raycastTarget = false;

            var so = new SerializedObject(banner);
            SetProp(so, "bannerRoot", bRt);
            SetProp(so, "titleLabel", titleTmp);
            SetProp(so, "bannerBackground", plateImg);
            so.FindProperty("hardColor").colorValue = Color.white;
            so.FindProperty("superHardColor").colorValue = new Color32(255, 245, 194, 255);
            SetProp(so, "dimScrim", dimImg);
            SetProp(so, "bannerContainer", bannerRt);
            SetProp(so, "backGlowImage", backGlowImg);
            SetProp(so, "pulseOverlayImage", pulseImg);
            SetProp(so, "emblemGlowImage", emblemGlowImg);
            SetProp(so, "emblemIconImage", emblemIconImg);
            SetProp(so, "fishAuraImage", fishAuraImg);
            SetProp(so, "impactRaysImage", raysImg);
            SetProp(so, "fishRoot", fishRt);
            SetProp(so, "hardBannerSprite", sprPlateHard);
            SetProp(so, "superHardBannerSprite", sprPlateSuper);
            SetProp(so, "hardBackGlowSprite", sprGlowHard);
            SetProp(so, "superHardBackGlowSprite", sprGlowSuper);
            SetProp(so, "hardEmblemGlowSprite", sprEmblemGlowGold);
            SetProp(so, "superHardEmblemGlowSprite", sprEmblemGlowGold);
            SetProp(so, "hardEmblemIconSprite", sprFlame);
            SetProp(so, "superHardEmblemIconSprite", sprBolt);
            SetProp(so, "hardFishAuraSprite", sprEmblemGlowGold);
            SetProp(so, "superHardFishAuraSprite", sprEmblemGlowMag);
            SetProp(so, "hardImpactRaysSprite", sprRaysHard);
            SetProp(so, "superHardImpactRaysSprite", sprRaysSuper);
            so.FindProperty("hardEmblemSize").vector2Value = new Vector2(114f, 114f);
            so.FindProperty("superHardEmblemSize").vector2Value = new Vector2(114f, 149f);
            so.FindProperty("hardPulseColor").colorValue = new Color(1f, 0.92f, 0.65f, 1f);
            so.FindProperty("superHardPulseColor").colorValue = new Color(1f, 0.78f, 1f, 1f);
            so.FindProperty("dimTargetAlpha").floatValue = 0.58f;
            so.FindProperty("holdDuration").floatValue = 2.25f;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(banner);
        }

        // ─────────────────────────── Modals & Popups ───────────────────────────

        private static RectTransform SetupV4Modal(UIPopup popup, Vector2 panelPos, Vector2 panelSize, string ribbonPath, string title, bool hasClose, out Button closeBtn)
        {
            var rt = Stretch(popup.transform as RectTransform);
            var dim = Stretch(Child(rt, "Dim"));
            var dimImg = Get<Image>(dim.gameObject);
            dimImg.sprite = null;
            dimImg.color = DimColor;
            dimImg.raycastTarget = true;
            dim.SetAsFirstSibling();

            var panel = Place(Child(rt, "Panel"), panelPos, panelSize);
            Img(panel, "Common/v4_parchment_modal.png", Color.white, true, false);

            float headerY = panelSize.y * 0.5f - 6f;
            float headerW = Mathf.Min(panelSize.x * 0.86f, 620f);
            var header = Place(Child(panel, "Header"), new Vector2(0f, headerY), new Vector2(headerW, 124f));
            Img(header, ribbonPath, Color.white, false, false);
            Text(header, "Title", title, 40f, new Vector2(0f, 10f), new Vector2(headerW * 0.68f, 70f), Color.white, TextAlignmentOptions.Center, true);

            if (hasClose)
            {
                closeBtn = Btn(panel, "CloseBtn", "Icons/v4_btn_close_red.png",
                    new Vector2(panelSize.x * 0.5f - 10f, headerY - 8f), new Vector2(96f, 100f));
                closeBtn.GetComponent<Image>().preserveAspect = true;
            }
            else
            {
                closeBtn = null;
            }

            Wire(popup, ("panel", panel));
            return panel;
        }

        private static void BuildBoosterUnlockPopup(RectTransform root)
        {
            if (root == null) return;
            BuildBoosterUnlockPopup(root.GetComponentInChildren<BoosterUnlockPopup>(true));
        }

        private static void BuildBoosterUnlockPopup(BoosterUnlockPopup p)
        {
            if (p == null) return;
            var pRt = p.transform as RectTransform;
            Stretch(pRt);
            ClearChildren(pRt);

            // 1. Dimmed backdrop matching Figma 814:3122 rgba(3, 10, 28, 0.76)
            var dim = Stretch(Child(pRt, "Dim"));
            var dimImg = Get<Image>(dim.gameObject);
            dimImg.sprite = null;
            dimImg.color = new Color(3f / 255f, 10f / 255f, 28f / 255f, 0.76f);
            dimImg.raycastTarget = true;

            // 2. Celebration sunburst behind modal matching Figma 814:3123 (left:0, top:140, 390x390 -> dy=+191, 856x856)
            var burst = Place(Child(pRt, "CelebrationBurst"), new Vector2(0f, 191f), new Vector2(856f, 856f));
            Img(burst, "Backdrops/v4_celebration_burst.png", Color.white, false, true);

            // 3. Parchment modal card matching Figma 814:3125 (346x496 -> 760x1088 at 2.195x)
            var panel = Place(Child(pRt, "Panel"), Vector2.zero, new Vector2(760f, 1088f));
            var panelImg = Img(panel, "Common/v4_parchment_modal.png", Color.white, true, false);
            panelImg.pixelsPerUnitMultiplier = 1.45f;

            // 4. Wide glowing booster card matching Figma 814:3136 (240x200 card + 30px outer golden glow pad = 588x500)
            var frame = Place(Child(panel, "IconFrame"), new Vector2(0f, 189f), new Vector2(588f, 500f));
            var faceBlue = Spr("Boosters/v4_booster_unlock_card_blue.png");
            var facePurple = Spr("Boosters/v4_booster_unlock_card_purple.png");
            var faceGreen = Spr("Boosters/v4_booster_unlock_card_green.png");
            var frameImg = Img(frame, "Boosters/v4_booster_unlock_card_blue.png", Color.white, false, false);

            var artAscend = Spr("Boosters/v4_booster_art_ascend.png");
            var artRainbow = Spr("Boosters/v4_booster_art_rainbow.png");
            var artShuffle = Spr("Boosters/v4_booster_art_shuffle.png");
            var icon = Img(Place(Child(frame, "Icon"), new Vector2(0f, -1f), new Vector2(369f, 358f)),
                "Boosters/v4_booster_art_ascend.png", Color.white, false, true);

            // 5. Gold capsule gift pill tucked bottom-right inside card (Figma 814:3138 56x30 -> ~123x66 visual)
            var giftPill = Anchor(Child(frame, "GiftPill"), 1f, 0f, 1f, 0f, new Vector2(-45f, 52f), new Vector2(129f, 70f));
            Img(giftPill, "Boosters/v4_booster_gift_pill.png", Color.white, false, false);
            var gift = TextStretch(giftPill, "Gift", "\u00D73", 37f, Color.white, TextAlignmentOptions.Center, true);
            gift.rectTransform.offsetMin = new Vector2(8f, 7f);
            gift.rectTransform.offsetMax = new Vector2(-8f, -2f);
            gift.fontSizeMax = 37f;
            gift.fontSizeMin = 20f;
            gift.textWrappingMode = TextWrappingModes.NoWrap;

            // 6. Booster title & 2-line wrapped description (non-outline brown ink on cream parchment)
            var nameLbl = Text(panel, "Name", "Dragon Ascend", 53f, new Vector2(0f, -99f), new Vector2(620f, 70f),
                DarkBrown, TextAlignmentOptions.Center, false);
            nameLbl.fontSizeMax = 53f;
            nameLbl.fontSizeMin = 28f;
            nameLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var desc = Text(panel, "Description", "Instantly ascends 1 matching Koi trio into a Golden Dragon through the gate!",
                29f, new Vector2(0f, -198f), new Vector2(604f, 120f), MidBrown, TextAlignmentOptions.Center, false);
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.fontSizeMax = 29f;
            desc.fontSizeMin = 18f;
            desc.lineSpacing = 8f;

            // 7. Chunky green glossy CTA button matching Figma 856:9444 (133x60 -> 292x132)
            var claim = Btn(panel, "ClaimBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -378f), new Vector2(292f, 132f), "CLAIM", 48f);
            var claimLbl = claim.GetComponentInChildren<TMP_Text>();
            if (claimLbl != null)
            {
                Stretch(claimLbl.rectTransform, 16f, 14f, 16f, 6f);
                claimLbl.fontSizeMax = 48f;
                claimLbl.fontSizeMin = 26f;
                claimLbl.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // 8. Gold ribbon header straddling top rim (created LAST so it renders on top of modal border)
            var header = Place(Child(panel, "Header"), new Vector2(0f, 540f), new Vector2(615f, 123f));
            var headerImg = Img(header, "Common/v4_ribbon_gold.png", Color.white, false, false);
            headerImg.type = Image.Type.Simple;
            headerImg.pixelsPerUnitMultiplier = 1f;
            var headerTitle = Text(header, "Title", "NEW BOOSTER!", 44f, new Vector2(0f, 11f), new Vector2(448f, 88f),
                Color.white, TextAlignmentOptions.Center, true);
            headerTitle.fontSizeMax = 44f;
            headerTitle.fontSizeMin = 24f;
            headerTitle.textWrappingMode = TextWrappingModes.NoWrap;

            Wire(p,
                ("panel", panel),
                ("boosterIcon", icon),
                ("nameLabel", nameLbl),
                ("descriptionLabel", desc),
                ("giftLabel", gift),
                ("claimButton", claim),
                ("iconFrameImage", frameImg),
                ("headerTitleLabel", headerTitle));
            WireArray(p, "boosterFaceSprites", new Sprite[] { faceBlue, facePurple, faceGreen });
            WireArray(p, "boosterArtSprites", new Sprite[] { artAscend, artRainbow, artShuffle });

            var pso = new SerializedObject(p);
            var multProp = pso.FindProperty("useMultiplyGiftPrefix");
            if (multProp != null) multProp.boolValue = true;
            var plainProp = pso.FindProperty("plainParchmentText");
            if (plainProp != null) plainProp.boolValue = true;
            pso.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(p);
        }

        private static void BuildSettingsPopup(RectTransform root)
        {
            var p = root.GetComponentInChildren<SettingsPopup>(true);
            if (p == null) return;
            var pRt = p.transform as RectTransform;

            // CRITICAL: Preserve existing TMP_Dropdown (and its working Template/Viewport/Item)
            var langDropdown = p.GetComponentInChildren<TMP_Dropdown>(true);
            if (langDropdown != null) langDropdown.transform.SetParent(root, false);

            ClearChildren(pRt);

            var panel = SetupV4Modal(p, Vector2.zero, new Vector2(704f, 1100f), "Common/v4_ribbon_blue.png", "SETTINGS", true, out var closeBtn);

            Sprite togOn = Spr("Icons/v4_toggle_on.png");
            Sprite togOff = Spr("Icons/v4_toggle_off.png");

            BuildSettingToggleRow(panel, "MusicRow", "Icons/v4_icon_music.png", "Music", 348f, togOn, out var musicBtn, out var musicImg);
            BuildSettingToggleRow(panel, "SoundRow", "Icons/v4_icon_sfx.png", "Sound Effects", 214f, togOn, out var soundBtn, out var soundImg);
            BuildSettingToggleRow(panel, "HapticRow", "Icons/v4_icon_haptic.png", "Vibration", 80f, togOn, out var hapticBtn, out var hapticImg);

            var langRow = Place(Child(panel, "LanguageRow"), new Vector2(0f, -54f), new Vector2(600f, 114f));
            Img(langRow, "Common/v4_cream_row.png", Color.white, false, false);
            Img(PlaceLeft(Child(langRow, "Icon"), new Vector2(56f, 0f), new Vector2(66f, 66f)), "Icons/v4_icon_globe.png", Color.white, false, true);
            var langLbl = TextLeft(langRow, "Label", "Language", 30f, new Vector2(208f, 0f), new Vector2(208f, 52f), DarkBrown, false);

            if (langDropdown != null)
            {
                langDropdown.transform.SetParent(langRow, false);
                var ddRt = PlaceRight(langDropdown.transform as RectTransform, new Vector2(-152f, 0f), new Vector2(254f, 68f));
                Img(ddRt, "Common/v4_input_field.png", Color.white, true, false);
                if (langDropdown.captionText != null)
                {
                    StyleText(langDropdown.captionText, 25f, DarkBrown, outline: false, TextAlignmentOptions.Left);
                    langDropdown.captionText.rectTransform.offsetMin = new Vector2(18f, 6f);
                    langDropdown.captionText.rectTransform.offsetMax = new Vector2(-46f, -6f);
                }
                if (langDropdown.itemText != null)
                    StyleText(langDropdown.itemText, 24f, DarkBrown, outline: false, TextAlignmentOptions.Left);

                var chevRt = PlaceRight(Child(ddRt, "DropdownChevron"), new Vector2(-24f, 0f), new Vector2(22f, 22f));
                chevRt.localEulerAngles = new Vector3(0f, 0f, 90f);
                var chevImg = Img(chevRt, "Meta/v4_meta_roadmap_icon_back.png", DarkBrown, false, true);
                chevImg.type = Image.Type.Simple;

                if (langDropdown.template != null)
                {
                    var tplImg = langDropdown.template.GetComponent<Image>();
                    if (tplImg != null)
                    {
                        tplImg.sprite = Spr("Common/v4_cream_row.png");
                        tplImg.type = Image.Type.Sliced;
                        tplImg.color = Color.white;
                    }
                    langDropdown.template.SetAsLastSibling();
                }
            }

            // In-game action buttons group
            var ingame = Place(Child(panel, "IngameButtons"), new Vector2(0f, -242f), new Vector2(600f, 224f));
            var resumeBtn = Btn(ingame, "ResumeBtn", "Buttons/v4_btn_gold.png", new Vector2(0f, 56f), new Vector2(364f, 102f), "RESUME", 38f);
            var restartBtn = Btn(ingame, "RestartBtn", "Buttons/v4_btn_blue.png", new Vector2(-152f, -58f), new Vector2(284f, 96f), "RESTART", 33f);
            var homeBtn = Btn(ingame, "HomeBtn", "Buttons/v4_btn_red.png", new Vector2(152f, -58f), new Vector2(284f, 96f), "HOME", 33f);

            // Links row
            var linksRow = Place(Child(panel, "LinksRow"), new Vector2(0f, -408f), new Vector2(600f, 58f));
            var lHlg = Get<HorizontalLayoutGroup>(linksRow.gameObject);
            lHlg.spacing = 14f;
            lHlg.childControlWidth = lHlg.childControlHeight = true;
            lHlg.childForceExpandWidth = lHlg.childForceExpandHeight = true;
            var rateBtn = BuildCreamPillLink(linksRow, "RateUsBtn", "Rate Us");
            var supBtn = BuildCreamPillLink(linksRow, "SupportBtn", "Support");
            var privBtn = BuildCreamPillLink(linksRow, "PrivacyBtn", "Privacy");

            var verTxt = Text(panel, "Version", "Support ID: #CF-402  -  v1.0.0", 22f, new Vector2(0f, -482f), new Vector2(560f, 38f), MutedBrown, TextAlignmentOptions.Center, false);

            var so = new SerializedObject(p);
            SetProp(so, "panel", panel);
            SetProp(so, "musicButton", musicBtn);
            SetProp(so, "musicIcon", musicImg);
            SetProp(so, "soundButton", soundBtn);
            SetProp(so, "soundIcon", soundImg);
            SetProp(so, "hapticButton", hapticBtn);
            SetProp(so, "hapticIcon", hapticImg);
            SetObjectArray(so, "musicSprite", new Object[] { togOff, togOn });
            SetObjectArray(so, "soundSprite", new Object[] { togOff, togOn });
            SetObjectArray(so, "hapticSprite", new Object[] { togOff, togOn });
            SetProp(so, "languageDropdown", langDropdown);
            SetProp(so, "languageLabel", langLbl);
            so.FindProperty("enableThemeDropdown").boolValue = false;
            SetProp(so, "themeDropdown", null);
            SetProp(so, "rateUsButton", rateBtn);
            SetProp(so, "supportButton", supBtn);
            SetProp(so, "privacyButton", privBtn);
            SetProp(so, "versionLabel", verTxt);
            so.FindProperty("showSupportIdPrefix").boolValue = true;
            SetProp(so, "ingameButtonsGroup", ingame.gameObject);
            SetProp(so, "resumeButton", resumeBtn);
            SetProp(so, "homeButton", homeBtn);
            SetProp(so, "restartButton", restartBtn);
            SetProp(so, "closeButton", closeBtn);
            so.ApplyModifiedPropertiesWithoutUndo();

            closeBtn.transform.SetAsLastSibling();
            EditorUtility.SetDirty(p);
        }

        private static void BuildSettingToggleRow(
            RectTransform panel, string name, string iconPath, string title, float y,
            Sprite defaultTog, out Button btn, out Image iconImg)
        {
            var row = Place(Child(panel, name), new Vector2(0f, y), new Vector2(600f, 114f));
            Img(row, "Common/v4_cream_row.png", Color.white, false, false);
            Img(PlaceLeft(Child(row, "Icon"), new Vector2(56f, 0f), new Vector2(66f, 66f)), iconPath, Color.white, false, true);
            TextLeft(row, "Title", title, 30f, new Vector2(244f, 0f), new Vector2(280f, 52f), DarkBrown, false);
            var togRt = PlaceRight(Child(row, "ToggleBtn"), new Vector2(-98f, 0f), new Vector2(148f, 64f));
            iconImg = Img(togRt, null, Color.white, true, true);
            iconImg.sprite = defaultTog;
            btn = Get<Button>(togRt.gameObject);
            btn.targetGraphic = iconImg;
            Get<UIButtonFx>(togRt.gameObject);
        }

        private static Button BuildCreamPillLink(RectTransform parent, string name, string text)
        {
            var rt = Child(parent, name);
            var bg = Img(rt, "Common/v4_cream_tray.png", Color.white, true, false);
            var b = Get<Button>(rt.gameObject);
            b.targetGraphic = bg;
            Get<UIButtonFx>(rt.gameObject);
            TextStretch(rt, "Label", text, 22f, DarkBrown, TextAlignmentOptions.Center, false);
            return b;
        }

        private static void BuildVictoryPopup(RectTransform root)
        {
            var p = root.GetComponentInChildren<VictoryPopup>(true);
            if (p == null) return;
            var pRt = p.transform as RectTransform;

            // Preserve existing dragon art sprite + particle VFX children
            var vso = new SerializedObject(p);
            var oldDragonTr = vso.FindProperty("dragonArt")?.objectReferenceValue as Transform;
            Sprite dragonSpr = oldDragonTr != null ? oldDragonTr.GetComponent<Image>()?.sprite : null;
            if (dragonSpr == null) dragonSpr = pRt.Find("Panel")?.GetComponent<Image>()?.sprite;

            var confetti = pRt.Find("vfx_win_confetti");
            var sparkle = pRt.Find("ItemSparkleYellow");
            var dust = pRt.Find("MagicDust");
            if (confetti != null) confetti.SetParent(root, false);
            if (sparkle != null) sparkle.SetParent(root, false);
            if (dust != null) dust.SetParent(root, false);

            ClearChildren(pRt);

            var panel = SetupV4Modal(p, Vector2.zero, new Vector2(704f, 940f), "Common/v4_ribbon_gold.png", "VICTORY!", false, out _);

            if (confetti != null) confetti.SetParent(panel, false);
            if (sparkle != null) sparkle.SetParent(panel, false);
            if (dust != null) dust.SetParent(panel, false);

            Img(Place(Child(panel, "CelebrationBurst"), new Vector2(0f, 120f), new Vector2(540f, 540f)), "Backdrops/v4_celebration_burst.png", Color.white, false, true);

            // 3 Stars arc
            var starEmptyArr = new Object[3];
            var starFillArr = new Object[3];
            Vector2[] sPos = { new Vector2(-148f, 294f), new Vector2(0f, 324f), new Vector2(148f, 294f) };
            float[] sRot = { 12f, 0f, -12f };
            for (int i = 0; i < 3; i++)
            {
                float sz = i == 1 ? 132f : 112f;
                var sRt = Place(Child(panel, $"Star_{i}"), sPos[i], new Vector2(sz, sz));
                sRt.localRotation = Quaternion.Euler(0f, 0f, sRot[i]);
                var emp = Place(Child(sRt, "Empty"), Vector2.zero, new Vector2(sz, sz));
                Img(emp, "Icons/v4_star_empty.png", Color.white, false, true);
                var fill = Place(Child(sRt, "Fill"), Vector2.zero, new Vector2(sz, sz));
                Img(fill, "Icons/v4_star_gold.png", Color.white, false, true);
                starEmptyArr[i] = emp.gameObject;
                starFillArr[i] = fill.gameObject;
            }

            // Preserved Dragon art (3 star states)
            var dragon1Spr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/Popups/victory_dragon_1star.png");
            var dragon2Spr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/Popups/victory_dragon_2star.png");
            var dragon3Spr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/Popups/victory_dragon_3star.png");

            var dragRt = Place(Child(panel, "DragonArt"), new Vector2(0f, 94f), new Vector2(356f, 356f));
            var dragImg = Get<Image>(dragRt.gameObject);
            dragImg.sprite = dragon3Spr != null ? dragon3Spr : (dragonSpr != null ? dragonSpr : Spr("Icons/v4_koi_redyellow.png"));
            dragImg.preserveAspect = true;
            dragImg.raycastTarget = false;

            // Reward box
            var rewBox = Place(Child(panel, "RewardBox"), new Vector2(0f, -162f), new Vector2(420f, 104f));
            Img(rewBox, "Common/v4_cream_row.png", Color.white, false, false);
            Img(Place(Child(rewBox, "GemIcon"), new Vector2(-78f, 0f), new Vector2(68f, 74f)), "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var rewTxt = Text(rewBox, "RewardTxt", "+50", 48f, new Vector2(36f, 0f), new Vector2(210f, 68f), GoldText, TextAlignmentOptions.Center, true);

            var contBtn = Btn(panel, "ContinueBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -334f), new Vector2(428f, 128f), "CONTINUE", 46f);

            Wire(p, ("panel", panel), ("rewardText", rewTxt), ("dragonArt", dragRt), ("dragonArtImage", dragImg), ("dragon1StarSprite", dragon1Spr), ("dragon2StarSprite", dragon2Spr), ("dragon3StarSprite", dragon3Spr), ("continueButton", contBtn));
            WireArray(p, "starEmpty", starEmptyArr);
            WireArray(p, "starFill", starFillArr);
            EditorUtility.SetDirty(p);
        }

        private static void BuildFailedPopup(RectTransform root)
        {
            var p = root.GetComponentInChildren<FailedPopup>(true);
            if (p == null) return;
            var pRt = p.transform as RectTransform;

            // Preserve Failed fish sprite & CurrencyView + VFX
            var failedFishSpr = pRt.Find("Panel")?.GetComponent<Image>()?.sprite ?? pRt.Find("Image")?.GetComponent<Image>()?.sprite;
            var sparkle = pRt.Find("ItemSparkleYellow");
            var dust = pRt.Find("MagicDust");
            if (sparkle != null) sparkle.SetParent(root, false);
            if (dust != null) dust.SetParent(root, false);

            ClearChildren(pRt);

            var panel = SetupV4Modal(p, Vector2.zero, new Vector2(704f, 960f), "Common/v4_ribbon_crimson.png", "POND FULL!", false, out _);

            if (sparkle != null) sparkle.SetParent(panel, false);
            if (dust != null) dust.SetParent(panel, false);

            // Top currency pill centered cleanly above the ribbon
            CreateGemCurrencyPill(panel, "CurrencyView", new Vector2(0f, 592f), new Vector2(260f, 76f), out _);

            var artRt = Place(Child(panel, "FailedArt"), new Vector2(0f, 198f), new Vector2(290f, 290f));
            var artImg = Get<Image>(artRt.gameObject);
            artImg.sprite = failedFishSpr != null ? failedFishSpr : Spr("Icons/v4_koi_orange.png");
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;

            Text(panel, "Message", "The pond is full! Revive to continue.", 28f, new Vector2(0f, 14f), new Vector2(560f, 64f), MidBrown, TextAlignmentOptions.Center, false);

            var playOnBtn = Btn(panel, "PlayOnBtn", "Buttons/v4_btn_gold.png", new Vector2(0f, -104f), new Vector2(490f, 118f));
            Img(Place(Child(playOnBtn.transform, "Gem"), new Vector2(-152f, 9f), new Vector2(54f, 58f)), "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var gemPriceTxt = Text(playOnBtn.transform, "Price", "100", 38f, new Vector2(-64f, 9f), new Vector2(92f, 54f), GoldText, TextAlignmentOptions.Left, true);
            Text(playOnBtn.transform, "Label", "CONTINUE", 38f, new Vector2(74f, 9f), new Vector2(240f, 60f), Color.white, TextAlignmentOptions.Center, true);

            var adBtn = Btn(panel, "AdReviveBtn", "Buttons/v4_btn_blue.png", new Vector2(0f, -236f), new Vector2(490f, 118f));
            Img(Place(Child(adBtn.transform, "AdIcon"), new Vector2(-134f, 9f), new Vector2(58f, 58f)), "Icons/v4_icon_advideo.png", Color.white, false, true);
            Text(adBtn.transform, "Label", "FREE REVIVE", 36f, new Vector2(36f, 9f), new Vector2(320f, 60f), Color.white, TextAlignmentOptions.Center, true);

            var restartBtn = Btn(panel, "RestartBtn", "Buttons/v4_btn_red.png", new Vector2(0f, -366f), new Vector2(360f, 102f), "RESTART", 36f);

            Wire(p, ("panel", panel), ("playOnButton", playOnBtn), ("adReviveButton", adBtn),
                ("gemPriceText", gemPriceTxt), ("restartButton", restartBtn));
            EditorUtility.SetDirty(p);
        }

        private static void BuildRateUsPopup(RectTransform root)
        {
            var p = root.GetComponentInChildren<RateUsPopup>(true);
            if (p == null) return;
            ClearChildren(p.transform as RectTransform);

            var panel = SetupV4Modal(p, Vector2.zero, new Vector2(684f, 756f), "Common/v4_ribbon_blue.png", "RATE US", true, out var closeBtn);
            UnityEventTools.AddVoidPersistentListener(closeBtn.onClick, p.Close);

            Text(panel, "Title", "Enjoying Koi Flow?", 40f, new Vector2(0f, 198f), new Vector2(580f, 56f), DarkBrown, TextAlignmentOptions.Center, false);
            Text(panel, "Subtitle", "Tap a star to rate your pond puzzle adventure!", 26f, new Vector2(0f, 116f), new Vector2(540f, 76f), MidBrown, TextAlignmentOptions.Center, false);

            var tray = Place(Child(panel, "StarTray"), new Vector2(0f, 6f), new Vector2(576f, 128f));
            Img(tray, "Common/v4_cream_tray.png", Color.white, false, false);

            var stars = new Object[5];
            var fills = new Object[5];
            for (int i = 0; i < 5; i++)
            {
                var st = Place(Child(tray, $"Star_{i}"), new Vector2(-216f + 108f * i, 0f), new Vector2(96f, 96f));
                var bg = Img(st, "Icons/v4_star_empty.png", Color.white, true, true);
                var b = Get<Button>(st.gameObject);
                b.targetGraphic = bg;
                Get<UIButtonFx>(st.gameObject);

                var fill = Stretch(Child(st, "Fill"));
                Img(fill, "Icons/v4_star_gold.png", Color.white, false, true);
                stars[i] = b;
                fills[i] = fill.gameObject;
            }

            var submit = Btn(panel, "SubmitBtn", "Buttons/v4_btn_gold.png", new Vector2(0f, -152f), new Vector2(404f, 118f), "SUBMIT RATING", 34f);

            var laterBtn = Btn(panel, "LaterBtn", null, new Vector2(0f, -264f), new Vector2(300f, 52f));
            laterBtn.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            TextStretch(laterBtn.transform as RectTransform, "Label", "Maybe Later", 26f, MidBrown, TextAlignmentOptions.Center, false);

            Wire(p, ("panel", panel), ("submitButton", submit), ("laterButton", laterBtn));
            WireArray(p, "starButtons", stars);
            WireArray(p, "starFills", fills);
            closeBtn.transform.SetAsLastSibling();
            EditorUtility.SetDirty(p);
        }

        private static void BuildDailyTaskPopup(RectTransform root)
        {
            var p = root.GetComponentInChildren<DailyTaskPopup>(true);
            if (p == null) return;
            var pRt = p.transform as RectTransform;
            ClearChildren(pRt);

            var rt = Stretch(pRt);
            var dim = Stretch(Child(rt, "Dim"));
            var dimImg = Get<Image>(dim.gameObject);
            dimImg.sprite = null;
            dimImg.color = new Color(3f / 255f, 11f / 255f, 30f / 255f, 0.85f);
            dimImg.raycastTarget = true;
            dim.SetAsFirstSibling();

            // Panel has NO Image so inactive tabs sit behind ParchmentBg while scaling together in UIPopup.AnimateIn
            var panel = Place(Child(rt, "Panel"), new Vector2(0f, 56f), new Vector2(768f, 1268f));

            // 1. Inactive footer tabs tucked behind ParchmentBg
            var signBtn = BuildDailyFooterTab(panel, "Tab_SignIn", "Sign in", new Vector2(-272f, -26f), new Vector2(176f, 104f), active: false);
            var weekBtn = BuildDailyFooterTab(panel, "Tab_Weekly", "Weekly", new Vector2(96f, -26f), new Vector2(176f, 104f), active: false);
            var achBtn = BuildDailyFooterTab(panel, "Tab_Achieve", "Achieve", new Vector2(280f, -26f), new Vector2(176f, 104f), active: false);

            // 2. Parchment modal frame
            var parchRt = Stretch(Child(panel, "ParchmentBg"));
            Img(parchRt, "Common/v4_parchment_modal.png", Color.white, true, false);

            // 3. Active Daily tab in front of ParchmentBg so its flat top merges seamlessly into the cream interior
            var dailyBtn = BuildDailyFooterTab(panel, "Tab_Daily", "Daily", new Vector2(-88f, -20f), new Vector2(176f, 128f), active: true);
            var dailyBadge = PlaceTopRight(Child(dailyBtn.transform, "AlertBadge"), new Vector2(-2f, -20f), new Vector2(44f, 44f));
            Img(dailyBadge, "Icons/v4_alert_badge_red.png", Color.white, false, true);
            TextStretch(dailyBadge, "Label", "!", 24f, Color.white, TextAlignmentOptions.Center, false);

            // 4. Top cream card enclosing blue milestone bar + Refresh Timer
            var topCard = Place(Child(panel, "TopCard"), new Vector2(0f, 412f), new Vector2(664f, 236f));
            Img(topCard, "Common/v4_cream_row.png", Color.white, false, false);

            var blueBar = Place(Child(topCard, "BlueBar"), new Vector2(0f, 24f), new Vector2(638f, 162f));
            Img(blueBar, "Common/v4_daily_top_bar_bg.png", Color.white, false, false);

            var oTrack = Place(Child(blueBar, "OverallTrack"), new Vector2(-10f, 16f), new Vector2(500f, 26f));
            Img(oTrack, "Common/v4_daily_milestone_track.png", Color.white, false, false);
            var oFillRt = Stretch(Child(oTrack, "Fill"), 2f, 2f, 2f, 2f);
            var oFill = Get<SlicedFilledImage>(oFillRt.gameObject);
            oFill.sprite = Spr("Common/v4_progress_fill_gold.png");
            oFill.pixelsPerUnitMultiplier = 2.0f;
            oFill.fillDirection = SlicedFilledImage.FillDirection.Right;
            oFill.fillAmount = 0f;

            var starBadgeRt = Place(Child(blueBar, "StarBadge"), new Vector2(-260f, 16f), new Vector2(66f, 66f));
            Sprite starSpr = Spr("Icons/v4_daily_star_badge.png");
            Img(starBadgeRt, "Icons/v4_daily_star_badge.png", Color.white, false, true);
            var oLbl = Text(blueBar, "OverallLabel", "0", 24f, new Vector2(-260f, -44f), new Vector2(76f, 32f), Color.white, TextAlignmentOptions.Center, true);

            Sprite giftClosedSpr = AssetDatabase.LoadAssetAtPath<Sprite>(StreakGiftClosedPath);
            Sprite giftOpenSpr = AssetDatabase.LoadAssetAtPath<Sprite>(StreakGiftOpenPath);
            if (giftClosedSpr == null) Debug.LogWarning($"[V4Builder] Missing sprite: {StreakGiftClosedPath}");
            if (giftOpenSpr == null) Debug.LogWarning($"[V4Builder] Missing sprite: {StreakGiftOpenPath}");

            string[] marks = { "20", "40", "60", "80", "100" };
            var milestoneChests = new Image[marks.Length];
            var chestBtns = new Button[marks.Length];
            var chestGlows = new GameObject[marks.Length];
            var chestLabels = new TMP_Text[marks.Length];

            for (int m = 0; m < marks.Length; m++)
            {
                float x = -160f + m * 100f;
                var chestRt = Place(Child(blueBar, $"MChest_{m}"), new Vector2(x, 18f), new Vector2(70f, 70f));
                var chestImg = Get<Image>(chestRt.gameObject);
                chestImg.sprite = giftClosedSpr;
                chestImg.type = Image.Type.Simple;
                chestImg.preserveAspect = true;
                chestImg.color = Color.white;
                chestImg.raycastTarget = true;
                chestImg.enabled = true;

                var chestBtn = Get<Button>(chestRt.gameObject);
                chestBtn.targetGraphic = chestImg;
                Get<UIButtonFx>(chestRt.gameObject);

                var glowRt = PlaceTopRight(Child(chestRt, "Glow"), new Vector2(4f, -2f), new Vector2(28f, 28f));
                Img(glowRt, "Icons/v4_alert_badge_red.png", Color.white, false, true);
                TextStretch(glowRt, "Label", "!", 18f, Color.white, TextAlignmentOptions.Center, false);
                Get<RedDot>(glowRt.gameObject);
                glowRt.gameObject.SetActive(false);

                var mLbl = Text(blueBar, $"MLbl_{m}", marks[m], 24f, new Vector2(x, -44f), new Vector2(68f, 32f), Color.white, TextAlignmentOptions.Center, true);

                chestBtns[m] = chestBtn;
                milestoneChests[m] = chestImg;
                chestGlows[m] = glowRt.gameObject;
                chestLabels[m] = mLbl;
            }

            Img(Place(Child(topCard, "TimerIcon"), new Vector2(-146f, -86f), new Vector2(30f, 30f)), "Icons/v4_icon_timer.png", Color.white, false, true);
            var timerTxt = Text(topCard, "Timer", "Refresh Timer: 23:59:59", 24f, new Vector2(22f, -86f), new Vector2(300f, 36f), new Color32(110, 72, 42, 255), TextAlignmentOptions.Left, false);

            // 5. Daily mission rows
            var listRt = Place(Child(panel, "TaskList"), new Vector2(0f, -130f), new Vector2(664f, 824f));
            var vlg = Get<VerticalLayoutGroup>(listRt.gameObject);
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;

            var dso = new SerializedObject(p);
            var itemsProp = dso.FindProperty("items");
            itemsProp.arraySize = 5;
            Sprite gemSpr = Spr("Icons/v4_icon_gem_coin.png");

            for (int i = 0; i < 5; i++)
            {
                var row = Child(listRt, $"Task_{i}");
                row.sizeDelta = new Vector2(0f, 152f);
                var le = Get<LayoutElement>(row.gameObject);
                le.preferredHeight = 152f;
                Img(row, "Common/v4_cream_row.png", Color.white, false, false);

                var rBox = Child(row, "RewardBox");
                rBox.anchorMin = new Vector2(0f, 0f);
                rBox.anchorMax = new Vector2(0f, 1f);
                rBox.pivot = new Vector2(0.5f, 0.5f);
                rBox.offsetMin = new Vector2(3f, 3f);
                rBox.offsetMax = new Vector2(104f, -3f);
                Img(rBox, "Common/v4_daily_row_left_strip.png", Color.white, false, false);
                var rIcon = Img(Place(Child(rBox, "Icon"), new Vector2(0f, 18f), new Vector2(54f, 54f)), "Icons/v4_daily_star_badge.png", Color.white, false, true);
                var rAmt = Text(rBox, "Amount", "+20", 25f, new Vector2(0f, -32f), new Vector2(92f, 34f), DarkBrown, TextAlignmentOptions.Center, false);

                var tTitle = Text(row, "Title", $"Mission {i + 1}", 27f, new Vector2(-22f, 28f), new Vector2(312f, 44f), DarkBrown, TextAlignmentOptions.Left, false);

                var pTrack = Place(Child(row, "Progress"), new Vector2(-22f, -28f), new Vector2(308f, 36f));
                Img(pTrack, "Common/v4_daily_prog_track.png", Color.white, false, false);
                var pFillRt = Stretch(Child(pTrack, "Fill"), 2f, 2f, 2f, 2f);
                var pFill = Get<SlicedFilledImage>(pFillRt.gameObject);
                pFill.sprite = Spr("Common/v4_progress_fill_green.png");
                pFill.pixelsPerUnitMultiplier = 2.0f;
                pFill.fillDirection = SlicedFilledImage.FillDirection.Right;
                pFill.fillAmount = 0f;
                var pLbl = TextStretch(pTrack, "Label", "0/3", 22f, Color.white, TextAlignmentOptions.Center, true);

                var goBtn = Btn(row, "GoBtn", "Buttons/v4_btn_gold.png", new Vector2(232f, 0f), new Vector2(164f, 76f), "Go", 30f);
                var claimBtn = Btn(row, "ClaimBtn", "Buttons/v4_btn_green.png", new Vector2(232f, 0f), new Vector2(164f, 76f), "Claim", 29f);
                claimBtn.gameObject.SetActive(false);

                var chk = Place(Child(row, "Check"), new Vector2(232f, 0f), new Vector2(64f, 64f));
                Img(chk, "Icons/v4_avatar_check_badge.png", Color.white, false, true);
                chk.gameObject.SetActive(false);

                row.gameObject.SetActive(true);

                var el = itemsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("root").objectReferenceValue = row.gameObject;
                el.FindPropertyRelative("titleLabel").objectReferenceValue = tTitle;
                el.FindPropertyRelative("progressSlider").objectReferenceValue = pFill;
                el.FindPropertyRelative("progressLabel").objectReferenceValue = pLbl;
                el.FindPropertyRelative("rewardIcon").objectReferenceValue = rIcon;
                el.FindPropertyRelative("rewardLabel").objectReferenceValue = rAmt;
                el.FindPropertyRelative("goButton").objectReferenceValue = goBtn;
                el.FindPropertyRelative("claimButton").objectReferenceValue = claimBtn;
                el.FindPropertyRelative("checkmark").objectReferenceValue = chk.gameObject;
            }

            // 6. Ribbon Header (keep Panel/Header/Title path intact) + Close Button
            var header = Place(Child(panel, "Header"), new Vector2(0f, 630f), new Vector2(614f, 124f));
            Img(header, "Common/v4_ribbon_blue.png", Color.white, false, false);
            Text(header, "Title", "Daily", 44f, new Vector2(0f, 10f), new Vector2(416f, 70f), Color.white, TextAlignmentOptions.Center, true);

            var closeBtn = Btn(panel, "CloseBtn", "Icons/v4_btn_close_red.png", new Vector2(358f, 616f), new Vector2(84f, 88f));
            closeBtn.GetComponent<Image>().preserveAspect = true;

            SetProp(dso, "panel", panel);
            SetProp(dso, "timerLabel", timerTxt);
            SetProp(dso, "overallSlider", oFill);
            SetProp(dso, "overallProgressLabel", oLbl);
            SetProp(dso, "bonusGiftButton", chestBtns[4]);
            SetProp(dso, "bonusGiftIcon", milestoneChests[4]);
            SetProp(dso, "bonusGiftClosedSprite", giftClosedSpr);
            SetProp(dso, "bonusGiftOpenSprite", giftOpenSpr);
            SetProp(dso, "bonusClaimableGlow", chestGlows[4]);
            SetProp(dso, "gemSprite", gemSpr);
            SetProp(dso, "starSprite", starSpr);
            SetProp(dso, "starBadgeRt", starBadgeRt);
            SetProp(dso, "dailyTabAlertBadge", dailyBadge.gameObject);
            SetProp(dso, "closeButton", closeBtn);
            SetObjectArray(dso, "comingSoonTabButtons", new Object[] { signBtn, weekBtn, achBtn });
            var useV4Prop = dso.FindProperty("useV4VisualStyle");
            if (useV4Prop != null) useV4Prop.boolValue = true;
            var fmtProp = dso.FindProperty("timerFormat");
            if (fmtProp != null) fmtProp.stringValue = "Refresh Timer: {0:D2}:{1:D2}:{2:D2}";
            SetProp(dso, "v4AscendSprite", Spr("Boosters/v4_booster_art_ascend.png"));
            SetProp(dso, "v4RainbowSprite", Spr("Boosters/v4_booster_art_rainbow.png"));
            SetProp(dso, "v4ShuffleSprite", Spr("Boosters/v4_booster_art_shuffle.png"));
            SetObjectArray(dso, "milestoneChestImages", milestoneChests);
            SetObjectArray(dso, "milestoneChestButtons", chestBtns);
            SetObjectArray(dso, "milestoneChestGlows", chestGlows);
            SetObjectArray(dso, "milestoneChestLabels", chestLabels);
            SetProp(dso, "milestoneChestClosedSprite", giftClosedSpr);
            SetProp(dso, "milestoneChestOpenSprite", giftOpenSpr);
            SetProp(dso, "streakBannerRoot", null);
            dso.ApplyModifiedPropertiesWithoutUndo();

            closeBtn.transform.SetAsLastSibling();
            EditorUtility.SetDirty(p);
        }

        private static Button BuildDailyFooterTab(RectTransform parent, string name, string title, Vector2 pos, Vector2 size, bool active)
        {
            var rt = PlaceBottom(Child(parent, name), pos, size);
            var img = Img(rt, active ? "Common/v4_daily_tab_active.png" : "Common/v4_daily_tab_inactive.png", Color.white, true, false);
            var b = Get<Button>(rt.gameObject);
            b.targetGraphic = img;
            Get<UIButtonFx>(rt.gameObject);
            var lblRt = Stretch(Child(rt, "Label"), 6f, active ? 10f : 8f, 6f, active ? 38f : 28f);
            CreateStyledTmp(lblRt, title, active ? 29f : 26f, active ? DarkBrown : new Color32(240, 211, 180, 255), TextAlignmentOptions.Center, false);
            return b;
        }

        private static void BuildLuckySpinPopup(RectTransform root)
        {
            var p = root.GetComponentInChildren<LuckySpinPopup>(true);
            if (p == null) return;
            var pRt = p.transform as RectTransform;
            ClearChildren(pRt);

            var bg = Stretch(Child(pRt, "Dim"));
            var bgImg = Img(bg, "Backdrops/v4_bg_spin_radial.png", Color.white, true, false);
            bgImg.type = Image.Type.Simple;
            var burst = Stretch(Child(bg, "Starburst"));
            var burstImg = Img(burst, "Backdrops/v4_bg_spin_starburst.png", Color.white, false, false);
            burstImg.type = Image.Type.Simple;

            var panel = Stretch(Child(pRt, "Panel"));

            var header = PlaceTop(Child(panel, "Header"), new Vector2(0f, -214f), new Vector2(614f, 124f));
            Img(header, "Common/v4_ribbon_blue.png", Color.white, false, false);
            Text(header, "Title", "LUCKY SPIN", 44f, new Vector2(0f, 10f), new Vector2(416f, 70f), Color.white, TextAlignmentOptions.Center, true);
            var closeBtn = Btn(panel, "CloseBtn", "Icons/v4_btn_close_red.png", Vector2.zero, new Vector2(84f, 88f));
            PlaceTopRight(closeBtn.transform as RectTransform, new Vector2(-64f, -210f), new Vector2(84f, 88f));
            closeBtn.GetComponent<Image>().preserveAspect = true;

            // Gold-bordered Bonus Chest card
            var chestBox = PlaceTop(Child(panel, "BonusChestBox"), new Vector2(0f, -380f), new Vector2(760f, 120f));
            Img(chestBox, "Spin/v4_spin_bonus_card.png", Color.white, false, false);
            Text(chestBox, "Title", "BONUS CHEST", 26f, new Vector2(-56f, 32f), new Vector2(420f, 36f), new Color32(255, 228, 122, 255), TextAlignmentOptions.Center, true);
            var bTrack = Place(Child(chestBox, "Track"), new Vector2(-56f, -16f), new Vector2(576f, 46f));
            Img(bTrack, "Common/v4_progress_track.png", Color.white, false, false).pixelsPerUnitMultiplier = 1.85f;
            var bFillRt = Stretch(Child(bTrack, "Fill"), 6f, 6f, 6f, 6f);
            var bFill = Get<SlicedFilledImage>(bFillRt.gameObject);
            bFill.sprite = Spr("Common/v4_progress_fill_cyan.png");
            bFill.pixelsPerUnitMultiplier = 1.85f;
            bFill.fillDirection = SlicedFilledImage.FillDirection.Right;
            bFill.fillAmount = 0f;
            var bProgTxt = TextStretch(bTrack, "Label", "0 / 6", 25f, Color.white, TextAlignmentOptions.Center, true);
            var chestGlowImg = Img(Place(Child(chestBox, "ChestGlow"), new Vector2(296f, 0f), new Vector2(118f, 118f)), "Spin/v4_spin_chest_glow.png", Color.white, false, true);
            var bonusChestRt = Place(Child(chestBox, "Chest"), new Vector2(296f, 2f), new Vector2(92f, 100f));
            var bonusChestImg = Img(bonusChestRt, "Icons/v4_chest_gold.png", Color.white, true, true);
            var bonusChestBtn = Get<Button>(bonusChestRt.gameObject);
            bonusChestBtn.targetGraphic = bonusChestImg;
            Get<UIButtonFx>(bonusChestRt.gameObject);
            var bonusBadgeRt = PlaceTopRight(Child(bonusChestRt, "AlertBadge"), new Vector2(8f, 6f), new Vector2(36f, 36f));
            Img(bonusBadgeRt, "Icons/v4_alert_badge_red.png", Color.white, false, true);
            TextStretch(bonusBadgeRt, "Label", "!", 20f, Color.white, TextAlignmentOptions.Center, false);
            bonusBadgeRt.gameObject.SetActive(false);

            // Multi-Layer Spin Wheel (Center y=+10 preserving top CurrencyView headroom)
            Img(Place(Child(panel, "WheelOuterGlow"), new Vector2(0f, 10f), new Vector2(756f, 756f)), "Spin/v4_spin_outer_glow.png", Color.white, false, true);
            Img(Place(Child(panel, "WheelPedestalShadow"), new Vector2(0f, -354f), new Vector2(462f, 58f)), "Spin/v4_spin_pedestal_shadow.png", Color.white, false, true);

            var rimRt = Place(Child(panel, "WheelRim"), new Vector2(0f, 10f), new Vector2(744f, 744f));
            Img(rimRt, "Spin/v4_spin_rim.png", Color.white, false, true);

            var wheelRt = Place(Child(panel, "Wheel"), new Vector2(0f, 10f), new Vector2(550f, 550f));
            Img(wheelRt, "Spin/v4_spin_wheel.png", Color.white, false, true);
            Stretch(Child(wheelRt, "Segments"));

            var cfg = AssetDatabase.LoadAssetAtPath<LuckySpinConfig>(SpinConfigPath);

            var hubRt = Place(Child(panel, "WheelHub"), new Vector2(0f, 10f), new Vector2(156f, 156f));
            Img(hubRt, "Spin/v4_spin_hub.png", Color.white, false, true);
            TextStretch(hubRt, "Label", "SPIN", 38f, Color.white, TextAlignmentOptions.Center, true);

            var pointerRt = Place(Child(panel, "Pointer"), new Vector2(0f, 352f), new Vector2(116f, 116f));
            pointerRt.pivot = new Vector2(0.5f, 0.74f);
            Img(pointerRt, "Spin/v4_spin_pointer.png", Color.white, false, true);

            // Reset timer pill
            var resPill = Place(Child(panel, "ResetTimerPill"), new Vector2(0f, -432f), new Vector2(514f, 58f));
            Img(resPill, "Common/v4_navy_pill.png", Color.white, false, false);
            var resTxt = TextStretch(resPill, "Label", "Free Reset - 04:12:30", 25f, new Color32(203, 232, 255, 255), TextAlignmentOptions.Center, false);

            // Stacked Spin buttons (Free -> switches to Gem Spin when 0/1; Ad Spin below with (n/max))
            var freeBtn = Btn(panel, "SpinFreeBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -572f), new Vector2(562f, 132f));
            var freeMainTxt = Text(freeBtn.transform, "Label", "FREE SPIN!", 38f, new Vector2(0f, 20f), new Vector2(460f, 48f),
                Color.white, TextAlignmentOptions.Center, true);
            freeMainTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var freeCountTxt = Text(freeBtn.transform, "Count", cfg != null ? $"({cfg.freeSpinsPerDay}/{cfg.freeSpinsPerDay})" : "(1/1)",
                22f, new Vector2(0f, -13f), new Vector2(260f, 30f), new Color32(230, 255, 217, 255), TextAlignmentOptions.Center, true);
            freeCountTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var gemBtn = Btn(panel, "SpinGemBtn", "Buttons/v4_btn_purple.png", new Vector2(0f, -572f), new Vector2(562f, 132f));
            Img(Place(Child(gemBtn.transform, "GemIcon"), new Vector2(-56f, 20f), new Vector2(46f, 46f)),
                "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var gemMainTxt = Text(gemBtn.transform, "Label", "SPIN", 38f, new Vector2(28f, 20f), new Vector2(170f, 48f),
                Color.white, TextAlignmentOptions.Center, true);
            gemMainTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var gemPriceTxt = Text(gemBtn.transform, "Price", cfg != null ? $"{cfg.gemSpinCost} Gems" : "75 Gems",
                23f, new Vector2(0f, -13f), new Vector2(260f, 30f), new Color32(255, 228, 107, 255), TextAlignmentOptions.Center, true);
            gemPriceTxt.textWrappingMode = TextWrappingModes.NoWrap;
            gemBtn.gameObject.SetActive(false);

            var adBtn = Btn(panel, "SpinAdBtn", "Buttons/v4_btn_blue.png", new Vector2(0f, -734f), new Vector2(562f, 128f));
            Img(Place(Child(adBtn.transform, "AdIcon"), new Vector2(-56f, 20f), new Vector2(50f, 50f)),
                "Icons/v4_icon_advideo.png", Color.white, false, true);
            var adMainTxt = Text(adBtn.transform, "Label", "SPIN", 38f, new Vector2(30f, 20f), new Vector2(170f, 48f),
                Color.white, TextAlignmentOptions.Center, true);
            adMainTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var adCountTxt = Text(adBtn.transform, "Count", cfg != null ? $"({cfg.adSpinsPerDay}/{cfg.adSpinsPerDay})" : "(2/2)",
                22f, new Vector2(0f, -13f), new Vector2(260f, 30f), new Color32(217, 242, 255, 255), TextAlignmentOptions.Center, true);
            adCountTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var so = new SerializedObject(p);
            SetProp(so, "panel", panel);
            SetProp(so, "wheelTransform", wheelRt);
            SetProp(so, "pointerTransform", pointerRt);
            SetProp(so, "spinFreeButton", freeBtn);
            SetProp(so, "spinAdButton", adBtn);
            SetProp(so, "spinGemButton", gemBtn);
            SetProp(so, "freeCountText", freeCountTxt);
            SetProp(so, "adCountText", adCountTxt);
            SetProp(so, "gemPriceText", gemPriceTxt);
            SetProp(so, "gemCountText", null);
            SetProp(so, "closeButton", closeBtn);
            so.FindProperty("alwaysShowFreeAndAdButtons").boolValue = true;
            SetProp(so, "bonusChestSlider", bFill);
            SetProp(so, "bonusChestProgressText", bProgTxt);
            SetProp(so, "resetTimerText", resTxt);
            SetProp(so, "bonusChestButton", bonusChestBtn);
            SetProp(so, "bonusChestIcon", bonusChestImg);
            SetProp(so, "bonusChestReadyGlow", chestGlowImg.gameObject);
            SetProp(so, "bonusChestAlertBadge", bonusBadgeRt.gameObject);
            SetProp(so, "bonusChestClosedSprite", Spr("Icons/v4_chest_gold.png"));
            SetProp(so, "bonusChestOpenSprite", null);
            so.ApplyModifiedPropertiesWithoutUndo();

            ApplyLuckySpinPanelLayout(p);
            SyncLuckySpinWheelSegments(p);
        }

        private static void ApplyLuckySpinPanelLayout(LuckySpinPopup p)
        {
            if (p == null) return;
            var panel = p.transform.Find("Panel") as RectTransform;
            if (panel == null) return;

            var header = panel.Find("Header") as RectTransform;
            if (header != null) PlaceTop(header, new Vector2(0f, -224f), new Vector2(614f, 124f));

            var closeBtn = panel.Find("CloseBtn") as RectTransform;
            if (closeBtn != null) PlaceTopRight(closeBtn, new Vector2(-64f, -220f), new Vector2(84f, 88f));

            var chestBox = panel.Find("BonusChestBox") as RectTransform;
            if (chestBox != null) PlaceTop(chestBox, new Vector2(0f, -384f), new Vector2(760f, 120f));

            void SetPos(string name, Vector2 pos)
            {
                var rt = panel.Find(name) as RectTransform;
                if (rt != null) rt.anchoredPosition = pos;
            }

            SetPos("WheelOuterGlow", new Vector2(0f, 4f));
            SetPos("WheelRim", new Vector2(0f, 4f));
            SetPos("Wheel", new Vector2(0f, 4f));
            SetPos("WheelHub", new Vector2(0f, 4f));
            SetPos("Pointer", new Vector2(0f, 346f));
            SetPos("WheelPedestalShadow", new Vector2(0f, -360f));
            SetPos("ResetTimerPill", new Vector2(0f, -438f));
            SetPos("SpinFreeBtn", new Vector2(0f, -578f));
            SetPos("SpinGemBtn", new Vector2(0f, -578f));
            SetPos("SpinAdBtn", new Vector2(0f, -738f));
        }

        private static void SyncLuckySpinWheelSegments(LuckySpinPopup p)
        {
            if (p == null) return;
            var wheelRt = p.transform.Find("Panel/Wheel") as RectTransform;
            if (wheelRt == null) return;
            var segRoot = Stretch(Child(wheelRt, "Segments"));
            ClearChildren(segRoot);

            var cfg = AssetDatabase.LoadAssetAtPath<LuckySpinConfig>(SpinConfigPath);
            var boosters = AssetDatabase.LoadAssetAtPath<BoosterConfig>(BoosterConfigPath);
            Sprite gemSpr = Spr("Icons/v4_icon_gem_coin.png");
            Sprite gemBagSpr = Spr("Shop/v4_shop_gems_md.png");
            Sprite gemChestSpr = Spr("Icons/v4_chest_gold.png");
            Sprite ascendSpr = Spr("Boosters/v4_booster_art_ascend.png");
            Sprite rainbowSpr = Spr("Boosters/v4_booster_art_rainbow.png");
            Sprite shuffleSpr = Spr("Boosters/v4_booster_art_shuffle.png");
            Sprite heartSpr = Spr("Icons/v4_icon_heart.png");
            Sprite legacyFishSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/icon_fish.png");
            Material rainbowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/CarpFlow/Shaders/KoiTintUI_Rainbow.mat");

            if (cfg != null)
            {
                bool cfgDirty = false;
                if (cfg.heartIcon != heartSpr && heartSpr != null)
                {
                    cfg.heartIcon = heartSpr;
                    cfgDirty = true;
                }
                if (cfg.rareFishIcon == null && legacyFishSpr != null)
                {
                    cfg.rareFishIcon = legacyFishSpr;
                    cfgDirty = true;
                }
                if (cfg.rareFishMaterial == null && rainbowMat != null)
                {
                    cfg.rareFishMaterial = rainbowMat;
                    cfgDirty = true;
                }
                if (cfgDirty)
                {
                    EditorUtility.SetDirty(cfg);
                    AssetDatabase.SaveAssets();
                }
            }

            int count = cfg != null && cfg.segments.Length > 0 ? cfg.segments.Length : 8;
            float step = 360f / count;
            int maxGemAmt = 0;
            if (cfg != null)
            {
                for (int i = 0; i < cfg.segments.Length; i++)
                {
                    if (cfg.segments[i].reward.type == RewardType.Gems && cfg.segments[i].reward.amount > maxGemAmt)
                        maxGemAmt = cfg.segments[i].reward.amount;
                }
            }

            var segIcons = new Object[count];
            var segAmts = new Object[count];
            var segFrames = new Object[count];

            for (int i = 0; i < count; i++)
            {
                float rad = i * step * Mathf.Deg2Rad;
                Vector2 iconPos = new Vector2(Mathf.Sin(rad) * 196f, Mathf.Cos(rad) * 196f);
                Vector2 amtPos = new Vector2(Mathf.Sin(rad) * 120f, Mathf.Cos(rad) * 120f);

                var seg = Stretch(Child(segRoot, $"Seg_{i}"));
                var frameRt = Place(Child(seg, "Frame"), iconPos, new Vector2(74f, 74f));
                Img(frameRt, "Spin/v4_spin_booster_frame.png", Color.white, false, false);

                bool showFrame = false;
                Sprite segSpr = gemSpr;
                Material iconMat = null;
                float iconSize = 74f;
                string amtStr = "25";

                if (cfg != null && i < cfg.segments.Length)
                {
                    var r = cfg.segments[i].reward;
                    if (r.type == RewardType.RareRainbowFish)
                    {
                        segSpr = cfg.rareFishIcon != null ? cfg.rareFishIcon : legacyFishSpr;
                        iconMat = cfg.rareFishMaterial != null ? cfg.rareFishMaterial : rainbowMat;
                        showFrame = false;
                        iconSize = 86f;
                        amtStr = $"×{r.amount}";
                    }
                    else if (r.type == RewardType.InfiniteHearts)
                    {
                        segSpr = cfg.heartIcon != null ? cfg.heartIcon : heartSpr;
                        iconMat = null;
                        showFrame = false;
                        iconSize = 78f;
                        amtStr = $"{r.amount}m";
                    }
                    else if (r.IsBooster)
                    {
                        segSpr = r.Booster switch
                        {
                            BoosterId.DragonStorm => ascendSpr,
                            BoosterId.RainbowFish => rainbowSpr,
                            BoosterId.Vortex => shuffleSpr,
                            _ => boosters?.Get(r.Booster)?.icon,
                        };
                        if (segSpr == null) segSpr = gemSpr;
                        iconMat = null;
                        showFrame = true;
                        iconSize = 64f;
                        amtStr = $"×{r.amount}";
                    }
                    else
                    {
                        int bagMin = cfg != null && cfg.v4GemBagMinAmount > 0 ? cfg.v4GemBagMinAmount : 25;
                        if (maxGemAmt > 0 && r.amount >= maxGemAmt && gemChestSpr != null) segSpr = gemChestSpr;
                        else if (r.amount >= bagMin && gemBagSpr != null) segSpr = gemBagSpr;
                        else segSpr = gemSpr;
                        iconMat = null;
                        showFrame = false;
                        iconSize = 74f;
                        amtStr = $"{r.amount:N0}";
                    }
                }

                frameRt.gameObject.SetActive(showFrame);
                var icon = Img(Place(Child(seg, "Icon"), iconPos, new Vector2(iconSize, iconSize)), null, Color.white, false, true);
                icon.sprite = segSpr;
                icon.material = iconMat;
                icon.enabled = icon.sprite != null;

                var amt = Text(seg, "Amount", amtStr, 32f, amtPos, new Vector2(130f, 44f), Color.white, TextAlignmentOptions.Center, true);

                segFrames[i] = frameRt.gameObject;
                segIcons[i] = icon;
                segAmts[i] = amt;
            }

            var so = new SerializedObject(p);
            SetObjectArray(so, "segmentRewardIcons", segIcons);
            SetObjectArray(so, "segmentRewardAmounts", segAmts);
            SetObjectArray(so, "segmentIconFrames", segFrames);
            var v4SpinProp = so.FindProperty("useV4VisualStyle");
            if (v4SpinProp != null) v4SpinProp.boolValue = true;
            var uprightProp = so.FindProperty("keepSegmentsUpright");
            if (uprightProp != null) uprightProp.boolValue = true;
            SetProp(so, "v4GemSprite", gemSpr);
            SetProp(so, "v4GemBagSprite", gemBagSpr);
            SetProp(so, "v4GemChestSprite", gemChestSpr);
            SetProp(so, "v4AscendSprite", ascendSpr);
            SetProp(so, "v4RainbowSprite", rainbowSpr);
            SetProp(so, "v4ShuffleSprite", shuffleSpr);
            SetProp(so, "v4RareFishSprite", null);
            SetProp(so, "v4HeartSprite", heartSpr);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(p);
        }

        private static void BuildStarterPackPopup(RectTransform root)
        {
            var sp = root.GetComponentInChildren<StarterPackPopup>(true);
            if (sp == null)
            {
                var go = new GameObject("StarterPackPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(StarterPackPopup));
                go.layer = root.gameObject.layer;
                go.transform.SetParent(root, false);
                sp = go.GetComponent<StarterPackPopup>();
            }
            var spRt = Stretch(sp.transform as RectTransform);
            ClearChildren(spRt);

            var dim = Stretch(Child(spRt, "Dim"));
            var dimImg = Get<Image>(dim.gameObject);
            dimImg.sprite = null;
            dimImg.color = new Color(4f / 255f, 18f / 255f, 36f / 255f, 0.72f);
            dimImg.raycastTarget = true;

            var panel = Place(Child(spRt, "Panel"), Vector2.zero, new Vector2(760f, 1220f));
            Img(Place(Child(panel, "CelebrationGlow"), new Vector2(0f, 334f), new Vector2(780f, 780f)), "Shop/v4_starter_celebration_glow.png", Color.white, false, true);

            var frameRt = Stretch(Child(panel, "ModalFrame"));
            Img(frameRt, "Shop/v4_starter_modal_frame.png", Color.white, true, false);

            Text(panel, "Title", "STARTER DRAGON PACK", 38f, new Vector2(0f, 496f), new Vector2(680f, 56f), new Color32(255, 228, 107, 255), TextAlignmentOptions.Center, true);
            Img(Place(Child(panel, "HeroGlow"), new Vector2(0f, 314f), new Vector2(400f, 276f)), "Shop/v4_starter_hero_glow.png", Color.white, false, true);
            Img(Place(Child(panel, "ChestArt"), new Vector2(0f, 310f), new Vector2(288f, 310f)), "Shop/v4_shop_starter_chest.png", Color.white, false, true);

            var badge80 = Place(Child(panel, "Badge80Off"), new Vector2(205f, 427f), new Vector2(190f, 58f));
            Img(badge80, "Shop/v4_starter_badge_80off.png", Color.white, false, false);
            var discountBadgeTxt = TextStretch(badge80, "Label", "75% OFF", 29f, Color.white, TextAlignmentOptions.Center, false);
            discountBadgeTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var timerPill = Place(Child(panel, "TimerPill"), new Vector2(0f, 126f), new Vector2(420f, 54f));
            Img(timerPill, "Shop/v4_starter_timer_pill.png", Color.white, false, false);
            var timerTxt = TextStretch(timerPill, "Label", "Limited Offer - 23:59:59", 25f, new Color32(234, 216, 255, 255), TextAlignmentOptions.Center, false);
            timerTxt.textWrappingMode = TextWrappingModes.NoWrap;

            Text(panel, "SectionLabel", "PACK INCLUDES", 24f, new Vector2(0f, 54f), new Vector2(680f, 36f), new Color32(216, 191, 255, 255), TextAlignmentOptions.Center, false);

            var rewardRow = LayoutRow(panel, "RewardRow", 268f, 22f);
            Place(rewardRow, new Vector2(0f, -104f), new Vector2(676f, 268f));

            var cardNoAds = CardFlex(rewardRow, "Reward_NoAds", "Shop/v4_starter_reward_card_purple.png");
            Img(Place(Child(cardNoAds, "Icon"), new Vector2(0f, 54f), new Vector2(106f, 106f)), "Icons/v4_icon_noads.png", Color.white, false, true);
            var freeAdsTitleTxt = Text(cardNoAds, "Title", "Free 20", 28.5f, new Vector2(0f, -36f), new Vector2(192f, 40f), Color.white, TextAlignmentOptions.Center, false);
            freeAdsTitleTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var freeAdsSubTxt = Text(cardNoAds, "Sub", "Ad Skips", 28.5f, new Vector2(0f, -78f), new Vector2(192f, 40f), Color.white, TextAlignmentOptions.Center, false);
            freeAdsSubTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var cardGems = CardFlex(rewardRow, "Reward_Gems", "Shop/v4_starter_reward_card_gold.png");
            Img(Place(Child(cardGems, "Icon"), new Vector2(0f, 58f), new Vector2(118f, 116f)), "Shop/v4_shop_gems_md.png", Color.white, false, true);
            var gemsAmtTxt = Text(cardGems, "Amount", "900", 33f, new Vector2(0f, -32f), new Vector2(192f, 42f), new Color32(255, 225, 77, 255), TextAlignmentOptions.Center, true);
            Text(cardGems, "Sub", "Gems", 24f, new Vector2(0f, -76f), new Vector2(192f, 34f), new Color32(255, 240, 194, 255), TextAlignmentOptions.Center, false);

            var cardBoost = CardFlex(rewardRow, "Reward_Boosters", "Shop/v4_starter_reward_card_purple.png");
            Img(Place(Child(cardBoost, "Ascend"), new Vector2(-46f, 48f), new Vector2(70f, 68f)), "Boosters/v4_booster_art_ascend.png", Color.white, false, true);
            Img(Place(Child(cardBoost, "Shuffle"), new Vector2(46f, 48f), new Vector2(68f, 70f)), "Boosters/v4_booster_art_shuffle.png", Color.white, false, true);
            Img(Place(Child(cardBoost, "Rainbow"), new Vector2(0f, 62f), new Vector2(56f, 84f)), "Boosters/v4_booster_art_rainbow.png", Color.white, false, true);
            var boostersAmtTxt = Text(cardBoost, "Amount", "×3 All", 28f, new Vector2(0f, -34f), new Vector2(192f, 40f), new Color32(123, 227, 255, 255), TextAlignmentOptions.Center, false);
            Text(cardBoost, "Sub", "Boosters", 23f, new Vector2(0f, -76f), new Vector2(192f, 34f), new Color32(216, 194, 255, 255), TextAlignmentOptions.Center, false);

            var cmpRow = Place(Child(panel, "PriceCompareRow"), new Vector2(0f, -293f), new Vector2(676f, 52f));
            var cmpHlg = Get<HorizontalLayoutGroup>(cmpRow.gameObject);
            cmpHlg.spacing = 18f;
            cmpHlg.childAlignment = TextAnchor.MiddleCenter;
            cmpHlg.childControlWidth = cmpHlg.childControlHeight = false;
            cmpHlg.childForceExpandWidth = cmpHlg.childForceExpandHeight = false;
            var oldPriceTxt = Text(cmpRow, "OldPrice", "$7.99", 31f, Vector2.zero, new Vector2(98f, 48f), new Color32(197, 166, 245, 255), TextAlignmentOptions.Center, false);
            oldPriceTxt.fontStyle |= FontStyles.Strikethrough;
            oldPriceTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var saveChip = Place(Child(cmpRow, "SaveChip"), Vector2.zero, new Vector2(142f, 46f));
            Img(saveChip, "Shop/v4_starter_save_chip.png", Color.white, false, false);
            var saveChipTxt = TextStretch(saveChip, "Label", "SAVE 75%", 23f, new Color32(59, 24, 5, 255), TextAlignmentOptions.Center, false);
            saveChipTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var buyBtn = Btn(panel, "BuyBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -405f), new Vector2(518f, 132f), "$1.99", 48f);
            var buyLbl = buyBtn.transform.Find("Label").GetComponent<TMP_Text>();

            Text(panel, "FooterNote", "One-time offer - Instant unlock", 24f, new Vector2(0f, -517f), new Vector2(676f, 40f), new Color32(201, 176, 245, 255), TextAlignmentOptions.Center, false);

            var header = Place(Child(panel, "Header"), new Vector2(0f, 606f), new Vector2(616f, 124f));
            Img(header, "Common/v4_ribbon_gold.png", Color.white, false, false);
            Text(header, "Title", "STARTER PACK", 44f, new Vector2(0f, 10f), new Vector2(416f, 70f), Color.white, TextAlignmentOptions.Center, true);

            var closeBtn = Btn(panel, "CloseBtn", "Icons/v4_btn_close_red.png", new Vector2(353f, 610f), new Vector2(84f, 88f));
            closeBtn.GetComponent<Image>().preserveAspect = true;

            Wire(sp,
                ("panel", panel),
                ("buyButton", buyBtn),
                ("closeButton", closeBtn),
                ("buyButtonLabel", buyLbl),
                ("oldPriceText", oldPriceTxt),
                ("timerText", timerTxt),
                ("gemsAmountText", gemsAmtTxt),
                ("boostersAmountText", boostersAmtTxt),
                ("freeAdsTitleText", freeAdsTitleTxt),
                ("freeAdsSubText", freeAdsSubTxt),
                ("discountBadgeText", discountBadgeTxt),
                ("saveChipText", saveChipTxt));

            closeBtn.transform.SetAsLastSibling();
            sp.gameObject.SetActive(false);
            EditorUtility.SetDirty(sp);
        }

        private static void BuildDragonPassPopup(RectTransform root)
        {
            var dp = root.GetComponentInChildren<DragonPassPopup>(true);
            if (dp == null)
            {
                var go = new GameObject("DragonPassPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(DragonPassPopup));
                go.layer = root.gameObject.layer;
                go.transform.SetParent(root, false);
                dp = go.GetComponent<DragonPassPopup>();
            }
            var dpRt = Stretch(dp.transform as RectTransform);
            ClearChildren(dpRt);

            var dim = Stretch(Child(dpRt, "Dim"));
            var dimImg = Get<Image>(dim.gameObject);
            dimImg.sprite = null;
            dimImg.color = new Color(4f / 255f, 18f / 255f, 36f / 255f, 0.72f);
            dimImg.raycastTarget = true;

            var panel = Place(Child(dpRt, "Panel"), Vector2.zero, new Vector2(760f, 1244f));
            var celeb = Img(Place(Child(panel, "CelebrationGlow"), new Vector2(0f, 346f), new Vector2(680f, 680f)),
                "Shop/v4_starter_celebration_glow.png", new Color(1f, 1f, 1f, 0.72f), false, true);
            celeb.preserveAspect = true;

            var frameRt = Stretch(Child(panel, "ModalFrame"));
            var frameImg = Img(frameRt, "Shop/v4_pass_modal_frame.png", Color.white, true, false);
            frameImg.type = Image.Type.Simple;

            Img(Place(Child(panel, "HeroGlow"), new Vector2(0f, 407f), new Vector2(440f, 290f)),
                "Shop/v4_pass_hero_glow.png", Color.white, false, true);
            Img(Place(Child(panel, "HeroMedallion"), new Vector2(0f, 407f), new Vector2(193f, 193f)),
                "Shop/v4_pass_hero_medallion.png", Color.white, false, true);
            Img(Place(Child(panel, "HeroIcon"), new Vector2(0f, 407f), new Vector2(167f, 167f)),
                "Icons/v4_icon_pass.png", Color.white, false, true);

            var badge30 = Place(Child(panel, "Badge30Days"), new Vector2(176f, 471f), new Vector2(171f, 48f));
            Img(badge30, "Shop/v4_starter_badge_80off.png", Color.white, false, false);
            var badge30Txt = TextStretch(badge30, "Label", "30 DAYS", 24f, Color.white, TextAlignmentOptions.Center, false);
            badge30Txt.textWrappingMode = TextWrappingModes.NoWrap;

            var instantCard = Place(Child(panel, "InstantBonusCard"), new Vector2(0f, 236f), new Vector2(676f, 105f));
            Img(instantCard, "Shop/v4_pass_instant_card.png", Color.white, false, false).type = Image.Type.Simple;
            Img(PlaceLeft(Child(instantCard, "GemArt"), new Vector2(52f, 0f), new Vector2(70f, 68f)),
                "Shop/v4_shop_gems_sm.png", Color.white, false, true);
            var instantTitleTxt = TextLeft(instantCard, "Title", "+450 Gems Bonus", 30f,
                new Vector2(305f, 19f), new Vector2(400f, 42f), new Color32(255, 228, 107, 255), false);
            instantTitleTxt.fontSizeMin = 20f;
            instantTitleTxt.fontSizeMax = 30f;
            instantTitleTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var instantSubTxt = TextLeft(instantCard, "Sub", "Claimed immediately on join", 23f,
                new Vector2(305f, -18f), new Vector2(400f, 34f), new Color32(198, 224, 255, 255), false);
            instantSubTxt.fontSizeMin = 17f;
            instantSubTxt.fontSizeMax = 23f;
            instantSubTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var nowPill = PlaceRight(Child(instantCard, "NowPill"), new Vector2(-88f, 0f), new Vector2(140f, 48f));
            Img(nowPill, "Shop/v4_starter_save_chip.png", Color.white, false, false);
            var nowPillTxt = TextStretch(nowPill, "Label", "INSTANT", 22f, new Color32(59, 24, 5, 255), TextAlignmentOptions.Center, false);
            nowPillTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var secLbl = Text(panel, "SectionLabel", "INCLUDED FOR 30 DAYS", 23f, new Vector2(0f, 148f), new Vector2(676f, 36f),
                new Color32(163, 204, 255, 255), TextAlignmentOptions.Center, false);
            secLbl.textWrappingMode = TextWrappingModes.NoWrap;

            RectTransform BuildPerkRow(string rowName, float y, string cardSprite, string slotBgSprite, string iconSprite,
                Vector2 iconSize, bool stretchIconInset, string title, Color32 titleCol, string sub, Color32 subCol,
                string pillSprite, string pillText, Color32 pillTextCol, out TMP_Text outTitle, out TMP_Text outSub)
            {
                var row = Place(Child(panel, rowName), new Vector2(0f, y), new Vector2(676f, 101f));
                Img(row, cardSprite, Color.white, false, false).type = Image.Type.Simple;
                var slot = PlaceLeft(Child(row, "IconSlot"), new Vector2(55f, 0f), new Vector2(75f, 75f));
                if (!string.IsNullOrEmpty(slotBgSprite))
                {
                    var slotImg = Img(slot, slotBgSprite, Color.white, false, false);
                    if (slotBgSprite == "Shop/v4_pass_icon_slot.png") slotImg.type = Image.Type.Simple;
                }
                if (!string.IsNullOrEmpty(iconSprite))
                {
                    var iconRt = stretchIconInset
                        ? Stretch(Child(slot, "Icon"), 6f, 6f, 6f, 6f)
                        : Place(Child(slot, "Icon"), Vector2.zero, iconSize);
                    Img(iconRt, iconSprite, Color.white, false, true);
                }

                outTitle = TextLeft(row, "Title", title, 27.5f, new Vector2(305f, 18f), new Vector2(390f, 38f), titleCol, false);
                outTitle.fontSizeMin = 20f;
                outTitle.fontSizeMax = 27.5f;
                outTitle.textWrappingMode = TextWrappingModes.NoWrap;

                outSub = TextLeft(row, "Sub", sub, 22f, new Vector2(305f, -18f), new Vector2(390f, 34f), subCol, false);
                outSub.fontSizeMin = 17f;
                outSub.fontSizeMax = 22f;
                outSub.textWrappingMode = TextWrappingModes.NoWrap;

                var badge = PlaceRight(Child(row, "ValueBadge"), new Vector2(-90f, 0f), new Vector2(145f, 48f));
                Img(badge, pillSprite, Color.white, false, false).pixelsPerUnitMultiplier = 1.375f;
                var bLbl = TextStretch(badge, "Label", pillText, 21f, pillTextCol, TextAlignmentOptions.Center, false);
                bLbl.textWrappingMode = TextWrappingModes.NoWrap;
                return row;
            }

            BuildPerkRow("Benefit_DailyGems", 71f, "Shop/v4_pass_benefit_card_blue.png", "Shop/v4_pass_icon_slot.png",
                "Icons/v4_icon_gem_coin.png", new Vector2(44f, 53f), false,
                "60 Gems / Day", Color.white,
                "1,800 Gems total in 30 days", new Color32(169, 210, 255, 255),
                "Shop/v4_pass_pill_gold.png", "×30 DAYS", new Color32(255, 230, 128, 255),
                out var dailyTitleTxt, out var dailySubTxt);

            BuildPerkRow("Benefit_FreeAds", -43f, "Shop/v4_pass_benefit_card_blue.png", "Shop/v4_pass_icon_slot.png",
                "Icons/v4_icon_noads.png", new Vector2(52f, 52f), false,
                "No Forced Ads + 30 Skips", Color.white,
                "Skip ads for chests & spins", new Color32(169, 210, 255, 255),
                "Shop/v4_pass_pill_green.png", "NO ADS", new Color32(140, 255, 197, 255),
                out var adsTitleTxt, out var adsSubTxt);

            BuildPerkRow("Perk_MaxHearts", -157f, "Shop/v4_pass_benefit_card_blue.png", "Shop/v4_pass_icon_slot.png",
                "Icons/v4_icon_heart.png", new Vector2(52f, 52f), false,
                "Max Hearts 5 → 7", Color.white,
                "2× faster heart regeneration", new Color32(169, 210, 255, 255),
                "Shop/v4_pass_pill_rose.png", "+2 MAX", new Color32(255, 194, 212, 255),
                out _, out _);

            var passAvatarRow = BuildPerkRow("Perk_PassAvatar", -271f, "Shop/v4_pass_perk_card_pass.png", null,
                null, Vector2.zero, false,
                "Pass Avatar & Frame", new Color32(255, 228, 107, 255),
                "Sakura Fairy + Dragon Sovereign", new Color32(203, 228, 255, 255),
                "Shop/v4_pass_pill_purple.png", "PASS", new Color32(255, 241, 181, 255),
                out _, out _);
            var passIconSlot = passAvatarRow.Find("IconSlot") as RectTransform;
            if (passIconSlot != null)
            {
                var pMaskRt = Place(Child(passIconSlot, "PortraitMask"), new Vector2(0f, -1f), new Vector2(57f, 57f));
                var pMaskImg = Img(pMaskRt, "Common/v4_edit_frame_portrait_mask.png", Color.white, false, false);
                pMaskImg.type = Image.Type.Simple;
                Get<Mask>(pMaskRt.gameObject).showMaskGraphic = false;
                Img(Stretch(Child(pMaskRt, "Portrait")), "Avatars/v4_avatar_7.png", Color.white, false, true);
                var pFrameRt = Place(Child(passIconSlot, "PassFrameOverlay"), Vector2.zero, new Vector2(84f, 84f));
                Img(pFrameRt, "Frames/v4_avatar_frame_7_dragon.png", Color.white, false, true);
            }

            var valRow = Place(Child(panel, "ValueRow"), new Vector2(0f, -368f), new Vector2(676f, 48f));
            var valHlg = Get<HorizontalLayoutGroup>(valRow.gameObject);
            valHlg.spacing = 18f;
            valHlg.childAlignment = TextAnchor.MiddleCenter;
            valHlg.childControlWidth = valHlg.childControlHeight = false;
            valHlg.childForceExpandWidth = valHlg.childForceExpandHeight = false;
            var totalValTxt = Text(valRow, "TotalValue", "2,250 Gems Total Value", 27.5f, Vector2.zero, new Vector2(316f, 44f),
                new Color32(184, 218, 255, 255), TextAlignmentOptions.Right, false);
            totalValTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var totalCsf = Get<ContentSizeFitter>(totalValTxt.gameObject);
            totalCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            totalCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            var bestChip = Place(Child(valRow, "BestValueChip"), Vector2.zero, new Vector2(166f, 44f));
            Img(bestChip, "Shop/v4_starter_save_chip.png", Color.white, false, false);
            var bestLbl = TextStretch(bestChip, "Label", "BEST VALUE", 22f, new Color32(59, 24, 5, 255), TextAlignmentOptions.Center, false);
            bestLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var subBtn = Btn(panel, "SubscribeBtn", "Buttons/v4_btn_gold.png", new Vector2(0f, -477f), new Vector2(391f, 127f), "$4.99", 40f);
            var subBtnImg = subBtn.GetComponent<Image>();
            V4ThemePaletteHelper.ApplySlicedFit(subBtnImg, subBtnImg.sprite);
            var subBtnLbl = subBtn.transform.Find("Label").GetComponent<TMP_Text>();
            subBtnLbl.enableAutoSizing = true;
            subBtnLbl.fontSizeMin = 26f;
            subBtnLbl.fontSizeMax = 40f;
            subBtnLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var header = Place(Child(panel, "Header"), new Vector2(0f, 618f), new Vector2(615f, 123f));
            Img(header, "Common/v4_ribbon_gold.png", Color.white, false, false);
            var hdrTitle = Text(header, "Title", "DRAGON'S PASS", 44f, new Vector2(0f, 10f), new Vector2(440f, 70f), Color.white, TextAlignmentOptions.Center, true);
            hdrTitle.textWrappingMode = TextWrappingModes.NoWrap;

            var closeBtn = Btn(panel, "CloseBtn", "Icons/v4_btn_close_red.png", new Vector2(353f, 622f), new Vector2(84f, 88f));
            closeBtn.GetComponent<Image>().preserveAspect = true;

            Wire(dp,
                ("panel", panel),
                ("actionButton", subBtn),
                ("closeButton", closeBtn),
                ("actionButtonImage", subBtnImg),
                ("subscribeButtonSprite", Spr("Buttons/v4_btn_gold.png")),
                ("claimButtonSprite", Spr("Buttons/v4_btn_green.png")),
                ("passBadgePurpleSprite", Spr("Shop/v4_pass_pill_purple.png")),
                ("actionButtonLabel", subBtnLbl),
                ("durationBadgeText", badge30Txt),
                ("instantBonusTitleText", instantTitleTxt),
                ("instantBonusSubText", instantSubTxt),
                ("instantBonusPillText", nowPillTxt),
                ("dailyGemsTitleText", dailyTitleTxt),
                ("dailyGemsSubText", dailySubTxt),
                ("freeAdsTitleText", adsTitleTxt),
                ("freeAdsSubText", adsSubTxt),
                ("totalValueText", totalValTxt));

            closeBtn.transform.SetAsLastSibling();
            dp.gameObject.SetActive(false);
            EditorUtility.SetDirty(dp);
        }

        private static void BuildEditProfilePopup(RectTransform root)
        {
            var ep = root.GetComponentInChildren<EditProfilePopup>(true);
            if (ep == null)
            {
                var go = new GameObject("EditProfilePopup", typeof(RectTransform), typeof(CanvasGroup), typeof(EditProfilePopup));
                go.layer = root.gameObject.layer;
                go.transform.SetParent(root, false);
                ep = go.GetComponent<EditProfilePopup>();
            }
            BuildEditProfilePopup(ep);
        }

        private static void BuildEditProfilePopup(EditProfilePopup ep)
        {
            if (ep == null) return;
            var epRt = Stretch(ep.transform as RectTransform);
            ClearChildren(epRt);

            // 1. Dimmed backdrop (Figma rgba(4, 18, 36, 0.66))
            var dim = Stretch(Child(epRt, "Dim"));
            var dimImg = Get<Image>(dim.gameObject);
            dimImg.sprite = null;
            dimImg.color = new Color(4f / 255f, 18f / 255f, 36f / 255f, 0.66f);
            dimImg.raycastTarget = true;

            // 2. Parchment modal (Figma 1409:27173: 346x542 @ 2.1965x = 760x1190)
            var panel = Place(Child(epRt, "Panel"), Vector2.zero, new Vector2(760f, 1190f));
            var panelImg = Img(panel, "Common/v4_edit_profile_modal.png", Color.white, true, false);
            panelImg.pixelsPerUnitMultiplier = 1f;

            // 3. Preview card (Figma 1409:27176: 308x88 -> 676x193, y=+415)
            var previewCard = Place(Child(panel, "PreviewCard"), new Vector2(0f, 415f), new Vector2(676f, 193f));
            var previewImg = Img(previewCard, "Common/v4_edit_preview_card.png", Color.white, false, false);
            previewImg.type = Image.Type.Simple;

            var pAvFrame = PlaceLeft(Child(previewCard, "AvatarFrame"), new Vector2(98f, 2f), new Vector2(174f, 174f));
            var pPortMaskRt = Place(Child(pAvFrame, "PortraitMask"), new Vector2(0f, -2f), new Vector2(118f, 114f));
            var pPortMaskImg = Img(pPortMaskRt, "Common/v4_edit_frame_portrait_mask.png", Color.white, false, false);
            pPortMaskImg.type = Image.Type.Simple;
            Get<Mask>(pPortMaskRt.gameObject).showMaskGraphic = false;
            var prevAvImg = Img(Stretch(Child(pPortMaskRt, "Portrait")), "Avatars/v4_avatar_0.png", Color.white, false, true);

            var prevFrameImg = Img(Stretch(Child(pAvFrame, "FrameOverlay")), "Frames/v4_avatar_frame_0_classic_gold.png", Color.white, false, true);

            var pLvPill = Place(Child(pAvFrame, "LvPill"), new Vector2(0f, -66f), new Vector2(82f, 36f));
            Img(pLvPill, "Common/v4_edit_level_pill_gold.png", Color.white, false, false).type = Image.Type.Simple;
            var prevLvTxt = TextStretch(pLvPill, "Label", "Lv.12", 21f, new Color32(61, 24, 0, 255), TextAlignmentOptions.Center, false);
            prevLvTxt.fontSizeMax = 21f;
            prevLvTxt.fontSizeMin = 14f;
            prevLvTxt.textWrappingMode = TextWrappingModes.NoWrap;
            pLvPill.SetAsLastSibling();

            var prevNameTxt = Text(previewCard, "PreviewName", "Sperush_VN", 38f, new Vector2(76f, 38f), new Vector2(440f, 54f),
                new Color32(59, 32, 11, 255), TextAlignmentOptions.Left, false);
            prevNameTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var lgPill = Place(Child(previewCard, "LeaguePill"), new Vector2(-32f, -15f), new Vector2(233f, 44f));
            Img(lgPill, "Common/v4_edit_league_pill.png", Color.white, false, false).type = Image.Type.Simple;
            Img(PlaceLeft(Child(lgPill, "Star"), new Vector2(24f, 0f), new Vector2(26f, 26f)), "Icons/v4_star_gold.png", Color.white, false, true);
            var prevLgTxt = TextStretch(lgPill, "Label", "Legend I - #5", 22f, new Color32(255, 241, 181, 255), TextAlignmentOptions.Left, false);
            Stretch(prevLgTxt.rectTransform, 44f, 2f, 10f, 2f);
            prevLgTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var prevIdTxt = Text(previewCard, "PreviewId", "Player ID: #CF-402", 22f, new Vector2(76f, -62f), new Vector2(440f, 36f),
                new Color32(142, 112, 77, 255), TextAlignmentOptions.Left, false);
            prevIdTxt.textWrappingMode = TextWrappingModes.NoWrap;

            // 4. Name Input section (y=+280, +213)
            var nameHdr = Text(panel, "NameHdr", "PLAYER NAME", 23f, new Vector2(-183f, 280f), new Vector2(308f, 34f),
                new Color32(138, 96, 56, 255), TextAlignmentOptions.Left, false);
            nameHdr.textWrappingMode = TextWrappingModes.NoWrap;
            var charCntTxt = Text(panel, "CharCount", "10 / 16", 23f, new Vector2(271f, 280f), new Vector2(132f, 34f),
                new Color32(163, 129, 91, 255), TextAlignmentOptions.Right, false);
            charCntTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var inputRt = Place(Child(panel, "NameInput"), new Vector2(0f, 213f), new Vector2(676f, 88f));
            var hitImg = Get<Image>(inputRt.gameObject);
            hitImg.sprite = null;
            hitImg.color = new Color(1f, 1f, 1f, 0f);
            hitImg.raycastTarget = true;

            var fieldBg = Img(Stretch(Child(inputRt, "FieldBg"), -8f, -8f, -8f, -8f), "Common/v4_edit_input_field.png", Color.white, false, false);
            fieldBg.type = Image.Type.Simple;

            var inputArea = Stretch(Child(inputRt, "Text Area"), 30f, 12f, 96f, 12f);
            Get<RectMask2D>(inputArea.gameObject);
            var placeholderTxt = TextStretch(inputArea, "Placeholder", "Enter name...", 32f, new Color32(163, 129, 91, 255), TextAlignmentOptions.Left, false);
            placeholderTxt.enableAutoSizing = false;
            var inputTxt = TextStretch(inputArea, "Text", "Sperush_VN", 34f, new Color32(41, 23, 9, 255), TextAlignmentOptions.Left, false);
            inputTxt.enableAutoSizing = false;
            inputTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var pencilRt = PlaceRight(Child(inputRt, "Pencil"), new Vector2(-44f, 0f), new Vector2(62f, 62f));
            var pencilImg = Img(pencilRt, "Icons/v4_icon_edit_pencil.png", Color.white, true, true);
            var pencilBtn = Get<Button>(pencilRt.gameObject);
            pencilBtn.targetGraphic = pencilImg;
            Get<UIButtonFx>(pencilRt.gameObject);

            var inputField = Get<TMP_InputField>(inputRt.gameObject);
            inputField.targetGraphic = fieldBg;
            inputField.textViewport = inputArea;
            inputField.textComponent = inputTxt;
            inputField.placeholder = placeholderTxt;
            inputField.characterLimit = 16;
            inputField.customCaretColor = true;
            inputField.caretColor = new Color32(27, 154, 245, 255);
            inputField.caretWidth = 4;
            inputField.text = "Sperush_VN";

            // 4b. Segmented Tab Switcher: AVATARS | FRAMES (Figma 1409:27285: 308x38 @ 2.1965x = 676x84, y=+105)
            var tabTrack = Place(Child(panel, "ProfileTabSwitcher"), new Vector2(0f, 105f), new Vector2(676f, 84f));
            var trackImg = Img(tabTrack, "Common/v4_edit_tab_track.png", Color.white, false, false);
            V4ThemePaletteHelper.ApplySlicedFit(trackImg, trackImg.sprite);

            var avTabRt = Place(Child(tabTrack, "AvatarsTab"), new Vector2(-165f, 0f), new Vector2(330f, 66f));
            var avTabBg = Img(avTabRt, "Common/v4_edit_tab_active.png", Color.white, true, false);
            V4ThemePaletteHelper.ApplySlicedFit(avTabBg, avTabBg.sprite);
            var avTabBtn = Get<Button>(avTabRt.gameObject);
            avTabBtn.targetGraphic = avTabBg;
            Get<UIButtonFx>(avTabRt.gameObject);
            var avTabLbl = TextStretch(avTabRt, "Label", "AVATARS", 26f, Color.white, TextAlignmentOptions.Center, false);
            avTabLbl.verticalAlignment = VerticalAlignmentOptions.Middle;
            avTabLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var frTabRt = Place(Child(tabTrack, "FramesTab"), new Vector2(165f, 0f), new Vector2(330f, 66f));
            var frTabBg = Img(frTabRt, "Common/v4_edit_tab_active.png", new Color(1f, 1f, 1f, 0f), true, false);
            V4ThemePaletteHelper.ApplySlicedFit(frTabBg, frTabBg.sprite);
            var frTabBtn = Get<Button>(frTabRt.gameObject);
            frTabBtn.targetGraphic = frTabBg;
            Get<UIButtonFx>(frTabRt.gameObject);
            var frTabLbl = TextStretch(frTabRt, "Label", "FRAMES", 26f, new Color32(125, 96, 64, 255), TextAlignmentOptions.Center, false);
            frTabLbl.verticalAlignment = VerticalAlignmentOptions.Middle;
            frTabLbl.textWrappingMode = TextWrappingModes.NoWrap;

            // Section header row (y=+26)
            var avHdr = Text(panel, "AvHdr", "CHOOSE AVATAR", 23f, new Vector2(-161f, 26f), new Vector2(352f, 34f),
                new Color32(138, 96, 56, 255), TextAlignmentOptions.Left, false);
            avHdr.textWrappingMode = TextWrappingModes.NoWrap;
            var avSub = Text(panel, "AvSub", "1 / 8 Unlocked", 23f, new Vector2(215f, 26f), new Vector2(244f, 34f),
                new Color32(163, 129, 91, 255), TextAlignmentOptions.Right, false);
            avSub.textWrappingMode = TextWrappingModes.NoWrap;

            // 5a. Avatar Grid 4x2 (y=-176)
            var avGrid = Place(Child(panel, "AvatarGrid"), new Vector2(0f, -176f), new Vector2(674f, 328f));
            var glg = Get<GridLayoutGroup>(avGrid.gameObject);
            glg.cellSize = new Vector2(149f, 149f);
            glg.spacing = new Vector2(26f, 30f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 4;

            var avBtns = new Object[8];
            var avPorts = new Object[8];
            var avFrames = new Object[8];
            var avChecks = new Object[8];
            var avLockedFrames = new Object[8];
            var avLockedRimOuters = new Object[8];
            var avLockedRimInners = new Object[8];
            var avLockOverlays = new Object[8];
            var avLockVeils = new Object[8];
            var avLockIcons = new Object[8];
            var avLockPills = new Object[8];
            var avLockPillBgs = new Object[8];
            var avLockGemIcons = new Object[8];
            var avLockLabels = new Object[8];

            Sprite selSpr = Spr("Common/v4_edit_avatar_frame_selected.png");
            Sprite idleSpr = Spr("Common/v4_edit_avatar_frame_idle.png");
            Sprite lockGemOuterSpr = Spr("Common/v4_avatar_locked_frame_gem.png");
            Sprite lockGemInnerSpr = Spr("Common/v4_avatar_locked_inner_gem.png");
            Sprite lockPassOuterSpr = Spr("Common/v4_avatar_locked_frame_pass.png");
            Sprite lockPassInnerSpr = Spr("Common/v4_avatar_locked_inner_pass.png");
            Sprite lockVeilGemSpr = Spr("Common/v4_avatar_locked_veil_gem.png");
            Sprite lockVeilPassSpr = Spr("Common/v4_avatar_locked_veil_pass.png");
            Sprite lockSilverSpr = Spr("Icons/v4_avatar_lock_silver.png");
            Sprite lockGoldSpr = Spr("Icons/v4_avatar_lock_gold.png");
            Sprite lockPillGemSpr = Spr("Common/v4_avatar_locked_pill_gem.png");
            Sprite lockPillPassSpr = Spr("Common/v4_avatar_locked_pill_pass.png");

            for (int i = 0; i < 8; i++)
            {
                var meta = PlayerProfileStore.GetMeta(i);
                bool isLockedPreview = meta.LockKind != AvatarLockKind.Free;
                bool isPassPreview = meta.LockKind == AvatarLockKind.DragonPass;
                bool isGemPreview = meta.LockKind == AvatarLockKind.Gems;

                var item = Child(avGrid, $"Avatar_{i}");
                var itemHit = Get<Image>(item.gameObject);
                itemHit.sprite = null;
                itemHit.color = new Color(1f, 1f, 1f, 0f);
                itemHit.raycastTarget = true;

                var fImg = Img(Stretch(Child(item, "FrameBg"), -8.5f, -8.5f, -8.5f, -8.5f),
                    i == 0 ? "Common/v4_edit_avatar_frame_selected.png" : "Common/v4_edit_avatar_frame_idle.png",
                    Color.white, false, false);
                fImg.type = Image.Type.Simple;
                fImg.gameObject.SetActive(!isLockedPreview);

                var lockedFrameRt = Stretch(Child(item, "LockedFrameBg"));
                var rimOuterImg = Img(Stretch(Child(lockedFrameRt, "RimOuter")),
                    isPassPreview ? "Common/v4_avatar_locked_frame_pass.png" : "Common/v4_avatar_locked_frame_gem.png",
                    Color.white, false, false);
                rimOuterImg.type = Image.Type.Simple;
                var rimInnerImg = Img(Stretch(Child(lockedFrameRt, "RimInner"), 6.5f, 6.5f, 6.5f, 6.5f),
                    isPassPreview ? "Common/v4_avatar_locked_inner_pass.png" : "Common/v4_avatar_locked_inner_gem.png",
                    Color.white, false, false);
                rimInnerImg.type = Image.Type.Simple;
                var innerBevelImg = Img(Stretch(Child(lockedFrameRt, "InnerBevel"), 10f, 10f, 10f, 10f),
                    "Common/v4_solid_rounded.png",
                    isPassPreview ? new Color32(27, 16, 64, 255) : new Color32(15, 43, 86, 255), false, false);
                innerBevelImg.pixelsPerUnitMultiplier = 1f;
                lockedFrameRt.gameObject.SetActive(isLockedPreview);

                var b = Get<Button>(item.gameObject);
                b.targetGraphic = fImg;
                Get<UIButtonFx>(item.gameObject);

                var portMaskRt = Stretch(Child(item, "PortraitMask"), 11f, 11f, 11f, 11f);
                var portMaskImg = Img(portMaskRt, "Common/v4_avatar_locked_mystery_bg.png", Color.white, false, false);
                portMaskImg.type = Image.Type.Simple;
                var portMask = Get<Mask>(portMaskRt.gameObject);
                portMask.showMaskGraphic = false;

                var port = Img(Stretch(Child(portMaskRt, "Portrait")), $"Avatars/v4_avatar_{i}.png",
                    isLockedPreview
                        ? (isPassPreview ? new Color32(172, 150, 184, 255) : new Color32(148, 160, 182, 255))
                        : Color.white,
                    false, true);

                var lockOverlayRt = Stretch(Child(item, "LockOverlay"));
                var veilImg = Img(Stretch(Child(lockOverlayRt, "Veil"), 11f, 11f, 11f, 11f),
                    isPassPreview ? "Common/v4_avatar_locked_veil_pass.png" : "Common/v4_avatar_locked_veil_gem.png",
                    Color.white, false, false);
                veilImg.type = Image.Type.Simple;
                var topGlossImg = Img(PlaceTop(Child(lockOverlayRt, "TopGloss"), new Vector2(0f, -26f), new Vector2(105f, 22f)),
                    "Common/v4_avatar_locked_gloss.png", Color.white, false, false);
                topGlossImg.type = Image.Type.Simple;
                var lockIconImg = Img(Place(Child(lockOverlayRt, "LockIcon"), new Vector2(0f, 6f), new Vector2(72f, 83f)),
                    isPassPreview ? "Icons/v4_avatar_lock_gold.png" : "Icons/v4_avatar_lock_silver.png",
                    Color.white, false, true);

                var pillRt = Anchor(Child(lockOverlayRt, "UnlockPill"), 0.5f, 0f, 0.5f, 0.5f,
                    new Vector2(0f, 5f), new Vector2(isPassPreview ? 124f : 136f, isPassPreview ? 54f : 56f));
                var pillBgImg = Img(pillRt,
                    isPassPreview ? "Common/v4_avatar_locked_pill_pass.png" : "Common/v4_avatar_locked_pill_gem.png",
                    Color.white, false, false);
                pillBgImg.type = Image.Type.Simple;

                var pillHlg = Get<HorizontalLayoutGroup>(pillRt.gameObject);
                pillHlg.padding = new RectOffset(14, 14, 5, 11);
                pillHlg.spacing = 6f;
                pillHlg.childAlignment = TextAnchor.MiddleCenter;
                pillHlg.childControlWidth = true;
                pillHlg.childControlHeight = true;
                pillHlg.childForceExpandWidth = false;
                pillHlg.childForceExpandHeight = false;

                var gemIconRt = Child(pillRt, "GemIcon");
                var gemIconImg = Img(gemIconRt, "Icons/v4_icon_gem_coin.png", Color.white, false, true);
                var gemLe = Get<LayoutElement>(gemIconRt.gameObject);
                gemLe.preferredWidth = 28f;
                gemLe.preferredHeight = 33f;
                gemIconRt.gameObject.SetActive(isGemPreview);

                var pillLblRt = Child(pillRt, "Label");
                var pillLbl = CreateStyledTmp(pillLblRt,
                    isGemPreview ? meta.GemCost.ToString() : (isPassPreview ? "PASS" : "LOCKED"),
                    isPassPreview ? 22f : 23f,
                    isPassPreview ? new Color32(255, 241, 181, 255) : new Color32(255, 246, 199, 255),
                    TextAlignmentOptions.Center, false);
                pillLbl.textWrappingMode = TextWrappingModes.NoWrap;
                pillLbl.enableAutoSizing = false;
                var lblLe = Get<LayoutElement>(pillLblRt.gameObject);
                lblLe.preferredHeight = 32f;

                lockOverlayRt.gameObject.SetActive(isLockedPreview);

                var chk = Anchor(Child(item, "CheckBadge"), 1f, 1f, 0.5f, 0.5f, new Vector2(-15f, -13f), new Vector2(52f, 52f));
                Img(chk, "Icons/v4_avatar_check_badge.png", Color.white, false, true);
                chk.gameObject.SetActive(i == 0);
                chk.SetAsLastSibling();

                avBtns[i] = b;
                avPorts[i] = port;
                avFrames[i] = fImg;
                avChecks[i] = chk.gameObject;
                avLockedFrames[i] = lockedFrameRt.gameObject;
                avLockedRimOuters[i] = rimOuterImg;
                avLockedRimInners[i] = rimInnerImg;
                avLockOverlays[i] = lockOverlayRt.gameObject;
                avLockVeils[i] = veilImg;
                avLockIcons[i] = lockIconImg;
                avLockPills[i] = pillRt.gameObject;
                avLockPillBgs[i] = pillBgImg;
                avLockGemIcons[i] = gemIconRt.gameObject;
                avLockLabels[i] = pillLbl;
            }

            // 5b. Frame Grid 4x2 (Figma 16b v2: 1409:27306..27592, y=-176, 674x347, cell 149x149, spacing 26x49)
            var frGrid = Place(Child(panel, "FrameGrid"), new Vector2(0f, -176f), new Vector2(674f, 347f));
            var frGlg = Get<GridLayoutGroup>(frGrid.gameObject);
            frGlg.cellSize = new Vector2(149f, 149f);
            frGlg.spacing = new Vector2(26f, 49f);
            frGlg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            frGlg.constraintCount = 4;

            var frBtns = new Object[8];
            var frSlotBgs = new Object[8];
            var frPorts = new Object[8];
            var frArts = new Object[8];
            var frChecks = new Object[8];
            var frLockOverlays = new Object[8];
            var frLockVeils = new Object[8];
            var frLockIcons = new Object[8];
            var frLockPills = new Object[8];
            var frLockPillBgs = new Object[8];
            var frLockGemIcons = new Object[8];
            var frLockLabels = new Object[8];

            Sprite frSlotIdleSpr = Spr("Common/v4_edit_frame_slot_idle.png");
            Sprite frSlotSelSpr = Spr("Common/v4_edit_frame_slot_selected.png");

            for (int i = 0; i < 8; i++)
            {
                var fMeta = PlayerProfileStore.GetFrameMeta(i);
                bool isLockedF = fMeta.LockKind != FrameLockKind.Free;
                bool isPassF = fMeta.LockKind == FrameLockKind.DragonPass;
                bool isGemsF = fMeta.LockKind == FrameLockKind.Gems;

                var cell = Child(frGrid, $"Frame_{i}");
                var tile = Stretch(Child(cell, "Tile"));

                var slotBgImg = Img(Stretch(Child(tile, "SlotBg")),
                    i == 0 ? "Common/v4_edit_frame_slot_selected.png" : "Common/v4_edit_frame_slot_idle.png",
                    new Color(1f, 1f, 1f, 0f), true, false);
                slotBgImg.type = Image.Type.Simple;

                var fBtn = Get<Button>(cell.gameObject);
                fBtn.targetGraphic = slotBgImg;
                Get<UIButtonFx>(cell.gameObject);

                var fMaskRt = Place(Child(tile, "PortraitMask"), Vector2.zero, new Vector2(97f, 97f));
                var fMaskImg = Img(fMaskRt, "Common/v4_edit_frame_portrait_mask.png", Color.white, false, false);
                fMaskImg.type = Image.Type.Simple;
                Get<Mask>(fMaskRt.gameObject).showMaskGraphic = false;

                var fPortImg = Img(Stretch(Child(fMaskRt, "Portrait")), "Avatars/v4_avatar_0.png",
                    isLockedF ? (isPassF ? new Color32(172, 150, 184, 255) : new Color32(148, 160, 182, 255)) : Color.white,
                    false, true);

                var fArtRt = Place(Child(tile, "FrameArt"), Vector2.zero, new Vector2(142f, 142f));
                var fArtImg = Img(fArtRt, null, Color.white, false, true);
                if (_avatarFrames != null && i < _avatarFrames.Length && _avatarFrames[i] != null)
                    fArtImg.sprite = _avatarFrames[i];

                var fLockOvRt = Stretch(Child(tile, "LockOverlay"));
                var fVeilImg = Img(Place(Child(fLockOvRt, "Veil"), Vector2.zero, new Vector2(97f, 97f)),
                    isPassF ? "Common/v4_avatar_locked_veil_pass.png" : "Common/v4_avatar_locked_veil_gem.png",
                    Color.white, false, false);
                fVeilImg.type = Image.Type.Simple;
                var fLockIconImg = Img(Place(Child(fLockOvRt, "LockIcon"), new Vector2(0f, 11f), new Vector2(62f, 70f)),
                    isPassF ? "Icons/v4_avatar_lock_gold.png" : "Icons/v4_avatar_lock_silver.png",
                    Color.white, false, true);

                var fPillRt = Anchor(Child(fLockOvRt, "UnlockPill"), 0.5f, 0f, 0.5f, 0.5f,
                    new Vector2(0f, 5f), new Vector2(isPassF ? 124f : 136f, isPassF ? 54f : 56f));
                var fPillBgImg = Img(fPillRt,
                    isPassF ? "Common/v4_avatar_locked_pill_pass.png" : "Common/v4_avatar_locked_pill_gem.png",
                    Color.white, false, false);
                fPillBgImg.type = Image.Type.Simple;

                var fPillHlg = Get<HorizontalLayoutGroup>(fPillRt.gameObject);
                fPillHlg.padding = new RectOffset(12, 12, 5, 11);
                fPillHlg.spacing = 6f;
                fPillHlg.childAlignment = TextAnchor.MiddleCenter;
                fPillHlg.childControlWidth = true;
                fPillHlg.childControlHeight = true;
                fPillHlg.childForceExpandWidth = false;
                fPillHlg.childForceExpandHeight = false;

                var fGemIconRt = Child(fPillRt, "GemIcon");
                Img(fGemIconRt, "Icons/v4_icon_gem_coin.png", Color.white, false, true);
                var fGemLe = Get<LayoutElement>(fGemIconRt.gameObject);
                fGemLe.preferredWidth = 28f;
                fGemLe.preferredHeight = 33f;
                fGemIconRt.gameObject.SetActive(isGemsF);

                var fPillLblRt = Child(fPillRt, "Label");
                string pillStr = fMeta.LockKind switch
                {
                    FrameLockKind.Level => $"Lv.{fMeta.UnlockParam}",
                    FrameLockKind.Gems => fMeta.UnlockParam.ToString(),
                    FrameLockKind.Chapter => $"CHAPTER.{fMeta.UnlockParam}",
                    FrameLockKind.DragonPass => "PASS",
                    _ => "FREE",
                };
                var fPillLbl = CreateStyledTmp(fPillLblRt, pillStr, isPassF ? 22f : 23f,
                    isPassF ? new Color32(255, 241, 181, 255) : new Color32(255, 246, 199, 255),
                    TextAlignmentOptions.Center, false);
                fPillLbl.textWrappingMode = TextWrappingModes.NoWrap;
                fPillLbl.enableAutoSizing = true;
                fPillLbl.fontSizeMin = 14f;
                fPillLbl.fontSizeMax = isPassF ? 22f : 23f;
                var fLblLe = Get<LayoutElement>(fPillLblRt.gameObject);
                fLblLe.preferredHeight = 32f;

                fLockOvRt.gameObject.SetActive(isLockedF);

                var fChk = Anchor(Child(tile, "CheckBadge"), 1f, 1f, 0.5f, 0.5f, new Vector2(-15f, -13f), new Vector2(48f, 48f));
                Img(fChk, "Icons/v4_avatar_check_badge.png", Color.white, false, true);
                fChk.gameObject.SetActive(i == 0);
                fChk.SetAsLastSibling();

                frBtns[i] = fBtn;
                frSlotBgs[i] = slotBgImg;
                frPorts[i] = fPortImg;
                frArts[i] = fArtImg;
                frChecks[i] = fChk.gameObject;
                frLockOverlays[i] = fLockOvRt.gameObject;
                frLockVeils[i] = fVeilImg;
                frLockIcons[i] = fLockIconImg;
                frLockPills[i] = fPillRt.gameObject;
                frLockPillBgs[i] = fPillBgImg;
                frLockGemIcons[i] = fGemIconRt.gameObject;
                frLockLabels[i] = fPillLbl;
            }
            frGrid.gameObject.SetActive(false);

            // 6. Actions row (Figma 1409:27265..27270: Cancel 114x48 & Save 184x48, y=-492)
            var cancelRt = Place(Child(panel, "CancelBtn"), new Vector2(-213f, -492f), new Vector2(258f, 106f));
            var cancelImg = Img(cancelRt, "Buttons/v4_edit_btn_cancel.png", Color.white, true, false);
            cancelImg.type = Image.Type.Simple;
            var cancelBtn = Get<Button>(cancelRt.gameObject);
            cancelBtn.targetGraphic = cancelImg;
            Get<UIButtonFx>(cancelRt.gameObject);
            var cancelLbl = CreateStyledTmp(Stretch(Child(cancelRt, "Label"), 12f, 16f, 12f, 4f), "CANCEL", 33f, Color.white, TextAlignmentOptions.Center, true);
            cancelLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var saveRt = Place(Child(panel, "SaveBtn"), new Vector2(136f, -492f), new Vector2(404f, 106f));
            var saveImg = Img(saveRt, "Buttons/v4_edit_btn_save.png", Color.white, true, false);
            saveImg.type = Image.Type.Simple;
            var saveBtn = Get<Button>(saveRt.gameObject);
            saveBtn.targetGraphic = saveImg;
            Get<UIButtonFx>(saveRt.gameObject);
            var saveLbl = CreateStyledTmp(Stretch(Child(saveRt, "Label"), 12f, 16f, 12f, 4f), "SAVE", 38f, Color.white, TextAlignmentOptions.Center, true);
            saveLbl.textWrappingMode = TextWrappingModes.NoWrap;

            // 7. Glossy header ribbon & red Close button (y=+592)
            var header = Place(Child(panel, "Header"), new Vector2(0f, 592f), new Vector2(606f, 108f));
            Img(header, "Common/v4_edit_profile_ribbon.png", Color.white, false, false).type = Image.Type.Simple;
            var hdrTitle = Text(header, "Title", "EDIT PROFILE", 42f, new Vector2(0f, 6f), new Vector2(490f, 80f),
                Color.white, TextAlignmentOptions.Center, true);
            hdrTitle.textWrappingMode = TextWrappingModes.NoWrap;

            var closeBtn = Btn(panel, "CloseBtn", "Icons/v4_btn_close_red.png", new Vector2(353f, 592f), new Vector2(88f, 92f));
            closeBtn.GetComponent<Image>().preserveAspect = true;

            var so = new SerializedObject(ep);
            SetProp(so, "panel", panel);
            SetProp(so, "previewAvatarImg", prevAvImg);
            SetProp(so, "previewFrameImg", prevFrameImg);
            SetProp(so, "previewNameText", prevNameTxt);
            SetProp(so, "previewLevelText", prevLvTxt);
            SetProp(so, "previewLeagueText", prevLgTxt);
            SetProp(so, "previewIdText", prevIdTxt);
            SetProp(so, "nameInput", inputField);
            SetProp(so, "charCountText", charCntTxt);
            SetProp(so, "pencilButton", pencilBtn);
            SetProp(so, "avatarsTabButton", avTabBtn);
            SetProp(so, "framesTabButton", frTabBtn);
            SetProp(so, "avatarsTabBg", avTabBg);
            SetProp(so, "framesTabBg", frTabBg);
            SetProp(so, "avatarsTabLabel", avTabLbl);
            SetProp(so, "framesTabLabel", frTabLbl);
            SetProp(so, "activeTabPillSprite", Spr("Common/v4_edit_tab_active.png"));
            SetProp(so, "sectionHeaderText", avHdr);
            SetProp(so, "avatarGridRoot", avGrid.gameObject);
            SetProp(so, "frameGridRoot", frGrid.gameObject);
            SetProp(so, "avatarCountText", avSub);
            SetObjectArray(so, "avatarButtons", avBtns);
            SetObjectArray(so, "avatarPortraits", avPorts);
            SetObjectArray(so, "avatarFrames", avFrames);
            SetObjectArray(so, "avatarCheckBadges", avChecks);
            SetObjectArray(so, "avatarSprites", _avatars);
            SetProp(so, "selectedFrameSprite", selSpr);
            SetProp(so, "idleFrameSprite", idleSpr);
            SetObjectArray(so, "avatarLockedFrameRoots", avLockedFrames);
            SetObjectArray(so, "avatarLockedRimOuters", avLockedRimOuters);
            SetObjectArray(so, "avatarLockedRimInners", avLockedRimInners);
            SetObjectArray(so, "avatarLockOverlays", avLockOverlays);
            SetObjectArray(so, "avatarLockVeils", avLockVeils);
            SetObjectArray(so, "avatarLockIcons", avLockIcons);
            SetObjectArray(so, "avatarLockPills", avLockPills);
            SetObjectArray(so, "avatarLockPillBgs", avLockPillBgs);
            SetObjectArray(so, "avatarLockGemIcons", avLockGemIcons);
            SetObjectArray(so, "avatarLockLabels", avLockLabels);
            SetProp(so, "lockedGemFrameOuterSprite", lockGemOuterSpr);
            SetProp(so, "lockedGemFrameInnerSprite", lockGemInnerSpr);
            SetProp(so, "lockedPassFrameOuterSprite", lockPassOuterSpr);
            SetProp(so, "lockedPassFrameInnerSprite", lockPassInnerSpr);
            SetProp(so, "lockedVeilGemSprite", lockVeilGemSpr);
            SetProp(so, "lockedVeilPassSprite", lockVeilPassSpr);
            SetProp(so, "lockIconSilverSprite", lockSilverSpr);
            SetProp(so, "lockIconGoldSprite", lockGoldSpr);
            SetProp(so, "lockPillGemSprite", lockPillGemSpr);
            SetProp(so, "lockPillPassSprite", lockPillPassSpr);
            SetObjectArray(so, "frameButtons", frBtns);
            SetObjectArray(so, "frameSlotBgs", frSlotBgs);
            SetObjectArray(so, "frameAvatarPortraits", frPorts);
            SetObjectArray(so, "frameArtImages", frArts);
            SetObjectArray(so, "frameCheckBadges", frChecks);
            SetObjectArray(so, "frameNameLabels", System.Array.Empty<Object>());
            SetObjectArray(so, "frameLockOverlays", frLockOverlays);
            SetObjectArray(so, "frameLockVeils", frLockVeils);
            SetObjectArray(so, "frameLockIcons", frLockIcons);
            SetObjectArray(so, "frameLockPills", frLockPills);
            SetObjectArray(so, "frameLockPillBgs", frLockPillBgs);
            SetObjectArray(so, "frameLockGemIcons", frLockGemIcons);
            SetObjectArray(so, "frameLockLabels", frLockLabels);
            SetObjectArray(so, "frameSprites", _avatarFrames);
            SetProp(so, "frameSlotIdleSprite", frSlotIdleSpr);
            SetProp(so, "frameSlotSelectedSprite", frSlotSelSpr);
            SetProp(so, "cancelButton", cancelBtn);
            SetProp(so, "saveButton", saveBtn);
            SetProp(so, "closeButton", closeBtn);
            so.ApplyModifiedPropertiesWithoutUndo();

            ep.gameObject.SetActive(false);
            closeBtn.transform.SetAsLastSibling();
            EditorUtility.SetDirty(ep);
        }

        private static void BuildConfirmPurchasePopup(RectTransform root)
        {
            var cp = root.GetComponentInChildren<ConfirmPurchasePopup>(true);
            if (cp == null)
            {
                var go = new GameObject("ConfirmPurchasePopup", typeof(RectTransform), typeof(CanvasGroup), typeof(ConfirmPurchasePopup));
                go.layer = root.gameObject.layer;
                go.transform.SetParent(root, false);
                cp = go.GetComponent<ConfirmPurchasePopup>();
            }
            BuildConfirmPurchasePopup(cp);
        }

        private static void AddTextDropShadow(TMP_Text label, Color32 color, Vector2 distance)
        {
            if (label == null) return;
            var sh = Get<UnityEngine.UI.Shadow>(label.gameObject);
            sh.effectColor = color;
            sh.effectDistance = distance;
            sh.useGraphicAlpha = true;
        }

        private static void BuildConfirmPurchasePopup(ConfirmPurchasePopup cp)
        {
            if (cp == null) return;
            var cpRt = Stretch(cp.transform as RectTransform);
            ClearChildren(cpRt);

            // 1. Dimmed backdrop (Figma 989:6023: rgba(4, 18, 36, 0.65))
            var dim = Stretch(Child(cpRt, "Dim"));
            var dimImg = Get<Image>(dim.gameObject);
            dimImg.sprite = null;
            dimImg.color = new Color(4f / 255f, 18f / 255f, 36f / 255f, 0.65f);
            dimImg.raycastTarget = true;

            // 2. Wood-framed parchment modal (Figma 989:6031: 328x323 -> 720x709 at 2.195x, center Y=+36)
            var panel = Place(Child(cpRt, "Panel"), new Vector2(0f, 36f), new Vector2(720f, 709f));
            var panelImg = Img(panel, "Common/v4_edit_profile_modal.png", Color.white, true, false);
            panelImg.type = Image.Type.Sliced;
            panelImg.pixelsPerUnitMultiplier = 1.2f;

            // 3. ItemPreviewCard (Figma 989:6034: 286x156 -> 628x342, y=+100)
            var previewCard = Place(Child(panel, "ItemPreviewCard"), new Vector2(0f, 100f), new Vector2(628f, 342f));
            var previewImg = Img(previewCard, "Common/v4_edit_preview_card.png", Color.white, false, false);
            previewImg.type = Image.Type.Sliced;
            previewImg.pixelsPerUnitMultiplier = 1f;

            var glowRt = Place(Child(previewCard, "AvatarGlow"), new Vector2(0f, 44f), new Vector2(255f, 255f));
            Img(glowRt, "Common/v4_confirm_avatar_glow.png", Color.white, false, true);

            var heroFrame = Place(Child(previewCard, "HeroAvatarFrame"), new Vector2(0f, 44f), new Vector2(193f, 193f));
            Img(heroFrame, "Common/v4_edit_avatar_frame_gold.png", Color.white, false, false).type = Image.Type.Simple;
            var heroMaskRt = Stretch(Child(heroFrame, "PortraitMask"), 22f, 22f, 22f, 22f);
            var heroMaskImg = Img(heroMaskRt, "Common/v4_avatar_locked_mystery_bg.png", Color.white, false, false);
            heroMaskImg.type = Image.Type.Simple;
            var heroMask = Get<Mask>(heroMaskRt.gameObject);
            heroMask.showMaskGraphic = false;
            var heroPort = Img(Stretch(Child(heroMaskRt, "HeroPortrait")),
                "Avatars/v4_avatar_6.png", Color.white, false, true);
            var heroGloss = Img(PlaceTop(Child(heroFrame, "TopGloss"), new Vector2(0f, -40f), new Vector2(136f, 33f)),
                "Common/v4_home_avatar_gloss.png", Color.white, false, false);
            heroGloss.type = Image.Type.Simple;

            var sparkleTl = Place(Child(previewCard, "SparkleTL"), new Vector2(-114f, 125f), new Vector2(31f, 31f));
            Img(sparkleTl, "Icons/v4_confirm_sparkle.png", Color.white, false, true);
            var sparkleBr = Place(Child(previewCard, "SparkleBR"), new Vector2(103f, -26f), new Vector2(26f, 26f));
            Img(sparkleBr, "Icons/v4_confirm_sparkle.png", Color.white, false, true);

            var itemTitle = Text(previewCard, "ItemTitle", "Ocean Mage", 35f, new Vector2(0f, -86f), new Vector2(600f, 48f),
                new Color32(59, 32, 11, 255), TextAlignmentOptions.Center, false);
            itemTitle.textWrappingMode = TextWrappingModes.NoWrap;

            var pricePill = Place(Child(previewCard, "PricePill"), new Vector2(0f, -130f), new Vector2(212f, 64f));
            var existingCsf = pricePill.GetComponent<ContentSizeFitter>();
            if (existingCsf != null) Object.DestroyImmediate(existingCsf);
            var pricePillBg = Img(pricePill, "Common/v4_confirm_price_pill.png", Color.white, false, false);
            pricePillBg.type = Image.Type.Simple;

            var priceHlg = Get<HorizontalLayoutGroup>(pricePill.gameObject);
            priceHlg.padding = new RectOffset(18, 18, 5, 11);
            priceHlg.spacing = 10f;
            priceHlg.childAlignment = TextAnchor.MiddleCenter;
            priceHlg.childControlWidth = true;
            priceHlg.childControlHeight = true;
            priceHlg.childForceExpandWidth = false;
            priceHlg.childForceExpandHeight = false;

            var gemIconRt = Child(pricePill, "GemIcon");
            Img(gemIconRt, "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var gemLe = Get<LayoutElement>(gemIconRt.gameObject);
            gemLe.preferredWidth = 33f;
            gemLe.preferredHeight = 40f;

            var priceTxtRt = Child(pricePill, "BuyPrice");
            var priceTxt = CreateStyledTmp(priceTxtRt, "500", 40f, new Color32(255, 246, 194, 255), TextAlignmentOptions.Center, false);
            priceTxt.textWrappingMode = TextWrappingModes.NoWrap;
            priceTxt.enableAutoSizing = false;
            AddTextDropShadow(priceTxt, new Color32(7, 71, 29, 190), new Vector2(0f, -2.5f));
            var priceLe = Get<LayoutElement>(priceTxtRt.gameObject);
            priceLe.preferredHeight = 42f;

            // 4. Question Text (Figma 989:6048)
            var questionTxt = Text(panel, "QuestionText", "Do you want to unlock this avatar\nfor 500 Gems?", 30f,
                new Vector2(0f, -115f), new Vector2(615f, 92f),
                new Color32(92, 56, 24, 255), TextAlignmentOptions.Center, false);
            questionTxt.lineSpacing = 14f;

            // 5. Actions Row (Figma 989:6055 & 989:6058)
            var cancelRt = Place(Child(panel, "CancelBtn"), new Vector2(-186f, -236f), new Vector2(255f, 110f));
            var cancelImg = Img(cancelRt, "Buttons/v4_edit_btn_cancel.png", Color.white, true, false);
            cancelImg.type = Image.Type.Simple;
            var cancelBtn = Get<Button>(cancelRt.gameObject);
            cancelBtn.targetGraphic = cancelImg;
            Get<UIButtonFx>(cancelRt.gameObject);
            var cancelLbl = CreateStyledTmp(Stretch(Child(cancelRt, "Label"), 12f, 15.4f, 12f, 4f),
                "CANCEL", 35f, Color.white, TextAlignmentOptions.Center, false);
            cancelLbl.textWrappingMode = TextWrappingModes.NoWrap;
            AddTextDropShadow(cancelLbl, new Color32(23, 50, 79, 192), new Vector2(0f, -3f));

            var buyRt = Place(Child(panel, "BuyBtn"), new Vector2(138f, -236f), new Vector2(351f, 110f));
            var buyImg = Img(buyRt, "Buttons/v4_edit_btn_save.png", Color.white, true, false);
            buyImg.type = Image.Type.Simple;
            var buyBtn = Get<Button>(buyRt.gameObject);
            buyBtn.targetGraphic = buyImg;
            Get<UIButtonFx>(buyRt.gameObject);
            var buyLbl = CreateStyledTmp(Stretch(Child(buyRt, "Label"), 12f, 15.4f, 12f, 4f),
                "BUY", 40f, Color.white, TextAlignmentOptions.Center, false);
            buyLbl.textWrappingMode = TextWrappingModes.NoWrap;
            AddTextDropShadow(buyLbl, new Color32(7, 71, 29, 204), new Vector2(0f, -3f));

            // 6. Confirm Ribbon & Close Button (Figma 989:6064 & 989:6070)
            var header = Place(Child(panel, "Header"), new Vector2(0f, 354f), new Vector2(628f, 104f));
            Img(header, "Common/v4_edit_profile_ribbon.png", Color.white, false, false).type = Image.Type.Simple;
            var hdrTitle = Text(header, "Title", "CONFIRM PURCHASE", 39f, new Vector2(0f, 6f), new Vector2(520f, 76f),
                Color.white, TextAlignmentOptions.Center, false);
            hdrTitle.textWrappingMode = TextWrappingModes.NoWrap;
            AddTextDropShadow(hdrTitle, new Color32(8, 75, 115, 217), new Vector2(0f, -3f));

            var closeBtn = Btn(panel, "CloseBtn", "Icons/v4_btn_close_red.png", new Vector2(342f, 354f), new Vector2(84f, 88f));
            closeBtn.GetComponent<Image>().preserveAspect = true;

            var so = new SerializedObject(cp);
            SetProp(so, "panel", panel);
            SetProp(so, "headerTitleText", hdrTitle);
            SetProp(so, "heroPortraitImg", heroPort);
            SetProp(so, "avatarGlowRt", glowRt);
            SetProp(so, "sparkleTlRt", sparkleTl);
            SetProp(so, "sparkleBrRt", sparkleBr);
            SetProp(so, "itemTitleText", itemTitle);
            SetProp(so, "priceText", priceTxt);
            SetProp(so, "questionText", questionTxt);
            SetProp(so, "cancelButton", cancelBtn);
            SetProp(so, "buyButton", buyBtn);
            SetProp(so, "closeButton", closeBtn);
            SetProp(so, "cancelLabel", cancelLbl);
            SetProp(so, "buyLabel", buyLbl);
            so.ApplyModifiedPropertiesWithoutUndo();

            cp.gameObject.SetActive(false);
            closeBtn.transform.SetAsLastSibling();
            EditorUtility.SetDirty(cp);
        }

        // ─────────────────────────── Utility Popups V4 Restyle ───────────────────────────

        private static void BuildNoAdsPopup(RectTransform root)
        {
            var p = root.GetComponentInChildren<NoAdsPopup>(true);
            if (p == null) return;
            ClearChildren(p.transform as RectTransform);

            var panel = SetupV4Modal(p, Vector2.zero, new Vector2(680f, 780f), "Common/v4_ribbon_crimson.png", "NO ADS", true, out var closeBtn);
            Img(Place(Child(panel, "NoAdsIcon"), new Vector2(0f, 146f), new Vector2(220f, 220f)), "Icons/v4_icon_noads.png", Color.white, false, true);
            Text(panel, "Line1", "- Remove all forced interstitial ads.", 28f, new Vector2(0f, -10f), new Vector2(560f, 44f), DarkBrown, TextAlignmentOptions.Center, false);
            Text(panel, "Line2", "- Keep optional rewarded ads.", 28f, new Vector2(0f, -64f), new Vector2(560f, 44f), MidBrown, TextAlignmentOptions.Center, false);
            var buyBtn = Btn(panel, "BuyBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -184f), new Vector2(360f, 118f), "$2.99", 44f);
            var priceTxt = buyBtn.transform.Find("Label").GetComponent<TMP_Text>();
            var restBtn = Btn(panel, "RestoreBtn", "Buttons/v4_btn_cancel_grey.png", new Vector2(0f, -304f), new Vector2(320f, 80f), "Restore Purchases", 24f);

            Wire(p, ("panel", panel), ("buyButton", buyBtn), ("priceText", priceTxt), ("closeButton", closeBtn), ("restoreButton", restBtn));
            closeBtn.transform.SetAsLastSibling();
            EditorUtility.SetDirty(p);
        }

        private static void BuildRewardInfoPopup(RectTransform root)
        {
            var p = root.GetComponentInChildren<RewardInfoPopup>(true);
            if (p == null) return;
            var pRt = p.transform as RectTransform;
            var sparkle = pRt.Find("ItemSparkleYellow");
            var dust = pRt.Find("MagicDust");
            if (sparkle != null) sparkle.SetParent(root, false);
            if (dust != null) dust.SetParent(root, false);

            ClearChildren(pRt);
            var panel = SetupV4Modal(p, Vector2.zero, new Vector2(640f, 760f), "Common/v4_ribbon_gold.png", "REWARD!", false, out _);
            if (sparkle != null) sparkle.SetParent(panel, false);
            if (dust != null) dust.SetParent(panel, false);

            Img(Place(Child(panel, "Burst"), new Vector2(0f, 70f), new Vector2(460f, 460f)), "Backdrops/v4_celebration_burst.png", Color.white, false, true);
            var icon = Img(Place(Child(panel, "Icon"), new Vector2(0f, 84f), new Vector2(220f, 220f)), "Icons/v4_icon_gem_coin.png", Color.white, false, true);
            var nameTxt = Text(panel, "Name", "Gems", 38f, new Vector2(0f, -86f), new Vector2(540f, 52f), DarkBrown, TextAlignmentOptions.Center, false);
            var cntTxt = Text(panel, "Count", "+50", 48f, new Vector2(0f, -152f), new Vector2(360f, 64f), GoldText, TextAlignmentOptions.Center, true);
            var claimBtn = Btn(panel, "ClaimBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -276f), new Vector2(340f, 118f), "CLAIM", 44f);

            Wire(p, ("panel", panel), ("titleText", nameTxt), ("rewardIcon", icon), ("countText", cntTxt),
                ("claimButton", claimBtn),
                ("sparkleVfx", sparkle != null ? sparkle.gameObject : null),
                ("magicDustVfx", dust != null ? dust.gameObject : null),
                ("gemSprite", Spr("Icons/v4_icon_gem_coin.png")));
            EditorUtility.SetDirty(p);
        }

        private static void BuildChestInfoPopup(RectTransform root)
        {
            var p = root.GetComponentInChildren<ChestInfoPopup>(true);
            if (p == null) return;
            var pRt = p.transform as RectTransform;
            var oldPrefab = new SerializedObject(p).FindProperty("slotPrefab")?.objectReferenceValue;
            ClearChildren(pRt);

            var panel = SetupV4Modal(p, Vector2.zero, new Vector2(704f, 920f), "Common/v4_ribbon_gold.png", "CHEST", true, out var closeBtn);
            var title = panel.Find("Header/Title").GetComponent<TMP_Text>();
            var hint = Text(panel, "Hint", "Open to get 1 of these rewards", 28f, new Vector2(0f, 336f), new Vector2(600f, 44f), MidBrown, TextAlignmentOptions.Center, false);

            var grid = Place(Child(panel, "Content"), new Vector2(0f, 6f), new Vector2(616f, 616f));
            var glg = Get<GridLayoutGroup>(grid.gameObject);
            glg.cellSize = new Vector2(190f, 192f);
            glg.spacing = new Vector2(18f, 16f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 3;

            var staticSlots = new Object[9];
            for (int i = 0; i < 9; i++)
            {
                var sl = Child(grid, $"Slot_{i}");
                Img(sl, "Common/v4_cream_row.png", Color.white, false, false);
                var sIcon = Img(Place(Child(sl, "Icon"), new Vector2(0f, 26f), new Vector2(88f, 88f)), "Icons/v4_icon_gem_coin.png", Color.white, false, true);
                var sAmt = Text(sl, "Amount", "x1", 28f, new Vector2(0f, -38f), new Vector2(168f, 36f), DarkBrown, TextAlignmentOptions.Center, false);
                var sRate = Text(sl, "Rate", "10%", 22f, new Vector2(0f, -72f), new Vector2(168f, 28f), MidBrown, TextAlignmentOptions.Center, false);
                var rs = Get<ChestRewardSlot>(sl.gameObject);
                Wire(rs, ("iconImage", sIcon), ("amountLabel", sAmt), ("rateLabel", sRate));
                staticSlots[i] = rs;
            }

            var confBtn = Btn(panel, "ConfirmBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -368f), new Vector2(360f, 118f), "OPEN", 42f);
            var confIcon = Img(Place(Child(confBtn.transform, "Icon"), new Vector2(-94f, 9f), new Vector2(56f, 56f)), "Icons/v4_icon_advideo.png", Color.white, false, true);
            var confLbl = confBtn.transform.Find("Label").GetComponent<TMP_Text>();
            confLbl.rectTransform.anchoredPosition = new Vector2(28f, 9f);

            Wire(p, ("panel", panel), ("titleLabel", title), ("hintLabel", hint), ("confirmButton", confBtn),
                ("confirmLabel", confLbl), ("confirmIcon", confIcon), ("closeButton", closeBtn),
                ("adSprite", Spr("Icons/v4_icon_advideo.png")),
                ("coinSprite", Spr("Icons/v4_icon_gem_coin.png")),
                ("gemSprite", Spr("Icons/v4_icon_gem_coin.png")),
                ("slotPrefab", oldPrefab), ("slotContainer", grid));
            WireArray(p, "staticSlots", staticSlots);
            closeBtn.transform.SetAsLastSibling();
            EditorUtility.SetDirty(p);
        }

        private static void BuildFishUnlockPopup(RectTransform root)
        {
            var p = root.GetComponentInChildren<FishUnlockPopup>(true);
            if (p == null) return;
            var pRt = p.transform as RectTransform;
            var oldFishContainer = pRt.Find("Panel/FishContainer");
            var oldFishVis = new SerializedObject(p).FindProperty("fishVisual")?.objectReferenceValue as FishVisualUI;
            if (oldFishContainer != null) oldFishContainer.SetParent(root, false);

            ClearChildren(pRt);
            var panel = SetupV4Modal(p, Vector2.zero, new Vector2(704f, 940f), "Common/v4_ribbon_gold.png", "NEW KOI!", false, out _);
            var hdrTitle = panel.Find("Header/Title").GetComponent<TMP_Text>();

            if (oldFishContainer != null)
            {
                oldFishContainer.SetParent(panel, false);
                Place(oldFishContainer as RectTransform, new Vector2(0f, 180f), new Vector2(360f, 340f));
            }
            else
            {
                var fc = Place(Child(panel, "FishContainer"), new Vector2(0f, 180f), new Vector2(360f, 340f));
                oldFishContainer = fc;
                oldFishVis = CreateFishVisual(Place(Child(fc, "Fish"), Vector2.zero, new Vector2(240f, 240f)), true);
            }

            var nameLbl = Text(panel, "Name", "KOHAKU RED", 40f, new Vector2(0f, -20f), new Vector2(580f, 54f), DarkBrown, TextAlignmentOptions.Center, false);
            var descBox = Place(Child(panel, "DescBox"), new Vector2(0f, -158f), new Vector2(588f, 186f));
            Img(descBox, "Common/v4_cream_tray.png", Color.white, false, false);
            var descLbl = TextStretch(descBox, "Description", "Unlocked Koi!", 26f, MidBrown, TextAlignmentOptions.Center, false);
            descLbl.rectTransform.offsetMin = new Vector2(26f, 20f);
            descLbl.rectTransform.offsetMax = new Vector2(-26f, -20f);

            var claimBtn = Btn(panel, "ClaimBtn", "Buttons/v4_btn_green.png", new Vector2(0f, -346f), new Vector2(360f, 118f), "CLAIM", 44f);
            var claimLbl = claimBtn.transform.Find("Label").GetComponent<TMP_Text>();

            Wire(p, ("panel", panel), ("headerTitle", hdrTitle), ("nameLabel", nameLbl),
                ("fishVisual", oldFishVis), ("fishContainer", oldFishContainer),
                ("descBoxRt", descBox), ("descriptionLabel", descLbl),
                ("claimButton", claimBtn), ("claimButtonText", claimLbl));
            EditorUtility.SetDirty(p);
        }

        private static void BuildAdBreaker(RectTransform root)
        {
            var ab = root.GetComponentInChildren<AdBreaker>(true);
            if (ab == null) return;
            ClearChildren(ab.transform as RectTransform);

            var rt = Stretch(ab.transform as RectTransform);
            var dim = Stretch(Child(rt, "Dim"));
            Img(dim, null, new Color(0.03f, 0.06f, 0.14f, 0.85f), true, false);

            var panel = Place(Child(rt, "Panel"), Vector2.zero, new Vector2(640f, 440f));
            Img(panel, "Common/v4_navy_card.png", Color.white, true, false);
            var adIcon = Place(Child(panel, "AdIcon"), new Vector2(0f, 84f), new Vector2(142f, 142f));
            Img(adIcon, "Icons/v4_icon_advideo.png", Color.white, false, true);
            var title = Text(panel, "Title", "AD BREAK...", 38f, new Vector2(0f, -36f), new Vector2(540f, 52f), Color.white, TextAlignmentOptions.Center, true);

            var barBg = Place(Child(panel, "ProgressBarBg"), new Vector2(0f, -126f), new Vector2(500f, 44f));
            Img(barBg, "Common/v4_progress_track.png", Color.white, false, false);
            var fillRt = Stretch(Child(barBg, "ProgressFill"), 6f, 6f, 6f, 6f);
            var fillImg = Img(fillRt, "Common/v4_progress_fill_cyan.png", Color.white, false, false);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0.5f;

            Wire(ab, ("panel", panel), ("adIcon", adIcon), ("progressFill", fillImg), ("titleLabel", title));
            EditorUtility.SetDirty(ab);
        }

        // ─────────────────────────── Visual Capture (Step 4) ───────────────────────────

        [MenuItem("CarpFlow/Capture V4 UI Previews")]
        public static void CaptureAllPreviewsMenu() => CaptureAllPreviews(null);

        public static void CaptureAllPreviews(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            // 1. Loading Scene
            var loadScene = EditorSceneManager.OpenScene(V4LoadingPath, OpenSceneMode.Single);
            var loadCanvas = Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            CaptureCanvas(loadCanvas, Path.Combine(outDir, "01_loading.png"));

            // 2. Main Scene
            var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            var router = FindMainRouter(mainScene);
            var mainCanvas = router.GetComponent<Canvas>();
            var home = router.GetComponentInChildren<HomeScreen>(true);
            var hso = new SerializedObject(home);
            var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

            // Show Home & cycle 5 tabs
            SetAllViewsInactive(router.transform);
            home.gameObject.SetActive(true);
            var homeCg = home.GetComponent<CanvasGroup>();
            if (homeCg != null) homeCg.alpha = 1f;
            SelectEditorTab(tabBar, "Home");
            CaptureCanvas(mainCanvas, Path.Combine(outDir, "02_home.png"), uiOnly: true);

            SelectEditorTab(tabBar, "Map");
            CaptureCanvas(mainCanvas, Path.Combine(outDir, "03_map.png"), uiOnly: true);

            SelectEditorTab(tabBar, "Shop");
            CaptureCanvas(mainCanvas, Path.Combine(outDir, "13_shop.png"), uiOnly: true);

            SelectEditorTab(tabBar, "KoiDex");
            var ks = home.GetComponentInChildren<KoiSanctuaryTabView>(true);
            var tmpCards = SpawnPreviewSanctuaryCards(ks, 8);
            CaptureCanvas(mainCanvas, Path.Combine(outDir, "14_sanctuary.png"), uiOnly: true);
            foreach (var c in tmpCards) Object.DestroyImmediate(c);

            SelectEditorTab(tabBar, "League");
            CaptureCanvas(mainCanvas, Path.Combine(outDir, "15_league.png"), uiOnly: true);

            SelectEditorTab(tabBar, "Home");

            // Gameplay HUD (with board visible behind HUD)
            var hud = router.GetComponentInChildren<GameHUD>(true);
            home.gameObject.SetActive(false);
            hud.gameObject.SetActive(true);
            var hudCg = hud.GetComponent<CanvasGroup>();
            if (hudCg != null) hudCg.alpha = 1f;
            var board = GameObject.Find("Board");
            if (board != null) board.SetActive(true);
            CaptureCanvas(mainCanvas, Path.Combine(outDir, "05_hud.png"), uiOnly: false);

            // Popups over Home
            hud.gameObject.SetActive(false);
            home.gameObject.SetActive(true);
            if (homeCg != null) homeCg.alpha = 1f;
            var popups = new (string file, UIView view)[]
            {
                ("06_booster_unlock.png", router.GetComponentInChildren<BoosterUnlockPopup>(true)),
                ("07_settings.png", router.GetComponentInChildren<SettingsPopup>(true)),
                ("08_victory.png", router.GetComponentInChildren<VictoryPopup>(true)),
                ("09_failed.png", router.GetComponentInChildren<FailedPopup>(true)),
                ("10_rateus.png", router.GetComponentInChildren<RateUsPopup>(true)),
                ("11_daily.png", router.GetComponentInChildren<DailyTaskPopup>(true)),
                ("12_spin.png", router.GetComponentInChildren<LuckySpinPopup>(true)),
                ("16_edit_profile.png", router.GetComponentInChildren<EditProfilePopup>(true)),
                ("17_starter_pack.png", router.GetComponentInChildren<StarterPackPopup>(true)),
            };
            foreach (var (file, view) in popups)
            {
                if (view == null) continue;
                view.gameObject.SetActive(true);
                view.transform.SetAsLastSibling();
                var cg = view.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f;
                CaptureCanvas(mainCanvas, Path.Combine(outDir, file), uiOnly: true);
                view.gameObject.SetActive(false);
            }

            // Reopen clean unmodified V4Main scene
            EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            Debug.Log($"[V4Builder] Captured all previews to {outDir}");
        }

        public static void CaptureMetaPreviews(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            var router = FindMainRouter(mainScene);
            var mainCanvas = router.GetComponent<Canvas>();
            var home = router.GetComponentInChildren<HomeScreen>(true);
            var hso = new SerializedObject(home);
            var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

            SetAllViewsInactive(router.transform);
            home.gameObject.SetActive(true);
            var homeCg = home.GetComponent<CanvasGroup>();
            if (homeCg != null) homeCg.alpha = 1f;

            SelectEditorTab(tabBar, "Shop");
            CaptureCanvas(mainCanvas, Path.Combine(outDir, "13_shop.png"), uiOnly: true);

            SelectEditorTab(tabBar, "KoiDex");
            var ks = home.GetComponentInChildren<KoiSanctuaryTabView>(true);
            var tmpCards = SpawnPreviewSanctuaryCards(ks, 8);
            CaptureCanvas(mainCanvas, Path.Combine(outDir, "14_sanctuary.png"), uiOnly: true);
            foreach (var c in tmpCards) Object.DestroyImmediate(c);

            SelectEditorTab(tabBar, "League");
            CaptureCanvas(mainCanvas, Path.Combine(outDir, "15_league.png"), uiOnly: true);

            EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            Debug.Log($"[V4Builder] Captured Shop/Sanctuary/League previews to {outDir}");
        }

        public static void CaptureTargetPreviews(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            var router = FindMainRouter(mainScene);
            var mainCanvas = router.GetComponent<Canvas>();
            var home = router.GetComponentInChildren<HomeScreen>(true);
            var hso = new SerializedObject(home);
            var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

            SetAllViewsInactive(router.transform);
            home.gameObject.SetActive(true);
            var homeCg = home.GetComponent<CanvasGroup>();
            if (homeCg != null) homeCg.alpha = 1f;

            SelectEditorTab(tabBar, "Shop");
            CaptureCanvas(mainCanvas, Path.Combine(outDir, "13_shop.png"), uiOnly: true);

            SelectEditorTab(tabBar, "Home");

            var popups = new (string file, UIView view)[]
            {
                ("11_daily.png", router.GetComponentInChildren<DailyTaskPopup>(true)),
                ("12_spin.png", router.GetComponentInChildren<LuckySpinPopup>(true)),
                ("17_starter_pack.png", router.GetComponentInChildren<StarterPackPopup>(true)),
            };
            foreach (var (file, view) in popups)
            {
                if (view == null) continue;
                view.gameObject.SetActive(true);
                view.transform.SetAsLastSibling();
                var cg = view.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f;
                CaptureCanvas(mainCanvas, Path.Combine(outDir, file), uiOnly: true);
                view.gameObject.SetActive(false);
            }

            EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            Debug.Log($"[V4Builder] Captured Daily/Spin/Shop/StarterPack previews to {outDir}");
        }

        public static void VerifyAndCaptureSanctuaryRuntime(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevFish = CarpFlow.Core.Services.Get<FishCollectionService>();
            var loc = LocalizationManager.Instance;
            var locField = typeof(LocalizationManager).GetField("_currentLanguageCode", BindingFlags.NonPublic | BindingFlags.Instance);
            string origLang = loc.CurrentLanguageCode;

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 11;
                memData.gems = 1000;
                memData.walletInitialized = true;
                memData.languageCode = "en";
                memData.fishClaimed = new bool[29];
                memData.fishUnlockSeen = new bool[29];
                memData.fishGrafted = new bool[29];
                memData.fishBlessingSteps = new int[29];
                memData.fishSummoned = new bool[29];
                memData.rareFishExpiryUtcTicks = new List<long>();

                memData.fishBlessingSteps[0] = 3; memData.fishGrafted[0] = true; memData.fishClaimed[0] = true; memData.fishSummoned[0] = true;
                memData.fishBlessingSteps[1] = 3; memData.fishGrafted[1] = true; memData.fishClaimed[1] = false;
                memData.fishBlessingSteps[2] = 1;
                memData.fishBlessingSteps[3] = 2;
                memData.fishBlessingSteps[4] = 3; memData.fishGrafted[4] = true; memData.fishClaimed[4] = true;

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                var syncLedger = ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                syncLedger?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var fishSvc = new FishCollectionService(save, cfg.fishCollection, eco);

                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(fishSvc);
                locField.SetValue(loc, "en");

                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router.GetComponent<Canvas>();
                var home = router.GetComponentInChildren<HomeScreen>(true);
                var hso = new SerializedObject(home);
                var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                SelectEditorTab(tabBar, "KoiDex");
                foreach (var cName in new[] { "ShopContent", "MapContent", "PlayLobbyContent", "KoiSanctuaryContent", "DragonLeagueContent" })
                {
                    var tr = home.transform.Find(cName);
                    if (tr != null) tr.gameObject.SetActive(cName == "KoiSanctuaryContent");
                }
                var ks = home.GetComponentInChildren<KoiSanctuaryTabView>(true);
                ks.gameObject.SetActive(true);

                typeof(KoiSanctuaryTabView).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ks, null);
                ks.Refresh();

                var ksSo = new SerializedObject(ks);
                var grid = ksSo.FindProperty("gridContainer").objectReferenceValue as Transform;
                var nmT = ksSo.FindProperty("selectedNameText").objectReferenceValue as TMP_Text;
                var lrT = ksSo.FindProperty("selectedLoreText").objectReferenceValue as TMP_Text;
                var bdT = ksSo.FindProperty("selectedBlessDescText").objectReferenceValue as TMP_Text;
                var rhT = ksSo.FindProperty("selectedRewardsHeaderText").objectReferenceValue as TMP_Text;
                var qGo = ksSo.FindProperty("selectedQuestionIcon").objectReferenceValue as GameObject;
                Assert(qGo != null, "KoiSanctuaryTabView.selectedQuestionIcon must be wired");
                var qImg = qGo.GetComponent<Image>();
                Assert(qImg != null && qImg.sprite != null && qImg.sprite.name == "question_mark",
                    $"SelectedQuestionIcon sprite should be question_mark (got '{qImg?.sprite?.name}')");

                Transform FindCardByTitle(string titleText)
                {
                    foreach (Transform c in grid)
                    {
                        if (!c.gameObject.activeSelf) continue;
                        var t = c.Find("Title")?.GetComponent<TMP_Text>();
                        if (t != null && t.text == titleText) return c;
                    }
                    return null;
                }

                static void Assert(bool cond, string msg)
                {
                    if (!cond) throw new Exception("[V4Verify] ASSERT FAILED: " + msg);
                }

                // TEST 1: Rainbow LOCKED
                var onCardClicked = typeof(KoiSanctuaryTabView).GetMethod("OnCardClicked", BindingFlags.NonPublic | BindingFlags.Instance);
                onCardClicked.Invoke(ks, new object[] { 28 });
                var rbCard = FindCardByTitle("Rainbow");
                Assert(rbCard != null, "Rainbow card present in grid");
                Assert(rbCard.Find("MythicBadge").gameObject.activeSelf, "MythicBadge active on locked Rainbow");
                Assert(!rbCard.Find("BlessingAura").gameObject.activeSelf, "BlessingAura hidden on locked Rainbow");
                Assert(!rbCard.Find("RainbowArt").gameObject.activeSelf, "RainbowArt hidden on locked Rainbow");
                Assert(rbCard.Find("LockedSilhouette").gameObject.activeSelf, "LockedSilhouette shown on locked Rainbow");
                Assert(string.IsNullOrEmpty(rbCard.Find("SubLabel").GetComponent<TMP_Text>().text), "No SubLabel on locked Rainbow");
                Assert(rbCard.Find("ActionPill/ActionLabel").GetComponent<TMP_Text>().text == "LOCKED", "LOCKED text on locked Rainbow");
                Assert(!rbCard.Find("ActionPill").GetComponent<Button>().interactable, "LOCKED pill non-interactable");
                Assert(!rbCard.Find("ActionPill").GetComponent<Image>().raycastTarget, "LOCKED pill raycastTarget disabled");

                onCardClicked.Invoke(ks, new object[] { 0 });
                Assert(rbCard.GetComponent<Image>().sprite.name == "v4_sanctuary_card_locked",
                    $"Unselected locked Rainbow bg={rbCard.GetComponent<Image>().sprite.name}");

                onCardClicked.Invoke(ks, new object[] { 28 });
                Assert(nmT != null && nmT.text == "???", $"Locked Rainbow name={nmT?.text}");
                Assert(lrT != null && lrT.gameObject.activeSelf && lrT.text == "LUCKY SPIN", $"Locked Rainbow lore={lrT?.text}");
                Assert(bdT != null && !bdT.gameObject.activeSelf, "Locked Rainbow BlessDesc hidden");
                Assert(!qGo.activeSelf, "Locked Rainbow SelectedQuestionIcon hidden");
                Assert(rhT != null && rhT.text == "REWARDS", $"Rewards header={rhT?.text}");
                Assert((ksSo.FindProperty("selectedLockedRoot").objectReferenceValue as GameObject).activeSelf, "Pedestal LockedRoot shown for locked Rainbow");
                Assert((ksSo.FindProperty("selectedShardText").objectReferenceValue as TMP_Text).text == "LOCKED", "ShardBar shows LOCKED");
                Assert((ksSo.FindProperty("selectedRewardStatusText").objectReferenceValue as TMP_Text).text == "Lucky Spin", "RewardStatus shows Lucky Spin");

                var sumBtnRt = ks.transform.Find("SelectedInfoPanel/SummonRecallBtn") as RectTransform;
                var sumLblRt = sumBtnRt.Find("Label") as RectTransform;
                var sumLockRt = sumBtnRt.Find("LockIcon") as RectTransform;
                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(ks.transform as RectTransform);
                Assert(!sumLockRt.gameObject.activeSelf, "LockIcon hidden on Locked Rainbow LUCKY SPIN");
                Assert(sumLblRt.GetComponent<TMP_Text>().text == "LUCKY SPIN", "Locked Rainbow shows LUCKY SPIN");
                Bounds luckyBtnLocal = RectTransformUtility.CalculateRelativeRectTransformBounds(sumBtnRt, sumBtnRt);
                Bounds luckyLblLocal = RectTransformUtility.CalculateRelativeRectTransformBounds(sumBtnRt, sumLblRt);
                Assert(Mathf.Abs(luckyLblLocal.center.x - luckyBtnLocal.center.x) <= 6f,
                    $"LUCKY SPIN label should be horizontally centered (delta={Mathf.Abs(luckyLblLocal.center.x - luckyBtnLocal.center.x):F1}px)");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "14_test_rainbow_locked.png"), uiOnly: true);

                // TEST 2: Rainbow UNLOCKED & CLAIMED -> SUMMON / RECALL
                memData.rareFishExpiryUtcTicks.Add(DateTime.UtcNow.AddDays(3).Ticks);
                memData.rareRainbowFish = 1;
                memData.fishClaimed[28] = true;
                memData.fishGrafted[28] = true;
                syncLedger?.Invoke(ledger, new object[] { memData });
                ks.Refresh();

                rbCard = FindCardByTitle("Rainbow");
                Assert(rbCard.Find("MythicBadge").gameObject.activeSelf, "MythicBadge active on unlocked Rainbow");
                Assert(rbCard.Find("BlessingAura").gameObject.activeSelf, "BlessingAura shown on unlocked Rainbow");
                Assert(rbCard.Find("RainbowArt").gameObject.activeSelf, "RainbowArt shown on unlocked Rainbow");
                Assert(!rbCard.Find("LockedSilhouette").gameObject.activeSelf, "LockedSilhouette hidden on unlocked Rainbow");
                var rbSubText = rbCard.Find("SubLabel").GetComponent<TMP_Text>().text;
                Assert(!string.IsNullOrEmpty(rbSubText) && rbSubText.StartsWith("(") && rbSubText.EndsWith(")") && rbSubText.Length > 2,
                    $"Unlocked Rainbow SubLabel should show remaining time in parentheses (got '{rbSubText}')");
                Assert(rbCard.Find("ActionPill/ActionLabel").GetComponent<TMP_Text>().text == "SUMMON", "Unlocked claimed Rainbow pill is SUMMON");
                Assert(rbCard.Find("ActionPill").GetComponent<Button>().interactable, "SUMMON pill interactable on Rainbow");
                Assert(sumLblRt.GetComponent<TMP_Text>().text == "SUMMON", "Unlocked claimed Rainbow info button is SUMMON");
                Assert(nmT.text == "NIJI RAINBOW", $"Unlocked Rainbow name={nmT.text}");
                Assert(lrT.gameObject.activeSelf && lrT.text == "Rainbow Blessing", $"Unlocked Rainbow lore={lrT.text}");
                Assert(bdT.gameObject.activeSelf && bdT.text.StartsWith("Boundless fulfillment"), $"Unlocked Rainbow desc={bdT.text}");
                Assert(!qGo.activeSelf, "Unlocked Rainbow SelectedQuestionIcon hidden");
                Assert(rhT.text == "REWARDS", "Rewards header=REWARDS");
                Assert(!(ksSo.FindProperty("selectedLockedRoot").objectReferenceValue as GameObject).activeSelf, "Pedestal LockedRoot hidden for unlocked Rainbow");

                // Summon Rainbow via ActionPill -> verify SummonedTray & RECALL state
                rbCard.Find("ActionPill").GetComponent<Button>().onClick.Invoke();
                Assert(fishSvc.IsSummoned(28), "Rainbow should be summoned after clicking ActionPill");
                rbCard = FindCardByTitle("Rainbow");
                Assert(rbCard.Find("ActionPill/ActionLabel").GetComponent<TMP_Text>().text == "RECALL", "Summoned Rainbow pill is RECALL");
                Assert(sumLblRt.GetComponent<TMP_Text>().text == "RECALL", "Summoned Rainbow info button is RECALL");
                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(ks.transform as RectTransform);

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "14_test_rainbow_active.png"), uiOnly: true,
                    afterLayout: _ => ks.UpdateGridLayoutForWidth());

                // Recall Rainbow -> returns to SUMMON
                sumBtnRt.GetComponent<Button>().onClick.Invoke();
                Assert(!fishSvc.IsSummoned(28), "Rainbow should be recalled after clicking SummonRecallBtn");
                rbCard = FindCardByTitle("Rainbow");
                Assert(rbCard.Find("ActionPill/ActionLabel").GetComponent<TMP_Text>().text == "SUMMON", "Recalled Rainbow pill returns to SUMMON");

                // TEST 3: Normal unblessed (Orange id 2, 1/3) vs blessed (Red id 0, 3/3) + VI language check
                onCardClicked.Invoke(ks, new object[] { 2 });
                Assert(nmT.text == "MIKAN ORANGE", $"Unblessed Orange name={nmT.text}");
                Assert(!lrT.gameObject.activeSelf, "Unblessed Orange lore hidden (matching FishCollectionPanel)");
                Assert(!bdT.gameObject.activeSelf, "Unblessed Orange BlessDesc hidden when question_mark icon shown");
                Assert(qGo.activeSelf, "Unblessed Orange SelectedQuestionIcon shown");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "14_test_unblessed_question_mark.png"), uiOnly: true,
                    afterLayout: _ => ks.UpdateGridLayoutForWidth());

                onCardClicked.Invoke(ks, new object[] { 0 });
                Assert(nmT.text == "KOHAKU RED", $"Blessed Red name={nmT.text}");
                Assert(lrT.text == "Auspicious Fortune", $"EN Red title={lrT.text}");
                Assert(bdT.text.StartsWith("Symbol of good fortune"), $"EN Red desc={bdT.text}");
                Assert(bdT.gameObject.activeSelf && !qGo.activeSelf, "Blessed Red shows BlessDesc and hides SelectedQuestionIcon");

                locField.SetValue(loc, "vi");
                ks.Refresh();
                Assert(lrT.text == "Hỷ Khánh Cát Tường", $"VI Red title={lrT.text}");
                locField.SetValue(loc, "en");
                ks.Refresh();

                // TEST 4: ActionPill clicks (CLAIM -> SUMMON -> RECALL) & RecallDot click
                var goldCard = FindCardByTitle("Gold");
                var goldPillBtn = goldCard.Find("ActionPill").GetComponent<Button>();
                Assert(goldCard.Find("ActionPill/ActionLabel").GetComponent<TMP_Text>().text == "CLAIM", "Gold initial pill CLAIM");
                goldPillBtn.onClick.Invoke();
                Assert(fishSvc.IsClaimed(1) && memData.gems == 1030, $"Gold claimed: claimed={fishSvc.IsClaimed(1)}, gems={memData.gems}");

                goldCard = FindCardByTitle("Gold");
                goldPillBtn = goldCard.Find("ActionPill").GetComponent<Button>();
                Assert(goldCard.Find("ActionPill/ActionLabel").GetComponent<TMP_Text>().text == "SUMMON", "Gold post-claim pill SUMMON");
                goldPillBtn.onClick.Invoke();
                Assert(fishSvc.IsSummoned(1), "Gold summoned via ActionPill click");

                goldCard = FindCardByTitle("Gold");
                goldPillBtn = goldCard.Find("ActionPill").GetComponent<Button>();
                Assert(goldCard.Find("ActionPill/ActionLabel").GetComponent<TMP_Text>().text == "RECALL", "Gold post-summon pill RECALL");
                goldPillBtn.onClick.Invoke();
                Assert(!fishSvc.IsSummoned(1), "Gold recalled via ActionPill click");

                var dot0Btn = ks.transform.Find("SummonedTray/SlotRow/Slot_0/RecallDot").GetComponent<Button>();
                Assert(fishSvc.IsSummoned(0), "Red currently in Slot_0");
                dot0Btn.onClick.Invoke();
                Assert(!fishSvc.IsSummoned(0), "Red recalled via Slot_0 RecallDot click!");

                // TEST 5: GemChip PlusBtn exists & wired + SummonRecallBtn HorizontalLayoutGroup centering
                var plusTr = ks.transform.Find("HeaderBar/GemChip/PlusBtn");
                Assert(plusTr != null && plusTr.gameObject.activeSelf && plusTr.GetComponent<Button>() != null,
                    "HeaderBar/GemChip/PlusBtn must exist with active Button");
                Assert(ksSo.FindProperty("gemPlusButton").objectReferenceValue == plusTr.GetComponent<Button>(),
                    "KoiSanctuaryTabView.gemPlusButton must be wired to GemChip/PlusBtn");

                // Verify Locked SUMMON (Orange id 2, 1/3 blessed) - LockIcon + SUMMON centered together inside button
                onCardClicked.Invoke(ks, new object[] { 2 });
                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(ks.transform as RectTransform);
                Assert(sumLockRt.gameObject.activeSelf, "LockIcon visible on unblessed Orange SUMMON");
                Assert(sumLblRt.GetComponent<TMP_Text>().text == "SUMMON", "Locked state shows SUMMON");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "14_test_summon_locked_btn.png"), uiOnly: true,
                    afterLayout: _ => ks.UpdateGridLayoutForWidth());
                Bounds btnLocal = RectTransformUtility.CalculateRelativeRectTransformBounds(sumBtnRt, sumBtnRt);
                Bounds lblLocal = RectTransformUtility.CalculateRelativeRectTransformBounds(sumBtnRt, sumLblRt);
                Bounds lockLocal = RectTransformUtility.CalculateRelativeRectTransformBounds(sumBtnRt, sumLockRt);
                Assert(lblLocal.min.x >= btnLocal.min.x && lblLocal.max.x <= btnLocal.max.x,
                    $"SUMMON label X bounds ({lblLocal.min.x:F1}..{lblLocal.max.x:F1}) outside button ({btnLocal.min.x:F1}..{btnLocal.max.x:F1})");
                Assert(Mathf.Abs(lblLocal.center.y - btnLocal.center.y) <= 10f,
                    $"SUMMON label Y center ({lblLocal.center.y:F1}) displaced from button center ({btnLocal.center.y:F1})");
                Assert(lockLocal.max.x <= lblLocal.min.x + 2f,
                    $"LockIcon ({lockLocal.max.x:F1}) overlaps SUMMON label ({lblLocal.min.x:F1})");
                float groupCenterX = (lockLocal.min.x + lblLocal.max.x) * 0.5f;
                Assert(Mathf.Abs(groupCenterX - btnLocal.center.x) <= 8f,
                    $"LockIcon+SUMMON group center ({groupCenterX:F1}) not centered in button ({btnLocal.center.x:F1})");

                // TEST 6: Responsive Tall & Tablet Layout (Bi-Color & Single)
                var gridScrollRt = ks.transform.Find("GridScroll") as RectTransform;
                Assert(gridScrollRt != null, "GridScroll RectTransform present");
                Assert(gridScrollRt.anchorMin == Vector2.zero && gridScrollRt.anchorMax == Vector2.one,
                    $"GridScroll must stretch both horizontally and vertically (got aMin={gridScrollRt.anchorMin}, aMax={gridScrollRt.anchorMax})");

                var gridLayout = grid != null ? grid.GetComponent<GridLayoutGroup>() : null;
                Assert(gridLayout != null, "GridContent GridLayoutGroup present");

                var singleTabBtn = ksSo.FindProperty("singleTabBtn").objectReferenceValue as Button;
                var biColorTabBtn = ksSo.FindProperty("biColorTabBtn").objectReferenceValue as Button;
                Assert(singleTabBtn != null && biColorTabBtn != null, "Category tab buttons wired");

                biColorTabBtn.onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(ks.transform as RectTransform);

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "14_test_sanctuary_tall_bicolor.png"),
                    uiOnly: true, width: 856, height: 2200,
                    afterLayout: _ =>
                    {
                        ks.UpdateGridLayoutForWidth();
                        Assert(gridScrollRt.rect.height > 900f,
                            $"Tall screen GridScroll height should stretch > 900 (got {gridScrollRt.rect.height:F1})");
                        Assert(gridLayout.constraintCount == 4,
                            $"Tall phone GridLayoutGroup constraintCount should be 4 (got {gridLayout.constraintCount})");
                    });

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "14_test_sanctuary_tablet_bicolor.png"),
                    uiOnly: true, width: 1536, height: 2048,
                    afterLayout: _ =>
                    {
                        ks.UpdateGridLayoutForWidth();
                        Assert(gridScrollRt.rect.width > 1250f,
                            $"Tablet GridScroll width should expand > 1250 (got {gridScrollRt.rect.width:F1})");
                        Assert(gridLayout.constraintCount == 6,
                            $"Tablet GridLayoutGroup constraintCount should be 6 (got {gridLayout.constraintCount})");
                    });

                singleTabBtn.onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(ks.transform as RectTransform);

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "14_test_sanctuary_tablet_single.png"),
                    uiOnly: true, width: 1536, height: 2048,
                    afterLayout: _ =>
                    {
                        ks.UpdateGridLayoutForWidth();
                        Assert(gridScrollRt.rect.width > 1250f,
                            $"Tablet Single GridScroll width should expand > 1250 (got {gridScrollRt.rect.width:F1})");
                        Assert(gridLayout.constraintCount == 6,
                            $"Tablet Single GridLayoutGroup constraintCount should be 6 (got {gridLayout.constraintCount})");
                    });

                Debug.Log("[V4Verify] ALL SANCTUARY VERIFICATION ASSERTIONS PASSED!");
            }
            finally
            {
                locField.SetValue(loc, origLang);
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevFish != null) CarpFlow.Core.Services.Register(prevFish); else CarpFlow.Core.Services.Unregister<FishCollectionService>();
                Object.DestroyImmediate(memData);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void VerifyAndCaptureLeagueResponsive(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            static void Assert(bool cond, string msg)
            {
                if (!cond) throw new Exception("[V4Verify] LEAGUE ASSERT FAILED: " + msg);
            }

            try
            {
                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router.GetComponent<Canvas>();
                var home = router.GetComponentInChildren<HomeScreen>(true);
                var hso = new SerializedObject(home);
                var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                SelectEditorTab(tabBar, "League");
                foreach (var cName in new[] { "ShopContent", "MapContent", "PlayLobbyContent", "KoiSanctuaryContent", "DragonLeagueContent" })
                {
                    var tr = home.transform.Find(cName);
                    if (tr != null) tr.gameObject.SetActive(cName == "DragonLeagueContent");
                }

                var league = home.GetComponentInChildren<DragonLeagueTabView>(true);
                league.gameObject.SetActive(true);

                var dock = league.transform.Find("PinnedMyRankDock")?.gameObject;
                Assert(dock != null, "PinnedMyRankDock present");
                dock.SetActive(true);

                var rankScrollRt = league.transform.Find("RankScrollView") as RectTransform;
                Assert(rankScrollRt != null, "RankScrollView present");
                Vector2 rMin = rankScrollRt.offsetMin;
                rMin.y = 500f;
                rankScrollRt.offsetMin = rMin;

                var fadeRt = league.transform.Find("ListBottomScrollFade") as RectTransform;
                if (fadeRt != null)
                {
                    fadeRt.anchoredPosition = new Vector2(fadeRt.anchoredPosition.x, 500f);
                    fadeRt.sizeDelta = new Vector2(fadeRt.sizeDelta.x, 97f);
                }

                var myCardRt = league.transform.Find("PinnedMyRankDock/MyRankCard_Outside") as RectTransform;
                var rowRt = league.transform.Find("RankScrollView/Viewport/Content/Row_0") as RectTransform;
                Assert(myCardRt != null && rowRt != null, "MyRankCard_Outside and Row_0 present");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "15_test_league_tablet_outside.png"),
                    uiOnly: true, width: 1536, height: 2048,
                    afterLayout: _ =>
                    {
                        Assert(myCardRt.rect.width > 1250f,
                            $"Tablet MyRankCard_Outside width should expand > 1250 (got {myCardRt.rect.width:F1})");
                        Assert(Mathf.Abs(myCardRt.rect.width - rowRt.rect.width) < 1f,
                            $"Tablet MyRankCard_Outside ({myCardRt.rect.width:F1}) must match Row_0 ({rowRt.rect.width:F1})");
                    });

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "15_test_league_phone_outside.png"),
                    uiOnly: true, width: 856, height: 1852,
                    afterLayout: _ =>
                    {
                        Assert(Mathf.Abs(myCardRt.rect.width - 786f) < 1f,
                            $"Phone MyRankCard_Outside width should remain 786 (got {myCardRt.rect.width:F1})");
                        Assert(Mathf.Abs(myCardRt.rect.width - rowRt.rect.width) < 1f,
                            $"Phone MyRankCard_Outside ({myCardRt.rect.width:F1}) must match Row_0 ({rowRt.rect.width:F1})");
                    });

                Debug.Log("[V4Verify] ALL LEAGUE RESPONSIVE ASSERTIONS PASSED!");
            }
            finally
            {
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void VerifyAndCaptureMapChallengeAndLeague(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            static void Assert(bool cond, string msg)
            {
                if (!cond) throw new Exception("[V4Verify] MAP CHALLENGE / LEAGUE ASSERT FAILED: " + msg);
            }

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevProg = CarpFlow.Core.Services.Get<ProgressService>();
            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;

            try
            {
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 42;
                memData.gems = 12450;
                memData.walletInitialized = true;
                memData.languageCode = "en";
                memData.levelBestStars = new int[45];
                for (int i = 0; i < 41; i++) memData.levelBestStars[i] = 3;
                memData.challengeStage = 3;
                memData.challengeBestStars = new[] { 3, 3, 0, 0, 0 };
                memData.challengeChestClaimed = false;
                memData.challengeBonusScore = 0;

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    ?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var curves = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curves);

                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(prog);

                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router.GetComponent<Canvas>();
                var home = router.GetComponentInChildren<HomeScreen>(true);
                var hso = new SerializedObject(home);
                var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                // 1. Map Adventure Mode (with MapModeSwitcher)
                SelectEditorTab(tabBar, "Map");
                foreach (var cName in new[] { "ShopContent", "MapContent", "HomeContent", "KoiSanctuaryContent", "DragonLeagueContent" })
                {
                    var tr = home.transform.Find(cName);
                    if (tr != null) tr.gameObject.SetActive(cName == "MapContent");
                }

                var map = home.GetComponentInChildren<MapTabView>(true);
                map.gameObject.SetActive(true);
                typeof(MapTabView).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(map, null);
                map.SetMode(false);

                var switcherTr = map.transform.Find("MapModeSwitcher");
                var chapBannerGo = map.transform.Find("ChapterBanner")?.gameObject;
                var advDockGo = map.transform.Find("BottomDock")?.gameObject;
                var tintGo = map.transform.Find("ChallengeTwilightTint")?.gameObject;
                var seasonBannerGo = map.transform.Find("ChallengeSeasonBanner")?.gameObject;
                var chalDockGo = map.transform.Find("ChallengeBottomDock")?.gameObject;
                Assert(switcherTr != null && switcherTr.gameObject.activeSelf, "MapModeSwitcher visible in Map");
                Assert(chapBannerGo != null && chapBannerGo.activeSelf && advDockGo != null && advDockGo.activeSelf, "Adventure banner & dock active");
                Assert(tintGo != null && !tintGo.activeSelf && seasonBannerGo != null && !seasonBannerGo.activeSelf && chalDockGo != null && !chalDockGo.activeSelf, "Challenge overlays hidden in Adventure");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "03_test_map_adventure.png"), uiOnly: true, width: 856, height: 1852);

                // 2. Map Challenge Mode
                var chalTabBtn = map.transform.Find("MapModeSwitcher/ChallengeTab").GetComponent<Button>();
                chalTabBtn.onClick.Invoke();
                Assert(map.IsChallengeMode, "MapTabView entered ChallengeMode after ChallengeTab click");
                Assert(tintGo.activeSelf && seasonBannerGo.activeSelf && chalDockGo.activeSelf, "Challenge overlays active");
                Assert(!chapBannerGo.activeSelf && !advDockGo.activeSelf, "Adventure overlays hidden in Challenge");
                Assert(map.transform.Find("Node_2/Number").GetComponent<TMP_Text>().text == "3", "Challenge node 2 shows stage 3");
                Assert(map.transform.Find("ChallengeBottomDock/ChallengeProgressTrack/Label").GetComponent<TMP_Text>().text == "2 / 5", "Challenge progress shows 2 / 5");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "03_test_map_challenge.png"), uiOnly: true, width: 856, height: 1852);

                // 3. Leaderboard - League Mode (Floating CHALLENGE -> CTA)
                SelectEditorTab(tabBar, "League");
                foreach (var cName in new[] { "ShopContent", "MapContent", "HomeContent", "KoiSanctuaryContent", "DragonLeagueContent" })
                {
                    var tr = home.transform.Find(cName);
                    if (tr != null) tr.gameObject.SetActive(cName == "DragonLeagueContent");
                }
                var league = home.GetComponentInChildren<DragonLeagueTabView>(true);
                league.gameObject.SetActive(true);
                typeof(DragonLeagueTabView).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(league, null);
                league.SetMode(false);

                var dockObj = league.transform.Find("PinnedMyRankDock")?.gameObject;
                var floatBtnObj = league.transform.Find("PlayChallengeDockBtn")?.gameObject;
                var pinnedBtnObj = league.transform.Find("PinnedMyRankDock/PlayChallengeDockBtn_Outside")?.gameObject;
                Assert(dockObj != null && dockObj.activeSelf, "PinnedMyRankDock always visible for player in League Top 50");
                Assert(floatBtnObj == null || !floatBtnObj.activeSelf, "Floating PlayChallengeDockBtn hidden when PinnedMyRankDock active");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "15_test_league_with_challenge_btn.png"), uiOnly: true, width: 856, height: 1852);

                // 4. Leaderboard - Global Outside Top 100 (PinnedMyRankDock 316px + PlayChallengeDockBtn_Outside)
                var globalBtn = league.transform.Find("ModeSwitcher/GlobalBtn").GetComponent<Button>();
                globalBtn.onClick.Invoke();
                Assert(dockObj.activeSelf, "PinnedMyRankDock active in Global Outside Top 100");
                Assert(!floatBtnObj.activeSelf, "Floating PlayChallengeDockBtn hidden when PinnedMyRankDock active");
                Assert(pinnedBtnObj != null && pinnedBtnObj.activeSelf, "PlayChallengeDockBtn_Outside active inside PinnedMyRankDock");

                var myCardRt = league.transform.Find("PinnedMyRankDock/MyRankCard_Outside") as RectTransform;
                var rowRt = league.transform.Find("RankScrollView/Viewport/Content/Row_0") as RectTransform;
                Assert(myCardRt != null && rowRt != null, "MyRankCard_Outside & Row_0 present");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "20_test_leaderboard_outside_with_challenge_btn.png"),
                    uiOnly: true, width: 856, height: 1852,
                    afterLayout: _ =>
                    {
                        Assert(Mathf.Abs(myCardRt.rect.width - rowRt.rect.width) < 1f,
                            $"Phone MyRankCard_Outside ({myCardRt.rect.width:F1}) must match Row_0 ({rowRt.rect.width:F1})");
                    });

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "20_test_leaderboard_outside_tablet.png"),
                    uiOnly: true, width: 1536, height: 2048,
                    afterLayout: _ =>
                    {
                        Assert(Mathf.Abs(myCardRt.rect.width - rowRt.rect.width) < 1f,
                            $"Tablet MyRankCard_Outside ({myCardRt.rect.width:F1}) must match Row_0 ({rowRt.rect.width:F1})");
                    });

                // 5. Challenge Stage Completion progression & League bonus score check
                prog.CompleteChallengeStage(3, 3, 50);
                Assert(prog.CurrentChallengeStage == 4, $"CurrentChallengeStage should advance to 4 (got {prog.CurrentChallengeStage})");
                Assert(prog.GetChallengeBestStars(3) == 3, $"Stage 3 best stars should be 3 (got {prog.GetChallengeBestStars(3)})");
                Assert(prog.ChallengeBonusScore > 0, $"ChallengeBonusScore should be > 0 (got {prog.ChallengeBonusScore})");

                Debug.Log("[V4Verify] ALL MAP CHALLENGE & LEAGUE VERIFICATION ASSERTIONS PASSED!");
            }
            finally
            {
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevProg != null) CarpFlow.Core.Services.Register(prevProg); else CarpFlow.Core.Services.Unregister<ProgressService>();
                Object.DestroyImmediate(memData);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void VerifyAndCaptureHomeSafeArea(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            static void Assert(bool cond, string msg)
            {
                if (!cond) throw new Exception("[V4Verify] SAFE AREA ASSERT FAILED: " + msg);
            }

            try
            {
                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router.GetComponent<Canvas>();
                var home = router.GetComponentInChildren<HomeScreen>(true);
                var safeLayout = home.GetComponent<HomeSafeAreaLayout>();
                Assert(safeLayout != null, "HomeSafeAreaLayout must be attached to HomeScreen");

                var hso = new SerializedObject(home);
                var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                void ActivateTab(string tabId, string activeContentName)
                {
                    SelectEditorTab(tabBar, tabId);
                    foreach (var cName in new[] { "ShopContent", "MapContent", "HomeContent", "PlayLobbyContent", "KoiSanctuaryContent", "DragonLeagueContent" })
                    {
                        var tr = home.transform.Find(cName);
                        if (tr != null) tr.gameObject.SetActive(cName == activeContentName);
                    }
                }

                Rect androidNotch = new Rect(0f, 0f, 1200f, 2499f);
                Rect iphoneIsland = new Rect(0f, 102f, 1179f, 2277f);

                // 1. HomeContent - Android pill cutout (1200x2640)
                ActivateTab("Home", "HomeContent");
                var topBar = home.transform.Find("HomeContent/TopBar") as RectTransform;
                var topBarImg = home.transform.Find("HomeContent/TopBar/Image") as RectTransform;
                var tabBarRt = home.transform.Find("TabBar") as RectTransform;
                Assert(topBar != null && topBarImg != null && tabBarRt != null, "HomeContent TopBar / TopBar/Image / TabBar present");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "01_test_home_safearea_android_notch.png"),
                    uiOnly: true, width: 1200, height: 2640,
                    afterLayout: _ =>
                    {
                        safeLayout.ApplyForMetrics(1200, 2640, androidNotch);
                        Assert(safeLayout.CurrentTopInset > 95f,
                            $"Android topInset should be > 95 (got {safeLayout.CurrentTopInset:F1})");
                        Assert(topBar.offsetMax.y <= -95f,
                            $"TopBar.offsetMax.y should shift <= -95 (got {topBar.offsetMax.y:F1})");
                        float scrimTop = topBar.offsetMax.y + topBarImg.offsetMax.y;
                        Assert(Mathf.Abs(scrimTop) < 1f,
                            $"TopBar/Image top edge must stay flush at 0 (got {scrimTop:F2})");
                    });

                // 2. HomeContent - iPhone Dynamic Island + Home Bar (1179x2556)
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "01_test_home_safearea_iphone_island.png"),
                    uiOnly: true, width: 1179, height: 2556,
                    afterLayout: _ =>
                    {
                        safeLayout.ApplyForMetrics(1179, 2556, iphoneIsland);
                        Assert(safeLayout.CurrentTopInset > 120f,
                            $"iPhone topInset should be > 120 (got {safeLayout.CurrentTopInset:F1})");
                        Assert(safeLayout.CurrentBottomPad > 35f,
                            $"iPhone bottomPad should be > 35 (got {safeLayout.CurrentBottomPad:F1})");
                        Assert(tabBarRt.sizeDelta.y > 220f,
                            $"TabBar height should expand > 220 (got {tabBarRt.sizeDelta.y:F1})");
                    });

                // 3. KoiSanctuaryContent - Android pill cutout (1200x2640)
                ActivateTab("KoiDex", "KoiSanctuaryContent");
                var ks = home.GetComponentInChildren<KoiSanctuaryTabView>(true);
                var ksHeader = home.transform.Find("KoiSanctuaryContent/HeaderBar") as RectTransform;
                var ksGridScroll = home.transform.Find("KoiSanctuaryContent/GridScroll") as RectTransform;
                Assert(ks != null && ksHeader != null && ksGridScroll != null, "Sanctuary SafeArea refs present");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "14_test_sanctuary_safearea_notch.png"),
                    uiOnly: true, width: 1200, height: 2640,
                    afterLayout: _ =>
                    {
                        safeLayout.ApplyForMetrics(1200, 2640, androidNotch);
                        ks.UpdateGridLayoutForWidth();
                        Assert(ksHeader.offsetMax.y <= -125f,
                            $"Sanctuary HeaderBar.offsetMax.y should shift <= -125 (got {ksHeader.offsetMax.y:F1})");
                        Assert(ksGridScroll.rect.height > 500f,
                            $"Sanctuary GridScroll height should remain > 500 (got {ksGridScroll.rect.height:F1})");
                    });

                // 4. DragonLeagueContent - Android pill cutout (1200x2640)
                ActivateTab("League", "DragonLeagueContent");
                var leagueBanner = home.transform.Find("DragonLeagueContent/LeagueBanner") as RectTransform;
                Assert(leagueBanner != null, "LeagueBanner present");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "15_test_league_safearea_notch.png"),
                    uiOnly: true, width: 1200, height: 2640,
                    afterLayout: _ =>
                    {
                        safeLayout.ApplyForMetrics(1200, 2640, androidNotch);
                        Assert(leagueBanner.offsetMax.y <= -125f,
                            $"LeagueBanner.offsetMax.y should shift <= -125 (got {leagueBanner.offsetMax.y:F1})");
                    });

                // 5. MapContent - Android pill cutout (1200x2640)
                ActivateTab("Map", "MapContent");
                var mapBanner = home.transform.Find("MapContent/ChapterBanner") as RectTransform;
                var mapTopScrim = home.transform.Find("MapContent/TopScrim") as RectTransform;
                Assert(mapBanner != null && mapTopScrim != null, "Map SafeArea refs present");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "12_test_map_safearea_notch.png"),
                    uiOnly: true, width: 1200, height: 2640,
                    afterLayout: _ =>
                    {
                        safeLayout.ApplyForMetrics(1200, 2640, androidNotch);
                        Assert(mapBanner.offsetMax.y <= -130f,
                            $"Map ChapterBanner.offsetMax.y should shift <= -130 (got {mapBanner.offsetMax.y:F1})");
                        Assert(mapTopScrim.sizeDelta.y > 350f,
                            $"Map TopScrim height should expand > 350 (got {mapTopScrim.sizeDelta.y:F1})");
                    });

                // 6. ShopContent assertion (1200x2640)
                ActivateTab("Shop", "ShopContent");
                var shopHeader = home.transform.Find("ShopContent/HeaderBar") as RectTransform;
                var shopScroll = home.transform.Find("ShopContent/Scroll") as RectTransform;
                Assert(shopHeader != null && shopScroll != null, "Shop SafeArea refs present");
                safeLayout.ApplyForMetrics(1200, 2640, androidNotch);
                Assert(shopHeader.offsetMax.y <= -130f,
                    $"Shop HeaderBar.offsetMax.y should shift <= -130 (got {shopHeader.offsetMax.y:F1})");
                Assert(shopScroll.offsetMax.y <= -220f,
                    $"Shop Scroll.offsetMax.y should shift <= -220 (got {shopScroll.offsetMax.y:F1})");

                // 6b. LuckySpinPopup + CurrencyView overlay (Android pill cutout & iPhone Dynamic Island)
                var spinPopup = router.GetComponentInChildren<LuckySpinPopup>(true);
                var currencyOverlay = router.transform.Find("CurrencyView") as RectTransform;
                var spinPanel = spinPopup != null ? spinPopup.transform.Find("Panel") as RectTransform : null;
                var spinHeader = spinPanel != null ? spinPanel.Find("Header") as RectTransform : null;
                var spinChest = spinPanel != null ? spinPanel.Find("BonusChestBox") as RectTransform : null;
                var spinPointer = spinPanel != null ? spinPanel.Find("Pointer") as RectTransform : null;
                var spinAdBtn = spinPanel != null ? spinPanel.Find("SpinAdBtn") as RectTransform : null;
                Assert(spinPopup != null && currencyOverlay != null && spinHeader != null &&
                       spinChest != null && spinPointer != null && spinAdBtn != null,
                    "LuckySpinPopup & CurrencyView SafeArea refs present");

                spinPopup.gameObject.SetActive(true);
                var spinCg = spinPopup.GetComponent<CanvasGroup>();
                if (spinCg != null) spinCg.alpha = 1f;
                currencyOverlay.gameObject.SetActive(true);
                var cvCg = currencyOverlay.GetComponent<CanvasGroup>();
                if (cvCg != null) cvCg.alpha = 1f;
                spinPopup.transform.SetAsLastSibling();
                currencyOverlay.SetAsLastSibling();

                void AssertSpinSafeArea(string label)
                {
                    Assert(spinHeader.offsetMax.y <= currencyOverlay.offsetMin.y - 24f,
                        $"{label}: Header top ({spinHeader.offsetMax.y:F1}) must stay <= CurrencyView bottom - 24 ({currencyOverlay.offsetMin.y - 24f:F1})");
                    float canvasH = (mainCanvas.transform as RectTransform).rect.height;
                    float chestBottomFromCenter = (canvasH * 0.5f) + spinChest.offsetMin.y;
                    Assert(chestBottomFromCenter >= spinPointer.offsetMax.y + 16f,
                        $"{label}: BonusChestBox bottom ({chestBottomFromCenter:F1}) must stay >= Pointer top + 16 ({spinPointer.offsetMax.y + 16f:F1})");
                    Assert(spinAdBtn.offsetMin.y >= -(canvasH * 0.5f) + safeLayout.CurrentBottomPad + 16f,
                        $"{label}: SpinAdBtn bottom ({spinAdBtn.offsetMin.y:F1}) must stay >= bottom safe limit ({-(canvasH * 0.5f) + safeLayout.CurrentBottomPad + 16f:F1})");
                }

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "09_test_luckyspin_safearea_android_notch.png"),
                    uiOnly: true, width: 1200, height: 2640,
                    afterLayout: _ =>
                    {
                        safeLayout.ApplyForMetrics(1200, 2640, androidNotch);
                        AssertSpinSafeArea("AndroidNotch");
                    });

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "09_test_luckyspin_safearea_iphone_island.png"),
                    uiOnly: true, width: 1179, height: 2556,
                    afterLayout: _ =>
                    {
                        safeLayout.ApplyForMetrics(1179, 2556, iphoneIsland);
                        AssertSpinSafeArea("iPhoneIsland");
                    });

                spinPopup.gameObject.SetActive(false);
                currencyOverlay.gameObject.SetActive(false);

                // 7. Notchless phone baseline revert check (856x1852)
                ActivateTab("Home", "HomeContent");
                safeLayout.ApplyForMetrics(856, 1852, new Rect(0f, 0f, 856f, 1852f));
                Assert(Mathf.Abs(topBar.offsetMax.y) < 0.1f,
                    $"Notchless TopBar.offsetMax.y must revert to 0 (got {topBar.offsetMax.y:F2})");
                Assert(Mathf.Abs(tabBarRt.sizeDelta.y - 184f) < 0.1f,
                    $"Notchless TabBar height must revert to 184 (got {tabBarRt.sizeDelta.y:F2})");
                Assert(Mathf.Abs(spinHeader.offsetMax.y - (-162f)) < 1f,
                    $"Notchless LuckySpin Header.offsetMax.y must revert to -162 (got {spinHeader.offsetMax.y:F2})");
                Assert(Mathf.Abs(spinPointer.offsetMax.y - 376.16f) < 1f,
                    $"Notchless LuckySpin Pointer.offsetMax.y must revert to 376.16 (got {spinPointer.offsetMax.y:F2})");

                Debug.Log("[V4Verify] ALL HOME SAFE AREA ASSERTIONS PASSED!");
            }
            finally
            {
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void VerifyAndCaptureDailyTaskRuntime(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevDaily = CarpFlow.Core.Services.Get<DailyTaskService>();
            var loc = LocalizationManager.Instance;
            var locField = typeof(LocalizationManager).GetField("_currentLanguageCode", BindingFlags.NonPublic | BindingFlags.Instance);
            string origLang = loc != null ? loc.CurrentLanguageCode : "en";

            static void Assert(bool cond, string msg)
            {
                if (!cond) throw new Exception("[V4VerifyDaily] ASSERT FAILED: " + msg);
            }

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                Assert(cfg != null && cfg.dailyTasks != null, "GameConfig.dailyTasks missing");
                Assert(cfg.dailyTasks.tasksPerDay == 5, $"tasksPerDay should be 5 (got {cfg.dailyTasks.tasksPerDay})");
                Assert(cfg.dailyTasks.milestoneChests != null && cfg.dailyTasks.milestoneChests.Length == 5,
                    $"milestoneChests length should be 5 (got {cfg.dailyTasks.milestoneChests?.Length})");

                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 12;
                memData.gems = 1000;
                memData.walletInitialized = true;
                memData.languageCode = "en";

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                var syncLedger = ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

                // Phase A: Verify same-day 4->5 migration preserves task 0 claim & adds 5th task
                memData.dailyDate = SaveService.Today;
                memData.dailyTaskIds = new[] { 0, 1, 2, 3 };
                memData.dailyTaskRewards = new[]
                {
                    new Reward(RewardType.Gems, 15),
                    new Reward(RewardType.Gems, 20),
                    new Reward(RewardType.Gems, 15),
                    new Reward(RewardType.Gems, 25),
                };
                memData.dailyProgress = new[] { 3, 0, 0, 0 };
                memData.dailyClaimed = new[] { true, false, false, false };
                memData.dailyBonusClaimed = false;
                memData.dailyMilestonesClaimed = Array.Empty<bool>();
                syncLedger?.Invoke(ledger, new object[] { memData });

                var ecoA = new CarpFlow.Core.EconomyService(save);
                var migratedSvc = new DailyTaskService(save, cfg.dailyTasks, ecoA);
                migratedSvc.Refresh();
                Assert(migratedSvc.Count == 5, $"Migrated Count should be 5 (got {migratedSvc.Count})");
                Assert(migratedSvc.IsClaimed(0), "Migrated task 0 claim preserved");
                Assert(!migratedSvc.IsClaimed(4), "Migrated task 4 initially unclaimed");
                Assert(migratedSvc.DailyPoints == 20, $"Migrated DailyPoints should be 20 (got {migratedSvc.DailyPoints})");
                Assert(migratedSvc.MaxDailyPoints == 100, $"MaxDailyPoints should be 100 (got {migratedSvc.MaxDailyPoints})");
                Assert(migratedSvc.CanClaimMilestone(0), "20-star chest should be claimable");
                Assert(!migratedSvc.CanClaimMilestone(1), "40-star chest should not be claimable yet");
                Assert(migratedSvc.HasClaimable, "HasClaimable should be true when chest 0 is claimable");

                // Phase B: Setup UI verification scenario (tasks 0 & 1 claimed -> 40 stars, task 2 ready to Claim, tasks 3 & 4 in progress/0)
                memData.gems = 1000;
                memData.dailyDate = SaveService.Today;
                memData.dailyTaskIds = new[] { 3, 2, 0, 4, 6 };
                memData.dailyTaskRewards = new Reward[5];
                memData.dailyProgress = new[]
                {
                    cfg.dailyTasks.pool[3].target,
                    cfg.dailyTasks.pool[2].target,
                    cfg.dailyTasks.pool[0].target,
                    1,
                    0,
                };
                memData.dailyClaimed = new[] { true, true, false, false, false };
                memData.dailyBonusClaimed = false;
                memData.dailyMilestonesClaimed = new bool[5];
                syncLedger?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var daily = new DailyTaskService(save, cfg.dailyTasks, eco);
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(daily);
                if (loc != null) locField.SetValue(loc, "en");

                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router.GetComponent<Canvas>();
                var home = router.GetComponentInChildren<HomeScreen>(true);
                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                var popup = router.GetComponentInChildren<DailyTaskPopup>(true);
                Assert(popup != null, "DailyTaskPopup missing in V4Main");
                popup.gameObject.SetActive(true);
                popup.transform.SetAsLastSibling();
                var popCg = popup.GetComponent<CanvasGroup>();
                if (popCg != null) popCg.alpha = 1f;

                typeof(DailyTaskPopup).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(popup, null);
                popup.Refresh();
                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(popup.transform as RectTransform);

                var pso = new SerializedObject(popup);
                var oSlider = pso.FindProperty("overallSlider").objectReferenceValue as SlicedFilledImage;
                var oLbl = pso.FindProperty("overallProgressLabel").objectReferenceValue as TMP_Text;
                var tabBadge = pso.FindProperty("dailyTabAlertBadge").objectReferenceValue as GameObject;
                var chestImgsProp = pso.FindProperty("milestoneChestImages");
                var chestBtnsProp = pso.FindProperty("milestoneChestButtons");
                var chestGlowsProp = pso.FindProperty("milestoneChestGlows");
                var itemsProp = pso.FindProperty("items");

                Assert(chestImgsProp.arraySize == 5 && chestBtnsProp.arraySize == 5 && chestGlowsProp.arraySize == 5,
                    "DailyTaskPopup should have 5 milestone chests wired");
                var chestImgs = new Image[5];
                var chestBtns = new Button[5];
                var chestGlows = new GameObject[5];
                for (int m = 0; m < 5; m++)
                {
                    chestImgs[m] = chestImgsProp.GetArrayElementAtIndex(m).objectReferenceValue as Image;
                    chestBtns[m] = chestBtnsProp.GetArrayElementAtIndex(m).objectReferenceValue as Button;
                    chestGlows[m] = chestGlowsProp.GetArrayElementAtIndex(m).objectReferenceValue as GameObject;
                    Assert(chestImgs[m] != null && chestBtns[m] != null && chestGlows[m] != null, $"Chest {m} missing component");
                }

                for (int i = 0; i < 5; i++)
                {
                    var el = itemsProp.GetArrayElementAtIndex(i);
                    var rowGo = el.FindPropertyRelative("root").objectReferenceValue as GameObject;
                    var rIcon = el.FindPropertyRelative("rewardIcon").objectReferenceValue as Image;
                    var rLbl = el.FindPropertyRelative("rewardLabel").objectReferenceValue as TMP_Text;
                    Assert(rowGo != null && rowGo.activeSelf, $"Task_{i} should be active");
                    Assert(rIcon != null && rIcon.sprite != null && rIcon.sprite.name == "v4_daily_star_badge",
                        $"Task_{i} rewardIcon should be v4_daily_star_badge (got '{rIcon?.sprite?.name}')");
                    Assert(rLbl != null && rLbl.text == "+20", $"Task_{i} rewardLabel should be +20 (got '{rLbl?.text}')");
                }

                // Open Chest 0 (20 stars -> +20 Gems); leave Chest 1 (40 stars) claimable for mid-progress visual capture
                chestBtns[0].onClick.Invoke();
                Assert(daily.IsMilestoneClaimed(0), "Chest 0 should be claimed after click");
                Assert(eco.Gems == 1020, $"Gems after Chest 0 should be 1020 (got {eco.Gems})");
                Assert(chestImgs[0].sprite.name == "streak_gift_open", $"Chest 0 sprite={chestImgs[0].sprite.name}");
                Assert(!chestGlows[0].activeSelf, "Chest 0 glow should be hidden after claim");
                Assert(chestImgs[1].sprite.name == "streak_gift_closed", $"Chest 1 sprite={chestImgs[1].sprite.name}");
                Assert(chestGlows[1].activeSelf, "Chest 1 glow should be visible when claimable");
                for (int m = 2; m < 5; m++)
                {
                    Assert(chestImgs[m].sprite.name == "streak_gift_closed", $"Chest {m} should be closed");
                    Assert(!chestGlows[m].activeSelf, $"Chest {m} glow should be hidden before reaching threshold");
                }
                Assert(oLbl.text == "40", $"OverallLabel should be '40' (got '{oLbl.text}')");
                Assert(Mathf.Abs(oSlider.fillAmount - 0.4f) < 0.01f, $"OverallSlider fill={oSlider.fillAmount}");
                Assert(tabBadge != null && tabBadge.activeSelf, "Daily tab badge should be active");

                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(popup.transform as RectTransform);
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "11_daily_test_mid_progress.png"), uiOnly: true);

                // Open Chest 1 (40 stars -> +30 Gems)
                chestBtns[1].onClick.Invoke();
                Assert(daily.IsMilestoneClaimed(1), "Chest 1 claimed");
                Assert(eco.Gems == 1050, $"Gems after Chest 1 should be 1050 (got {eco.Gems})");
                Assert(chestImgs[1].sprite.name == "streak_gift_open", $"Chest 1 sprite={chestImgs[1].sprite.name}");
                Assert(!chestGlows[1].activeSelf, "Chest 1 glow hidden after claim");

                // Claim Task 2 -> adds +20 stars ONLY (Gems remain 1050), unlocks Chest 2 (60 stars)
                var t2ClaimBtn = itemsProp.GetArrayElementAtIndex(2).FindPropertyRelative("claimButton").objectReferenceValue as Button;
                Assert(t2ClaimBtn.gameObject.activeSelf, "Task 2 ClaimBtn should be active");
                t2ClaimBtn.onClick.Invoke();
                Assert(daily.DailyPoints == 60, $"DailyPoints after Task 2 should be 60 (got {daily.DailyPoints})");
                Assert(eco.Gems == 1050, $"Claiming Task 2 must not grant Gems directly (got {eco.Gems})");
                Assert(oLbl.text == "60", $"OverallLabel={oLbl.text}");
                Assert(Mathf.Abs(oSlider.fillAmount - 0.6f) < 0.01f, $"OverallSlider fill={oSlider.fillAmount}");
                Assert(daily.CanClaimMilestone(2) && chestGlows[2].activeSelf, "Chest 2 (60) should now be claimable");

                // Complete & claim Task 3 & Task 4 -> 100 stars
                memData.dailyProgress[3] = daily.Get(3).target;
                memData.dailyProgress[4] = daily.Get(4).target;
                popup.Refresh();
                var t3ClaimBtn = itemsProp.GetArrayElementAtIndex(3).FindPropertyRelative("claimButton").objectReferenceValue as Button;
                var t4ClaimBtn = itemsProp.GetArrayElementAtIndex(4).FindPropertyRelative("claimButton").objectReferenceValue as Button;
                t3ClaimBtn.onClick.Invoke();
                t4ClaimBtn.onClick.Invoke();
                Assert(daily.DailyPoints == 100, $"DailyPoints after all 5 tasks should be 100 (got {daily.DailyPoints})");
                Assert(Mathf.Abs(oSlider.fillAmount - 1.0f) < 0.01f, $"OverallSlider fill={oSlider.fillAmount}");
                Assert(eco.Gems == 1050, $"Gems still 1050 before opening chests 2..4 (got {eco.Gems})");

                // Open Chests 2, 3, 4 (+40, +50, +80 = +170 => 1220)
                chestBtns[2].onClick.Invoke();
                chestBtns[3].onClick.Invoke();
                chestBtns[4].onClick.Invoke();
                Assert(eco.Gems == 1220, $"Final Gems after all 5 chests should be 1220 (got {eco.Gems})");
                for (int m = 0; m < 5; m++)
                {
                    Assert(daily.IsMilestoneClaimed(m), $"Chest {m} claimed");
                    Assert(chestImgs[m].sprite.name == "streak_gift_open", $"Chest {m} should display streak_gift_open");
                    Assert(!chestGlows[m].activeSelf, $"Chest {m} glow hidden");
                }
                Assert(!daily.HasClaimable, "No claimable rewards left");
                Assert(tabBadge != null && !tabBadge.activeSelf, "Daily tab badge hidden once everything claimed");

                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(popup.transform as RectTransform);
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "11_daily_test_all_opened.png"), uiOnly: true);

                Debug.Log("[V4VerifyDaily] ALL DAILY TASK STAR & 5-CHEST ASSERTIONS PASSED!");
            }
            finally
            {
                if (loc != null) locField.SetValue(loc, origLang);
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevDaily != null) CarpFlow.Core.Services.Register(prevDaily); else CarpFlow.Core.Services.Unregister<DailyTaskService>();
                Object.DestroyImmediate(memData);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void CaptureMapMultiAspect(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevProg = CarpFlow.Core.Services.Get<ProgressService>();

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 12;
                memData.gems = 87;
                memData.walletInitialized = true;
                memData.languageCode = "en";

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var prog = new ProgressService(save, cfg, eco, null);
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(prog);

                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router.GetComponent<Canvas>();
                var home = router.GetComponentInChildren<HomeScreen>(true);
                var hso = new SerializedObject(home);
                var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                SelectEditorTab(tabBar, "Map");
                foreach (var cName in new[] { "ShopContent", "MapContent", "PlayLobbyContent", "KoiSanctuaryContent", "DragonLeagueContent" })
                {
                    var tr = home.transform.Find(cName);
                    if (tr != null) tr.gameObject.SetActive(cName == "MapContent");
                }
                var map = home.GetComponentInChildren<MapTabView>(true);
                map.gameObject.SetActive(true);
                typeof(MapTabView).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(map, null);
                map.Refresh();

                var diffRt = map.transform.Find("DifficultyBadge") as RectTransform;
                var n2 = map.transform.Find("Node_2") as RectTransform;
                if (diffRt != null && n2 != null)
                {
                    diffRt.gameObject.SetActive(true);
                    diffRt.anchorMin = n2.anchorMin;
                    diffRt.anchorMax = n2.anchorMax;
                    diffRt.anchoredPosition = n2.anchoredPosition + new Vector2(0f, -94f);
                }

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "map_9x19_5.png"), uiOnly: true, 856, 1852);
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "map_9x16.png"), uiOnly: true, 1080, 1920);
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "map_3x4.png"), uiOnly: true, 1200, 1600);
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "map_9x21.png"), uiOnly: true, 900, 2100);

                Debug.Log($"[V4Verify] Captured Map multi-aspect previews to {outDir}");
            }
            finally
            {
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevProg != null) CarpFlow.Core.Services.Register(prevProg); else CarpFlow.Core.Services.Unregister<ProgressService>();
                Object.DestroyImmediate(memData);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void CaptureMapAndHudVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevProg = CarpFlow.Core.Services.Get<ProgressService>();
            var prevCurve = CarpFlow.Core.Services.Get<LevelCurveService>();
            var loc = LocalizationManager.Instance;
            var locField = typeof(LocalizationManager).GetField("_currentLanguageCode", BindingFlags.NonPublic | BindingFlags.Instance);
            string origLang = loc.CurrentLanguageCode;

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            var tempLevels = new List<LevelDefinition>();
            try
            {
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 12;
                memData.gems = 12450;
                memData.boosters = new[] { 3, 0, 2 };
                memData.boosterUnlocked = new[] { true, true, true };
                memData.walletInitialized = true;
                memData.languageCode = "en";

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var curve = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curve);
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(curve);
                CarpFlow.Core.Services.Register(prog);
                locField.SetValue(loc, "en");

                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router.GetComponent<Canvas>();
                var home = router.GetComponentInChildren<HomeScreen>(true);
                var hso = new SerializedObject(home);
                var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

                static void Assert(bool cond, string msg)
                {
                    if (!cond) throw new Exception("[V4Verify] ASSERT FAILED: " + msg);
                }

                // ── Part A: Map Difficulty & State Visuals ──
                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                SelectEditorTab(tabBar, "Map");
                foreach (var cName in new[] { "ShopContent", "MapContent", "PlayLobbyContent", "KoiSanctuaryContent", "DragonLeagueContent" })
                {
                    var tr = home.transform.Find(cName);
                    if (tr != null) tr.gameObject.SetActive(cName == "MapContent");
                }
                var map = home.GetComponentInChildren<MapTabView>(true);
                map.gameObject.SetActive(true);
                typeof(MapTabView).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(map, null);

                // 1) Level 12 (Bonus -> Normal/Blue current node, NO Hard tag; Lv 10,11 Green Done; Lv 13,14 Orange Hard Upcoming)
                memData.level = 12;
                map.Refresh();
                var n0Img = map.transform.Find("Node_0").GetComponent<Image>();
                var n2Img = map.transform.Find("Node_2").GetComponent<Image>();
                var n3Img = map.transform.Find("Node_3").GetComponent<Image>();
                var mapDiff = map.transform.Find("DifficultyBadge").gameObject;
                Assert(n0Img.sprite.name == "v4_map_node_done", $"Lv10 done sprite={n0Img.sprite.name}");
                Assert(n2Img.sprite.name == "v4_map_node_current_normal", $"Lv12 Normal current sprite={n2Img.sprite.name} (expected v4_map_node_current_normal!)");
                Assert(n3Img.sprite.name == "v4_map_node_upcoming_hard", $"Lv13 Hard upcoming sprite={n3Img.sprite.name}");
                Assert(!mapDiff.activeSelf, "Lv12 should NOT show Hard/SuperHard badge");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "map_lv12_normal_9x19_5.png"), uiOnly: true, 856, 1852);
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "map_lv12_normal_3x4.png"), uiOnly: true, 1200, 1600);

                // 2) Level 13 (Hard -> Orange-Red current + Gold rim + crimson Hard tag)
                memData.level = 13;
                map.Refresh();
                Assert(n2Img.sprite.name == "v4_map_node_current_hard", $"Lv13 Hard current sprite={n2Img.sprite.name}");
                Assert(mapDiff.activeSelf && mapDiff.transform.Find("Label").GetComponent<TMP_Text>().text == "Hard", "Lv13 shows Hard tag");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "map_lv13_hard_9x19_5.png"), uiOnly: true, 856, 1852);

                // 3) Level 10 (SuperHard -> Crimson current + Gold rim + Super Hard tag)
                memData.level = 10;
                map.Refresh();
                Assert(n2Img.sprite.name == "v4_map_node_current", $"Lv10 SuperHard current sprite={n2Img.sprite.name}");
                Assert(mapDiff.activeSelf && mapDiff.transform.Find("Label").GetComponent<TMP_Text>().text == "Super Hard", "Lv10 shows Super Hard tag");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "map_lv10_superhard_9x19_5.png"), uiOnly: true, 856, 1852);

                // ── Part B: Gameplay HUD (05) Across Normal, Hard, SuperHard ──
                home.gameObject.SetActive(false);
                var hud = router.GetComponentInChildren<CarpFlow.UI.GameHUD>(true);
                hud.gameObject.SetActive(true);
                var hudCg = hud.GetComponent<CanvasGroup>();
                if (hudCg != null) hudCg.alpha = 1f;

                var ctrl = Object.FindFirstObjectByType<CarpFlow.Gameplay.GameController>();
                Assert(ctrl != null, "GameController present in scene");
                CarpFlow.Core.Services.Register(ctrl);
                ctrl.SetBoardVisualsActive(true);

                // Setup Board/CapacitySlider to visible 6/12 (0.5 fill) for HUD capture
                var boardGo = GameObject.Find("Board");
                var capTr = boardGo != null ? boardGo.transform.Find("CapacitySlider") : null;
                if (capTr != null)
                {
                    capTr.gameObject.SetActive(true);
                    var sfi = capTr.Find("Image")?.GetComponent<SlicedFilledImage>();
                    if (sfi != null) sfi.fillAmount = 0.5f;
                    var ctmp = capTr.Find("CapacityText")?.GetComponent<TMP_Text>();
                    if (ctmp != null) ctmp.text = "6/12";
                }

                typeof(CarpFlow.UI.GameHUD).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, null);

                var levelProp = typeof(CarpFlow.Gameplay.GameController).GetProperty("Level", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var stateProp = typeof(CarpFlow.Gameplay.GameController).GetProperty("State", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var redField = typeof(CarpFlow.Gameplay.GameController).GetField("_redZoneSeconds", BindingFlags.NonPublic | BindingFlags.Instance);
                var fastField = typeof(CarpFlow.Gameplay.GameController).GetField("_fast", BindingFlags.NonPublic | BindingFlags.Instance);
                var elapsedField = typeof(CarpFlow.UI.GameHUD).GetField("_levelElapsedSeconds", BindingFlags.NonPublic | BindingFlags.Instance);

                LevelDefinition MakeTempDef(int num, LevelDifficulty d)
                {
                    var ld = ScriptableObject.CreateInstance<LevelDefinition>();
                    ld.hideFlags = HideFlags.HideAndDontSave;
                    ld.levelNumber = num;
                    ld.difficulty = d;
                    tempLevels.Add(ld);
                    return ld;
                }

                // Normal HUD (Lv 6, 3 stars, 1x, 02:15, booster 1 shows AD pill)
                stateProp.SetValue(ctrl, CarpFlow.Gameplay.GameState.Playing);
                levelProp.SetValue(ctrl, MakeTempDef(6, LevelDifficulty.Normal));
                redField.SetValue(ctrl, 0f);
                fastField.SetValue(ctrl, false);
                elapsedField.SetValue(hud, 135f);
                hud.Refresh();
                var fishTxt = hud.transform.Find("TopLayout/FishCounterPill/Count").GetComponent<TMP_Text>();
                fishTxt.text = "18/24";
                Assert(!hud.transform.Find("TopLayout/DifficultBanner/DifficultyTag").gameObject.activeSelf, "Normal HUD hides DifficultyTag");
                Assert(hud.transform.Find("BottomLayout/Booster_0/Badge").gameObject.activeSelf, "Booster 0 count badge visible");
                Assert(hud.transform.Find("BottomLayout/Booster_1/Ads").gameObject.activeSelf, "Booster 1 AD badge visible when count=0");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "hud_normal.png"), uiOnly: false, 856, 1852);

                // Hard HUD (Lv 42, HARD tag, 2 stars, 2x, 01:45 — direct Figma 05 comparison!)
                levelProp.SetValue(ctrl, MakeTempDef(42, LevelDifficulty.Hard));
                redField.SetValue(ctrl, 5f); // 2 stars
                fastField.SetValue(ctrl, true);
                elapsedField.SetValue(hud, 105f);
                hud.Refresh();
                fishTxt.text = "18/24";
                Assert(hud.transform.Find("TopLayout/DifficultBanner/DifficultyTag").gameObject.activeSelf, "Hard HUD shows DifficultyTag");
                Assert(hud.transform.Find("TopLayout/DifficultBanner/TimeStarBar/Star_2").GetComponent<Image>().sprite.name == "v4_star_empty", "Hard HUD shows 3rd star empty when CurrentStars=2");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "hud_hard.png"), uiOnly: false, 856, 1852);

                // SuperHard HUD (Lv 20, SUPER HARD tag, 3 stars, 01:30)
                levelProp.SetValue(ctrl, MakeTempDef(20, LevelDifficulty.SuperHard));
                redField.SetValue(ctrl, 0f);
                fastField.SetValue(ctrl, true);
                elapsedField.SetValue(hud, 90f);
                hud.Refresh();
                fishTxt.text = "18/24";
                Assert(hud.transform.Find("TopLayout/DifficultBanner/DifficultyTag/Label").GetComponent<TMP_Text>().text == "SUPER HARD", "SuperHard tag text");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "hud_superhard.png"), uiOnly: false, 856, 1852);

                Debug.Log("[V4Verify] ALL MAP & GAMEPLAY HUD VERIFICATION ASSERTIONS PASSED!");
            }
            finally
            {
                locField.SetValue(loc, origLang);
                foreach (var ld in tempLevels)
                {
                    if (ld != null) Object.DestroyImmediate(ld);
                }
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevCurve != null) CarpFlow.Core.Services.Register(prevCurve); else CarpFlow.Core.Services.Unregister<LevelCurveService>();
                if (prevProg != null) CarpFlow.Core.Services.Register(prevProg); else CarpFlow.Core.Services.Unregister<ProgressService>();
                Object.DestroyImmediate(memData);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void VerifyAndCaptureHudLockedBoosters(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevProg = CarpFlow.Core.Services.Get<ProgressService>();
            var prevCurve = CarpFlow.Core.Services.Get<LevelCurveService>();
            var prevCtrl = CarpFlow.Core.Services.Get<CarpFlow.Gameplay.GameController>();
            var loc = LocalizationManager.Instance;
            var locField = typeof(LocalizationManager).GetField("_currentLanguageCode", BindingFlags.NonPublic | BindingFlags.Instance);
            string origLang = loc != null ? loc.CurrentLanguageCode : "en";

            static void Assert(bool cond, string msg)
            {
                if (!cond) throw new Exception("[V4VerifyHudLocked] ASSERT FAILED: " + msg);
            }

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            var tempLevels = new List<LevelDefinition>();
            try
            {
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 1;
                memData.gems = 12450;
                memData.boosters = new[] { 3, 2, 1 };
                memData.boosterUnlocked = new[] { false, false, false };
                memData.walletInitialized = true;
                memData.languageCode = "en";

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var curve = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curve);
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(curve);
                CarpFlow.Core.Services.Register(prog);
                if (loc != null) locField.SetValue(loc, "en");

                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router.GetComponent<Canvas>();
                SetAllViewsInactive(router.transform);

                var hud = router.GetComponentInChildren<CarpFlow.UI.GameHUD>(true);
                Assert(hud != null, "GameHUD missing in V4Main");
                hud.gameObject.SetActive(true);
                var hudCg = hud.GetComponent<CanvasGroup>();
                if (hudCg != null) hudCg.alpha = 1f;

                var ctrl = Object.FindFirstObjectByType<CarpFlow.Gameplay.GameController>();
                Assert(ctrl != null, "GameController present in scene");
                CarpFlow.Core.Services.Register(ctrl);
                ctrl.SetBoardVisualsActive(true);

                var boardGo = GameObject.Find("Board");
                var capTr = boardGo != null ? boardGo.transform.Find("CapacitySlider") : null;
                if (capTr != null)
                {
                    capTr.gameObject.SetActive(true);
                    var sfi = capTr.Find("Image")?.GetComponent<SlicedFilledImage>();
                    if (sfi != null) sfi.fillAmount = 0.5f;
                    var ctmp = capTr.Find("CapacityText")?.GetComponent<TMP_Text>();
                    if (ctmp != null) ctmp.text = "6/12";
                }

                typeof(CarpFlow.UI.GameHUD).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, null);

                var levelProp = typeof(CarpFlow.Gameplay.GameController).GetProperty("Level", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var stateProp = typeof(CarpFlow.Gameplay.GameController).GetProperty("State", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var redField = typeof(CarpFlow.Gameplay.GameController).GetField("_redZoneSeconds", BindingFlags.NonPublic | BindingFlags.Instance);
                var fastField = typeof(CarpFlow.Gameplay.GameController).GetField("_fast", BindingFlags.NonPublic | BindingFlags.Instance);
                var elapsedField = typeof(CarpFlow.UI.GameHUD).GetField("_levelElapsedSeconds", BindingFlags.NonPublic | BindingFlags.Instance);

                LevelDefinition MakeTempDef(int num, LevelDifficulty d)
                {
                    var ld = ScriptableObject.CreateInstance<LevelDefinition>();
                    ld.hideFlags = HideFlags.HideAndDontSave;
                    ld.levelNumber = num;
                    ld.difficulty = d;
                    tempLevels.Add(ld);
                    return ld;
                }

                void AssertLockedCard(int idx, string expectedLabel, string expectedFaceSprite)
                {
                    var card = hud.transform.Find($"BottomLayout/Booster_{idx}");
                    Assert(card != null, $"Booster_{idx} exists");
                    Assert(!card.Find("Shell").GetComponent<Image>().enabled, $"Booster_{idx} Shell Image disabled while locked");
                    Assert(!card.Find("Face").gameObject.activeSelf, $"Booster_{idx} Face hidden while locked");
                    Assert(!card.Find("Art").gameObject.activeSelf, $"Booster_{idx} Art hidden while locked");
                    Assert(!card.Find("Badge").gameObject.activeSelf, $"Booster_{idx} Badge hidden while locked");
                    Assert(!card.Find("Ads").gameObject.activeSelf, $"Booster_{idx} Ads hidden while locked");

                    var lockTr = card.Find("Lock");
                    Assert(lockTr != null && lockTr.gameObject.activeSelf, $"Booster_{idx} Lock active");
                    Assert(lockTr.Find("LockShell").GetComponent<Image>().sprite.name == "v4_booster_locked_shell", $"Booster_{idx} LockShell sprite");
                    Assert(lockTr.Find("LockFace").GetComponent<Image>().sprite.name == expectedFaceSprite,
                        $"Booster_{idx} LockFace sprite expected '{expectedFaceSprite}' got '{lockTr.Find("LockFace").GetComponent<Image>().sprite.name}'");
                    Assert(lockTr.Find("LockIcon").GetComponent<Image>().sprite.name == "v4_booster_lock_icon_3d", $"Booster_{idx} LockIcon sprite");
                    Assert(lockTr.Find("UnlockPill").GetComponent<Image>().sprite.name == "v4_booster_locked_pill", $"Booster_{idx} UnlockPill sprite");
                    var lbl = lockTr.Find("UnlockPill/UnlockLabel").GetComponent<TMP_Text>().text;
                    Assert(lbl == expectedLabel, $"Booster_{idx} UnlockLabel expected '{expectedLabel}' got '{lbl}'");
                }

                // State 1: Lv 1 — All 3 boosters locked (Lv. 5, Lv. 10, Lv. 15) with per-booster dark faces
                stateProp.SetValue(ctrl, CarpFlow.Gameplay.GameState.Playing);
                memData.level = 1;
                levelProp.SetValue(ctrl, MakeTempDef(1, LevelDifficulty.Normal));
                redField.SetValue(ctrl, 0f);
                fastField.SetValue(ctrl, false);
                elapsedField.SetValue(hud, 45f);
                hud.Refresh();
                var fishTxt = hud.transform.Find("TopLayout/FishCounterPill/Count").GetComponent<TMP_Text>();
                fishTxt.text = "6/12";
                AssertLockedCard(0, "Lv. 5", "v4_booster_locked_face_blue");
                AssertLockedCard(1, "Lv. 10", "v4_booster_locked_face_purple");
                AssertLockedCard(2, "Lv. 15", "v4_booster_locked_face_green");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "05_hud_boosters_all_locked.png"), uiOnly: false, 856, 1852);

                // State 2: Lv 6 — Figma 05d exact scenario (Booster 0 unlocked count=3, Boosters 1 & 2 locked, click Booster 1 -> Toast)
                memData.level = 6;
                levelProp.SetValue(ctrl, MakeTempDef(6, LevelDifficulty.Normal));
                redField.SetValue(ctrl, 5f); // 2 stars matching Figma 05d
                fastField.SetValue(ctrl, true); // 2x matching Figma 05d
                elapsedField.SetValue(hud, 135f); // 02:15 matching Figma 05d
                hud.Refresh();
                fishTxt.text = "18/24";
                var b0 = hud.transform.Find("BottomLayout/Booster_0");
                var b1 = hud.transform.Find("BottomLayout/Booster_1");
                var b2 = hud.transform.Find("BottomLayout/Booster_2");
                Assert(!b0.Find("Lock").gameObject.activeSelf, "Booster_0 Lock hidden at Lv 6");
                Assert(b0.Find("Shell").GetComponent<Image>().enabled, "Booster_0 Shell enabled at Lv 6");
                Assert(b0.Find("Face").gameObject.activeSelf && b0.Find("Art").gameObject.activeSelf, "Booster_0 Face & Art visible at Lv 6");
                Assert(b0.Find("Badge").gameObject.activeSelf, "Booster_0 Badge visible at Lv 6");
                AssertLockedCard(1, "Lv. 10", "v4_booster_locked_face_purple");
                AssertLockedCard(2, "Lv. 15", "v4_booster_locked_face_green");

                b1.GetComponent<Button>().onClick.Invoke();
                var toastTr = hud.transform.Find("BottomLayout/BoosterLockedToast") as RectTransform;
                var toastTxt = toastTr.Find("Content/ToastText").GetComponent<TMP_Text>();
                var pointerTr = toastTr.Find("Pointer") as RectTransform;
                Assert(toastTr.gameObject.activeSelf, "BoosterLockedToast should activate on locked booster tap");
                Assert(toastTxt.text == "Rainbow unlocks at Level 10!", $"Toast text expected 'Rainbow unlocks at Level 10!' got '{toastTxt.text}'");
                float b1CenterX = b1.localPosition.x + (b1.Find("Lock")?.localPosition.x ?? 0f);
                float ptr1X = toastTr.anchoredPosition.x + pointerTr.anchoredPosition.x;
                Assert(Mathf.Abs(b1CenterX - ptr1X) <= 6f,
                    $"Pointer X should aim at Booster_1 (expected {b1CenterX:F1}, got {ptr1X:F1})");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "05d_hud_boosters_locked_toast.png"), uiOnly: false, 856, 1852);

                // Tap Booster 2 -> pointer shifts right over Booster_2 and text updates
                b2.GetComponent<Button>().onClick.Invoke();
                Assert(toastTxt.text == "Shuffle unlocks at Level 15!", $"Booster 2 toast text got '{toastTxt.text}'");
                float b2CenterX = b2.localPosition.x + (b2.Find("Lock")?.localPosition.x ?? 0f);
                float ptr2X = toastTr.anchoredPosition.x + pointerTr.anchoredPosition.x;
                Assert(Mathf.Abs(b2CenterX - ptr2X) <= 6f,
                    $"Pointer X should shift right over Booster_2 (expected {b2CenterX:F1}, got {ptr2X:F1})");

                Debug.Log("[V4VerifyHudLocked] ALL LOCKED BOOSTER ASSERTIONS PASSED!");
            }
            finally
            {
                if (loc != null) locField.SetValue(loc, origLang);
                foreach (var ld in tempLevels)
                {
                    if (ld != null) Object.DestroyImmediate(ld);
                }
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevCtrl != null) CarpFlow.Core.Services.Register(prevCtrl); else CarpFlow.Core.Services.Unregister<CarpFlow.Gameplay.GameController>();
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevCurve != null) CarpFlow.Core.Services.Register(prevCurve); else CarpFlow.Core.Services.Unregister<LevelCurveService>();
                if (prevProg != null) CarpFlow.Core.Services.Register(prevProg); else CarpFlow.Core.Services.Unregister<ProgressService>();
                Object.DestroyImmediate(memData);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void CaptureBoosterUnlockVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            try
            {
                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
                var bcfg = cfg != null && cfg.boosters != null
                    ? cfg.boosters
                    : AssetDatabase.LoadAssetAtPath<BoosterConfig>(BoosterConfigPath);
                var router = FindMainRouter(mainScene);
                BoosterUnlockPopup popup = null;
                foreach (var p in Object.FindObjectsByType<BoosterUnlockPopup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (p != null && p.gameObject.scene == mainScene) { popup = p; break; }
                }

                static void Assert(bool cond, string msg)
                {
                    if (!cond) throw new Exception("[V4Verify] ASSERT FAILED: " + msg);
                }

                Assert(popup != null, "BoosterUnlockPopup exists in CarpFlow_Main_V4");
                Assert(bcfg != null && bcfg.boosters != null && bcfg.boosters.Length >= 3, "BoosterConfig has 3 boosters");

                var mainCanvas = popup.GetComponentInParent<Canvas>();

                // Show HUD + Board behind modal (matches gameplay victory/unlock flow)
                if (router != null) SetAllViewsInactive(router.transform);
                var home = router != null ? router.GetComponentInChildren<HomeScreen>(true) : null;
                if (home != null) home.gameObject.SetActive(false);
                var hud = router != null ? router.GetComponentInChildren<CarpFlow.UI.GameHUD>(true) : null;
                if (hud != null)
                {
                    hud.gameObject.SetActive(true);
                    var hudCg = hud.GetComponent<CanvasGroup>();
                    if (hudCg != null) hudCg.alpha = 1f;
                }
                var ctrl = Object.FindFirstObjectByType<CarpFlow.Gameplay.GameController>();
                if (ctrl != null) ctrl.SetBoardVisualsActive(true);

                popup.gameObject.SetActive(true);
                popup.transform.SetAsLastSibling();
                var cg = popup.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f;

                var frameImg = popup.transform.Find("Panel/IconFrame")?.GetComponent<Image>();
                var iconImg = popup.transform.Find("Panel/IconFrame/Icon")?.GetComponent<Image>();
                var giftTmp = popup.transform.Find("Panel/IconFrame/GiftPill/Gift")?.GetComponent<TMP_Text>();
                var nameTmp = popup.transform.Find("Panel/Name")?.GetComponent<TMP_Text>();
                var descTmp = popup.transform.Find("Panel/Description")?.GetComponent<TMP_Text>();
                Assert(frameImg != null && iconImg != null && giftTmp != null && nameTmp != null && descTmp != null, "All BoosterUnlockPopup visual nodes present");

                // Verify zero missing scripts on scene root
                int missingScripts = 0;
                foreach (var rootGo in mainScene.GetRootGameObjects())
                    foreach (var tr in rootGo.GetComponentsInChildren<Transform>(true))
                        missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject);
                Assert(missingScripts == 0, $"missingScripts={missingScripts}");

                // 1) Default Edit-Mode layout capture (direct 1:1 comparison with Figma 06 — New Booster Unlocked)
                Assert(frameImg.sprite != null && frameImg.sprite.name == "v4_booster_unlock_card_blue", $"Default card={frameImg.sprite?.name}");
                Assert(iconImg.sprite != null && iconImg.sprite.name == "v4_booster_art_ascend", $"Default art={iconImg.sprite?.name}");
                Assert(giftTmp.text == "\u00D73", $"Default gift='{giftTmp.text}'");
                Assert(descTmp.textWrappingMode == TextWrappingModes.Normal, "Description wrapping enabled");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "06_booster_unlock_default.png"), uiOnly: false, 856, 1852);

                // 2) Runtime Setup() calls across all 3 boosters
                string[] expectedCards = { "v4_booster_unlock_card_blue", "v4_booster_unlock_card_purple", "v4_booster_unlock_card_green" };
                string[] expectedArts = { "v4_booster_art_ascend", "v4_booster_art_rainbow", "v4_booster_art_shuffle" };
                string[] outNames = { "06_booster_unlock_rt_0_storm.png", "06_booster_unlock_rt_1_rainbow.png", "06_booster_unlock_rt_2_vortex.png" };

                for (int i = 0; i < 3; i++)
                {
                    var def = bcfg.boosters[i];
                    popup.Setup(def, null);
                    Assert(frameImg.sprite != null && frameImg.sprite.name == expectedCards[i], $"RT booster {i} card={frameImg.sprite?.name}");
                    Assert(iconImg.sprite != null && iconImg.sprite.name == expectedArts[i], $"RT booster {i} art={iconImg.sprite?.name}");
                    Assert(giftTmp.text == $"\u00D7{def.unlockGift}", $"RT booster {i} gift='{giftTmp.text}'");
                    Assert(nameTmp.fontSharedMaterial != null && nameTmp.fontSharedMaterial.name.IndexOf("Outline", StringComparison.OrdinalIgnoreCase) < 0,
                        $"RT booster {i} Name must NOT use outline material (mat={nameTmp.fontSharedMaterial?.name})");
                    Assert(descTmp.fontSharedMaterial != null && descTmp.fontSharedMaterial.name.IndexOf("Outline", StringComparison.OrdinalIgnoreCase) < 0,
                        $"RT booster {i} Description must NOT use outline material (mat={descTmp.fontSharedMaterial?.name})");
                    CaptureCanvas(mainCanvas, Path.Combine(outDir, outNames[i]), uiOnly: false, 856, 1852);
                }

                Debug.Log("[V4Verify] ALL BOOSTER UNLOCK VERIFICATION ASSERTIONS PASSED!");
            }
            finally
            {
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void CaptureDifficultyBannerVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevProg = CarpFlow.Core.Services.Get<ProgressService>();
            var prevCurve = CarpFlow.Core.Services.Get<LevelCurveService>();
            var loc = LocalizationManager.Instance;
            var locField = typeof(LocalizationManager).GetField("_currentLanguageCode", BindingFlags.NonPublic | BindingFlags.Instance);
            string origLang = loc != null ? loc.CurrentLanguageCode : "en";

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            var tempLevels = new List<LevelDefinition>();

            try
            {
                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 42;
                memData.gems = 12450;
                memData.boosters = new[] { 3, 0, 2 };
                memData.boosterUnlocked = new[] { true, true, true };
                memData.walletInitialized = true;
                memData.languageCode = "en";

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var curve = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curve);
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(curve);
                CarpFlow.Core.Services.Register(prog);
                locField?.SetValue(loc, "en");

                var router = FindMainRouter(mainScene);
                DifficultyBanner banner = null;
                foreach (var b in Object.FindObjectsByType<DifficultyBanner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (b != null && b.gameObject.scene == mainScene) { banner = b; break; }
                }

                static void Assert(bool cond, string msg)
                {
                    if (!cond) throw new Exception("[V4Verify] ASSERT FAILED: " + msg);
                }

                Assert(banner != null, "DifficultyBanner exists in CarpFlow_Main_V4");

                // 1) Guard verification: Normal and Bonus must NOT activate banner
                banner.gameObject.SetActive(false);
                banner.ShowDifficulty(LevelDifficulty.Normal);
                Assert(!banner.gameObject.activeSelf, "ShowDifficulty(Normal) must ignore Normal");
                banner.ShowDifficulty(LevelDifficulty.Bonus);
                Assert(!banner.gameObject.activeSelf, "ShowDifficulty(Bonus) must ignore Bonus");

                // 2) Show Gameplay HUD + Board behind DifficultyBanner (matching Figma 05b / 05c)
                if (router != null) SetAllViewsInactive(router.transform);
                var hud = router != null ? router.GetComponentInChildren<CarpFlow.UI.GameHUD>(true) : null;
                Assert(hud != null, "GameHUD exists in CarpFlow_Main_V4");
                hud.gameObject.SetActive(true);
                var hudCg = hud.GetComponent<CanvasGroup>();
                if (hudCg != null) hudCg.alpha = 1f;

                var ctrl = Object.FindFirstObjectByType<CarpFlow.Gameplay.GameController>();
                Assert(ctrl != null, "GameController exists in CarpFlow_Main_V4");
                CarpFlow.Core.Services.Register(ctrl);
                ctrl.SetBoardVisualsActive(true);
                typeof(CarpFlow.UI.GameHUD).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, null);

                var levelProp = typeof(CarpFlow.Gameplay.GameController).GetProperty("Level", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var stateProp = typeof(CarpFlow.Gameplay.GameController).GetProperty("State", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var redField = typeof(CarpFlow.Gameplay.GameController).GetField("_redZoneSeconds", BindingFlags.NonPublic | BindingFlags.Instance);
                var fastField = typeof(CarpFlow.Gameplay.GameController).GetField("_fast", BindingFlags.NonPublic | BindingFlags.Instance);
                var elapsedField = typeof(CarpFlow.UI.GameHUD).GetField("_levelElapsedSeconds", BindingFlags.NonPublic | BindingFlags.Instance);

                LevelDefinition MakeTempDef(int num, LevelDifficulty d)
                {
                    var ld = ScriptableObject.CreateInstance<LevelDefinition>();
                    ld.hideFlags = HideFlags.HideAndDontSave;
                    ld.levelNumber = num;
                    ld.difficulty = d;
                    tempLevels.Add(ld);
                    return ld;
                }

                // Check components & Animator preservation
                var titleTmp = banner.transform.Find("Banner/Content/Title")?.GetComponent<TMP_Text>();
                var plateImg = banner.transform.Find("Banner/Plate")?.GetComponent<Image>();
                var iconImg = banner.transform.Find("Banner/Content/EmblemIcon")?.GetComponent<Image>();
                var fishTr = banner.transform.Find("Banner/Content/FishDifficult");
                var fishAnim = fishTr != null ? fishTr.GetComponent<Animator>() : null;
                Assert(titleTmp != null && plateImg != null && iconImg != null && fishTr != null, "All DifficultyBanner V4 nodes present");
                Assert(titleTmp.GetComponent<LocalizedText>() == null, "Title must NOT carry conflicting LocalizedText component");
                Assert(fishAnim != null && fishAnim.runtimeAnimatorController != null && fishAnim.runtimeAnimatorController.name == "FishDifficult",
                    "FishDifficult Animator controller preserved");

                int missingScripts = 0;
                foreach (var rootGo in mainScene.GetRootGameObjects())
                    foreach (var tr in rootGo.GetComponentsInChildren<Transform>(true))
                        missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject);
                Assert(missingScripts == 0, $"missingScripts={missingScripts}");

                var mainCanvas = banner.GetComponentInParent<Canvas>();
                banner.gameObject.SetActive(true);
                banner.transform.SetAsLastSibling();
                var bCg = banner.GetComponent<CanvasGroup>();
                if (bCg != null) bCg.alpha = 1f;

                // Capture Hard Entry Noti (05b)
                stateProp.SetValue(ctrl, CarpFlow.Gameplay.GameState.Playing);
                levelProp.SetValue(ctrl, MakeTempDef(42, LevelDifficulty.Hard));
                redField.SetValue(ctrl, 5f);
                fastField.SetValue(ctrl, true);
                elapsedField.SetValue(hud, 105f);
                hud.Refresh();
                var fishTxt = hud.transform.Find("TopLayout/FishCounterPill/Count")?.GetComponent<TMP_Text>();
                if (fishTxt != null) fishTxt.text = "18/24";

                banner.ApplyVisuals(LevelDifficulty.Hard);
                Assert(plateImg.sprite != null && plateImg.sprite.name == "v4_diff_noti_plate_hard", $"Hard plate={plateImg.sprite?.name}");
                Assert(iconImg.sprite != null && iconImg.sprite.name == "v4_icon_flame", $"Hard emblem={iconImg.sprite?.name}");
                Assert(titleTmp.text == "HARD LEVEL", $"Hard title='{titleTmp.text}'");
                Assert(titleTmp.color == Color.white, "Hard title color is white");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "05b_difficulty_noti_hard_9x19_5.png"), uiOnly: false, 856, 1852);
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "05b_difficulty_noti_hard_3x4.png"), uiOnly: false, 1200, 1600);

                // Capture SuperHard Entry Noti (05c)
                levelProp.SetValue(ctrl, MakeTempDef(42, LevelDifficulty.SuperHard));
                hud.Refresh();
                if (fishTxt != null) fishTxt.text = "18/24";

                banner.ApplyVisuals(LevelDifficulty.SuperHard);
                Assert(plateImg.sprite != null && plateImg.sprite.name == "v4_diff_noti_plate_superhard", $"SuperHard plate={plateImg.sprite?.name}");
                Assert(iconImg.sprite != null && iconImg.sprite.name == "v4_diff_noti_icon_bolt", $"SuperHard emblem={iconImg.sprite?.name}");
                Assert(titleTmp.text == "SUPER HARD", $"SuperHard title='{titleTmp.text}'");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "05c_difficulty_noti_superhard_9x19_5.png"), uiOnly: false, 856, 1852);

                Debug.Log("[V4Verify] ALL DIFFICULTY NOTI VERIFICATION ASSERTIONS PASSED!");
            }
            finally
            {
                locField?.SetValue(loc, origLang);
                foreach (var ld in tempLevels)
                {
                    if (ld != null) Object.DestroyImmediate(ld);
                }
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevCurve != null) CarpFlow.Core.Services.Register(prevCurve); else CarpFlow.Core.Services.Unregister<LevelCurveService>();
                if (prevProg != null) CarpFlow.Core.Services.Register(prevProg); else CarpFlow.Core.Services.Unregister<ProgressService>();
                Object.DestroyImmediate(memData);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void CaptureEditProfileVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            try
            {
                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var home = router != null ? router.GetComponentInChildren<HomeScreen>(true) : null;
                EditProfilePopup ep = null;
                foreach (var p in Object.FindObjectsByType<EditProfilePopup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (p != null && p.gameObject.scene == mainScene) { ep = p; break; }
                }

                static void Assert(bool cond, string msg)
                {
                    if (!cond) throw new Exception("[V4Verify] ASSERT FAILED: " + msg);
                }

                Assert(ep != null && home != null, "EditProfilePopup & HomeScreen exist in CarpFlow_Main_V4");

                if (router != null) SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                var mainCanvas = ep.GetComponentInParent<Canvas>();
                ep.gameObject.SetActive(true);
                ep.transform.SetAsLastSibling();
                var cg = ep.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f;

                int missingScripts = 0;
                foreach (var rootGo in mainScene.GetRootGameObjects())
                    foreach (var tr in rootGo.GetComponentsInChildren<Transform>(true))
                        missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject);
                Assert(missingScripts == 0, $"missingScripts={missingScripts}");

                var input = ep.transform.Find("Panel/NameInput")?.GetComponent<TMP_InputField>();
                var charCnt = ep.transform.Find("Panel/CharCount")?.GetComponent<TMP_Text>();
                var prevName = ep.transform.Find("Panel/PreviewCard/PreviewName")?.GetComponent<TMP_Text>();
                var prevAv = ep.transform.Find("Panel/PreviewCard/AvatarFrame/Portrait")?.GetComponent<Image>();
                var lvLbl = ep.transform.Find("Panel/PreviewCard/AvatarFrame/LvPill/Label")?.GetComponent<TMP_Text>();
                var lgStar = ep.transform.Find("Panel/PreviewCard/LeaguePill/Star")?.GetComponent<Image>();
                var cancelRt = ep.transform.Find("Panel/CancelBtn") as RectTransform;
                var saveRt = ep.transform.Find("Panel/SaveBtn") as RectTransform;
                Assert(input != null && charCnt != null && prevName != null && prevAv != null && lvLbl != null && lgStar != null && cancelRt != null && saveRt != null,
                    "All EditProfilePopup V4 nodes present");
                Assert(input.textComponent != null && !input.textComponent.enableAutoSizing, "TMP_InputField.textComponent.enableAutoSizing must be false");
                Assert(Mathf.Approximately(cancelRt.anchoredPosition.y, saveRt.anchoredPosition.y) && Mathf.Approximately(cancelRt.sizeDelta.y, saveRt.sizeDelta.y),
                    "Cancel & Save buttons must align cleanly");

                // 1) Default Edit-Mode capture (direct 1:1 comparison with Figma 16 — Edit Profile)
                Assert(input.text == "Sperush_VN", $"Default input text='{input.text}'");
                Assert(charCnt.text == "10 / 16", $"Default char count='{charCnt.text}'");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "16_edit_profile_default.png"), uiOnly: true, 856, 1852);

                // 2) Runtime selection + live name preview check (without saving to PlayerPrefs!)
                typeof(EditProfilePopup).GetMethod("SelectAvatar", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ep, new object[] { 3 });
                input.SetTextWithoutNotify("KoiMaster");
                typeof(EditProfilePopup).GetMethod("RefreshPreview", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ep, null);

                Assert(prevName.text == "KoiMaster", $"RT prevName='{prevName.text}'");
                Assert(charCnt.text == "9 / 16", $"RT charCnt='{charCnt.text}'");
                Assert(prevAv.sprite != null && prevAv.sprite.name == "v4_avatar_3", $"RT prevAv={prevAv.sprite?.name}");
                Assert(ep.transform.Find("Panel/AvatarGrid/Avatar_3/CheckBadge").gameObject.activeSelf, "Avatar 3 CheckBadge active");
                Assert(!ep.transform.Find("Panel/AvatarGrid/Avatar_0/CheckBadge").gameObject.activeSelf, "Avatar 0 CheckBadge inactive");
                Assert(ep.transform.Find("Panel/AvatarGrid/Avatar_3/FrameBg").GetComponent<Image>().sprite.name == "v4_edit_avatar_frame_selected", "Avatar 3 selected frame");
                Assert(ep.transform.Find("Panel/AvatarGrid/Avatar_0/FrameBg").GetComponent<Image>().sprite.name == "v4_edit_avatar_frame_idle", "Avatar 0 idle frame");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "16_edit_profile_rt_select3.png"), uiOnly: true, 856, 1852);

                Debug.Log("[V4Verify] ALL EDIT PROFILE VERIFICATION ASSERTIONS PASSED!");
            }
            finally
            {
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void CaptureStarterAndDragonPassVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevAds = CarpFlow.Core.Services.Get<AdService>();
            var prevShop = CarpFlow.Core.Services.Get<ShopService>();
            var prevIap = CarpFlow.Core.Services.Get<IAPService>();

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            var memData2 = ScriptableObject.CreateInstance<PlayerData>();
            memData2.hideFlags = HideFlags.HideAndDontSave;

            try
            {
                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
                static void Assert(bool cond, string msg)
                {
                    if (!cond) throw new Exception("[V4Verify] ASSERT FAILED: " + msg);
                }

                Assert(cfg != null && cfg.shop != null, "GameConfig & ShopCatalog exist");

                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 12;
                memData.gems = 12450;
                memData.walletInitialized = true;
                memData.boosters = new[] { 1, 1, 1 };
                memData.boosterUnlocked = new[] { true, true, true };
                memData.passActive = false;
                memData.starterPackPurchased = false;
                memData.freeAdSkipsLeft = 0;

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var ads = new AdService(save);
                var shop = new ShopService(save, cfg.shop, eco, ads);
                var iap = new IAPService();
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(ads);
                CarpFlow.Core.Services.Register(shop);
                CarpFlow.Core.Services.Register(iap);

                int missingScripts = 0;
                foreach (var rootGo in mainScene.GetRootGameObjects())
                    foreach (var tr in rootGo.GetComponentsInChildren<Transform>(true))
                        missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject);
                Assert(missingScripts == 0, $"missingScripts={missingScripts}");

                var router = FindMainRouter(mainScene);
                var home = router != null ? router.GetComponentInChildren<HomeScreen>(true) : null;
                var sp = router != null ? router.GetComponentInChildren<StarterPackPopup>(true) : null;
                var dp = router != null ? router.GetComponentInChildren<DragonPassPopup>(true) : null;
                Assert(router != null && home != null && sp != null && dp != null, "HomeScreen, StarterPackPopup & DragonPassPopup exist");

                var mainCanvas = dp.GetComponentInParent<Canvas>();
                if (router != null) SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                // 1) Home Lobby Pass icon verification
                var passIconImg = (home.transform.Find("HomeContent/LeftSideBadges/PassBtn/Orb/Icon")
                                ?? home.transform.Find("HomeContent/RightSideBadges/PassBtn/Orb/Icon"))?.GetComponent<Image>();
                Assert(passIconImg != null && passIconImg.sprite != null && passIconImg.sprite.name == "v4_icon_pass",
                    $"PassBtn icon sprite={passIconImg?.sprite?.name}");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "02_home_lobby_pass_icon.png"), uiOnly: false, 856, 1852);

                // 2) StarterPackPopup (17) verification
                sp.gameObject.SetActive(true);
                sp.transform.SetAsLastSibling();
                var spCg = sp.GetComponent<CanvasGroup>();
                if (spCg != null) spCg.alpha = 1f;
                var spDim = sp.transform.Find("Dim")?.GetComponent<Image>();
                var spPanel = sp.transform.Find("Panel") as RectTransform;
                var spBadge = sp.transform.Find("Panel/Badge80Off/Label")?.GetComponent<TMP_Text>();
                var spTimer = sp.transform.Find("Panel/TimerPill/Label")?.GetComponent<TMP_Text>();
                var spFreeTitle = sp.transform.Find("Panel/RewardRow/Reward_NoAds/Title")?.GetComponent<TMP_Text>();
                var spFreeSub = sp.transform.Find("Panel/RewardRow/Reward_NoAds/Sub")?.GetComponent<TMP_Text>();
                var spOldPrice = sp.transform.Find("Panel/PriceCompareRow/OldPrice")?.GetComponent<TMP_Text>();
                var spSaveChip = sp.transform.Find("Panel/PriceCompareRow/SaveChip/Label")?.GetComponent<TMP_Text>();
                var spBuyLbl = sp.transform.Find("Panel/BuyBtn/Label")?.GetComponent<TMP_Text>();
                Assert(spPanel != null && spPanel.anchoredPosition == Vector2.zero, $"SP Panel pos={spPanel?.anchoredPosition}");
                Assert(spDim != null && Mathf.Approximately(spDim.color.a, 0.72f), $"SP Dim alpha={spDim?.color.a}");
                Assert(spBadge?.text == "75% OFF", $"SP badge='{spBadge?.text}'");
                Assert(spTimer?.text == "Limited Offer - 23:59:59", $"SP timer='{spTimer?.text}'");
                Assert(spFreeTitle?.text == "Free 20" && spFreeSub?.text == "Ad Skips", $"SP Free='{spFreeTitle?.text}/{spFreeSub?.text}'");
                Assert(spOldPrice?.text == "$7.99" && spSaveChip?.text == "SAVE 75%", $"SP cmp='{spOldPrice?.text}/{spSaveChip?.text}'");
                Assert(spBuyLbl?.text == "$1.99", $"SP buy='{spBuyLbl?.text}'");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "17_starter_pack_v4.png"), uiOnly: true, 856, 1852);
                sp.gameObject.SetActive(false);

                // 3) DragonPassPopup (18) default & inactive runtime RefreshUI verification
                dp.gameObject.SetActive(true);
                dp.transform.SetAsLastSibling();
                var dpCg = dp.GetComponent<CanvasGroup>();
                if (dpCg != null) dpCg.alpha = 1f;
                dp.RefreshUI();
                var dpHdr = dp.transform.Find("Panel/Header/Title")?.GetComponent<TMP_Text>();
                var dpHeroIcon = dp.transform.Find("Panel/HeroIcon")?.GetComponent<Image>();
                var dpBadge30 = dp.transform.Find("Panel/Badge30Days/Label")?.GetComponent<TMP_Text>();
                var dpInstTitle = dp.transform.Find("Panel/InstantBonusCard/Title")?.GetComponent<TMP_Text>();
                var dpInstPill = dp.transform.Find("Panel/InstantBonusCard/NowPill/Label")?.GetComponent<TMP_Text>();
                var dpDailyTitle = dp.transform.Find("Panel/Benefit_DailyGems/Title")?.GetComponent<TMP_Text>();
                var dpAdsTitle = dp.transform.Find("Panel/Benefit_FreeAds/Title")?.GetComponent<TMP_Text>();
                var dpSubBtn = dp.transform.Find("Panel/SubscribeBtn")?.GetComponent<Button>();
                var dpSubImg = dp.transform.Find("Panel/SubscribeBtn")?.GetComponent<Image>();
                var dpSubLbl = dp.transform.Find("Panel/SubscribeBtn/Label")?.GetComponent<TMP_Text>();
                Assert(dpHdr?.text == "DRAGON'S PASS", $"DP hdr='{dpHdr?.text}'");
                Assert(dpHeroIcon != null && dpHeroIcon.sprite != null && dpHeroIcon.sprite.name == "v4_icon_pass", $"DP heroIcon={dpHeroIcon?.sprite?.name}");
                Assert(dpBadge30?.text == "30 DAYS", $"DP badge='{dpBadge30?.text}'");
                Assert(dpInstTitle?.text == "+450 Gems Bonus", $"DP inst='{dpInstTitle?.text}'");
                Assert(dpInstPill?.text == "INSTANT", $"DP now='{dpInstPill?.text}'");
                Assert(dpDailyTitle?.text == "60 Gems / Day", $"DP daily='{dpDailyTitle?.text}'");
                Assert(dpAdsTitle?.text == "No Forced Ads + 30 Skips", $"DP ads='{dpAdsTitle?.text}'");
                Assert(dp.transform.Find("Panel/Perk_MaxHearts") != null, "Perk_MaxHearts row exists");
                Assert(dp.transform.Find("Panel/Perk_PassAvatar") != null, "Perk_PassAvatar row exists");
                Assert(dpSubLbl?.text == "$4.99", $"DP btn='{dpSubLbl?.text}'");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "18_dragon_pass_v4_default.png"), uiOnly: true, 856, 1852);

                // 4) Runtime Dragon's Pass fulfillment + Home hearts/badge + claim flow
                shop.Fulfill(cfg.shop.dragonPassProductId, System.DateTime.UtcNow.AddDays(cfg.shop.dragonPassDays));
                Assert(eco.Gems == 12900, $"Post-pass gems={eco.Gems}");
                Assert(shop.PassActive, "PassActive after Fulfill");
                Assert(shop.PassFreeAdsLeft == 30, $"PassFreeAdsLeft={shop.PassFreeAdsLeft}");
                Assert(shop.CanClaimPass, "CanClaimPass after Fulfill");

                home.Refresh();
                var homeHearts = home.transform.Find("HomeContent/TopBar/HeartPill/Count")?.GetComponent<TMP_Text>();
                var passBadgeGo = (home.transform.Find("HomeContent/LeftSideBadges/PassBtn/Orb/Badge")
                                ?? home.transform.Find("HomeContent/RightSideBadges/PassBtn/Orb/Badge"))?.gameObject;
                Assert(homeHearts?.text == "7", $"Pass active hearts='{homeHearts?.text}'");
                Assert(passBadgeGo != null && passBadgeGo.activeSelf, "PassBtn red alert badge active when claimable");

                dp.RefreshUI();
                Assert(dpSubLbl?.text == "CLAIM +60 GEMS", $"Active DP btn='{dpSubLbl?.text}'");
                Assert(dpBadge30?.text == "30D LEFT", $"Active DP badge='{dpBadge30?.text}'");
                Assert(dpInstPill?.text == "DONE", $"Active DP pill='{dpInstPill?.text}'");
                Assert(dpSubImg?.sprite?.name == "v4_btn_green", $"Active DP btn sprite={dpSubImg?.sprite?.name}");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "18_dragon_pass_v4_active.png"), uiOnly: true, 856, 1852);

                Assert(shop.ClaimPass(), "ClaimPass succeeds");
                dp.RefreshUI();
                Assert(eco.Gems == 12960, $"Post-claim gems={eco.Gems}");
                Assert(!shop.CanClaimPass, "CanClaimPass false after claim");
                Assert(dpSubLbl?.text == "CLAIMED TODAY", $"Claimed DP btn='{dpSubLbl?.text}'");
                Assert(dpSubBtn != null && !dpSubBtn.interactable, "ActionBtn non-interactable after claim");

                // 5) Runtime StarterPack fulfillment (900 gems + 3x boosters + 20 Free Ad Skips + Ad skip consume)
                memData2.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData2.gems = 0;
                memData2.boosters = new[] { 0, 0, 0 };
                memData2.boosterUnlocked = new[] { true, true, true };
                memData2.freeAdSkipsLeft = 0;
                var save2 = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save2, memData2);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save2, null);
                var ledger2 = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save2);
                ledger2.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger2, new object[] { memData2 });
                var eco2 = new CarpFlow.Core.EconomyService(save2);
                var ads2 = new AdService(save2);
                var shop2 = new ShopService(save2, cfg.shop, eco2, ads2);

                shop2.Fulfill(cfg.shop.starterPackProductId, null);
                Assert(eco2.Gems == 900, $"SP gems={eco2.Gems}");
                Assert(eco2.GetBooster(BoosterId.DragonStorm) == 3 && eco2.GetBooster(BoosterId.RainbowFish) == 3 && eco2.GetBooster(BoosterId.Vortex) == 3,
                    "SP grants x3 all boosters");
                Assert(memData2.freeAdSkipsLeft == 20, $"SP freeAdSkipsLeft={memData2.freeAdSkipsLeft}");
                Assert(!ads2.NoAds, "SP does not set permanent NoAds");
                bool rewardCb = false;
                ads2.ShowRewarded("starter_test", () => rewardCb = true);
                Assert(rewardCb && memData2.freeAdSkipsLeft == 19, $"ShowRewarded consumed 1 free ad skip, rem={memData2.freeAdSkipsLeft}");

                Debug.Log("[V4Verify] ALL STARTER PACK (17) & DRAGON PASS (18) VERIFICATION ASSERTIONS PASSED!");
            }
            finally
            {
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevAds != null) CarpFlow.Core.Services.Register(prevAds); else CarpFlow.Core.Services.Unregister<AdService>();
                if (prevShop != null) CarpFlow.Core.Services.Register(prevShop); else CarpFlow.Core.Services.Unregister<ShopService>();
                if (prevIap != null) CarpFlow.Core.Services.Register(prevIap); else CarpFlow.Core.Services.Unregister<IAPService>();
                Object.DestroyImmediate(memData);
                Object.DestroyImmediate(memData2);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void CaptureLuckySpinAndStarterVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevCurve = CarpFlow.Core.Services.Get<LevelCurveService>();
            var prevProg = CarpFlow.Core.Services.Get<ProgressService>();
            var prevSpin = CarpFlow.Core.Services.Get<LuckySpinService>();
            var prevRouter = CarpFlow.Core.Services.Get<UIRouter>();
            var loc = LocalizationManager.Instance;
            var locField = typeof(LocalizationManager).GetField("_currentLanguageCode", BindingFlags.NonPublic | BindingFlags.Instance);
            string origLang = loc != null ? loc.CurrentLanguageCode : "en";

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            LuckySpinPopup lp = null;
            GameObject overlayCv = null;

            try
            {
                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
                static void Assert(bool cond, string msg)
                {
                    if (!cond) throw new Exception("[V4Verify] ASSERT FAILED: " + msg);
                }

                Assert(cfg != null && cfg.luckySpin != null, "GameConfig & LuckySpinConfig exist");

                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 12;
                memData.gems = 200;
                memData.walletInitialized = true;
                memData.languageCode = "en";
                memData.boosters = new[] { 1, 1, 1 };
                memData.boosterUnlocked = new[] { true, true, true };
                memData.spinDate = SaveService.Today;
                memData.freeSpinsUsed = 0;
                memData.adSpinsUsed = 0;
                memData.gemSpinsUsed = 0;

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var curve = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curve);
                var spinSvc = new LuckySpinService(save, cfg.luckySpin, eco);

                int missingScripts = 0;
                foreach (var rootGo in mainScene.GetRootGameObjects())
                    foreach (var tr in rootGo.GetComponentsInChildren<Transform>(true))
                        missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject);
                Assert(missingScripts == 0, $"missingScripts={missingScripts}");

                var router = FindMainRouter(mainScene);
                var home = router != null ? router.GetComponentInChildren<HomeScreen>(true) : null;
                lp = router != null ? router.GetComponentInChildren<LuckySpinPopup>(true) : null;
                overlayCv = router != null ? router.transform.Find("CurrencyView")?.gameObject : null;
                Assert(router != null && home != null && lp != null && overlayCv != null,
                    "HomeScreen, LuckySpinPopup & overlay CurrencyView exist");

                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(curve);
                CarpFlow.Core.Services.Register(prog);
                CarpFlow.Core.Services.Register(spinSvc);
                CarpFlow.Core.Services.Register(router);
                if (loc != null && locField != null) locField.SetValue(loc, "en");

                var mainCanvas = router.GetComponent<Canvas>();
                SetAllViewsInactive(router.transform);

                // 1) Home PlayerAvatar matches Figma 02 + Starter Badge removed & SaleTag preserved + CurrencyView hidden on Home
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;
                home.Refresh();
                Assert(home.transform.Find("HomeContent/RightSideBadges/StarterBtn/Orb/Badge") == null,
                    "StarterBtn/Orb/Badge must be removed");
                Assert(home.transform.Find("HomeContent/RightSideBadges/StarterBtn/SaleTag") != null,
                    "StarterBtn/SaleTag must be preserved");
                Assert(!overlayCv.activeSelf, "Overlay CurrencyView must remain hidden on Home");

                var avBtn = home.transform.Find("HomeContent/TopBar/AvatarBtn");
                Assert(avBtn != null, "Home TopBar/AvatarBtn exists");
                Assert(avBtn.GetComponent<Image>()?.sprite?.name == "v4_edit_avatar_frame_gold",
                    $"Avatar frame expected 'v4_edit_avatar_frame_gold' got '{avBtn.GetComponent<Image>()?.sprite?.name}'");
                Assert(avBtn.Find("TopGloss")?.GetComponent<Image>()?.sprite?.name == "v4_home_avatar_gloss",
                    "Avatar TopGloss sprite must be v4_home_avatar_gloss");
                var avLvBg = avBtn.Find("LvPill")?.GetComponent<Image>();
                var avLvTxt = avBtn.Find("LvPill/Label")?.GetComponent<TMP_Text>();
                Assert(avLvBg?.sprite?.name == "v4_home_avatar_lv_pill", $"LvPill expected v4_home_avatar_lv_pill got {avLvBg?.sprite?.name}");
                Assert(avLvTxt != null && avLvTxt.text == "Lv.12" && avLvTxt.color == Color.white,
                    $"LvPill label expected white 'Lv.12' got '{avLvTxt?.text}' col={avLvTxt?.color}");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "02_home_avatar_v4.png"), uiOnly: false, 856, 1852);
                home.gameObject.SetActive(false);

                // 2) LuckySpin opens -> overlay CurrencyView VISIBLE with GemPill(+) & HeartPill(+), wheel shows icon_fish+rainbow & 10m heart
                overlayCv.SetActive(false);
                lp.gameObject.SetActive(true);
                lp.transform.SetAsLastSibling();
                var lpCg = lp.GetComponent<CanvasGroup>();
                if (lpCg != null) lpCg.alpha = 1f;
                typeof(LuckySpinPopup).GetMethod("OnShow", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(lp, null);

                var cvComp = overlayCv.GetComponent<CurrencyView>();
                var cvGemAmt = overlayCv.transform.Find("GemPill/Amount")?.GetComponent<TMP_Text>();
                var cvGemPlus = overlayCv.transform.Find("GemPill/PlusBtn")?.gameObject;
                var cvHeartCnt = overlayCv.transform.Find("HeartPill/Count")?.GetComponent<TMP_Text>();
                var cvHeartTimer = overlayCv.transform.Find("HeartPill/TimerSub/Label")?.GetComponent<TMP_Text>();
                var cvHeartPlus = overlayCv.transform.Find("HeartPill/PlusBtn")?.gameObject;
                Assert(overlayCv.activeSelf && (overlayCv.GetComponent<CanvasGroup>()?.alpha ?? 1f) >= 0.99f,
                    "Overlay CurrencyView must be visible with alpha=1 when LuckySpin opens");
                Assert(cvComp != null && cvComp.HasInteractiveButtons, "CurrencyView must have interactive + buttons");
                Assert(cvGemAmt != null && cvGemAmt.text == "200" && cvGemPlus != null && cvGemPlus.activeSelf,
                    $"CurrencyView GemPill amt='{cvGemAmt?.text}' plus={cvGemPlus?.activeSelf}");
                Assert(cvHeartCnt != null && cvHeartCnt.text == "5" && cvHeartTimer != null && cvHeartTimer.text == "FULL" && cvHeartPlus != null && cvHeartPlus.activeSelf,
                    $"CurrencyView HeartPill cnt='{cvHeartCnt?.text}' timer='{cvHeartTimer?.text}' plus={cvHeartPlus?.activeSelf}");

                var seg4 = lp.transform.Find("Panel/Wheel/Segments/Seg_4");
                var seg4Icon = seg4?.Find("Icon")?.GetComponent<Image>();
                var seg4Frame = seg4?.Find("Frame")?.gameObject;
                var seg4Amt = seg4?.Find("Amount")?.GetComponent<TMP_Text>();
                Assert(seg4Icon != null && seg4Icon.sprite?.name == "icon_fish",
                    $"Seg_4 RareRainbowFish icon expected 'icon_fish' got '{seg4Icon?.sprite?.name}'");
                Assert(seg4Icon.material != null && seg4Icon.material.name.Contains("KoiTintUI_Rainbow"),
                    $"Seg_4 material expected KoiTintUI_Rainbow got '{seg4Icon.material?.name}'");
                Assert(seg4Frame != null && !seg4Frame.activeSelf && seg4Amt?.text == "×1",
                    $"Seg_4 Frame={!seg4Frame?.activeSelf} amt='{seg4Amt?.text}'");

                var seg7 = lp.transform.Find("Panel/Wheel/Segments/Seg_7");
                var seg7Icon = seg7?.Find("Icon")?.GetComponent<Image>();
                var seg7Frame = seg7?.Find("Frame")?.gameObject;
                var seg7Amt = seg7?.Find("Amount")?.GetComponent<TMP_Text>();
                Assert(seg7Icon != null && seg7Icon.sprite?.name == "v4_icon_heart",
                    $"Seg_7 InfiniteHearts icon expected 'v4_icon_heart' got '{seg7Icon?.sprite?.name}'");
                Assert(seg7Frame != null && !seg7Frame.activeSelf && seg7Amt?.text == "10m",
                    $"Seg_7 Frame={!seg7Frame?.activeSelf} amt='{seg7Amt?.text}'");

                var freeGo = lp.transform.Find("Panel/SpinFreeBtn")?.gameObject;
                var gemGo = lp.transform.Find("Panel/SpinGemBtn")?.gameObject;
                var adGo = lp.transform.Find("Panel/SpinAdBtn")?.gameObject;
                var freeCnt = lp.transform.Find("Panel/SpinFreeBtn/Count")?.GetComponent<TMP_Text>();
                var adCnt = lp.transform.Find("Panel/SpinAdBtn/Count")?.GetComponent<TMP_Text>();
                var gemPrice = lp.transform.Find("Panel/SpinGemBtn/Price")?.GetComponent<TMP_Text>();
                var adBtnComp = adGo != null ? adGo.GetComponent<Button>() : null;
                Assert(freeGo != null && gemGo != null && adGo != null && freeCnt != null && adCnt != null && gemPrice != null && adBtnComp != null,
                    "All LuckySpin V4 button nodes exist");
                Assert(freeGo.activeSelf && !gemGo.activeSelf && adGo.activeSelf,
                    $"Initial buttons Free={freeGo.activeSelf}, Gem={gemGo.activeSelf}, Ad={adGo.activeSelf}");
                Assert(freeCnt.text == "(1/1)" && adCnt.text == "(2/2)",
                    $"Initial counts Free='{freeCnt.text}', Ad='{adCnt.text}'");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "12_spin_currency_and_wheel_v4.png"), uiOnly: true, 856, 1852);

                // 3) Free spin exhausted -> SpinGemBtn replaces SpinFreeBtn
                Assert(spinSvc.TrySpin(SpinPayment.Free, out _), "TrySpin(Free) succeeds");
                Assert(spinSvc.FreeSpinsLeft == 0 && !spinSvc.HasFreeSpin, "Free spins exhausted");
                lp.RefreshUI();
                Assert(!freeGo.activeSelf && gemGo.activeSelf && gemGo.GetComponent<Button>().interactable,
                    $"After Free: Free={freeGo.activeSelf}, Gem={gemGo.activeSelf}");
                Assert(gemPrice.text == $"{cfg.luckySpin.gemSpinCost} Gems", $"Gem price='{gemPrice.text}'");
                Assert(adCnt.text == "(2/2)" && adGo.activeSelf && adBtnComp.interactable,
                    $"After Free Ad='{adCnt.text}'");
                Assert(overlayCv.activeSelf, "Overlay CurrencyView stays visible while LuckySpin is open");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "12_spin_gem_unlocked.png"), uiOnly: true, 856, 1852);

                // 4) Unlimited Gem spins beyond gemSpinsPerDay (e.g. 5 spins > cap=3)
                eco.AddGems(1000 - eco.Gems, "verify_topup");
                cvComp.SetShown(eco.Gems);
                for (int i = 1; i <= 5; i++)
                {
                    Assert(spinSvc.TrySpin(SpinPayment.Gems, out _), $"Unlimited Gem Spin #{i} must succeed");
                }
                Assert(memData.gemSpinsUsed == 5, $"gemSpinsUsed={memData.gemSpinsUsed}");
                if (eco.Gems > 10) eco.TrySpendGems(eco.Gems - 10, "verify_drain");
                Assert(!spinSvc.TrySpin(SpinPayment.Gems, out _), "Gem spin fails cleanly when gems < cost");

                // 5) Ad spins decrement to (0/2) and disable SpinAdBtn while SpinGemBtn remains active
                Assert(spinSvc.TrySpin(SpinPayment.Ad, out _), "Ad Spin #1 succeeds");
                Assert(spinSvc.TrySpin(SpinPayment.Ad, out _), "Ad Spin #2 succeeds");
                Assert(spinSvc.AdSpinsLeft == 0, $"AdSpinsLeft={spinSvc.AdSpinsLeft}");
                lp.RefreshUI();
                Assert(adCnt.text == "(0/2)" && !adBtnComp.interactable, $"Exhausted Ad='{adCnt.text}', interactable={adBtnComp.interactable}");
                Assert(gemGo.activeSelf && gemGo.GetComponent<Button>().interactable, "SpinGemBtn stays visible & interactable");

                // 6) Grant 10m Infinite Hearts reward & verify RewardInfoPopup + CurrencyView + HomeScreen HeartPill
                eco.Grant(new Reward(RewardType.InfiniteHearts, 10), "verify_spin");
                Assert(eco.HasInfiniteHearts, "HasInfiniteHearts must be true after grant");
                cvComp.SetShown(eco.Gems);
                cvComp.RefreshHearts();
                Assert(cvHeartCnt.text == "\u221E", $"CurrencyView Heart count expected '∞' got '{cvHeartCnt.text}'");
                Assert(cvHeartTimer.text == "10:00" || cvHeartTimer.text.StartsWith("09:"),
                    $"CurrencyView Heart timer expected 10:00/09:xx got '{cvHeartTimer.text}'");
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "12_spin_infinite_hearts_active.png"), uiOnly: true, 856, 1852);

                var rewardPopup = router.GetComponentInChildren<RewardInfoPopup>(true);
                Assert(rewardPopup != null, "RewardInfoPopup exists");
                typeof(RewardInfoPopup).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(rewardPopup, null);
                rewardPopup.Setup(new Reward(RewardType.InfiniteHearts, 10));
                var rpIcon = rewardPopup.transform.Find("Panel/Icon")?.GetComponent<Image>() ?? rewardPopup.transform.Find("icon")?.GetComponent<Image>() ?? rewardPopup.transform.Find("Icon")?.GetComponent<Image>();
                var rpTitle = (rewardPopup.transform.Find("Panel/Name") ?? rewardPopup.transform.Find("name") ?? rewardPopup.transform.Find("Name") ?? rewardPopup.transform.Find("Text (TMP)") ?? rewardPopup.transform.Find("Title"))?.GetComponent<TMP_Text>();
                var rpCount = (rewardPopup.transform.Find("Panel/Count") ?? rewardPopup.transform.Find("count") ?? rewardPopup.transform.Find("Count"))?.GetComponent<TMP_Text>();
                Assert(rpIcon?.sprite?.name == "v4_icon_heart", $"RewardInfoPopup heart icon got '{rpIcon?.sprite?.name}'");
                Assert(rpTitle?.text == "Infinite Hearts", $"RewardInfoPopup title got '{rpTitle?.text}'");
                Assert(rpCount?.text == "10m", $"RewardInfoPopup count got '{rpCount?.text}'");

                home.gameObject.SetActive(true);
                home.Refresh();
                var homeHeartCnt = home.transform.Find("HomeContent/TopBar/HeartPill/Count")?.GetComponent<TMP_Text>();
                var homeHeartTimer = home.transform.Find("HomeContent/TopBar/HeartPill/TimerSub/Label")?.GetComponent<TMP_Text>();
                Assert(homeHeartCnt?.text == "\u221E", $"Home Heart count expected '∞' got '{homeHeartCnt?.text}'");
                Assert(homeHeartTimer != null && (homeHeartTimer.text == "10:00" || homeHeartTimer.text.StartsWith("09:")),
                    $"Home Heart timer got '{homeHeartTimer?.text}'");
                home.gameObject.SetActive(false);

                // 7) Closing LuckySpin unpins and hides CurrencyView
                typeof(LuckySpinPopup).GetMethod("OnHide", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(lp, null);
                Assert(!overlayCv.activeSelf, "Overlay CurrencyView hides when LuckySpin closes");

                Debug.Log("[V4Verify] ALL HOME AVATAR, CURRENCY VIEW & LUCKY SPIN VERIFICATION ASSERTIONS PASSED!");
            }
            finally
            {
                if (lp != null && overlayCv != null && overlayCv.activeSelf)
                {
                    typeof(LuckySpinPopup).GetMethod("OnHide", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(lp, null);
                }
                if (loc != null && locField != null) locField.SetValue(loc, origLang);
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevCurve != null) CarpFlow.Core.Services.Register(prevCurve); else CarpFlow.Core.Services.Unregister<LevelCurveService>();
                if (prevProg != null) CarpFlow.Core.Services.Register(prevProg); else CarpFlow.Core.Services.Unregister<ProgressService>();
                if (prevSpin != null) CarpFlow.Core.Services.Register(prevSpin); else CarpFlow.Core.Services.Unregister<LuckySpinService>();
                if (prevRouter != null) CarpFlow.Core.Services.Register(prevRouter); else CarpFlow.Core.Services.Unregister<UIRouter>();
                Object.DestroyImmediate(memData);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void CaptureHudTopBarAndDailyStarFlyVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevCurve = CarpFlow.Core.Services.Get<LevelCurveService>();
            var prevProg = CarpFlow.Core.Services.Get<ProgressService>();
            var prevDaily = CarpFlow.Core.Services.Get<DailyTaskService>();
            var prevRouter = CarpFlow.Core.Services.Get<UIRouter>();
            var loc = LocalizationManager.Instance;
            var locField = typeof(LocalizationManager).GetField("_currentLanguageCode", BindingFlags.NonPublic | BindingFlags.Instance);
            string origLang = loc != null ? loc.CurrentLanguageCode : "en";

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            var tempLevels = new List<LevelDefinition>();
            RectTransform flyLayer = null;

            try
            {
                static void Assert(bool cond, string msg)
                {
                    if (!cond) throw new Exception("[V4Verify] ASSERT FAILED: " + msg);
                }

                Assert(cfg != null && cfg.dailyTasks != null, "GameConfig & DailyTaskConfig exist");

                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 3;
                memData.gems = 12450;
                memData.boosters = new[] { 3, 0, 0 };
                memData.boosterUnlocked = new[] { true, false, false };
                memData.walletInitialized = true;
                memData.languageCode = "en";
                memData.dailyDate = SaveService.Today;
                memData.dailyTaskIds = new[] { 3, 2, 0, 4, 6 };
                memData.dailyTaskRewards = new Reward[5];
                memData.dailyProgress = new[]
                {
                    cfg.dailyTasks.pool[3].target,
                    cfg.dailyTasks.pool[2].target,
                    1,
                    0,
                    0
                };
                memData.dailyClaimed = new[] { true, false, false, false, false };
                memData.dailyMilestonesClaimed = new bool[5];

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var curve = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curve);
                var dailySvc = new DailyTaskService(save, cfg.dailyTasks, eco);

                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router != null ? router.GetComponent<Canvas>() : null;
                var hud = router != null ? router.GetComponentInChildren<GameHUD>(true) : null;
                var popup = router != null ? router.GetComponentInChildren<DailyTaskPopup>(true) : null;
                var home = router != null ? router.GetComponentInChildren<HomeScreen>(true) : null;
                Assert(router != null && mainCanvas != null && hud != null && popup != null && home != null,
                    "Core V4 views exist");

                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(curve);
                CarpFlow.Core.Services.Register(prog);
                CarpFlow.Core.Services.Register(dailySvc);
                CarpFlow.Core.Services.Register(router);
                if (loc != null && locField != null) locField.SetValue(loc, "en");

                // ── Part A: GameHUD TopScrim & TopLayout Layout Assertions + Capture ──
                SetAllViewsInactive(router.transform);
                hud.gameObject.SetActive(true);
                var hudCg = hud.GetComponent<CanvasGroup>();
                if (hudCg != null) hudCg.alpha = 1f;

                var ctrl = Object.FindFirstObjectByType<CarpFlow.Gameplay.GameController>();
                Assert(ctrl != null, "GameController present in scene");
                CarpFlow.Core.Services.Register(ctrl);
                ctrl.SetBoardVisualsActive(true);

                var boardGo = GameObject.Find("Board");
                var capTr = boardGo != null ? boardGo.transform.Find("CapacitySlider") : null;
                if (capTr != null)
                {
                    capTr.gameObject.SetActive(true);
                    var sfi = capTr.Find("Image")?.GetComponent<SlicedFilledImage>();
                    if (sfi != null) sfi.fillAmount = 0.25f;
                    var ctmp = capTr.Find("CapacityText")?.GetComponent<TMP_Text>();
                    if (ctmp != null) ctmp.text = "3/12";
                }

                typeof(CarpFlow.UI.GameHUD).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, null);

                var levelProp = typeof(CarpFlow.Gameplay.GameController).GetProperty("Level", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var stateProp = typeof(CarpFlow.Gameplay.GameController).GetProperty("State", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var redField = typeof(CarpFlow.Gameplay.GameController).GetField("_redZoneSeconds", BindingFlags.NonPublic | BindingFlags.Instance);
                var fastField = typeof(CarpFlow.Gameplay.GameController).GetField("_fast", BindingFlags.NonPublic | BindingFlags.Instance);
                var elapsedField = typeof(CarpFlow.UI.GameHUD).GetField("_levelElapsedSeconds", BindingFlags.NonPublic | BindingFlags.Instance);

                var ld = ScriptableObject.CreateInstance<LevelDefinition>();
                ld.hideFlags = HideFlags.HideAndDontSave;
                ld.levelNumber = 3;
                ld.difficulty = LevelDifficulty.Normal;
                tempLevels.Add(ld);

                stateProp.SetValue(ctrl, CarpFlow.Gameplay.GameState.Playing);
                levelProp.SetValue(ctrl, ld);
                redField.SetValue(ctrl, 0f);
                fastField.SetValue(ctrl, false);
                elapsedField.SetValue(hud, 2f);
                hud.Refresh();
                var fishCnt = hud.transform.Find("TopLayout/FishCounterPill/Count")?.GetComponent<TMP_Text>();
                if (fishCnt != null) fishCnt.text = "0/24";
                hud.ApplyResponsiveLayout();
                Canvas.ForceUpdateCanvases();

                var topScrim = hud.transform.Find("TopScrim") as RectTransform;
                Assert(topScrim != null && topScrim.parent == hud.transform && topScrim.GetSiblingIndex() == 0,
                    $"TopScrim must be first child of GameHUD (found={topScrim != null}, idx={topScrim?.GetSiblingIndex()})");
                Assert(topScrim.anchoredPosition == Vector2.zero && topScrim.localScale == Vector3.one && topScrim.sizeDelta.y >= 260f,
                    $"TopScrim pos={topScrim.anchoredPosition}, scale={topScrim.localScale}, h={topScrim.sizeDelta.y}");
                Assert(hud.transform.Find("TopLayout/TopScrim") == null, "Old TopLayout/TopScrim must not exist");

                var koiRt = hud.transform.Find("TopLayout/FishCounterPill/KoiIcon") as RectTransform;
                var bannerRt = hud.transform.Find("TopLayout/DifficultBanner") as RectTransform;
                var pauseRt = hud.transform.Find("TopLayout/PauseBtn") as RectTransform;
                Assert(koiRt != null && Vector2.Distance(koiRt.anchoredPosition, new Vector2(42f, 2f)) < 0.1f && Vector2.Distance(koiRt.sizeDelta, new Vector2(84f, 90f)) < 0.1f,
                    $"KoiIcon pos={koiRt?.anchoredPosition} size={koiRt?.sizeDelta}");
                Assert(bannerRt != null && Vector2.Distance(bannerRt.anchoredPosition, new Vector2(0f, -8f)) < 0.1f,
                    $"DifficultBanner pos={bannerRt?.anchoredPosition}");
                Assert(pauseRt != null && Vector2.Distance(pauseRt.anchoredPosition, new Vector2(347f, -16f)) < 0.1f && Vector2.Distance(pauseRt.sizeDelta, new Vector2(96f, 96f)) < 0.1f,
                    $"PauseBtn pos={pauseRt?.anchoredPosition} size={pauseRt?.sizeDelta}");

                // Assert multi-resolution safe-area & scale metrics (notched phone, narrow 21:9, iPad)
                hud.EvaluateResponsiveMetrics(1440, 3088, new Rect(0f, 0f, 1440f, 2999f), 0.50f,
                    out float nTopIn, out _, out _, out float nScale, out _, out _);
                Assert(nTopIn > 45f && nScale <= 1.001f, $"Notched 1440x3088 topInset={nTopIn}, scale={nScale}");

                hud.EvaluateResponsiveMetrics(1080, 2520, new Rect(0f, 0f, 1080f, 2440f), 0.50f,
                    out _, out _, out _, out float narrowScale, out _, out _);
                Assert(narrowScale < 1f && narrowScale >= 0.75f, $"Narrow 21:9 uiScale expected <1f got {narrowScale}");

                hud.EvaluateResponsiveMetrics(1536, 2048, new Rect(0f, 0f, 1536f, 2048f), 0.50f,
                    out _, out _, out _, out float ipadScale, out _, out _);
                Assert(ipadScale < 0.9f, $"iPad uiScale expected <0.9f got {ipadScale}");

                CaptureCanvas(mainCanvas, Path.Combine(outDir, "05_hud_topbar_notched_v4.png"), uiOnly: false, 856, 1852);

                // ── Part B: StarFlyFx Math, DailyTaskPopup Wiring & Visual Arc Preview ──
                Assert(StarFlyFx.ComputeVisualCount(10) == 5, $"ComputeVisualCount(10) got {StarFlyFx.ComputeVisualCount(10)}");
                Assert(StarFlyFx.ComputeVisualCount(20) == 7, $"ComputeVisualCount(20) got {StarFlyFx.ComputeVisualCount(20)}");
                Assert(StarFlyFx.ComputeVisualCount(30) == 8, $"ComputeVisualCount(30) got {StarFlyFx.ComputeVisualCount(30)}");
                Assert(StarFlyFx.ComputeVisualCount(3) == 3, $"ComputeVisualCount(3) got {StarFlyFx.ComputeVisualCount(3)}");
                Assert(StarFlyFx.ComputeVisualCount(1) == 1, $"ComputeVisualCount(1) got {StarFlyFx.ComputeVisualCount(1)}");

                foreach (int totalPts in new[] { 10, 20, 30, 3, 1 })
                {
                    int vis = StarFlyFx.ComputeVisualCount(totalPts);
                    int[] chunks = StarFlyFx.SplitPoints(totalPts, vis);
                    Assert(chunks.Length == vis, $"SplitPoints({totalPts}) len={chunks.Length}");
                    int sum = 0;
                    foreach (int c in chunks)
                    {
                        Assert(c >= 1, $"SplitPoints({totalPts}) chunk={c}");
                        sum += c;
                    }
                    Assert(sum == totalPts, $"SplitPoints({totalPts}) sum={sum}");
                }

                ctrl.SetBoardVisualsActive(false);
                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                popup.gameObject.SetActive(true);
                popup.transform.SetAsLastSibling();
                var popCg = popup.GetComponent<CanvasGroup>();
                if (popCg != null) popCg.alpha = 1f;
                typeof(DailyTaskPopup).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(popup, null);
                popup.Refresh();
                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(popup.transform as RectTransform);

                var pso = new SerializedObject(popup);
                var starSpr = pso.FindProperty("starSprite")?.objectReferenceValue as Sprite;
                var badgeRt = pso.FindProperty("starBadgeRt")?.objectReferenceValue as RectTransform;
                var oSlider = pso.FindProperty("overallSlider")?.objectReferenceValue as SlicedFilledImage;
                var oLbl = pso.FindProperty("overallProgressLabel")?.objectReferenceValue as TMP_Text;
                var itemsProp = pso.FindProperty("items");
                Assert(starSpr != null && badgeRt != null && oSlider != null && oLbl != null,
                    "DailyTaskPopup starSprite/starBadgeRt/overallSlider/overallLabel must be non-null");
                Assert(itemsProp != null && itemsProp.arraySize >= 5, "DailyTaskPopup items >= 5");
                RectTransform firstOrigin = null;
                for (int i = 0; i < 5; i++)
                {
                    var rIcon = itemsProp.GetArrayElementAtIndex(i).FindPropertyRelative("rewardIcon")?.objectReferenceValue as Image;
                    Assert(rIcon != null, $"Task_{i} rewardIcon must be non-null");
                    if (i == 0) firstOrigin = rIcon.rectTransform;
                }

                // Spawn EditMode preview FlyStar sprites along a curved burst trajectory to StarBadge for visual check
                flyLayer = StarFlyFx.EnsureLayer(popup.transform);
                Vector3 p0 = firstOrigin.position;
                Vector3 p2 = badgeRt.position;
                Vector3 p1 = (p0 + p2) * 0.5f + new Vector3(160f * flyLayer.lossyScale.x, 40f * flyLayer.lossyScale.x, 0f);
                int previewStars = 7;
                for (int s = 0; s < previewStars; s++)
                {
                    float t = (float)s / (previewStars - 1);
                    float inv = 1f - t;
                    Vector3 pos = inv * inv * p0 + 2f * inv * t * p1 + t * t * p2;
                    var go = new GameObject($"FlyStarPreview_{s}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    var rt = (RectTransform)go.transform;
                    rt.SetParent(flyLayer, false);
                    rt.sizeDelta = new Vector2(60f, 60f);
                    rt.position = pos;
                    float sc = Mathf.Lerp(1.05f, 0.78f, t);
                    rt.localScale = new Vector3(sc, sc, 1f);
                    rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(-24f, 160f, t));
                    var img = go.GetComponent<Image>();
                    img.sprite = starSpr;
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                }
                Canvas.ForceUpdateCanvases();
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "11_daily_starfly_preview_v4.png"), uiOnly: true, 856, 1852);

                StarFlyFx.ClearLayer(flyLayer);
                Assert(flyLayer.childCount == 0, $"ClearLayer should remove all FlyStars (left={flyLayer.childCount})");

                Debug.Log("[V4Verify] ALL HUD TOPBAR & DAILY STARFLY VERIFICATION ASSERTIONS PASSED!");
            }
            finally
            {
                if (flyLayer != null)
                {
                    StarFlyFx.ClearLayer(flyLayer);
                    Object.DestroyImmediate(flyLayer.gameObject);
                }
                if (loc != null && locField != null) locField.SetValue(loc, origLang);
                foreach (var ld in tempLevels)
                {
                    if (ld != null) Object.DestroyImmediate(ld);
                }
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevCurve != null) CarpFlow.Core.Services.Register(prevCurve); else CarpFlow.Core.Services.Unregister<LevelCurveService>();
                if (prevProg != null) CarpFlow.Core.Services.Register(prevProg); else CarpFlow.Core.Services.Unregister<ProgressService>();
                if (prevDaily != null) CarpFlow.Core.Services.Register(prevDaily); else CarpFlow.Core.Services.Unregister<DailyTaskService>();
                if (prevRouter != null) CarpFlow.Core.Services.Register(prevRouter); else CarpFlow.Core.Services.Unregister<UIRouter>();
                Object.DestroyImmediate(memData);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static void CaptureCapacityBarVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevCurve = CarpFlow.Core.Services.Get<LevelCurveService>();
            var prevProg = CarpFlow.Core.Services.Get<ProgressService>();
            var prevRouter = CarpFlow.Core.Services.Get<UIRouter>();
            var prevCtrl = CarpFlow.Core.Services.Get<CarpFlow.Gameplay.GameController>();

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            LevelDefinition tempLevel = null;

            try
            {
                static void Assert(bool cond, string msg)
                {
                    if (!cond) throw new Exception("[V4Verify] ASSERT FAILED: " + msg);
                }

                Assert(cfg != null, "GameConfig exists");
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 3;
                memData.gems = 12450;
                memData.boosters = new[] { 3, 0, 0 };
                memData.boosterUnlocked = new[] { true, false, false };
                memData.walletInitialized = true;
                memData.languageCode = "en";

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var curve = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curve);

                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router != null ? router.GetComponent<Canvas>() : null;
                var hud = router != null ? router.GetComponentInChildren<GameHUD>(true) : null;
                Assert(router != null && mainCanvas != null && hud != null, "Core V4 HUD views exist");

                var hso = new SerializedObject(hud);
                var normSprProp = hso.FindProperty("normalCapacitySprite")?.objectReferenceValue as Sprite;
                var warnSprProp = hso.FindProperty("warningCapacitySprite")?.objectReferenceValue as Sprite;
                var capSlider = hso.FindProperty("capacitySlider")?.objectReferenceValue as SlicedFilledImage;
                var capText = hso.FindProperty("capacityText")?.objectReferenceValue as TMP_Text;
                Assert(normSprProp != null && normSprProp.name == "v4_progress_fill_cyan",
                    $"normalCapacitySprite expected v4_progress_fill_cyan got {normSprProp?.name}");
                Assert(warnSprProp != null && warnSprProp.name == "v4_progress_fill_red",
                    $"warningCapacitySprite expected v4_progress_fill_red got {warnSprProp?.name}");
                Assert(capSlider != null && capText != null, "capacitySlider and capacityText wired");

                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(curve);
                CarpFlow.Core.Services.Register(prog);
                CarpFlow.Core.Services.Register(router);

                SetAllViewsInactive(router.transform);
                hud.gameObject.SetActive(true);
                var hudCg = hud.GetComponent<CanvasGroup>();
                if (hudCg != null) hudCg.alpha = 1f;

                var ctrl = Object.FindFirstObjectByType<CarpFlow.Gameplay.GameController>(FindObjectsInactive.Include);
                Assert(ctrl != null, "GameController present in scene");
                CarpFlow.Core.Services.Register(ctrl);
                ctrl.SetBoardVisualsActive(true);

                var pond = ctrl.Pond ?? Object.FindFirstObjectByType<CarpFlow.Gameplay.Pond>(FindObjectsInactive.Include);
                Assert(pond != null, "Pond present in scene");
                if (ctrl.Pond == null)
                {
                    typeof(CarpFlow.Gameplay.GameController).GetField("pond", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(ctrl, pond);
                }

                var boardGo = GameObject.Find("Board");
                var capTr = boardGo != null ? boardGo.transform.Find("CapacitySlider") : null;
                if (capTr != null) capTr.gameObject.SetActive(true);

                tempLevel = ScriptableObject.CreateInstance<LevelDefinition>();
                tempLevel.hideFlags = HideFlags.HideAndDontSave;
                tempLevel.levelNumber = 3;
                tempLevel.difficulty = LevelDifficulty.Normal;
                typeof(CarpFlow.Gameplay.GameController).GetProperty("State", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(ctrl, CarpFlow.Gameplay.GameState.Playing);
                typeof(CarpFlow.Gameplay.GameController).GetProperty("Level", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(ctrl, tempLevel);
                typeof(CarpFlow.Gameplay.GameController).GetField("_redZoneSeconds", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(ctrl, 0f);
                typeof(CarpFlow.Gameplay.GameController).GetField("_fast", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(ctrl, false);
                typeof(GameHUD).GetField("_levelElapsedSeconds", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(hud, 2f);

                var incomingField = typeof(CarpFlow.Gameplay.Pond).GetField("_incoming", BindingFlags.NonPublic | BindingFlags.Instance);
                var refreshCapMethod = typeof(GameHUD).GetMethod("RefreshCapacity", BindingFlags.NonPublic | BindingFlags.Instance);
                var feverChangedMethod = typeof(GameHUD).GetMethod("OnFeverModeChanged", BindingFlags.NonPublic | BindingFlags.Instance);
                var dangerChangedMethod = typeof(GameHUD).GetMethod("OnPondDangerStateChanged", BindingFlags.NonPublic | BindingFlags.Instance);
                var pondWarningMethod = typeof(GameHUD).GetMethod("OnPondWarning", BindingFlags.NonPublic | BindingFlags.Instance);
                var resetDangerMethod = typeof(GameHUD).GetMethod("ResetDangerVisuals", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert(incomingField != null && refreshCapMethod != null && feverChangedMethod != null
                    && dangerChangedMethod != null && pondWarningMethod != null && resetDangerMethod != null,
                    "Pond._incoming and GameHUD capacity/danger methods accessible");

                Assert(capSlider.transform.localScale == Vector3.one,
                    $"Fill Image localScale must be Vector3.one got {capSlider.transform.localScale}");
                var barParent = capSlider.transform.parent;
                Assert(barParent != null && barParent.localScale.x > 0.001f && barParent.localScale.x < 0.05f,
                    $"CapacitySlider parent world-space localScale invalid: {barParent?.localScale}");
                Vector3 expectedBarScale = barParent.localScale;

                pond.Capacity = 12;

                // 1) Normal state (6 / 12 = 0.50 -> v4_progress_fill_cyan, Color.white)
                incomingField.SetValue(pond, 6);
                hud.Refresh();
                refreshCapMethod.Invoke(hud, null);
                hud.ApplyResponsiveLayout();
                Canvas.ForceUpdateCanvases();
                Assert(Mathf.Approximately(capSlider.fillAmount, 0.5f), $"Normal fillAmount expected 0.5 got {capSlider.fillAmount}");
                Assert(capSlider.sprite == normSprProp, $"Normal sprite expected {normSprProp.name} got {capSlider.sprite?.name}");
                Assert(capSlider.color == Color.white, $"Normal color expected white got {capSlider.color}");
                Assert(capText.text == "6/12", $"Normal text expected 6/12 got {capText.text}");
                string normalShot = Path.Combine(outDir, "05_capacity_normal_v4.png");
                CaptureCanvas(mainCanvas, normalShot, uiOnly: false, 856, 1852);

                // 2) Warning state (11 / 12 >= 0.9 -> v4_progress_fill_red, Color.white)
                incomingField.SetValue(pond, 11);
                refreshCapMethod.Invoke(hud, null);
                Canvas.ForceUpdateCanvases();
                Assert(capSlider.fillAmount >= 0.9f, $"Warning fillAmount expected >=0.9 got {capSlider.fillAmount}");
                Assert(capSlider.sprite == warnSprProp, $"Warning sprite expected {warnSprProp.name} got {capSlider.sprite?.name}");
                Assert(capSlider.color == Color.white, $"Warning color expected white got {capSlider.color}");
                Assert(capText.text == "11/12", $"Warning text expected 11/12 got {capText.text}");
                string warningShot = Path.Combine(outDir, "05_capacity_warning_red_v4.png");
                CaptureCanvas(mainCanvas, warningShot, uiOnly: false, 856, 1852);

                // 3) Full state (12 / 12 == 1.0 -> v4_progress_fill_red, Color.white)
                incomingField.SetValue(pond, 12);
                refreshCapMethod.Invoke(hud, null);
                Assert(Mathf.Approximately(capSlider.fillAmount, 1f), $"Full fillAmount expected 1.0 got {capSlider.fillAmount}");
                Assert(capSlider.sprite == warnSprProp, $"Full sprite expected {warnSprProp.name} got {capSlider.sprite?.name}");
                Assert(capSlider.color == Color.white, $"Full color expected white got {capSlider.color}");
                Assert(capText.text == "12/12", $"Full text expected 12/12 got {capText.text}");

                // 4) Fever mode toggle while at 11 / 12 (active=true -> cyan + #E3E397, active=false -> red + white)
                incomingField.SetValue(pond, 11);
                refreshCapMethod.Invoke(hud, null);
                feverChangedMethod.Invoke(hud, new object[] { new FeverModeChangedEvent { active = true, stacks = 3, maxStacks = 3, remainingTime = 5f } });
                Color expectedFever = new Color32(227, 227, 151, 255);
                Assert(capSlider.sprite == normSprProp, $"Fever active sprite expected {normSprProp.name} got {capSlider.sprite?.name}");
                Assert(capSlider.color == expectedFever, $"Fever active color expected #E3E397 got {capSlider.color}");

                feverChangedMethod.Invoke(hud, new object[] { new FeverModeChangedEvent { active = false, stacks = 0, maxStacks = 3, remainingTime = 0f } });
                Assert(capSlider.sprite == warnSprProp, $"Fever inactive sprite expected {warnSprProp.name} got {capSlider.sprite?.name}");
                Assert(capSlider.color == Color.white, $"Fever inactive color expected white got {capSlider.color}");

                // 5) Danger pulse & warning punch scale parent bar (CapacitySlider) cleanly while Fill Image stays (1,1,1)
                dangerChangedMethod.Invoke(hud, new object[] { new PondDangerStateChangedEvent { dangerLevel = 2 } });
                Assert(capSlider.transform.localScale == Vector3.one, $"Danger level 2 must not scale Fill Image (got {capSlider.transform.localScale})");
                Assert(DOTween.IsTweening(barParent), "Danger level 2 should tween CapacitySlider parent bar");
                Assert(!DOTween.IsTweening(capSlider.transform), "Danger level 2 must not tween Fill Image independently");

                pondWarningMethod.Invoke(hud, new object[] { new PondFullWarningEvent() });
                Assert(capSlider.transform.localScale == Vector3.one, $"OnPondWarning must not scale Fill Image (got {capSlider.transform.localScale})");

                resetDangerMethod.Invoke(hud, null);
                Assert(capSlider.transform.localScale == Vector3.one, $"ResetDangerVisuals Fill Image scale expected Vector3.one got {capSlider.transform.localScale}");
                Assert(Vector3.Distance(barParent.localScale, expectedBarScale) < 0.0001f,
                    $"ResetDangerVisuals must restore parent localScale to (0.01,0.01,0.01) got {barParent.localScale}");

                Debug.Log($"[V4Verify] ALL CAPACITY BAR RED FILL ASSERTIONS PASSED! shots=({normalShot}, {warningShot})");
            }
            finally
            {
                if (tempLevel != null) Object.DestroyImmediate(tempLevel);
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevCurve != null) CarpFlow.Core.Services.Register(prevCurve); else CarpFlow.Core.Services.Unregister<LevelCurveService>();
                if (prevProg != null) CarpFlow.Core.Services.Register(prevProg); else CarpFlow.Core.Services.Unregister<ProgressService>();
                if (prevRouter != null) CarpFlow.Core.Services.Register(prevRouter); else CarpFlow.Core.Services.Unregister<UIRouter>();
                if (prevCtrl != null) CarpFlow.Core.Services.Register(prevCtrl); else CarpFlow.Core.Services.Unregister<CarpFlow.Gameplay.GameController>();
                Object.DestroyImmediate(memData);
                var reloaded = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                Debug.Log($"[V4Verify] Reloaded {reloaded.path} cleanly (isDirty={reloaded.isDirty})");
            }
        }

        public static void CaptureDragonLeagueVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevCurve = CarpFlow.Core.Services.Get<LevelCurveService>();
            var prevProg = CarpFlow.Core.Services.Get<ProgressService>();
            var prevRouter = CarpFlow.Core.Services.Get<UIRouter>();

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;

            try
            {
                static void Assert(bool cond, string msg)
                {
                    if (!cond) throw new Exception("[V4Verify] ASSERT FAILED: " + msg);
                }

                Assert(cfg != null && cfg.metaProgression != null, "GameConfig & MetaProgressionConfig exist");
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 1;
                memData.gems = 12450;
                memData.walletInitialized = true;
                memData.languageCode = "en";

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var curve = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curve);

                var mainScene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(mainScene);
                var mainCanvas = router != null ? router.GetComponent<Canvas>() : null;
                var home = router != null ? router.GetComponentInChildren<HomeScreen>(true) : null;
                var league = router != null ? router.GetComponentInChildren<DragonLeagueTabView>(true) : null;
                Assert(router != null && mainCanvas != null && home != null && league != null,
                    "HomeScreen & DragonLeagueTabView exist");

                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);
                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(curve);
                CarpFlow.Core.Services.Register(prog);
                CarpFlow.Core.Services.Register(router);

                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var homeCg = home.GetComponent<CanvasGroup>();
                if (homeCg != null) homeCg.alpha = 1f;

                var hso = new SerializedObject(home);
                var lobbyGo = hso.FindProperty("homeContent")?.objectReferenceValue as GameObject;
                var tabBar = hso.FindProperty("tabBar")?.objectReferenceValue as TabBar;
                if (lobbyGo != null) lobbyGo.SetActive(false);
                league.gameObject.SetActive(true);
                SelectEditorTab(tabBar, "League");

                Assert(league.transform.Find("RankScrollView/Viewport/Content/PromotionDivider") == null,
                    "PromotionDivider must be removed");
                Assert(league.transform.Find("PodiumGroup/PodiumEffects/SpotGold_1")?.gameObject.activeSelf == true,
                    "SpotGold_1 effect active under PodiumGroup/PodiumEffects");
                Assert(league.transform.Find("PodiumGroup/PodiumEffects/SpotSilver_2")?.gameObject.activeSelf == true,
                    "SpotSilver_2 effect active under PodiumGroup/PodiumEffects");
                Assert(league.transform.Find("PodiumGroup/PodiumEffects/SpotBronze_3")?.gameObject.activeSelf == true,
                    "SpotBronze_3 effect active under PodiumGroup/PodiumEffects");

                // 1) League Mode (Figma 15 — TOP 50 PLAYERS)
                league.SetMode(false);
                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(league.transform as RectTransform);

                var titleTxt = league.transform.Find("LeagueBanner/Title")?.GetComponent<TMP_Text>();
                var tierGroup = league.transform.Find("LeagueBanner/TierTrackGroup")?.gameObject;
                var globalPill = league.transform.Find("LeagueBanner/MyGlobalStatusPill")?.gameObject;
                var headerTxt = league.transform.Find("TopNHeaderBar/Title")?.GetComponent<TMP_Text>();
                var pinnedDock = league.transform.Find("PinnedMyRankDock")?.gameObject;
                var contentTr = league.transform.Find("RankScrollView/Viewport/Content");

                Assert(titleTxt != null && titleTxt.text == "LEGEND I", $"League title expected LEGEND I got {titleTxt?.text}");
                Assert(tierGroup != null && tierGroup.activeSelf, "TierTrackGroup must be active in League mode");
                Assert(globalPill != null && !globalPill.activeSelf, "MyGlobalStatusPill must be inactive in League mode");
                Assert(headerTxt != null && headerTxt.text == "TOP 50 PLAYERS", $"League header expected TOP 50 PLAYERS got {headerTxt?.text}");
                Assert(pinnedDock != null && pinnedDock.activeSelf, "PinnedMyRankDock must stay active when player is rank #5");

                int activeLeagueRows = 0;
                for (int i = 0; i < contentTr.childCount; i++)
                    if (contentTr.GetChild(i).gameObject.activeSelf) activeLeagueRows++;
                Assert(activeLeagueRows == 47, $"League Top 50 expects 47 scroll rows (#4..#50), got {activeLeagueRows}");

                var youRowRank = contentTr.Find("Row_1/Rank")?.GetComponent<TMP_Text>()?.text;
                var youRowScore = contentTr.Find("Row_1/ScorePill/Score")?.GetComponent<TMP_Text>()?.text;
                Assert(youRowRank == "5" && youRowScore == "4,120", $"Expected YOU at #5 with 4,120 got rank={youRowRank} score={youRowScore}");

                string leagueShot = Path.Combine(outDir, "15_dragon_league_v4.png");
                CaptureCanvas(mainCanvas, leagueShot, uiOnly: true, 856, 1852);
                string leagueWideShot = Path.Combine(outDir, "15_dragon_league_3x4_v4.png");
                CaptureCanvas(mainCanvas, leagueWideShot, uiOnly: true, 1389, 1852);

                // 2) Global Mode (Figma 20 — TOP 100 GLOBAL, Outside Top 100)
                league.SetMode(true);
                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(league.transform as RectTransform);

                var globalStatusTxt = league.transform.Find("LeagueBanner/MyGlobalStatusPill/StatusText")?.GetComponent<TMP_Text>();
                var pinnedRankTxt = league.transform.Find("PinnedMyRankDock/MyRankCard_Outside/MyRankBadge/RankBadgeText")?.GetComponent<TMP_Text>();
                var pinnedDeltaTxt = league.transform.Find("PinnedMyRankDock/MyRankCard_Outside/GapHintPill/GapDeltaText")?.GetComponent<TMP_Text>();
                var pinnedTargetTxt = league.transform.Find("PinnedMyRankDock/MyRankCard_Outside/GapHintPill/GapTargetText")?.GetComponent<TMP_Text>();
                var pinnedScoreTxt = league.transform.Find("PinnedMyRankDock/MyRankCard_Outside/MyScorePill/MyScoreVal")?.GetComponent<TMP_Text>();

                Assert(titleTxt.text == "TOP 100 GLOBAL", $"Global title expected TOP 100 GLOBAL got {titleTxt.text}");
                Assert(!tierGroup.activeSelf, "TierTrackGroup must be hidden in Global mode");
                Assert(globalPill.activeSelf, "MyGlobalStatusPill must be active in Global mode");
                Assert(globalStatusTxt != null && globalStatusTxt.text.Contains("Rank #142"), $"Global pill text got {globalStatusTxt?.text}");
                Assert(headerTxt.text == "TOP 100 GLOBAL", $"Global header expected TOP 100 GLOBAL got {headerTxt.text}");
                Assert(pinnedDock.activeSelf, "PinnedMyRankDock must be active when player is outside Top 100");
                Assert(pinnedRankTxt != null && pinnedRankTxt.text == "#142", $"Pinned rank expected #142 got {pinnedRankTxt?.text}");
                Assert(pinnedDeltaTxt != null && pinnedDeltaTxt.text == "+480", $"Pinned gap expected +480 got {pinnedDeltaTxt?.text}");
                Assert(pinnedTargetTxt != null && pinnedTargetTxt.text == "to Top 100", $"Pinned target expected to Top 100 got {pinnedTargetTxt?.text}");
                Assert(pinnedScoreTxt != null && pinnedScoreTxt.text == "2,640", $"Pinned score expected 2,640 got {pinnedScoreTxt?.text}");

                int activeGlobalRows = 0;
                for (int i = 0; i < contentTr.childCount; i++)
                    if (contentTr.GetChild(i).gameObject.activeSelf) activeGlobalRows++;
                Assert(activeGlobalRows == 97, $"Global Top 100 expects 97 scroll rows (#4..#100), got {activeGlobalRows}");

                string globalShot = Path.Combine(outDir, "20_leaderboard_outside_top100_v4.png");
                CaptureCanvas(mainCanvas, globalShot, uiOnly: true, 856, 1852);

                // 3) Global Inside-Top-100 transition (high level -> inside Top 100, dock hides)
                memData.level = 60;
                league.Refresh();
                Assert(pinnedDock.activeSelf, "PinnedMyRankDock must stay visible when player score enters Top 100");

                Debug.Log($"[V4Verify] ALL DRAGON LEAGUE (15 & 20) VERIFICATION ASSERTIONS PASSED! shots=({leagueShot}, {globalShot})");
            }
            finally
            {
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevCurve != null) CarpFlow.Core.Services.Register(prevCurve); else CarpFlow.Core.Services.Unregister<LevelCurveService>();
                if (prevProg != null) CarpFlow.Core.Services.Register(prevProg); else CarpFlow.Core.Services.Unregister<ProgressService>();
                if (prevRouter != null) CarpFlow.Core.Services.Register(prevRouter); else CarpFlow.Core.Services.Unregister<UIRouter>();
                Object.DestroyImmediate(memData);
                var reloaded = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                Debug.Log($"[V4Verify] Reloaded {reloaded.path} cleanly (isDirty={reloaded.isDirty})");
            }
        }

        public static void VerifyTimeStarRatingAndBestStars()
        {
            static void Assert(bool cond, string msg)
            {
                if (!cond) throw new Exception("[V4VerifyTimeStars] ASSERT FAILED: " + msg);
            }

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            Assert(cfg != null && cfg.economy != null, "GameConfig and EconomyConfig exist");
            var ecoCfg = cfg.economy;

            // 1) Difficulty-based star time thresholds
            Assert(ecoCfg.EvaluateStars(LevelDifficulty.Normal, 60f) == 3, "Normal 60s -> 3 stars");
            Assert(ecoCfg.EvaluateStars(LevelDifficulty.Normal, 60.1f) == 2, "Normal 60.1s -> 2 stars");
            Assert(ecoCfg.EvaluateStars(LevelDifficulty.Normal, 120f) == 2, "Normal 120s -> 2 stars");
            Assert(ecoCfg.EvaluateStars(LevelDifficulty.Normal, 120.1f) == 1, "Normal 120.1s -> 1 star");

            Assert(ecoCfg.EvaluateStars(LevelDifficulty.Bonus, 75f) == 3, "Bonus 75s -> 3 stars");
            Assert(ecoCfg.EvaluateStars(LevelDifficulty.Bonus, 150f) == 2, "Bonus 150s -> 2 stars");
            Assert(ecoCfg.EvaluateStars(LevelDifficulty.Bonus, 151f) == 1, "Bonus 151s -> 1 star");

            Assert(ecoCfg.EvaluateStars(LevelDifficulty.Hard, 90f) == 3, "Hard 90s -> 3 stars");
            Assert(ecoCfg.EvaluateStars(LevelDifficulty.Hard, 105f) == 2, "Hard 105s -> 2 stars");
            Assert(ecoCfg.EvaluateStars(LevelDifficulty.Hard, 181f) == 1, "Hard 181s -> 1 star");

            Assert(ecoCfg.EvaluateStars(LevelDifficulty.SuperHard, 120f) == 3, "SuperHard 120s -> 3 stars");
            Assert(ecoCfg.EvaluateStars(LevelDifficulty.SuperHard, 240f) == 2, "SuperHard 240s -> 2 stars");
            Assert(ecoCfg.EvaluateStars(LevelDifficulty.SuperHard, 241f) == 1, "SuperHard 241s -> 1 star");

            // 2) Best star persistence per level (keeps highest, never downgrades, legacy fallback = 3)
            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 1;
                memData.gems = 100;
                memData.walletInitialized = true;

                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var curve = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curve);

                prog.CompleteLevel(1, 2, 15);
                Assert(memData.level == 2, $"Completing lv1 advances level to 2 (got {memData.level})");
                Assert(prog.GetBestStars(1) == 2, $"Lv1 best stars expected 2 got {prog.GetBestStars(1)}");

                prog.CompleteLevel(1, 1, 15);
                Assert(memData.level == 2, "Replaying lv1 must not advance D.level");
                Assert(prog.GetBestStars(1) == 2, "Lv1 best stars must not downgrade from 2 to 1");

                prog.CompleteLevel(1, 3, 15);
                Assert(memData.level == 2, "Replaying lv1 with 3 stars keeps D.level at 2");
                Assert(prog.GetBestStars(1) == 3, "Lv1 best stars upgrades from 2 to 3");

                // Legacy cleared level fallback (level=5, levelBestStars empty)
                memData.level = 5;
                memData.levelBestStars = Array.Empty<int>();
                Assert(prog.GetBestStars(3) == 3, "Legacy cleared lv3 defaults to 3 stars");
                Assert(prog.GetBestStars(5) == 0, "Uncleared lv5 returns 0 stars");

                Debug.Log("[V4VerifyTimeStars] ALL TIME-BASED STAR & BEST-STAR PERSISTENCE ASSERTIONS PASSED!");
            }
            finally
            {
                Object.DestroyImmediate(memData);
            }
        }

        private static void SetAllViewsInactive(Transform root)
        {
            foreach (var v in root.GetComponentsInChildren<UIView>(true))
                v.gameObject.SetActive(false);
        }

        private static void SelectEditorTab(TabBar bar, string id)
        {
            if (bar == null) return;
            int activeIdx = -1;
            int idx = 0;
            foreach (var t in bar.Tabs)
            {
                if (t == null) { idx++; continue; }
                bool sel = string.Equals(t.TabId, id, StringComparison.OrdinalIgnoreCase);
                if (sel) activeIdx = idx;
                t.SetSelected(sel, instant: true);
                idx++;
            }
            bar.SyncDividersForActiveTab(activeIdx);
        }

        private static List<GameObject> SpawnPreviewSanctuaryCards(KoiSanctuaryTabView ks, int count)
        {
            var spawned = new List<GameObject>();
            if (ks == null) return spawned;
            var so = new SerializedObject(ks);
            var grid = so.FindProperty("gridContainer")?.objectReferenceValue as Transform;
            var tpl = so.FindProperty("cardTemplate")?.objectReferenceValue as GameObject;
            var lockedBg = so.FindProperty("cardLockedBg")?.objectReferenceValue as Sprite;
            var shardBg = so.FindProperty("cardShardBg")?.objectReferenceValue as Sprite;
            var unlockedBg = so.FindProperty("cardUnlockedBg")?.objectReferenceValue as Sprite;
            var summonedBg = so.FindProperty("cardSummonedBg")?.objectReferenceValue as Sprite;
            var selectedBg = so.FindProperty("cardSelectedBg")?.objectReferenceValue as Sprite;
            var mythicBg = so.FindProperty("cardMythicBg")?.objectReferenceValue as Sprite;
            var recallSpr = so.FindProperty("cardBtnRecallSprite")?.objectReferenceValue as Sprite;
            var summonSpr = so.FindProperty("cardBtnSummonSprite")?.objectReferenceValue as Sprite;
            var lockBtnSpr = so.FindProperty("cardBtnLockedSprite")?.objectReferenceValue as Sprite;
            var mythicBtnSpr = so.FindProperty("cardBtnMythicSprite")?.objectReferenceValue as Sprite;
            var progOrange = so.FindProperty("progressFillOrangeSprite")?.objectReferenceValue as Sprite;
            var progCyan = so.FindProperty("progressFillCyanSprite")?.objectReferenceValue as Sprite;
            var slotFilled = so.FindProperty("slotFilledSprite")?.objectReferenceValue as Sprite;
            var slotVisualsProp = so.FindProperty("summonedSlotVisuals");
            var slotEmptyProp = so.FindProperty("summonedSlotEmptyIcons");
            var slotBgProp = so.FindProperty("summonedSlotBgs");
            var slotAuraProp = so.FindProperty("summonedSlotAuras");
            var slotGlowProp = so.FindProperty("summonedSlotAuraGlows");
            var slotDotProp = so.FindProperty("summonedSlotRecallDots");
            if (grid == null || tpl == null) return spawned;

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var fc = cfg != null ? cfg.fishCollection : null;
            var pal = cfg != null ? cfg.palette : null;

            FishDefinition FindSampleFish(int monoIdx)
            {
                if (fc == null || fc.fishList == null) return null;
                int seen = 0;
                foreach (var f in fc.fishList)
                {
                    if (f != null && !f.IsRainbow && f.IsMono)
                    {
                        if (seen == monoIdx) return f;
                        seen++;
                    }
                }
                return fc.fishList.Count > monoIdx ? fc.fishList[monoIdx] : null;
            }

            // Also preview 4 summoned slots matching Figma (Red, Orange, Red-Yellow, Blue-Cyan)
            Color[] slotColors =
            {
                new Color32(255, 65, 54, 255),
                new Color32(255, 145, 35, 255),
                new Color32(255, 200, 45, 255),
                new Color32(35, 210, 255, 255),
            };
            for (int s = 0; s < 4; s++)
            {
                if (slotBgProp != null && s < slotBgProp.arraySize && slotBgProp.GetArrayElementAtIndex(s).objectReferenceValue is Image sbg && slotFilled != null)
                    sbg.sprite = slotFilled;
                if (slotEmptyProp != null && s < slotEmptyProp.arraySize && slotEmptyProp.GetArrayElementAtIndex(s).objectReferenceValue is GameObject emp)
                    emp.SetActive(false);
                if (slotAuraProp != null && s < slotAuraProp.arraySize && slotAuraProp.GetArrayElementAtIndex(s).objectReferenceValue is GameObject sa)
                    sa.SetActive(true);
                if (slotGlowProp != null && s < slotGlowProp.arraySize && slotGlowProp.GetArrayElementAtIndex(s).objectReferenceValue is Image sg)
                    sg.color = new Color(slotColors[s].r, slotColors[s].g, slotColors[s].b, 0.55f);
                if (slotDotProp != null && s < slotDotProp.arraySize && slotDotProp.GetArrayElementAtIndex(s).objectReferenceValue is GameObject sd)
                    sd.SetActive(true);
                if (slotVisualsProp != null && s < slotVisualsProp.arraySize && slotVisualsProp.GetArrayElementAtIndex(s).objectReferenceValue is FishVisualUI svis)
                {
                    var fDef = s < 2 ? FindSampleFish(s == 0 ? 0 : 2) : (fc != null && fc.fishList.Count > 10 ? fc.fishList[8 + s] : FindSampleFish(s));
                    if (fDef != null && pal != null)
                    {
                        svis.RotationAngle = 72f;
                        svis.Setup(fDef, pal, false, fc.defaultFishSprite, fc.swimFrames);
                    }
                }
            }

            string[] names = { "Red", "Orange", "Yellow", "Green", "Cyan", "Blue", "Purple", "Rainbow" };
            string[] subs = { "+5% Gems", "+6% Gems", "+6% Gems", "+7% Gems", "", "", "", "" };
            int[] fishOrder = { 0, 2, 1, 3, 4, 4, 5, 0 };
            Color[] fishGlowCols =
            {
                new Color32(255, 80, 50, 145),
                new Color32(255, 148, 35, 145),
                new Color32(255, 224, 56, 145),
                new Color32(45, 225, 105, 145),
                new Color32(28, 212, 255, 255),
                new Color32(43, 107, 255, 255),
                new Color32(120, 120, 160, 140),
                new Color32(215, 105, 255, 155),
            };

            for (int i = 0; i < count; i++)
            {
                var go = Object.Instantiate(tpl, grid);
                go.SetActive(true);
                var img = go.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = i switch
                    {
                        0 or 1 => summonedBg != null ? summonedBg : unlockedBg,
                        2 or 3 => unlockedBg,
                        4 => selectedBg != null ? selectedBg : shardBg,
                        5 => shardBg,
                        6 => lockedBg,
                        _ => mythicBg != null ? mythicBg : unlockedBg,
                    };
                }

                var titleTmp = go.transform.Find("Title")?.GetComponent<TMP_Text>();
                if (titleTmp != null)
                {
                    titleTmp.text = names[i % names.Length];
                    titleTmp.color = i switch
                    {
                        4 => new Color32(156, 233, 255, 255),
                        5 => new Color32(184, 228, 255, 255),
                        6 => new Color32(110, 142, 173, 255),
                        7 => new Color32(255, 227, 140, 255),
                        _ => Color.white,
                    };
                }

                var subTmp = go.transform.Find("SubLabel")?.GetComponent<TMP_Text>();
                if (subTmp != null)
                {
                    bool isRainbowSample = i == 7;
                    subTmp.text = isRainbowSample ? subs[i % subs.Length] : "";
                    subTmp.color = isRainbowSample ? new Color32(255, 194, 255, 255) : new Color32(115, 247, 181, 255);
                    subTmp.gameObject.SetActive(isRainbowSample);
                }

                var expMiniSample = go.transform.Find("ExpBarMini")?.gameObject;
                if (expMiniSample != null) expMiniSample.SetActive(i < 4);

                var aura = go.transform.Find("BlessingAura")?.gameObject;
                if (aura != null) aura.SetActive(i < 4 || i == 7);
                var auraGlow = go.transform.Find("BlessingAura/Glow")?.GetComponent<Image>();
                if (auraGlow != null) auraGlow.color = fishGlowCols[i % fishGlowCols.Length];

                var sel = go.transform.Find("SelectedRing")?.gameObject;
                if (sel != null) sel.SetActive(false);

                var mythicB = go.transform.Find("MythicBadge")?.gameObject;
                if (mythicB != null) mythicB.SetActive(i == 7);

                var rb = go.transform.Find("RainbowArt")?.gameObject;
                if (rb != null) rb.SetActive(i == 7);

                var puzzle = go.transform.Find("PuzzleRoot")?.gameObject;
                if (puzzle != null) puzzle.SetActive(i == 4 || i == 5);
                var shardKoi = go.transform.Find("PuzzleRoot/ShardKoi")?.GetComponent<Image>();
                if (shardKoi != null) shardKoi.color = i == 5 ? new Color32(43, 107, 255, 255) : new Color32(28, 212, 255, 255);

                var lockedSil = go.transform.Find("LockedSilhouette")?.gameObject;
                if (lockedSil != null) lockedSil.SetActive(i == 6);

                var fv = go.transform.Find("FishVisual")?.GetComponent<FishVisualUI>();
                if (fv != null)
                {
                    if (i < 4)
                    {
                        var fDef = FindSampleFish(fishOrder[i]);
                        if (fDef != null && pal != null)
                        {
                            fv.RotationAngle = 76f;
                            fv.Setup(fDef, pal, false, fc.defaultFishSprite, fc.swimFrames);
                        }
                        else
                        {
                            fv.gameObject.SetActive(true);
                        }
                    }
                    else
                    {
                        fv.gameObject.SetActive(false);
                    }
                }

                var lockOv = go.transform.Find("LockOverlay")?.gameObject;
                if (lockOv != null) lockOv.SetActive(false);

                var bar = go.transform.Find("ProgressTrack")?.gameObject;
                if (bar != null) bar.SetActive(i == 4 || i == 5);
                var barFill = go.transform.Find("ProgressTrack/ProgressFill")?.GetComponent<SlicedFilledImage>();
                var barTxt = go.transform.Find("ProgressTrack/ProgressText")?.GetComponent<TMP_Text>();
                if (barFill != null)
                {
                    barFill.fillAmount = i == 4 ? 2f / 3f : 1f / 3f;
                    barFill.sprite = i == 4 ? progOrange : progCyan;
                }
                if (barTxt != null) barTxt.text = i == 4 ? "2/3" : "1/3";

                var pillImg = go.transform.Find("ActionPill")?.GetComponent<Image>();
                var pillTxt = go.transform.Find("ActionPill/ActionLabel")?.GetComponent<TMP_Text>();
                if (pillImg != null)
                {
                    pillImg.gameObject.SetActive(i != 4 && i != 5);
                    if (i == 0 || i == 1)
                    {
                        if (recallSpr != null) pillImg.sprite = recallSpr;
                        if (pillTxt != null) { pillTxt.text = "RECALL"; pillTxt.color = Color.white; }
                    }
                    else if (i == 2 || i == 3)
                    {
                        if (summonSpr != null) pillImg.sprite = summonSpr;
                        if (pillTxt != null) { pillTxt.text = "SUMMON"; pillTxt.color = Color.white; }
                    }
                    else if (i == 6)
                    {
                        if (lockBtnSpr != null) pillImg.sprite = lockBtnSpr;
                        if (pillTxt != null) { pillTxt.text = "LOCKED"; pillTxt.color = new Color32(116, 149, 184, 255); }
                    }
                    else if (i == 7)
                    {
                        if (mythicBtnSpr != null) pillImg.sprite = mythicBtnSpr;
                        if (pillTxt != null) { pillTxt.text = "LUCKY SPIN"; pillTxt.color = Color.white; }
                    }
                }
                spawned.Add(go);
            }
            return spawned;
        }

        private static void CaptureCanvas(Canvas canvas, string pngPath, bool uiOnly = true, int width = 856, int height = 1852, Action<Canvas> afterLayout = null)
        {
            if (canvas == null) return;
            int w = Mathf.Max(64, width);
            int h = Mathf.Max(64, height);
            var prevMode = canvas.renderMode;
            var prevCam = canvas.worldCamera;
            var prevDist = canvas.planeDistance;
            var scaler = canvas.GetComponent<CanvasScaler>();
            float prevMatch = scaler != null ? scaler.matchWidthOrHeight : 0.5f;

            var cam = Camera.main;
            bool createdTemp = false;
            if (cam == null)
            {
                var camGo = new GameObject("__TempV4CaptureCam");
                cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                createdTemp = true;
            }

            var prevFlags = cam.clearFlags;
            var prevBg = cam.backgroundColor;
            var prevMask = cam.cullingMask;
            var prevRt = cam.targetTexture;

            if (uiOnly)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(10, 22, 46, 255);
                cam.cullingMask = (1 << canvas.gameObject.layer) | LayerMask.GetMask("UI");
            }
            else
            {
                cam.cullingMask |= (1 << canvas.gameObject.layer) | LayerMask.GetMask("UI");
            }

            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            cam.targetTexture = rt;

            try
            {
                if (scaler != null && h > 0)
                {
                    float aspect = (float)w / h;
                    float refAspect = scaler.referenceResolution.x / scaler.referenceResolution.y;
                    scaler.matchWidthOrHeight = aspect > refAspect ? 1f : 0f;
                }

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;

                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(canvas.transform as RectTransform);
                cam.Render();
                afterLayout?.Invoke(canvas);
                Canvas.ForceUpdateCanvases();
                UIView.ForceRebuildLayoutImmediate(canvas.transform as RectTransform);
                cam.Render();

                var prevActive = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(pngPath, tex.EncodeToPNG());
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(tex);
            }
            finally
            {
                if (scaler != null) scaler.matchWidthOrHeight = prevMatch;
                cam.targetTexture = prevRt;
                cam.clearFlags = prevFlags;
                cam.backgroundColor = prevBg;
                cam.cullingMask = prevMask;
                rt.Release();
                Object.DestroyImmediate(rt);
                if (createdTemp) Object.DestroyImmediate(cam.gameObject);

                canvas.renderMode = prevMode;
                canvas.worldCamera = prevCam;
                canvas.planeDistance = prevDist;
                Canvas.ForceUpdateCanvases();
            }
        }

        // ─────────────────────────── UI Helpers ───────────────────────────

        private static UIRouter FindMainRouter(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
                foreach (var r in go.GetComponentsInChildren<UIRouter>(true))
                    if (r.GetComponentsInChildren<UIView>(true).Length > 0)
                        return r;
            return null;
        }

        private static void EnsureCanvasScaler(GameObject canvasGo)
        {
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(856f, 1852f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }
        }

        private static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(t.GetChild(i).gameObject);
        }

        private static void DestroyImmediateIfExists(Transform t)
        {
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            GameObject go;
            if (existing == null)
            {
                go = new GameObject(name, typeof(RectTransform));
                go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = existing.gameObject;
            }
            var rt = go.GetComponent<RectTransform>();
            return rt != null ? rt : go.AddComponent<RectTransform>();
        }

        private static T Get<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static RectTransform Place(RectTransform rt, Vector2 pos, Vector2 size) => Anchor(rt, 0.5f, 0.5f, 0.5f, 0.5f, pos, size);
        private static RectTransform PlaceTop(RectTransform rt, Vector2 pos, Vector2 size) => Anchor(rt, 0.5f, 1f, 0.5f, 0.5f, pos, size);
        private static RectTransform PlaceBottom(RectTransform rt, Vector2 pos, Vector2 size) => Anchor(rt, 0.5f, 0f, 0.5f, 0.5f, pos, size);
        private static RectTransform PlaceLeft(RectTransform rt, Vector2 pos, Vector2 size) => Anchor(rt, 0f, 0.5f, 0.5f, 0.5f, pos, size);
        private static RectTransform PlaceRight(RectTransform rt, Vector2 pos, Vector2 size) => Anchor(rt, 1f, 0.5f, 0.5f, 0.5f, pos, size);
        private static RectTransform PlaceTopLeft(RectTransform rt, Vector2 pos, Vector2 size) => Anchor(rt, 0f, 1f, 0.5f, 0.5f, pos, size);
        private static RectTransform PlaceTopRight(RectTransform rt, Vector2 pos, Vector2 size) => Anchor(rt, 1f, 1f, 0.5f, 0.5f, pos, size);
        private static RectTransform PlaceBottomLeft(RectTransform rt, Vector2 pos, Vector2 size) => Anchor(rt, 0f, 0f, 0.5f, 0.5f, pos, size);
        private static RectTransform PlaceBottomRight(RectTransform rt, Vector2 pos, Vector2 size) => Anchor(rt, 1f, 0f, 0.5f, 0.5f, pos, size);

        private static RectTransform Anchor(RectTransform rt, float ax, float ay, float px, float py, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(ax, ay);
            rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            return rt;
        }

        private static RectTransform Stretch(RectTransform rt, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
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

        private static Sprite Spr(string relPath)
        {
            if (string.IsNullOrEmpty(relPath)) return null;
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + relPath);
            if (s == null) Debug.LogWarning($"[V4Builder] Missing sprite: {ArtRoot + relPath}");
            return s;
        }

        private static bool IsHorizontalPillSprite(string spriteName)
        {
            if (string.IsNullOrEmpty(spriteName)) return false;
            return spriteName.StartsWith("v4_btn_", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_sanctuary_btn_", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_navy_pill", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_pill_", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_diff_tag_", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_map_chapter_banner", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_hud_fish_pill", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_hud_timestar_", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_shop_tag_", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_shop_badge_", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_starter_timer_pill", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_starter_badge_80off", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_starter_save_chip", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_daily_prog_track", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_daily_milestone_track", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_sanctuary_counter_pill", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_sanctuary_gem_chip", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_sanctuary_tab_track", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_tab_active_orange", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_sanctuary_bonus_pill", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_sanctuary_mythic_badge", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_sanctuary_cost_pill", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_league_timer_pill", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_league_score_pill", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_league_promoting_pill", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_league_you_badge", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_edit_league_pill", StringComparison.OrdinalIgnoreCase)
                || spriteName.StartsWith("v4_avatar_locked_pill_gem", StringComparison.OrdinalIgnoreCase);
        }

        private static float ComputeSlicedPpuMultiplier(RectTransform rt, Sprite s)
        {
            if (rt == null || s == null) return 1.45f;
            float rw = rt.rect.width > 1f ? rt.rect.width : (Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x) ? rt.sizeDelta.x : 0f);
            float rh = rt.rect.height > 1f ? rt.rect.height : (Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y) ? rt.sizeDelta.y : 0f);
            if ((rw <= 1f || rh <= 1f) && rt.parent is RectTransform prt)
            {
                var hlg = prt.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null)
                {
                    float pw = prt.rect.width > 1f ? prt.rect.width : prt.sizeDelta.x;
                    float ph = prt.rect.height > 1f ? prt.rect.height : prt.sizeDelta.y;
                    if (rh <= 1f && ph > 1f) rh = Mathf.Max(1f, ph - hlg.padding.top - hlg.padding.bottom);
                    if (rw <= 1f && pw > 1f && prt.childCount > 0)
                        rw = Mathf.Max(1f, (pw - hlg.padding.left - hlg.padding.right - hlg.spacing * (prt.childCount - 1)) / prt.childCount);
                }
            }

            float hBorder = s.border.x + s.border.z;
            float vBorder = s.border.y + s.border.w;
            if (IsHorizontalPillSprite(s.name))
            {
                float mult = rh > 1f ? s.rect.height / rh : 1.45f;
                if (rw > 1f && hBorder > 0f)
                    mult = Mathf.Max(mult, hBorder / (rw * 0.92f));
                return Mathf.Clamp(mult, 0.5f, 5f);
            }

            float fallback = 1.45f;
            if (rw > 1f && hBorder > 0f && (hBorder / fallback) > rw * 0.72f)
                fallback = Mathf.Max(fallback, hBorder / (rw * 0.65f));
            if (rh > 1f && vBorder > 0f && (vBorder / fallback) > rh * 0.72f)
                fallback = Mathf.Max(fallback, vBorder / (rh * 0.65f));
            return Mathf.Clamp(fallback, 1.45f, 2.8f);
        }

        private static Image Img(RectTransform rt, string relPath, Color? color = null, bool raycast = false, bool preserveAspect = false)
        {
            var img = Get<Image>(rt.gameObject);
            var s = Spr(relPath);
            img.sprite = s;
            img.type = s != null && s.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = preserveAspect && img.type == Image.Type.Simple;
            if (img.type == Image.Type.Sliced)
            {
                img.pixelsPerUnitMultiplier = ComputeSlicedPpuMultiplier(rt, s);
            }
            else
            {
                img.pixelsPerUnitMultiplier = 1f;
            }
            img.color = color ?? Color.white;
            img.raycastTarget = raycast;
            img.enabled = true;
            return img;
        }

        private static bool TryGetButtonLabelVerticalInsets(string spriteOrPath, float buttonHeight, out float bottomInset, out float topInset, out float targetShiftY, out float minAcceptableRatio)
        {
            bottomInset = 8f;
            topInset = 8f;
            targetShiftY = 0f;
            minAcceptableRatio = 0f;
            if (string.IsNullOrEmpty(spriteOrPath)) return false;

            string name = Path.GetFileNameWithoutExtension(spriteOrPath);
            if (string.Equals(name, "v4_btn_gold", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "v4_btn_green", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "v4_btn_blue", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "v4_btn_purple", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "v4_btn_red", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "v4_btn_play_home", StringComparison.OrdinalIgnoreCase))
            {
                float h = buttonHeight > 1f ? buttonHeight : 100f;
                targetShiftY = Mathf.Round(h * 0.074f * 10f) / 10f;
                topInset = 6f;
                bottomInset = topInset + 2f * targetShiftY;
                minAcceptableRatio = 0.064f;
                return true;
            }

            if (string.Equals(name, "v4_edit_btn_save", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "v4_edit_btn_cancel", StringComparison.OrdinalIgnoreCase))
            {
                float h = buttonHeight > 1f ? buttonHeight : 110f;
                targetShiftY = Mathf.Round(h * 0.052f * 10f) / 10f;
                topInset = 4f;
                bottomInset = topInset + 2f * targetShiftY;
                minAcceptableRatio = 0.045f;
                return true;
            }

            if (string.Equals(name, "v4_btn_cancel_grey", StringComparison.OrdinalIgnoreCase))
            {
                targetShiftY = 2f;
                topInset = 6f;
                bottomInset = 10f;
                minAcceptableRatio = 0.015f;
                return true;
            }

            if (string.Equals(name, "v4_tab_active_orange", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "v4_btn_speed_hud", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("v4_sanctuary_btn_", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "v4_league_info_btn", StringComparison.OrdinalIgnoreCase))
            {
                targetShiftY = 0f;
                topInset = 8f;
                bottomInset = 8f;
                minAcceptableRatio = -1f; // flat/symmetric sprite: enforce centered 0
                return true;
            }

            return false;
        }

        private static Button Btn(Transform parent, string name, string relSprite, Vector2 pos, Vector2 size, string label = null, float fontSize = 40f)
        {
            var rt = Place(Child(parent, name), pos, size);
            var img = Img(rt, relSprite, relSprite == null ? Color.white : (Color?)null, true, false);
            var b = Get<Button>(rt.gameObject);
            b.targetGraphic = img;
            Get<UIButtonFx>(rt.gameObject);
            if (label != null)
            {
                float bottomInset = 10f;
                float topInset = 6f;
                if (TryGetButtonLabelVerticalInsets(relSprite, size.y, out float bInset, out float tInset, out _, out _))
                {
                    bottomInset = bInset;
                    topInset = tInset;
                }
                CreateStyledTmp(Stretch(Child(rt, "Label"), 12f, bottomInset, 12f, topInset), label, fontSize, Color.white, TextAlignmentOptions.Center, true);
            }
            return b;
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string content, float size, Vector2 pos, Vector2 box,
            Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center, bool outline = true)
        {
            var rt = Place(Child(parent, name), pos, box);
            return CreateStyledTmp(rt, content, size, color ?? Color.white, align, outline);
        }

        private static TextMeshProUGUI TextLeft(Transform parent, string name, string content, float size, Vector2 pos, Vector2 box, Color color, bool outline)
            => CreateStyledTmp(PlaceLeft(Child(parent, name), pos, box), content, size, color, TextAlignmentOptions.Left, outline);

        private static TextMeshProUGUI TextRight(Transform parent, string name, string content, float size, Vector2 pos, Vector2 box, Color color, bool outline)
            => CreateStyledTmp(PlaceRight(Child(parent, name), pos, box), content, size, color, TextAlignmentOptions.Right, outline);

        private static TextMeshProUGUI TextTop(Transform parent, string name, string content, float size, Vector2 pos, Vector2 box, Color color, TextAlignmentOptions align, bool outline)
            => CreateStyledTmp(PlaceTop(Child(parent, name), pos, box), content, size, color, align, outline);

        private static TextMeshProUGUI TextTopLeft(Transform parent, string name, string content, float size, Vector2 pos, Vector2 box, Color color, bool outline)
            => CreateStyledTmp(PlaceTopLeft(Child(parent, name), pos, box), content, size, color, TextAlignmentOptions.Left, outline);

        private static TextMeshProUGUI TextTopRight(Transform parent, string name, string content, float size, Vector2 pos, Vector2 box, Color color, bool outline)
            => CreateStyledTmp(PlaceTopRight(Child(parent, name), pos, box), content, size, color, TextAlignmentOptions.Right, outline);

        private static TextMeshProUGUI TextBottomLeft(Transform parent, string name, string content, float size, Vector2 pos, Vector2 box, Color color, bool outline)
            => CreateStyledTmp(PlaceBottomLeft(Child(parent, name), pos, box), content, size, color, TextAlignmentOptions.Left, outline);

        private static TextMeshProUGUI TextBottom(Transform parent, string name, string content, float size, Vector2 pos, Vector2 box, Color color, TextAlignmentOptions align, bool outline)
            => CreateStyledTmp(PlaceBottom(Child(parent, name), pos, box), content, size, color, align, outline);

        private static TextMeshProUGUI TextStretch(Transform parent, string name, string content, float size, Color color, TextAlignmentOptions align, bool outline)
            => CreateStyledTmp(Stretch(Child(parent, name)), content, size, color, align, outline);

        private static TextMeshProUGUI CreateStyledTmp(RectTransform rt, string content, float size, Color color, TextAlignmentOptions align, bool outline)
        {
            var t = Get<TextMeshProUGUI>(rt.gameObject);
            t.text = content;
            StyleText(t, size, color, outline, align);
            return t;
        }

        private static void StyleText(TMP_Text t, float size, Color color, bool outline, TextAlignmentOptions align)
        {
            if (_font != null)
            {
                t.font = _font;
                t.fontSharedMaterial = outline && _outline != null ? _outline : _font.material;
            }
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = Mathf.Max(10f, size * 0.48f);
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.richText = true;
        }

        private static void SetProp(SerializedObject so, string field, Object value)
        {
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[V4Builder] Field {so.targetObject.GetType().Name}.{field} not found.");
                return;
            }
            p.objectReferenceValue = value;
        }

        private static void SetObjectArray<T>(SerializedObject so, string field, IList<T> values) where T : Object
        {
            var p = so.FindProperty(field);
            if (p == null || !p.isArray)
            {
                Debug.LogWarning($"[V4Builder] Array {so.targetObject.GetType().Name}.{field} not found.");
                return;
            }
            p.arraySize = values != null ? values.Count : 0;
            for (int i = 0; i < p.arraySize; i++)
                p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void Wire(Object target, params (string field, Object value)[] pairs)
        {
            var so = new SerializedObject(target);
            foreach (var (f, v) in pairs) SetProp(so, f, v);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireArray<T>(Object target, string field, IList<T> values) where T : Object
        {
            var so = new SerializedObject(target);
            SetObjectArray(so, field, values);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ─────────────────────────── MagicDust UI VFX ───────────────────────────

        [MenuItem("CarpFlow/Apply MagicDust VFX In Open V4 Scene (In-Place)")]
        public static void ApplyMagicDustVfxInOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before applying MagicDust VFX.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != V4MainPath)
            {
                if (!File.Exists(V4MainPath))
                {
                    Debug.LogError($"[V4Builder] {V4MainPath} not found.");
                    return;
                }
                scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }

            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] UIRouter not found in active scene.");
                return;
            }

            var attached = ApplyMagicDustVfxToRoot(router.transform);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Applied MagicDust VFX in-place to {attached.Count} targets cleanly!");
        }

        private static List<string> ApplyMagicDustVfxToRoot(Transform canvasRoot)
        {
            var attached = new List<string>();
            if (canvasRoot == null) return attached;

            var template = EnsureMagicDustTemplate(canvasRoot);
            if (template == null)
            {
                Debug.LogError("[V4Builder] Could not resolve MagicDust template prefab or source in scene.");
                return attached;
            }

            void AttachDirect(string label, Transform parent, Vector2 pos, float scale3D, float rate, bool anchorTop = false, int siblingIdx = -1, bool active = true)
            {
                if (parent == null)
                {
                    Debug.LogWarning($"[V4Builder] MagicDust target missing: {label}");
                    return;
                }
                var md = AttachMagicDust(parent, template, pos, scale3D, rate, anchorTop, siblingIdx, active);
                if (md != null) attached.Add($"{label} -> {GetHierarchyPath(md.transform)}");
            }

            void AttachAfter(string label, Transform parent, string childName, Vector2 pos, float scale3D, float rate, bool anchorTop = false, bool active = true)
            {
                if (parent == null)
                {
                    Debug.LogWarning($"[V4Builder] MagicDust target missing: {label}");
                    return;
                }
                var md = AttachMagicDustAfterChild(parent, childName, template, pos, scale3D, rate, anchorTop, active);
                if (md != null) attached.Add($"{label} -> {GetHierarchyPath(md.transform)}");
            }

            // 1. Shop Bronze Chest
            AttachAfter("ShopBronzeChest",
                canvasRoot.Find("HomeScreen/ShopContent/Scroll/Viewport/Content/ChestRow/BronzeChestCard"),
                "Icon", new Vector2(0f, 76f), 120f, 8f);

            // 2. Shop Silver Chest
            AttachAfter("ShopSilverChest",
                canvasRoot.Find("HomeScreen/ShopContent/Scroll/Viewport/Content/ChestRow/SilverChestCard"),
                "Icon", new Vector2(0f, 76f), 120f, 8f);

            // 3. Shop Daily Free Gift (sibling of Icon so sparkles stay upright during Gift icon rock/pulse)
            AttachAfter("ShopDailyFreeGift",
                canvasRoot.Find("HomeScreen/ShopContent/Scroll/Viewport/Content/SpecialRow/DailyGiftCard"),
                "Icon", new Vector2(0f, -54f), 115f, 8f, anchorTop: true);

            // 4. Shop Gem Pack BEST VALUE (GemPack_2)
            AttachAfter("ShopGemPackBestValue",
                canvasRoot.Find("HomeScreen/ShopContent/Scroll/Viewport/Content/GemRow/GemPack_2"),
                "Icon", new Vector2(0f, 48f), 135f, 9f);

            // 5. Shop Rainbow Booster (Booster_1) should NOT have MagicDust — clean up any leftover
            var booster1MagicDust = canvasRoot.Find("HomeScreen/ShopContent/Scroll/Viewport/Content/BoosterRow/Booster_1/MagicDust");
            if (booster1MagicDust != null)
            {
                Object.DestroyImmediate(booster1MagicDust.gameObject);
            }

            // 6. Home Win Streak Chest
            AttachDirect("HomeWinStreakChest",
                canvasRoot.Find("HomeScreen/HomeContent/WinStreakBar/ChestBtn"),
                Vector2.zero, 95f, 8f);

            // 7. Map Bottom Dock Chest
            AttachDirect("MapBottomDockChest",
                canvasRoot.Find("HomeScreen/MapContent/BottomDock/ChestBtn"),
                Vector2.zero, 85f, 7f);

            // 8. Daily Task Milestone Gift Boxes (MChest_0..4)
            for (int m = 0; m < 5; m++)
            {
                AttachDirect($"DailyMilestoneGift_{m}",
                    canvasRoot.Find($"DailyTaskPopup/Panel/TopCard/BlueBar/MChest_{m}"),
                    Vector2.zero, m == 4 ? 70f : 55f, m == 4 ? 8f : 6f, anchorTop: false, siblingIdx: 0);
            }

            // 9. Lucky Spin Bonus Chest
            AttachDirect("LuckySpinBonusChest",
                canvasRoot.Find("LuckySpinPopup/Panel/BonusChestBox/Chest"),
                Vector2.zero, 90f, 8f);

            // 10. Koi Sanctuary Rainbow Koi Card (child of RainbowArt so active state follows unlock)
            AttachDirect("SanctuaryRainbowCard",
                canvasRoot.Find("HomeScreen/KoiSanctuaryContent/GridScroll/Viewport/GridContent/CardTemplate/RainbowArt"),
                Vector2.zero, 95f, 8f);

            // 11. Koi Sanctuary Selected Rainbow Pedestal (toggled dynamically in KoiSanctuaryTabView.RefreshInfoPanel)
            AttachAfter("SanctuaryRainbowPedestal",
                canvasRoot.Find("HomeScreen/KoiSanctuaryContent/SelectedInfoPanel/MysteryPedestal"),
                "SelectedFish", new Vector2(0f, 52f), 165f, 9f, anchorTop: false, active: false);

            // 12. GameHUD Rainbow Booster Button
            AttachDirect("GameHudRainbowBooster",
                canvasRoot.Find("GameHUD/BottomLayout/Booster_1/Art"),
                Vector2.zero, 85f, 7f);

            // 13. Starter Pack Home Badge
            AttachAfter("StarterPackHomeBadge",
                canvasRoot.Find("HomeScreen/HomeContent/LeftSideBadges/StarterBtn/Orb")
                ?? canvasRoot.Find("HomeScreen/HomeContent/RightSideBadges/StarterBtn/Orb"),
                "Icon", new Vector2(0f, 2f), 95f, 8f);

            // 14. Starter Pack Popup Hero
            AttachAfter("StarterPackPopupHero",
                canvasRoot.Find("StarterPackPopup/Panel"),
                "ChestArt", new Vector2(0f, 310f), 240f, 10f);

            // 15. Dragon's Pass Home Badge
            AttachAfter("DragonPassHomeBadge",
                canvasRoot.Find("HomeScreen/HomeContent/LeftSideBadges/PassBtn/Orb")
                ?? canvasRoot.Find("HomeScreen/HomeContent/RightSideBadges/PassBtn/Orb"),
                "Icon", new Vector2(0f, 2f), 95f, 8f);

            // 16. Dragon's Pass Popup Hero
            AttachAfter("DragonPassPopupHero",
                canvasRoot.Find("DragonPassPopup/Panel"),
                "HeroIcon", new Vector2(0f, 394f), 230f, 10f);

            return attached;
        }

        private static GameObject EnsureMagicDustTemplate(Transform canvasRoot)
        {
            var existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MagicDustPrefabPath);
            if (existingPrefab != null) return existingPrefab;

            Transform src = canvasRoot.Find("FishUnlockPopup/Panel/FishContainer/MagicDust")
                         ?? canvasRoot.Find("VictoryPopup/Panel/MagicDust");
            if (src == null)
            {
                foreach (var t in canvasRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "MagicDust" && t.GetComponent<ParticleSystem>() != null)
                    {
                        src = t;
                        break;
                    }
                }
            }
            if (src == null) return null;

            var tmp = Object.Instantiate(src.gameObject);
            tmp.name = "UI_MagicDust";
            tmp.SetActive(true);

            var rt = tmp.transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(100f, 100f);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
            }

            var ps = tmp.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.prewarm = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }

            ConfigureUiParticleComponent(tmp, ps, 120f);

            string dir = Path.GetDirectoryName(MagicDustPrefabPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var prefab = PrefabUtility.SaveAsPrefabAsset(tmp, MagicDustPrefabPath);
            Object.DestroyImmediate(tmp);
            return prefab;
        }

        private static GameObject AttachMagicDustAfterChild(
            Transform parent, string childName, GameObject template,
            Vector2 anchoredPos, float scale3D, float rateOverTime = 8f,
            bool anchorTop = false, bool active = true)
        {
            if (parent == null) return null;
            DestroyImmediateIfExists(parent.Find("MagicDust"));
            var child = !string.IsNullOrEmpty(childName) ? parent.Find(childName) : null;
            int idx = child != null ? child.GetSiblingIndex() + 1 : -1;
            return AttachMagicDust(parent, template, anchoredPos, scale3D, rateOverTime, anchorTop, idx, active);
        }

        private static GameObject AttachMagicDust(
            Transform parent, GameObject template,
            Vector2 anchoredPos, float scale3D, float rateOverTime = 8f,
            bool anchorTop = false, int siblingIndex = -1, bool active = true)
        {
            if (parent == null || template == null) return null;
            DestroyImmediateIfExists(parent.Find("MagicDust"));

            var go = Object.Instantiate(template, parent);
            go.name = "MagicDust";
            go.layer = parent.gameObject.layer;

            var rt = go.transform as RectTransform;
            if (rt != null)
            {
                Vector2 anchor = anchorTop ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0.5f);
                rt.anchorMin = anchor;
                rt.anchorMax = anchor;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = anchoredPos;
                rt.sizeDelta = new Vector2(100f, 100f);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                if (siblingIndex >= 0 && parent.childCount > 0)
                    rt.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, parent.childCount - 1));
            }

            var ps = go.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.prewarm = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                var em = ps.emission;
                em.enabled = true;
                em.rateOverTime = rateOverTime;
            }

            ConfigureUiParticleComponent(go, ps, scale3D);
            go.SetActive(active);
            EditorUtility.SetDirty(go);
            return go;
        }

        private static void ConfigureUiParticleComponent(GameObject go, ParticleSystem ps, float scale3D)
        {
            if (go == null) return;
            Component up = null;
            foreach (var c in go.GetComponents<Component>())
            {
                if (c != null && c.GetType().Name == "UIParticle")
                {
                    up = c;
                    break;
                }
            }
            if (up == null) return;

            var so = new SerializedObject(up);
            var rayProp = so.FindProperty("m_RaycastTarget");
            if (rayProp != null) rayProp.boolValue = false;
            var maskProp = so.FindProperty("m_Maskable");
            if (maskProp != null) maskProp.boolValue = true;
            var scaleProp = so.FindProperty("m_Scale3D");
            if (scaleProp != null) scaleProp.vector3Value = new Vector3(scale3D, scale3D, scale3D);
            var autoScaleProp = so.FindProperty("m_AutoScalingMode");
            if (autoScaleProp != null) autoScaleProp.enumValueIndex = 1;
            var posModeProp = so.FindProperty("m_PositionMode");
            if (posModeProp != null) posModeProp.enumValueIndex = 0;

            var partsProp = so.FindProperty("m_Particles");
            if (partsProp != null && partsProp.isArray && ps != null)
            {
                partsProp.arraySize = 1;
                partsProp.GetArrayElementAtIndex(0).objectReferenceValue = ps;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            up.GetType().GetMethod("RefreshParticles",
                BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null)
                ?.Invoke(up, null);
        }

        public static void CaptureMagicDustVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_magicdust_verify")
                : outputDir;
            Directory.CreateDirectory(outDir);

            var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            var router = FindMainRouter(scene);
            var home = router.GetComponentInChildren<HomeScreen>(true);
            var hso = new SerializedObject(home);
            var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

            var cam = Camera.main;
            var prevRt = cam.targetTexture;
            var prevActive = RenderTexture.active;
            int w = 1080, h = 2340;
            RenderTexture rt = null;
            Texture2D tex = null;

            void ForceUpdateMagicDust(Transform root)
            {
                Canvas.ForceUpdateCanvases();
                foreach (var t in root.GetComponentsInChildren<Transform>(false))
                {
                    if (t.name != "MagicDust") continue;
                    var ps = t.GetComponent<ParticleSystem>();
                    if (ps != null)
                    {
                        ps.Simulate(1.2f, true, true);
                    }
                    foreach (var c in t.GetComponents<Component>())
                    {
                        if (c == null || c.GetType().Name != "UIParticle") continue;
                        var tp = c.GetType();
                        tp.GetMethod("RefreshParticles", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null)?.Invoke(c, null);
                        tp.GetMethod("UpdateTransformScale", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null)?.Invoke(c, null);
                        tp.GetMethod("UpdateRenderers", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null)?.Invoke(c, null);
                    }
                }
                Canvas.ForceUpdateCanvases();
            }

            void RenderToFile(string fileName)
            {
                ForceUpdateMagicDust(router.transform);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                string path = Path.Combine(outDir, fileName);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Debug.Log($"[V4Verify] Captured {path}");
            }

            try
            {
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                rt.Create();
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var hcg = home.GetComponent<CanvasGroup>();
                if (hcg != null) hcg.alpha = 1f;

                SelectEditorTab(tabBar, "Home");
                RenderToFile("01_home.png");

                SelectEditorTab(tabBar, "Shop");
                RenderToFile("02_shop.png");

                SelectEditorTab(tabBar, "KoiDex");
                var pedDust = home.transform.Find("KoiSanctuaryContent/SelectedInfoPanel/MysteryPedestal/MagicDust")?.gameObject;
                var selFish = home.transform.Find("KoiSanctuaryContent/SelectedInfoPanel/MysteryPedestal/SelectedFish")?.gameObject;
                if (selFish != null) selFish.SetActive(true);
                if (pedDust != null) pedDust.SetActive(true);
                RenderToFile("07_sanctuary_rainbow.png");

                SelectEditorTab(tabBar, "Home");
                var popups = new (string file, UIView view)[]
                {
                    ("03_daily.png", router.GetComponentInChildren<DailyTaskPopup>(true)),
                    ("04_starter_pack.png", router.GetComponentInChildren<StarterPackPopup>(true)),
                    ("05_dragon_pass.png", router.GetComponentInChildren<DragonPassPopup>(true)),
                    ("06_spin.png", router.GetComponentInChildren<LuckySpinPopup>(true)),
                };
                foreach (var (file, view) in popups)
                {
                    if (view == null) continue;
                    view.gameObject.SetActive(true);
                    view.transform.SetAsLastSibling();
                    var cg = view.GetComponent<CanvasGroup>();
                    if (cg != null) cg.alpha = 1f;
                    RenderToFile(file);
                    view.gameObject.SetActive(false);
                }
            }
            finally
            {
                cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;
                if (rt != null) Object.DestroyImmediate(rt);
                if (tex != null) Object.DestroyImmediate(tex);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        [MenuItem("CarpFlow/Sync Data Config Assets + Patch LuckySpin Bonus Chest (In-Place)")]
        public static void SyncDataConfigsAndPatchLuckySpinBonusChest()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before syncing data configs.", "OK");
                return;
            }

            ConfigureV4Sprites();
            LoadSharedAssets();

            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (gameCfg == null)
            {
                Debug.LogError("[V4Builder] GameConfig.asset not found.");
                return;
            }

            var profileCfg = AssetDatabase.LoadAssetAtPath<ProfileConfig>(ProfileConfigPath);
            if (profileCfg == null)
            {
                profileCfg = ScriptableObject.CreateInstance<ProfileConfig>();
                profileCfg.PopulateDefaults();
                AssetDatabase.CreateAsset(profileCfg, ProfileConfigPath);
            }
            else if (profileCfg.avatars == null || profileCfg.avatars.Length == 0)
            {
                profileCfg.PopulateDefaults();
            }
            EditorUtility.SetDirty(profileCfg);

            var metaCfg = AssetDatabase.LoadAssetAtPath<MetaProgressionConfig>(MetaProgressionConfigPath);
            if (metaCfg == null)
            {
                metaCfg = ScriptableObject.CreateInstance<MetaProgressionConfig>();
                metaCfg.PopulateDefaults();
                AssetDatabase.CreateAsset(metaCfg, MetaProgressionConfigPath);
            }
            else if (metaCfg.chapterNames == null || metaCfg.chapterNames.Length == 0)
            {
                metaCfg.PopulateDefaults();
            }
            EditorUtility.SetDirty(metaCfg);

            gameCfg.profile = profileCfg;
            gameCfg.metaProgression = metaCfg;
            EditorUtility.SetDirty(gameCfg);

            var spinCfg = AssetDatabase.LoadAssetAtPath<LuckySpinConfig>(SpinConfigPath);
            if (spinCfg != null)
            {
                if (spinCfg.bonusChestSpinsRequired <= 0) spinCfg.bonusChestSpinsRequired = 6;
                spinCfg.bonusChestRepeatable = true;
                if (string.IsNullOrEmpty(spinCfg.bonusChestTitle)) spinCfg.bonusChestTitle = "LUCKY BONUS CHEST";
                if (spinCfg.v4GemBagMinAmount <= 0 || spinCfg.v4GemBagMinAmount > 25) spinCfg.v4GemBagMinAmount = 25;
                if (spinCfg.bonusChestRewards == null || spinCfg.bonusChestRewards.Length == 0)
                {
                    spinCfg.bonusChestRewards = new[]
                    {
                        new Reward(RewardType.Gems, 50, 37f),
                        new Reward(RewardType.Gems, 100, 14f),
                        new Reward(RewardType.DragonStorm, 1, 18f),
                        new Reward(RewardType.RainbowFish, 1, 14f),
                        new Reward(RewardType.Vortex, 1, 11f),
                        new Reward(RewardType.InfiniteHearts, 15, 6f),
                    };
                }
                EditorUtility.SetDirty(spinCfg);
            }

            var shopCfg = AssetDatabase.LoadAssetAtPath<ShopCatalog>(ShopCatalogPath);
            if (shopCfg != null) EditorUtility.SetDirty(shopCfg);

            var ecoCfg = AssetDatabase.LoadAssetAtPath<EconomyConfig>(EconomyConfigPath);
            if (ecoCfg != null) EditorUtility.SetDirty(ecoCfg);

            var fishCfg = AssetDatabase.LoadAssetAtPath<CarpFlow.Data.FishCollectionConfig>(FishCollectionConfigPath);
            if (fishCfg != null) EditorUtility.SetDirty(fishCfg);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // In-place patch Canvas/LuckySpinPopup/Panel/BonusChestBox/Chest (preserving MagicDust & manual edits)
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != V4MainPath)
            {
                scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
            var router = FindMainRouter(scene);
            var spinPopup = router != null ? router.GetComponentInChildren<LuckySpinPopup>(true) : null;
            if (spinPopup != null)
            {
                var chestBox = spinPopup.transform.Find("Panel/BonusChestBox") as RectTransform;
                var chestTr = chestBox != null ? chestBox.Find("Chest") as RectTransform : null;
                var chestGlow = chestBox != null ? chestBox.Find("ChestGlow")?.gameObject : null;
                if (chestTr != null)
                {
                    var chestImg = chestTr.GetComponent<Image>() ?? Get<Image>(chestTr.gameObject);
                    chestImg.raycastTarget = true;
                    chestImg.preserveAspect = true;
                    var chestBtn = Get<Button>(chestTr.gameObject);
                    chestBtn.targetGraphic = chestImg;
                    Get<UIButtonFx>(chestTr.gameObject);

                    var badgeRt = chestTr.Find("AlertBadge") as RectTransform;
                    if (badgeRt == null)
                    {
                        badgeRt = PlaceTopRight(Child(chestTr, "AlertBadge"), new Vector2(8f, 6f), new Vector2(36f, 36f));
                        Img(badgeRt, "Icons/v4_alert_badge_red.png", Color.white, false, true);
                        TextStretch(badgeRt, "Label", "!", 20f, Color.white, TextAlignmentOptions.Center, false);
                    }
                    badgeRt.SetAsLastSibling();
                    badgeRt.gameObject.SetActive(false);

                    var lso = new SerializedObject(spinPopup);
                    SetProp(lso, "bonusChestButton", chestBtn);
                    SetProp(lso, "bonusChestIcon", chestImg);
                    SetProp(lso, "bonusChestReadyGlow", chestGlow);
                    SetProp(lso, "bonusChestAlertBadge", badgeRt.gameObject);
                    SetProp(lso, "bonusChestClosedSprite", Spr("Icons/v4_chest_gold.png"));
                    SetProp(lso, "bonusChestOpenSprite", null);
                    lso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(spinPopup);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Synced Data config assets & patched LuckySpin Bonus Chest cleanly!");
        }

        public static string VerifyBonusChestAndDataConfigs(string outputPath)
        {
            var sb = new System.Text.StringBuilder();
            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var spinCfg = AssetDatabase.LoadAssetAtPath<LuckySpinConfig>(SpinConfigPath);
            var shopCfg = AssetDatabase.LoadAssetAtPath<ShopCatalog>(ShopCatalogPath);
            var ecoCfg = AssetDatabase.LoadAssetAtPath<EconomyConfig>(EconomyConfigPath);
            var fishCfg = AssetDatabase.LoadAssetAtPath<CarpFlow.Data.FishCollectionConfig>(FishCollectionConfigPath);
            var profileCfg = AssetDatabase.LoadAssetAtPath<ProfileConfig>(ProfileConfigPath);
            var metaCfg = AssetDatabase.LoadAssetAtPath<MetaProgressionConfig>(MetaProgressionConfigPath);
            var locDb = AssetDatabase.LoadAssetAtPath<CarpFlow.Localization.LocalizationDatabase>("Assets/CarpFlow/Resources/Localization/LocalizationDatabase.asset");

            if (gameCfg == null) throw new System.InvalidOperationException("GameConfig.asset missing");
            if (gameCfg.luckySpin != spinCfg || spinCfg == null) throw new System.InvalidOperationException("GameConfig.luckySpin mismatch");
            if (gameCfg.shop != shopCfg || shopCfg == null) throw new System.InvalidOperationException("GameConfig.shop mismatch");
            if (gameCfg.economy != ecoCfg || ecoCfg == null) throw new System.InvalidOperationException("GameConfig.economy mismatch");
            if (gameCfg.fishCollection != fishCfg || fishCfg == null) throw new System.InvalidOperationException("GameConfig.fishCollection mismatch");
            if (gameCfg.profile != profileCfg || profileCfg == null) throw new System.InvalidOperationException("GameConfig.profile mismatch");
            if (gameCfg.metaProgression != metaCfg || metaCfg == null) throw new System.InvalidOperationException("GameConfig.metaProgression mismatch");
            if (locDb == null) throw new System.InvalidOperationException("LocalizationDatabase.asset missing");

            if (profileCfg.avatars == null || profileCfg.avatars.Length != 8)
                throw new System.InvalidOperationException("Expected ProfileConfig.avatars.Length == 8, got " + (profileCfg.avatars?.Length ?? -1));
            if (metaCfg.levelsPerChapter != 15)
                throw new System.InvalidOperationException("Expected MetaProgressionConfig.levelsPerChapter == 15, got " + metaCfg.levelsPerChapter);
            if (spinCfg.bonusChestSpinsRequired != 6)
                throw new System.InvalidOperationException("Expected LuckySpinConfig.bonusChestSpinsRequired == 6, got " + spinCfg.bonusChestSpinsRequired);
            if (spinCfg.bonusChestRewards == null || spinCfg.bonusChestRewards.Length != 6)
                throw new System.InvalidOperationException("Expected LuckySpinConfig.bonusChestRewards.Length == 6, got " + (spinCfg.bonusChestRewards?.Length ?? -1));

            sb.AppendLine("[PASS] Config links & counts verified (Profile avatars=8, LevelsPerChapter=15, BonusSpins=6, BonusRewards=6).");

            var clones = new System.Collections.Generic.List<UnityEngine.Object>();
            T Track<T>(T src) where T : UnityEngine.Object
            {
                if (src == null) return null;
                var c = Object.Instantiate(src);
                c.hideFlags = HideFlags.HideAndDontSave;
                clones.Add(c);
                return c;
            }

            var prevConfig = GameServices.Config;
            var prevSave = Services.Get<SaveService>();
            var prevEco = Services.Get<EconomyService>();
            var prevSpin = Services.Get<LuckySpinService>();
            var cfgProp = typeof(GameServices).GetProperty("Config", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var saveDataProp = typeof(SaveService).GetProperty("Data", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

            RenderTexture rt = null;
            Texture2D tex = null;
            Camera cam = null;
            RenderTexture prevRt = null;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                // 1. In-memory LuckySpinService + Bonus Chest test (never touches PlayerData.asset)
                var memData = ScriptableObject.CreateInstance<PlayerData>();
                memData.hideFlags = HideFlags.HideAndDontSave;
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                clones.Add(memData);

                var testSave = new SaveService();
                saveDataProp.SetValue(testSave, memData, null);
                testSave.ResetAll(500);

                var spinCfgCopy = Track(spinCfg);
                spinCfgCopy.freeSpinsPerDay = 2;
                spinCfgCopy.adSpinsPerDay = 2;
                spinCfgCopy.gemSpinsPerDay = 2;
                spinCfgCopy.gemSpinCost = 50;
                spinCfgCopy.bonusChestSpinsRequired = 6;
                spinCfgCopy.bonusChestRepeatable = true;

                var testGameCfg = Track(gameCfg);
                testGameCfg.luckySpin = spinCfgCopy;
                cfgProp.SetValue(null, testGameCfg, null);

                var testEco = new EconomyService(testSave);
                var testSpin = new LuckySpinService(testSave, spinCfgCopy, testEco);

                Services.Register(testSave);
                Services.Register<EconomyService>(testEco);
                Services.Register<CarpFlow.EconomyService>(testEco);
                Services.Register(testSpin);

                var trySpinMethod = typeof(LuckySpinService).GetMethod("TrySpin", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (trySpinMethod == null) throw new System.InvalidOperationException("LuckySpinService.TrySpin not found");
                var parms = trySpinMethod.GetParameters();
                if (parms.Length < 1 || !parms[0].ParameterType.IsEnum)
                    throw new System.InvalidOperationException("Unexpected TrySpin signature: " + trySpinMethod);

                var enumVals = System.Enum.GetValues(parms[0].ParameterType);
                int spinCount = 0;
                foreach (var modeVal in enumVals)
                {
                    for (int s = 0; s < 2; s++)
                    {
                        var args = new object[parms.Length];
                        args[0] = modeVal;
                        bool ok = (bool)trySpinMethod.Invoke(testSpin, args);
                        if (!ok)
                            throw new System.InvalidOperationException($"TrySpin({modeVal}) failed on spin #{spinCount + 1}");
                        spinCount++;
                    }
                }

                if (spinCount != 6 || testSpin.BonusChestProgress != 6 || !testSpin.CanClaimBonusChest || !testSpin.HasActionable)
                    throw new System.InvalidOperationException(
                        $"Expected 6/6 ready state; spins={spinCount}, prog={testSpin.BonusChestProgress}, canClaim={testSpin.CanClaimBonusChest}, actionable={testSpin.HasActionable}");

                var preview = testSpin.BuildBonusChestPreview();
                int previewCount = 0;
                float probSum = 0f;
                System.Collections.IEnumerable previewItems = preview as System.Collections.IEnumerable;
                if (previewItems == null)
                {
                    foreach (var f in preview.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                    {
                        if (typeof(System.Collections.IEnumerable).IsAssignableFrom(f.FieldType) && f.FieldType != typeof(string))
                        {
                            previewItems = f.GetValue(preview) as System.Collections.IEnumerable;
                            if (previewItems != null) break;
                        }
                    }
                }
                if (previewItems == null)
                    throw new System.InvalidOperationException("Could not enumerate drops on BuildBonusChestPreview() of type " + preview.GetType());

                foreach (var entry in previewItems)
                {
                    previewCount++;
                    var chanceField = entry.GetType().GetField("chance") ?? entry.GetType().GetField("dropChance") ?? entry.GetType().GetField("weight");
                    if (chanceField != null) probSum += System.Convert.ToSingle(chanceField.GetValue(entry));
                    else
                    {
                        var p = entry.GetType().GetProperty("chance") ?? entry.GetType().GetProperty("Chance") ?? entry.GetType().GetProperty("DropChance");
                        if (p != null) probSum += System.Convert.ToSingle(p.GetValue(entry, null));
                    }
                }
                if (previewCount != 6 || (Mathf.Abs(probSum - 100f) > 0.01f && Mathf.Abs(probSum - 1f) > 0.01f))
                    throw new System.InvalidOperationException($"BonusChestPreview invalid: count={previewCount}, probSum={probSum}");

                sb.AppendLine($"[PASS] 6 spins simulated (Free/Ad/Gems x2): BonusChestProgress={testSpin.BonusChestProgress}/{testSpin.BonusChestRequired}, CanClaim={testSpin.CanClaimBonusChest}, PreviewCount={previewCount}, ProbSum={probSum:F4}");

                // 2. Scene check & Visual capture at 6/6 ready-to-claim state
                var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(scene);
                var spinPopup = router != null ? router.GetComponentInChildren<LuckySpinPopup>(true) : null;
                if (spinPopup == null) throw new System.InvalidOperationException("LuckySpinPopup not found in CarpFlow_Main_V4.unity");

                var chestTr = spinPopup.transform.Find("Panel/BonusChestBox/Chest");
                var magicDustTr = chestTr != null ? chestTr.Find("MagicDust") : null;
                var alertBadgeTr = chestTr != null ? chestTr.Find("AlertBadge") : null;
                var chestBtn = chestTr != null ? chestTr.GetComponent<Button>() : null;
                if (chestTr == null || magicDustTr == null || alertBadgeTr == null || chestBtn == null)
                    throw new System.InvalidOperationException($"BonusChest UI hierarchy missing: chest={chestTr != null}, magicDust={magicDustTr != null}, badge={alertBadgeTr != null}, btn={chestBtn != null}");

                var lso = new SerializedObject(spinPopup);
                if (lso.FindProperty("bonusChestButton").objectReferenceValue != chestBtn)
                    throw new System.InvalidOperationException("LuckySpinPopup.bonusChestButton not wired to BonusChestBox/Chest Button");

                // Hide unrelated active popups/screens temporarily and show LuckySpinPopup
                for (int i = 0; i < router.transform.childCount; i++)
                {
                    var ch = router.transform.GetChild(i).gameObject;
                    if (ch != spinPopup.gameObject && !spinPopup.transform.IsChildOf(ch.transform))
                        ch.SetActive(false);
                }
                spinPopup.gameObject.SetActive(true);
                spinPopup.transform.SetAsLastSibling();
                var cg = spinPopup.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f;

                var popupFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                var popupType = typeof(LuckySpinPopup);
                popupType.GetField("_spinService", popupFlags)?.SetValue(spinPopup, testSpin);
                popupType.GetMethod("AutoWireBonusChest", popupFlags)?.Invoke(spinPopup, null);
                popupType.GetMethod("FillSegments", popupFlags)?.Invoke(spinPopup, null);
                popupType.GetMethod("RefreshUI", popupFlags)?.Invoke(spinPopup, null);

                if (!alertBadgeTr.gameObject.activeSelf)
                    throw new System.InvalidOperationException("Expected BonusChest AlertBadge to be active at 6/6 ready state!");

                foreach (var ps in magicDustTr.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.Simulate(0.6f, true, true);
                }

                var canvas = router.GetComponentInParent<Canvas>();
                cam = Camera.main ?? Object.FindFirstObjectByType<Camera>();
                if (canvas != null && cam != null)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = cam;
                    Canvas.ForceUpdateCanvases();
                }

                if (!string.IsNullOrEmpty(outputPath) && cam != null)
                {
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outputPath));
                    rt = new RenderTexture(1080, 1920, 24);
                    tex = new Texture2D(1080, 1920, TextureFormat.RGBA32, false);
                    prevRt = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1080, 1920), 0, 0);
                    tex.Apply();
                    System.IO.File.WriteAllBytes(outputPath, tex.EncodeToPNG());
                    sb.AppendLine("[PASS] Captured LuckySpinPopup (6/6 Ready + AlertBadge + MagicDust) -> " + outputPath);
                }

                // 3. Claim tests (repeatable vs non-repeatable)
                bool claimOk = testSpin.TryClaimBonusChest(out var claimedReward);
                if (!claimOk || claimedReward.amount <= 0)
                    throw new System.InvalidOperationException(
                        $"Repeatable TryClaimBonusChest failed: claimOk={claimOk}, type={claimedReward.type}, amount={claimedReward.amount}, prog={testSpin.BonusChestProgress}, req={testSpin.BonusChestRequired}, claimedToday={testSpin.BonusChestClaimedToday}, canClaim={testSpin.CanClaimBonusChest}, rewardsLen={spinCfgCopy.bonusChestRewards?.Length ?? -1}");
                if (testSpin.BonusChestProgress != 0 || testSpin.BonusChestClaimedToday || testSpin.CanClaimBonusChest)
                    throw new System.InvalidOperationException($"Expected reset after repeatable claim: prog={testSpin.BonusChestProgress}, claimedToday={testSpin.BonusChestClaimedToday}, canClaim={testSpin.CanClaimBonusChest}");

                spinCfgCopy.bonusChestRepeatable = false;
                spinCfgCopy.freeSpinsPerDay = 8;
                for (int i = 0; i < 6; i++)
                {
                    var args = new object[parms.Length];
                    args[0] = enumVals.GetValue(0); // Free
                    if (!(bool)trySpinMethod.Invoke(testSpin, args))
                        throw new System.InvalidOperationException("Non-repeatable setup spin failed at " + i);
                }
                if (!testSpin.CanClaimBonusChest || !testSpin.TryClaimBonusChest(out _))
                    throw new System.InvalidOperationException("Non-repeatable first TryClaimBonusChest failed");
                if (!testSpin.BonusChestClaimedToday || testSpin.CanClaimBonusChest || testSpin.TryClaimBonusChest(out _))
                    throw new System.InvalidOperationException("Non-repeatable second claim should be blocked");

                sb.AppendLine($"[PASS] Claim tests passed (repeatable reset + non-repeatable daily lock; reward={claimedReward.type}:{claimedReward.amount}).");

                // 4. VaultDataHydrator round-trip test for all migrated configs
                gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
                spinCfg = AssetDatabase.LoadAssetAtPath<LuckySpinConfig>(SpinConfigPath);
                shopCfg = AssetDatabase.LoadAssetAtPath<ShopCatalog>(ShopCatalogPath);
                ecoCfg = AssetDatabase.LoadAssetAtPath<EconomyConfig>(EconomyConfigPath);
                fishCfg = AssetDatabase.LoadAssetAtPath<CarpFlow.Data.FishCollectionConfig>(FishCollectionConfigPath);
                profileCfg = AssetDatabase.LoadAssetAtPath<ProfileConfig>(ProfileConfigPath);
                metaCfg = AssetDatabase.LoadAssetAtPath<MetaProgressionConfig>(MetaProgressionConfigPath);
                locDb = AssetDatabase.LoadAssetAtPath<CarpFlow.Localization.LocalizationDatabase>("Assets/CarpFlow/Resources/Localization/LocalizationDatabase.asset");

                var vGame = Track(gameCfg);
                vGame.palette = Track(gameCfg.palette);
                vGame.economy = Track(ecoCfg);
                vGame.shop = Track(shopCfg);
                vGame.luckySpin = Track(spinCfg);
                vGame.dailyTasks = Track(gameCfg.dailyTasks);
                vGame.boosters = Track(gameCfg.boosters);
                vGame.fishCollection = Track(fishCfg);
                vGame.profile = Track(profileCfg);
                vGame.metaProgression = Track(metaCfg);

                LevelDatabase CloneLevelDbLocal(LevelDatabase srcDb)
                {
                    if (srcDb == null) return null;
                    var dbCopy = Track(srcDb);
                    if (srcDb.levels != null)
                    {
                        dbCopy.levels = new System.Collections.Generic.List<CarpFlow.LevelDefinition>(srcDb.levels.Count);
                        for (int i = 0; i < srcDb.levels.Count; i++)
                        {
                            dbCopy.levels.Add(srcDb.levels[i] != null ? Track(srcDb.levels[i]) : null);
                        }
                    }
                    return dbCopy;
                }

                vGame.levels = CloneLevelDbLocal(gameCfg.levels);
                if (gameCfg.levelCurves != null)
                {
                    var curvesCopy = new System.Collections.Generic.List<LevelCurve>(gameCfg.levelCurves.Count);
                    for (int i = 0; i < gameCfg.levelCurves.Count; i++)
                    {
                        var srcCurve = gameCfg.levelCurves[i];
                        if (srcCurve == null) continue;
                        curvesCopy.Add(new LevelCurve
                        {
                            id = srcCurve.id,
                            database = CloneLevelDbLocal(srcCurve.database)
                        });
                    }
                    vGame.levelCurves = curvesCopy;
                }
                var vLoc = Track(locDb);

                byte[] vaultBytes = CarpFlow.Internal.VaultDataHydrator.PackToEncryptedVault(vGame, vLoc, 0x4F29A7C3u);

                // Wipe migrated fields before hydrating
                vGame.luckySpin.bonusChestSpinsRequired = 0;
                vGame.luckySpin.bonusChestRewards = System.Array.Empty<Reward>();
                vGame.luckySpin.v4GemBagMinAmount = 0;
                vGame.shop.starterPackGems = 0;
                vGame.shop.dragonPassMaxHeartsBonus = 0;
                vGame.economy.maxHearts = 0;
                vGame.fishCollection.maxBlessingSteps = 0;
                vGame.fishCollection.maxTotalGemBonusPercent = 0;
                vGame.profile.avatars = System.Array.Empty<ProfileConfig.AvatarEntry>();
                vGame.profile.maxNameLength = 0;
                vGame.metaProgression.levelsPerChapter = 0;
                vGame.metaProgression.leagueTopCount = 0;
                vGame.metaProgression.globalTopCount = 0;
                vGame.metaProgression.challengeChestRewardGems = 0;

                if (!CarpFlow.Internal.VaultDataHydrator.TryHydrateFromEncryptedBytes(vaultBytes, vGame, vLoc, out _, out _))
                    throw new System.InvalidOperationException("VaultDataHydrator.TryHydrateFromEncryptedBytes returned false");

                if (vGame.luckySpin.bonusChestSpinsRequired != spinCfg.bonusChestSpinsRequired ||
                    vGame.luckySpin.bonusChestRewards.Length != spinCfg.bonusChestRewards.Length ||
                    vGame.luckySpin.v4GemBagMinAmount != spinCfg.v4GemBagMinAmount ||
                    vGame.shop.starterPackGems != shopCfg.starterPackGems ||
                    vGame.shop.dragonPassMaxHeartsBonus != shopCfg.dragonPassMaxHeartsBonus ||
                    vGame.economy.maxHearts != ecoCfg.maxHearts ||
                    vGame.fishCollection.maxBlessingSteps != fishCfg.maxBlessingSteps ||
                    vGame.fishCollection.maxTotalGemBonusPercent != fishCfg.maxTotalGemBonusPercent ||
                    vGame.profile.avatars.Length != profileCfg.avatars.Length ||
                    vGame.profile.maxNameLength != profileCfg.maxNameLength ||
                    vGame.metaProgression.levelsPerChapter != metaCfg.levelsPerChapter ||
                    vGame.metaProgression.leagueTopCount != metaCfg.leagueTopCount ||
                    vGame.metaProgression.globalTopCount != metaCfg.globalTopCount ||
                    vGame.metaProgression.challengeChestRewardGems != metaCfg.challengeChestRewardGems)
                {
                    throw new System.InvalidOperationException("VaultDataHydrator round-trip mismatch on migrated config fields!");
                }

                sb.AppendLine("[PASS] VaultDataHydrator round-trip verified across LuckySpin, Shop, Economy, FishCollection, Profile, and MetaProgression.");
                return sb.ToString();
            }
            finally
            {
                if (cam != null) cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;
                if (rt != null) Object.DestroyImmediate(rt);
                if (tex != null) Object.DestroyImmediate(tex);

                cfgProp?.SetValue(null, prevConfig, null);
                if (prevSave != null) Services.Register(prevSave); else Services.Unregister<SaveService>();
                if (prevEco != null) { Services.Register<EconomyService>(prevEco); Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { Services.Unregister<EconomyService>(); Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevSpin != null) Services.Register(prevSpin); else Services.Unregister<LuckySpinService>();

                for (int i = clones.Count - 1; i >= 0; i--)
                {
                    if (clones[i] != null) Object.DestroyImmediate(clones[i]);
                }

                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        [MenuItem("CarpFlow/Fix Shop Booster MagicDust & Sanctuary Rainbow Icon (In-Place)")]
        public static void FixShopBoosterMagicDustAndSanctuaryRainbowIcon()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before patching scene.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != V4MainPath)
            {
                scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] MainRouter not found in CarpFlow_Main_V4.unity");
                return;
            }

            var root = router.transform;

            // 1. Remove MagicDust from Shop Booster_1
            var shopBoosterDust = root.Find("HomeScreen/ShopContent/Scroll/Viewport/Content/BoosterRow/Booster_1/MagicDust");
            if (shopBoosterDust != null)
            {
                Object.DestroyImmediate(shopBoosterDust.gameObject);
            }

            // 2. Replace Sanctuary RainbowArt sprite & material with icon_fish + KoiTintUI_Rainbow
            var fishSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/icon_fish.png");
            var rainbowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/CarpFlow/Shaders/KoiTintUI_Rainbow.mat");
            if (fishSpr == null || rainbowMat == null)
            {
                Debug.LogError($"[V4Builder] Missing icon_fish or KoiTintUI_Rainbow asset: spr={fishSpr != null}, mat={rainbowMat != null}");
                return;
            }

            var gridContent = root.Find("HomeScreen/KoiSanctuaryContent/GridScroll/Viewport/GridContent");
            if (gridContent != null)
            {
                for (int i = 0; i < gridContent.childCount; i++)
                {
                    var card = gridContent.GetChild(i);
                    var rb = card.Find("RainbowArt") as RectTransform;
                    if (rb == null) continue;
                    var img = rb.GetComponent<Image>();
                    if (img != null)
                    {
                        img.sprite = fishSpr;
                        img.material = rainbowMat;
                        img.color = Color.white;
                        img.preserveAspect = true;
                        EditorUtility.SetDirty(img);
                    }
                    rb.sizeDelta = new Vector2(120f, 120f);
                    EditorUtility.SetDirty(rb);
                }
            }

            var ks = root.GetComponentInChildren<KoiSanctuaryTabView>(true);
            if (ks != null)
            {
                var so = new SerializedObject(ks);
                SetProp(so, "rainbowKoiSprite", fishSpr);
                SetProp(so, "rainbowKoiMaterial", rainbowMat);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ks);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4Builder] Removed Shop Booster_1 MagicDust and updated Sanctuary RainbowArt to icon_fish + KoiTintUI_Rainbow.");
        }

        public static string VerifyShopBoosterAndSanctuaryRainbow(string sanctuaryOut, string shopOut)
        {
            var sb = new System.Text.StringBuilder();
            var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            if (scene.isDirty)
                throw new System.InvalidOperationException("Expected CarpFlow_Main_V4.unity to be clean (isDirty=false) after save.");

            var router = FindMainRouter(scene);
            if (router == null) throw new System.InvalidOperationException("MainRouter missing");
            var root = router.transform;

            if (root.Find("HomeScreen/ShopContent/Scroll/Viewport/Content/BoosterRow/Booster_1/MagicDust") != null)
                throw new System.InvalidOperationException("Shop Booster_1 still has MagicDust!");
            sb.AppendLine("[PASS] HomeScreen/ShopContent/.../BoosterRow/Booster_1/MagicDust is null.");

            var gridContent = root.Find("HomeScreen/KoiSanctuaryContent/GridScroll/Viewport/GridContent");
            if (gridContent == null) throw new System.InvalidOperationException("GridContent missing");

            int checkedRainbowArts = 0;
            for (int i = 0; i < gridContent.childCount; i++)
            {
                var card = gridContent.GetChild(i);
                var rb = card.Find("RainbowArt");
                if (rb == null) continue;
                var img = rb.GetComponent<Image>();
                if (img == null || img.sprite == null || img.sprite.name != "icon_fish")
                    throw new System.InvalidOperationException($"{card.name}/RainbowArt sprite mismatch: {img?.sprite?.name}");
                if (img.material == null || img.material.name != "KoiTintUI_Rainbow")
                    throw new System.InvalidOperationException($"{card.name}/RainbowArt material mismatch: {img?.material?.name}");
                if (rb.Find("MagicDust") == null)
                    throw new System.InvalidOperationException($"{card.name}/RainbowArt missing MagicDust child!");
                checkedRainbowArts++;
            }
            if (checkedRainbowArts < 1)
                throw new System.InvalidOperationException($"Expected at least CardTemplate/RainbowArt checked, got {checkedRainbowArts}");
            sb.AppendLine($"[PASS] Verified {checkedRainbowArts} RainbowArt entries (CardTemplate + KoiCards) use icon_fish + KoiTintUI_Rainbow + MagicDust.");

            var clones = new System.Collections.Generic.List<UnityEngine.Object>();
            T Track<T>(T src) where T : UnityEngine.Object
            {
                if (src == null) return null;
                var c = Object.Instantiate(src);
                c.hideFlags = HideFlags.HideAndDontSave;
                clones.Add(c);
                return c;
            }

            var prevConfig = GameServices.Config;
            var prevSave = Services.Get<SaveService>();
            var prevEco = Services.Get<EconomyService>();
            var prevFish = Services.Get<FishCollectionService>();
            var prevShop = Services.Get<ShopService>();
            var prevAds = Services.Get<AdService>();
            var cfgProp = typeof(GameServices).GetProperty("Config", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var saveDataProp = typeof(SaveService).GetProperty("Data", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

            try
            {
                var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
                var testCfg = Track(gameCfg);
                testCfg.economy = Track(gameCfg.economy);
                testCfg.shop = Track(gameCfg.shop);
                testCfg.luckySpin = Track(gameCfg.luckySpin);
                testCfg.fishCollection = Track(gameCfg.fishCollection);
                testCfg.palette = Track(gameCfg.palette);
                cfgProp.SetValue(null, testCfg, null);

                var memData = ScriptableObject.CreateInstance<PlayerData>();
                memData.hideFlags = HideFlags.HideAndDontSave;
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                clones.Add(memData);

                var testSave = new SaveService();
                saveDataProp.SetValue(testSave, memData, null);
                testSave.ResetAll(500);
                memData.level = 100;
                memData.rareFishExpiryUtcTicks.Add(System.DateTime.UtcNow.AddDays(2).Ticks);
                memData.rareRainbowFish = 1;
                if (memData.fishGrafted != null && memData.fishGrafted.Length > 28) memData.fishGrafted[28] = true;
                if (memData.fishClaimed != null && memData.fishClaimed.Length > 28) memData.fishClaimed[28] = false;
                testSave.CommitAuthorizedMutation();

                var testEco = new EconomyService(testSave);
                var testAds = new AdService(testSave);
                var testFish = new FishCollectionService(testSave, testCfg.fishCollection, testEco);
                var testShop = new ShopService(testSave, testCfg.shop, testEco, testAds);

                Services.Register(testSave);
                Services.Register<EconomyService>(testEco);
                Services.Register<CarpFlow.EconomyService>(testEco);
                Services.Register(testAds);
                Services.Register(testFish);
                Services.Register(testShop);

                var mainCanvas = router.GetComponentInParent<Canvas>();
                var cam = Camera.main ?? Object.FindFirstObjectByType<Camera>();
                if (mainCanvas != null && cam != null)
                {
                    mainCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                    mainCanvas.worldCamera = cam;
                }

                // Hide popups, show HomeScreen
                for (int i = 0; i < root.childCount; i++)
                {
                    var ch = root.GetChild(i).gameObject;
                    ch.SetActive(ch.name == "HomeScreen");
                }
                var home = root.Find("HomeScreen");
                if (home != null)
                {
                    for (int i = 0; i < home.childCount; i++)
                    {
                        var hc = home.GetChild(i).gameObject;
                        if (hc.name == "KoiSanctuaryContent" || hc.name == "ShopContent" || hc.name == "HomeContent" || hc.name == "MapContent" || hc.name == "LeagueContent" || hc.name == "DragonLeagueContent")
                            hc.SetActive(false);
                    }
                }

                // 1) Sanctuary screenshot
                var ksTr = root.Find("HomeScreen/KoiSanctuaryContent");
                if (ksTr != null)
                {
                    ksTr.gameObject.SetActive(true);
                    var ks = ksTr.GetComponent<KoiSanctuaryTabView>();
                    ks.Refresh();

                    Transform FindRainbowCard()
                    {
                        for (int i = 0; i < gridContent.childCount; i++)
                        {
                            var c = gridContent.GetChild(i);
                            if (!c.gameObject.activeSelf) continue;
                            var t = c.Find("Title")?.GetComponent<TMP_Text>()?.text;
                            if (t == "Rainbow") return c;
                        }
                        return null;
                    }

                    var rbCard = FindRainbowCard();
                    if (rbCard == null)
                    {
                        typeof(KoiSanctuaryTabView).GetMethod("SetCategory", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.Invoke(ks, new object[] { true });
                        rbCard = FindRainbowCard();
                    }
                    if (rbCard == null) throw new System.InvalidOperationException("Rainbow card not found in active Sanctuary grid");
                    var rbArt = rbCard.Find("RainbowArt");
                    var rbArtImg = rbArt != null ? rbArt.GetComponent<Image>() : null;
                    if (rbArt == null || !rbArt.gameObject.activeSelf || rbArtImg?.sprite?.name != "icon_fish" || rbArtImg?.material?.name != "KoiTintUI_Rainbow")
                        throw new System.InvalidOperationException($"Spawned Rainbow card art mismatch: active={rbArt?.gameObject.activeSelf}, spr={rbArtImg?.sprite?.name}, mat={rbArtImg?.material?.name}");

                    var gridScroll = ksTr.Find("GridScroll")?.GetComponent<ScrollRect>();
                    if (gridScroll != null) gridScroll.verticalNormalizedPosition = 0f;
                    Canvas.ForceUpdateCanvases();
                    foreach (var ps in rbArt.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ps.Simulate(0.6f, true, true);
                    }
                    if (!string.IsNullOrEmpty(sanctuaryOut))
                    {
                        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(sanctuaryOut));
                        CaptureCanvas(mainCanvas, sanctuaryOut, uiOnly: true);
                        sb.AppendLine("[PASS] Captured Sanctuary Rainbow card -> " + sanctuaryOut);
                    }
                    ksTr.gameObject.SetActive(false);
                }

                // 2) Shop Booster screenshot
                var shopTr = root.Find("HomeScreen/ShopContent");
                if (shopTr != null)
                {
                    shopTr.gameObject.SetActive(true);
                    var sv = shopTr.GetComponent<ShopView>();
                    sv?.Refresh();
                    var scroll = shopTr.Find("Scroll")?.GetComponent<ScrollRect>();
                    if (scroll != null) scroll.verticalNormalizedPosition = 0f;
                    Canvas.ForceUpdateCanvases();
                    if (!string.IsNullOrEmpty(shopOut))
                    {
                        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(shopOut));
                        CaptureCanvas(mainCanvas, shopOut, uiOnly: true);
                        sb.AppendLine("[PASS] Captured Shop BoosterRow -> " + shopOut);
                    }
                    shopTr.gameObject.SetActive(false);
                }

                return sb.ToString();
            }
            finally
            {
                cfgProp?.SetValue(null, prevConfig, null);
                if (prevSave != null) Services.Register(prevSave); else Services.Unregister<SaveService>();
                if (prevEco != null) { Services.Register<EconomyService>(prevEco); Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { Services.Unregister<EconomyService>(); Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevAds != null) Services.Register(prevAds); else Services.Unregister<AdService>();
                if (prevFish != null) Services.Register(prevFish); else Services.Unregister<FishCollectionService>();
                if (prevShop != null) Services.Register(prevShop); else Services.Unregister<ShopService>();

                for (int i = clones.Count - 1; i >= 0; i--)
                {
                    if (clones[i] != null) Object.DestroyImmediate(clones[i]);
                }

                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }

        public static string VerifyDragonRibbonGeometry(string outputPath)
        {
            var sb = new System.Text.StringBuilder();
            var prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CarpFlow/Prefabs/Dragon.prefab");
            var dragonMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/CarpFlow/Shaders/DragonTint.mat");
            var dragonTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/CarpFlow/Art/Gameplay/Dragon.png");
            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var palette = gameCfg != null ? gameCfg.palette : null;
            if (prefabGo == null || dragonMat == null || dragonTex == null)
                throw new System.InvalidOperationException($"Missing dragon assets: prefab={prefabGo != null}, mat={dragonMat != null}, tex={dragonTex != null}");

            var prefabCfg = prefabGo.GetComponent<CarpFlow.Gameplay.DragonAscensionConfig>();
            if (prefabCfg == null)
                throw new System.InvalidOperationException("Dragon.prefab missing DragonAscensionConfig");

            var tempObjects = new System.Collections.Generic.List<UnityEngine.Object>();
            RenderTexture rt = null;
            Texture2D tex = null;

            try
            {
                var hostGo = new GameObject("__TempDragonRibbonVerify");
                hostGo.hideFlags = HideFlags.HideAndDontSave;
                tempObjects.Add(hostGo);

                var gateView = hostGo.AddComponent<CarpFlow.Gameplay.GateView>();
                var gvType = typeof(CarpFlow.Gameplay.GateView);
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;

                gvType.GetField("ascendingDragonPrefab", flags)?.SetValue(gateView, prefabGo);
                gvType.GetField("_palette", flags)?.SetValue(gateView, palette);
                gvType.GetField("_cachedDragonMat", flags)?.SetValue(gateView, dragonMat);
                gvType.GetField("_cachedDragonTex", flags)?.SetValue(gateView, dragonTex);

                var testCfgHolder = new GameObject("__TempDragonCfg");
                testCfgHolder.hideFlags = HideFlags.HideAndDontSave;
                tempObjects.Add(testCfgHolder);
                var testCfg = testCfgHolder.AddComponent<CarpFlow.Gameplay.DragonAscensionConfig>();
                // Copy serialized config from Dragon.prefab
                testCfg.totalDuration = prefabCfg.totalDuration;
                testCfg.coilPhaseRatio = prefabCfg.coilPhaseRatio;
                testCfg.hoverPhaseRatio = prefabCfg.hoverPhaseRatio;
                testCfg.coilDecelPower = prefabCfg.coilDecelPower;
                testCfg.hoverCreepDistance = prefabCfg.hoverCreepDistance;
                testCfg.launchAccelPower = prefabCfg.launchAccelPower;
                testCfg.chargeCoilCompression = prefabCfg.chargeCoilCompression;
                testCfg.chargeGlowIntensity = prefabCfg.chargeGlowIntensity;
                testCfg.dragonLength = prefabCfg.dragonLength;
                testCfg.dragonWidthRatio = prefabCfg.dragonWidthRatio;
                testCfg.emergeStartWidthScale = prefabCfg.emergeStartWidthScale;
                testCfg.coilLoopRadius = prefabCfg.coilLoopRadius;
                testCfg.skyTargetHeight = prefabCfg.skyTargetHeight;
                testCfg.waveFrequency = prefabCfg.waveFrequency;
                testCfg.waveSpeed = prefabCfg.waveSpeed;
                testCfg.waveAmplitudeMultiplier = prefabCfg.waveAmplitudeMultiplier;
                testCfg.hoverWaveSpeedMultiplier = prefabCfg.hoverWaveSpeedMultiplier;
                testCfg.launchWaveSpeedMultiplier = prefabCfg.launchWaveSpeedMultiplier;
                testCfg.useCustomDistanceCurve = prefabCfg.useCustomDistanceCurve;
                testCfg.customDistanceCurve = prefabCfg.customDistanceCurve;
                gvType.GetField("dragonConfig", flags)?.SetValue(gateView, testCfg);

                var spawnMethod = gvType.GetMethod("SpawnAscension", flags);
                var updateMethod = gvType.GetMethod("UpdateRibbonMesh", flags);
                var poolField = gvType.GetField("_dragonPool", flags);
                if (spawnMethod == null || updateMethod == null || poolField == null)
                    throw new System.InvalidOperationException("Missing expected GateView internals for verification");

                var poolObj = poolField.GetValue(gateView);
                var poolDequeue = poolObj.GetType().GetMethod("Dequeue");
                var poolCountProp = poolObj.GetType().GetProperty("Count");

                float baseHalfWidth = (testCfg.dragonLength * testCfg.dragonWidthRatio * (0.50f / 0.87f)) * 0.5f;
                float expectedMinEmergWidth = 2f * baseHalfWidth * testCfg.emergeStartWidthScale;
                float expectedFullWidth = 2f * baseHalfWidth;

                int totalQuads = 0;
                int invertedQuads = 0;
                float globalMinWidthRatio = float.MaxValue;
                float globalMaxOrthoDot = 0f;
                float globalMaxSegRatio = 0f;

                var previewMeshes = new System.Collections.Generic.List<(Mesh mesh, MaterialPropertyBlock mpb, Vector3 rootOffset)>();

                string[] patternNames = { "HaloCoil360", "FigureEightInfinity", "CorkscrewSkyBlitz", "LowPondSwoopAscent" };
                KoiColor[] sampleColors =
                {
                    new KoiColor { a = 0, b = 1 },
                    new KoiColor { a = 1, b = 2 },
                    new KoiColor { a = 3, b = 4 },
                    new KoiColor { a = 5, b = 6 },
                };

                for (int p = 0; p < 4; p++)
                {
                    testCfg.allowHaloCoil360 = (p == 0);
                    testCfg.allowFigureEight = (p == 1);
                    testCfg.allowCorkscrewBlitz = (p == 2);
                    testCfg.allowLowPondSwoop = (p == 3);

                    spawnMethod.Invoke(gateView, new object[] { sampleColors[p], false, new Vector3(0.55f, 0.83f, 0f) });
                    // Complete tween synchronously to enqueue instance cleanly into _dragonPool
                    for (int c = 0; c < hostGo.transform.childCount; c++)
                    {
                        var ch = hostGo.transform.GetChild(c).gameObject;
                        DG.Tweening.DOTween.Complete(ch);
                    }
                    if ((int)poolCountProp.GetValue(poolObj) <= 0)
                        throw new System.InvalidOperationException($"Failed to obtain RibbonDragonInstance for pattern {patternNames[p]}");

                    var inst = poolDequeue.Invoke(poolObj, null);
                    var instType = inst.GetType();
                    var instRoot = (GameObject)instType.GetField("Root").GetValue(inst);
                    instRoot.SetActive(true);
                    var instMpb = (MaterialPropertyBlock)instType.GetField("Mpb").GetValue(inst);
                    var instMesh = (Mesh)instType.GetField("Mesh").GetValue(inst);
                    var verts = (Vector3[])instType.GetField("Vertices").GetValue(inst);
                    var cols = (Color32[])instType.GetField("Colors").GetValue(inst);
                    var spinePts = (Vector3[])instType.GetField("SpineWorldPts").GetValue(inst);
                    var arcs = (float[])instType.GetField("SplineArcLengths").GetValue(inst);
                    float maxArcLen = arcs[arcs.Length - 1];
                    float dur = testCfg.totalDuration;

                    // Reset wave accumulators cleanly across 50 time samples
                    instType.GetField("LastT").SetValue(inst, 0f);
                    instType.GetField("AccumulatedWaveTime").SetValue(inst, 0f);

                    for (int step = 0; step < 50; step++)
                    {
                        float t = Mathf.Lerp(0.05f, 0.95f, step / 49f);
                        updateMethod.Invoke(gateView, new object[] { inst, instMpb, t, dur, maxArcLen, 0.7f });

                        // 1. Quad winding / non-inversion across all 64 segments
                        for (int i = 0; i < 64; i++)
                        {
                            totalQuads++;
                            Vector3 v0 = verts[2 * i];
                            Vector3 v1 = verts[2 * i + 1];
                            Vector3 v2 = verts[2 * i + 2];
                            Vector3 v3 = verts[2 * i + 3];
                            float cross1 = (v2.x - v0.x) * (v1.y - v0.y) - (v2.y - v0.y) * (v1.x - v0.x);
                            float cross2 = (v3.x - v2.x) * (v1.y - v2.y) - (v3.y - v2.y) * (v1.x - v2.x);
                            if (cross1 <= 1e-6f || cross2 <= 1e-6f)
                                invertedQuads++;
                        }

                        // 2. Width ratio & cross-section orthogonality at interior stations
                        for (int i = 1; i < 64; i++)
                        {
                            float w = Vector3.Distance(verts[2 * i + 1], verts[2 * i]);
                            // Fully visible body stations (cols alpha == 255 and after emerge ramp i >= 20 at t >= 0.35f) match full width;
                            // stations still inside emerge zone are guaranteed >= expectedMinEmergWidth.
                            float refW = (cols[2 * i].a == 255 && t >= 0.35f && i >= 24) ? expectedFullWidth : expectedMinEmergWidth;
                            float wRatio = w / Mathf.Max(0.001f, refW);
                            if (wRatio < globalMinWidthRatio) globalMinWidthRatio = wRatio;

                            Vector3 wDir = (verts[2 * i + 1] - verts[2 * i]).normalized;
                            Vector3 sDir = (spinePts[i + 1] - spinePts[i - 1]).normalized;
                            float orthoDot = Mathf.Abs(Vector3.Dot(wDir, sDir));
                            if (orthoDot > globalMaxOrthoDot) globalMaxOrthoDot = orthoDot;
                        }

                        // 3. Uniform spine spacing across u in [0.1, 0.9] -> indices 7..57
                        float minDs = float.MaxValue;
                        float maxDs = 0f;
                        for (int i = 7; i < 57; i++)
                        {
                            float ds = Vector3.Distance(spinePts[i + 1], spinePts[i]);
                            if (ds < minDs) minDs = ds;
                            if (ds > maxDs) maxDs = ds;
                        }
                        float segRatio = maxDs / Mathf.Max(0.0001f, minDs);
                        if (segRatio > globalMaxSegRatio) globalMaxSegRatio = segRatio;

                        // Snapshot mesh right at peak S-curve / bend (step == 22 -> t ~ 0.45f)
                        if (step == 22)
                        {
                            var snapMesh = Object.Instantiate(instMesh);
                            snapMesh.hideFlags = HideFlags.HideAndDontSave;
                            tempObjects.Add(snapMesh);
                            var snapMpb = new MaterialPropertyBlock();
                            inst.GetType().GetField("MeshRenderer").GetValue(inst);
                            var mr = (MeshRenderer)instType.GetField("MeshRenderer").GetValue(inst);
                            mr.GetPropertyBlock(snapMpb);
                            snapMpb.SetFloat("_Flash", 0f);
                            snapMpb.SetFloat("_AscendGlow", 0.15f);
                            previewMeshes.Add((snapMesh, snapMpb, new Vector3((p - 1.5f) * 3.8f, 0f, 0f)));
                        }
                    }

                    Object.DestroyImmediate(instRoot);
                }

                sb.AppendLine($"[INFO] Quads={totalQuads}, Inverted={invertedQuads}, MinWidthRatio={globalMinWidthRatio:F4}, MaxOrthoDot={globalMaxOrthoDot:F4}, MaxSegRatio={globalMaxSegRatio:F4}");

                if (invertedQuads > 0)
                    throw new System.InvalidOperationException($"Detected {invertedQuads}/{totalQuads} inverted/degenerate quads!");
                if (globalMinWidthRatio < 0.90f)
                    throw new System.InvalidOperationException($"Ribbon pinched below 90% width: minWidthRatio={globalMinWidthRatio:F4}");
                if (globalMaxOrthoDot >= 0.12f)
                    throw new System.InvalidOperationException($"Ribbon cross-section skewed: maxOrthoDot={globalMaxOrthoDot:F4}");
                if (globalMaxSegRatio > 1.25f)
                    throw new System.InvalidOperationException($"Spine spacing non-uniform: maxSegRatio={globalMaxSegRatio:F4}");

                // 4. Render all 4 snapshots side-by-side in an orthographic offscreen scene
                if (!string.IsNullOrEmpty(outputPath))
                {
                    var previewRoot = new GameObject("__TempDragonPreviewRender");
                    previewRoot.hideFlags = HideFlags.HideAndDontSave;
                    tempObjects.Add(previewRoot);

                    Bounds allBounds = new Bounds();
                    bool hasBounds = false;
                    for (int p = 0; p < previewMeshes.Count; p++)
                    {
                        var (m, mpb, offset) = previewMeshes[p];
                        var itemGo = new GameObject($"DragonPreview_{p}");
                        itemGo.hideFlags = HideFlags.HideAndDontSave;
                        itemGo.layer = 31;
                        itemGo.transform.SetParent(previewRoot.transform, false);
                        itemGo.transform.localPosition = offset;
                        tempObjects.Add(itemGo);

                        var mf = itemGo.AddComponent<MeshFilter>();
                        mf.sharedMesh = m;
                        var mr = itemGo.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = dragonMat;
                        mr.SetPropertyBlock(mpb);

                        var mv = m.vertices;
                        for (int vi = 0; vi < mv.Length; vi++)
                        {
                            Vector3 wp = offset + mv[vi];
                            if (!hasBounds) { allBounds = new Bounds(wp, Vector3.zero); hasBounds = true; }
                            else allBounds.Encapsulate(wp);
                        }
                    }

                    var camGo = new GameObject("__TempDragonCam");
                    camGo.hideFlags = HideFlags.HideAndDontSave;
                    tempObjects.Add(camGo);
                    var cam = camGo.AddComponent<Camera>();
                    cam.orthographic = true;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color32(28, 52, 88, 255);
                    cam.cullingMask = 1 << 31;
                    float aspect = 1280f / 800f;
                    float halfH = Mathf.Max(allBounds.extents.y + 0.6f, (allBounds.extents.x + 0.8f) / aspect);
                    cam.orthographicSize = Mathf.Max(2.5f, halfH);
                    cam.transform.position = new Vector3(allBounds.center.x, allBounds.center.y, -10f);
                    cam.nearClipPlane = 0.1f;
                    cam.farClipPlane = 50f;

                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outputPath));
                    rt = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32);
                    tex = new Texture2D(1280, 800, TextureFormat.RGBA32, false);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture prevActive = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prevActive;
                    cam.targetTexture = null;
                    System.IO.File.WriteAllBytes(outputPath, tex.EncodeToPNG());
                    sb.AppendLine("[PASS] Rendered 4 dragon pattern snapshots -> " + outputPath);
                }

                return sb.ToString();
            }
            finally
            {
                if (rt != null) Object.DestroyImmediate(rt);
                if (tex != null) Object.DestroyImmediate(tex);
                for (int i = tempObjects.Count - 1; i >= 0; i--)
                {
                    if (tempObjects[i] != null) Object.DestroyImmediate(tempObjects[i]);
                }
            }
        }

        private static string GetHierarchyPath(Transform t)
        {
            if (t == null) return string.Empty;
            string s = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                s = t.name + "/" + s;
            }
            return s;
        }

        [MenuItem("CarpFlow/Patch Balanced Economy in V4 Scene (In-Place)")]
        public static void PatchBalancedEconomyInV4Scene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[V4Builder] Exit Play Mode before patching balanced economy.");
                return;
            }

            ConfigureV4Sprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            LoadSharedAssets();

            var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[V4Builder] Main UIRouter not found.");
                return;
            }

            void SetTxt(Transform rootTr, string relPath, string value)
            {
                if (rootTr == null) return;
                var tmp = rootTr.Find(relPath)?.GetComponent<TMP_Text>();
                if (tmp != null)
                {
                    tmp.text = value;
                    EditorUtility.SetDirty(tmp);
                }
            }

            var home = router.GetComponentInChildren<HomeScreen>(true);
            if (home != null)
            {
                var shopContent = home.transform.Find("ShopContent/Scroll/Viewport/Content");
                SetTxt(shopContent, "ChestRow/SilverChestCard/BuyBtn/Label", "130 Gems");
                SetTxt(shopContent, "SpecialRow/RemoveAdsCard/BuyBtn/Label", "$2.99");
                SetTxt(shopContent, "GemRow/GemPack_0/Amount", "180 Gems");
                SetTxt(shopContent, "GemRow/GemPack_1/Amount", "1,000 Gems");
                SetTxt(shopContent, "GemRow/GemPack_2/Amount", "3,400 Gems");
                SetTxt(shopContent, "GemRow/GemPack_0/BuyBtn/Label", "$0.99");
                SetTxt(shopContent, "GemRow/GemPack_1/BuyBtn/Label", "$4.99");
                SetTxt(shopContent, "GemRow/GemPack_2/BuyBtn/Label", "$14.99");
                SetTxt(shopContent, "BoosterRow/Booster_0/Title", "Ascend ×3");
                SetTxt(shopContent, "BoosterRow/Booster_1/Title", "Rainbow ×3");
                SetTxt(shopContent, "BoosterRow/Booster_2/Title", "Shuffle ×3");
                SetTxt(shopContent, "BoosterRow/Booster_0/BuyBtn/Label", "200 Gems");
                SetTxt(shopContent, "BoosterRow/Booster_1/BuyBtn/Label", "250 Gems");
                SetTxt(shopContent, "BoosterRow/Booster_2/BuyBtn/Label", "290 Gems");
                var shopView = home.GetComponentInChildren<ShopView>(true);
                if (shopView != null) EditorUtility.SetDirty(shopView);
            }

            var sp = router.GetComponentInChildren<StarterPackPopup>(true);
            if (sp != null)
            {
                var spPanel = sp.transform.Find("Panel");
                SetTxt(spPanel, "Badge80Off/Label", "75% OFF");
                SetTxt(spPanel, "RewardRow/Reward_NoAds/Title", "Free 20");
                SetTxt(spPanel, "RewardRow/Reward_Gems/Amount", "900");
                SetTxt(spPanel, "PriceCompareRow/OldPrice", "$7.99");
                SetTxt(spPanel, "PriceCompareRow/SaveChip/Label", "SAVE 75%");
                SetTxt(spPanel, "BuyBtn/Label", "$1.99");
                EditorUtility.SetDirty(sp);
            }

            var dp = router.GetComponentInChildren<DragonPassPopup>(true);
            if (dp != null)
            {
                var dpPanel = dp.transform.Find("Panel");
                SetTxt(dpPanel, "InstantBonusCard/Title", "+450 Gems Bonus");
                SetTxt(dpPanel, "Benefit_DailyGems/Title", "60 Gems / Day");
                SetTxt(dpPanel, "Benefit_DailyGems/Sub", "1,800 Gems total in 30 days");
                SetTxt(dpPanel, "Benefit_FreeAds/Title", "No Forced Ads + 30 Skips");
                SetTxt(dpPanel, "ValueRow/TotalValue", "2,250 Gems Total Value");
                EditorUtility.SetDirty(dp);
            }

            var noAds = router.GetComponentInChildren<NoAdsPopup>(true);
            if (noAds != null)
            {
                SetTxt(noAds.transform, "Panel/BuyBtn/Label", "$2.99");
                EditorUtility.SetDirty(noAds);
            }

            var lp = router.GetComponentInChildren<LuckySpinPopup>(true);
            if (lp != null)
            {
                SyncLuckySpinWheelSegments(lp);
                EditorUtility.SetDirty(lp);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[V4Builder] Patched balanced economy in {scene.path} (isDirty={scene.isDirty})");
        }

        public static void VerifyBalancedEconomyRuntime(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            static void Assert(bool cond, string msg)
            {
                if (!cond) throw new Exception("[V4Verify] ECONOMY ASSERT FAILED: " + msg);
            }

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            Assert(cfg != null && cfg.economy != null && cfg.boosters != null && cfg.shop != null &&
                   cfg.luckySpin != null && cfg.dailyTasks != null && cfg.fishCollection != null &&
                   cfg.metaProgression != null && cfg.levels != null, "GameConfig links intact");

            var prevCfg = GameServices.Config;
            var prevSave = CarpFlow.Core.Services.Get<SaveService>();
            var prevEco = CarpFlow.Core.Services.Get<CarpFlow.Core.EconomyService>();
            var prevAds = CarpFlow.Core.Services.Get<AdService>();
            var prevShop = CarpFlow.Core.Services.Get<ShopService>();
            var prevSpin = CarpFlow.Core.Services.Get<LuckySpinService>();
            var prevDaily = CarpFlow.Core.Services.Get<DailyTaskService>();
            var prevFish = CarpFlow.Core.Services.Get<FishCollectionService>();
            var prevProg = CarpFlow.Core.Services.Get<ProgressService>();
            var prevCurve = CarpFlow.Core.Services.Get<LevelCurveService>();

            var memData = ScriptableObject.CreateInstance<PlayerData>();
            memData.hideFlags = HideFlags.HideAndDontSave;

            try
            {
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, cfg);

                // 1. Assert Config & Asset balance numbers
                Assert(cfg.economy.startGems == 80, $"startGems={cfg.economy.startGems}");
                Assert(cfg.economy.rewardNormal == 8 && cfg.economy.rewardHard == 14 &&
                       cfg.economy.rewardSuperHard == 25 && cfg.economy.rewardBonus == 15,
                    "Economy level rewards mismatch");
                Assert(cfg.economy.firstGemReviveCost == 90 && cfg.economy.secondGemReviveCost == 160,
                    "Revive costs mismatch");
                Assert(cfg.economy.interstitialFromLevel == 5, $"interFrom={cfg.economy.interstitialFromLevel}");

                var b0 = cfg.boosters.Get(BoosterId.DragonStorm);
                var b1 = cfg.boosters.Get(BoosterId.RainbowFish);
                var b2 = cfg.boosters.Get(BoosterId.Vortex);
                Assert(b0.gemPrice == 80 && b0.unlockGift == 2 &&
                       b1.gemPrice == 100 && b1.unlockGift == 1 &&
                       b2.gemPrice == 120 && b2.unlockGift == 1, "BoosterConfig mismatch");

                Assert(cfg.shop.starterPackPriceLabel == "$1.99" && cfg.shop.starterPackGems == 900 &&
                       cfg.shop.starterPackFreeAds == 20 && cfg.shop.dragonPassInstantGems == 450 &&
                       cfg.shop.dragonPassDaily.amount == 60 && cfg.shop.dragonPassFreeAds == 30 &&
                       cfg.shop.hudBoosterAdsPerDay == 2 && cfg.shop.boosterOffers.Length == 3 &&
                       cfg.shop.boosterOffers[0].amount == 3 && cfg.shop.boosterOffers[0].gemCost == 200 &&
                       cfg.shop.boosterOffers[1].amount == 3 && cfg.shop.boosterOffers[1].gemCost == 250 &&
                       cfg.shop.boosterOffers[2].amount == 3 && cfg.shop.boosterOffers[2].gemCost == 290,
                    "ShopCatalog mismatch");

                Assert(cfg.luckySpin.gemSpinsPerDay == 5 && cfg.luckySpin.rareFishBuffDays == 2 &&
                       cfg.luckySpin.v4GemBagMinAmount == 25, "LuckySpinConfig mismatch");
                float segWeightSum = 0f;
                float directGemBoosterEv = 0f;
                foreach (var seg in cfg.luckySpin.segments) segWeightSum += seg.weight;
                Assert(Mathf.Abs(segWeightSum - 100f) < 0.01f, $"LuckySpin weight sum={segWeightSum}");
                foreach (var seg in cfg.luckySpin.segments)
                {
                    float p = seg.weight / segWeightSum;
                    if (seg.reward.type == RewardType.Gems) directGemBoosterEv += p * seg.reward.amount;
                    else if (seg.reward.IsBooster) directGemBoosterEv += p * cfg.boosters.Get(seg.reward.Booster).gemPrice * seg.reward.amount;
                }
                Assert(directGemBoosterEv < cfg.luckySpin.gemSpinCost,
                    $"LuckySpin direct Gem+Booster EV ({directGemBoosterEv:F2}) must be < gemSpinCost ({cfg.luckySpin.gemSpinCost})");

                int totalLevelGems = 0;
                foreach (var lv in cfg.levels.levels) totalLevelGems += lv.rewardGems;
                Assert(cfg.levels.levels.Count == 120 && totalLevelGems == 1519,
                    $"Levels={cfg.levels.levels.Count}, totalLevelGems={totalLevelGems}");

                int permCost = 0, permReward = 0;
                foreach (var f in cfg.fishCollection.fishList)
                {
                    if (!f.IsRainbow) { permCost += f.graftingCostGems; permReward += f.rewardGems; }
                }
                Assert(permCost == 7170 && permReward == 1230, $"Fish permCost={permCost}, permReward={permReward}");
                Assert(cfg.metaProgression.challengeChestRewardGems == 100,
                    $"challengeChestRewardGems={cfg.metaProgression.challengeChestRewardGems}");

                // 2. Runtime service simulation (in-memory only)
                memData.saveType = CarpFlow.Core.SaveType.PlayerData;
                memData.level = 16;
                memData.gems = 3000;
                memData.boosters = new[] { 0, 0, 0 };
                memData.boosterUnlocked = new[] { true, true, true };
                var save = new SaveService();
                typeof(SaveService).GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).SetValue(save, memData);
                typeof(SaveService).GetMethod("EnsureArrays", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(save, null);
                var ledger = typeof(SaveService).GetProperty("Ledger", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(save);
                ledger.GetType().GetMethod("SyncFromAuthorized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(ledger, new object[] { memData });

                var eco = new CarpFlow.Core.EconomyService(save);
                var ads = new AdService(save);
                var shop = new ShopService(save, cfg.shop, eco, ads);
                var spin = new LuckySpinService(save, cfg.luckySpin, eco);
                var daily = new DailyTaskService(save, cfg.dailyTasks, eco);
                var fish = new FishCollectionService(save, cfg.fishCollection, eco);
                var curve = new LevelCurveService(save, cfg);
                var prog = new ProgressService(save, cfg, eco, curve);

                CarpFlow.Core.Services.Register(save);
                CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(eco);
                CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(eco);
                CarpFlow.Core.Services.Register(ads);
                CarpFlow.Core.Services.Register(shop);
                CarpFlow.Core.Services.Register(spin);
                CarpFlow.Core.Services.Register(daily);
                CarpFlow.Core.Services.Register(fish);
                CarpFlow.Core.Services.Register(prog);
                CarpFlow.Core.Services.Register(curve);

                // HUD booster ad cap (2/day) & single-gem fallback
                Assert(shop.HudBoosterAdsLeft == 2 && shop.CanClaimHudBooster(BoosterId.DragonStorm), "HUD ad #1 ready");
                Assert(shop.TryClaimHudBooster(BoosterId.DragonStorm) && eco.TryConsumeBooster(BoosterId.DragonStorm), "HUD ad #1 claimed+used");
                Assert(shop.HudBoosterAdsLeft == 1 && shop.CanClaimHudBooster(BoosterId.RainbowFish), "HUD ad #2 ready");
                Assert(shop.TryClaimHudBooster(BoosterId.RainbowFish) && eco.TryConsumeBooster(BoosterId.RainbowFish), "HUD ad #2 claimed+used");
                Assert(shop.HudBoosterAdsLeft == 0 && !shop.CanClaimHudBooster(BoosterId.Vortex), "HUD ad cap blocks #3");

                int preGems = eco.Gems;
                Assert(shop.BuySingleBoosterWithGems(BoosterId.Vortex) && eco.Gems == preGems - 120 && eco.GetBooster(BoosterId.Vortex) == 1,
                    "BuySingleBoosterWithGems Vortex works");

                // Shop x3 booster bundles
                preGems = eco.Gems;
                Assert(shop.BuyBooster(cfg.shop.boosterOffers[0]) && eco.Gems == preGems - 200 && eco.GetBooster(BoosterId.DragonStorm) == 3,
                    "Shop x3 DragonStorm offer works");

                // Lucky Spin Gem cap (5/day)
                Assert(spin.GemSpinsLeft == 5, $"Initial GemSpinsLeft={spin.GemSpinsLeft}");
                for (int i = 0; i < 5; i++) Assert(spin.TrySpin(SpinPayment.Gems, out _), $"Gem spin #{i + 1} succeeds");
                Assert(spin.GemSpinsLeft == 0 && !spin.TrySpin(SpinPayment.Gems, out _), "6th Gem spin blocked");

                // Rainbow Fish infinite-claim exploit blocked
                eco.Grant(new Reward(RewardType.RareRainbowFish, 1), Placements.LuckySpin);
                Assert(fish.CanClaim(CarpFlow.Data.FishDefinition.RareRainbowFishId), "Rainbow first claim unlocked");
                int beforeRainbowClaim = eco.Gems;
                fish.Claim(CarpFlow.Data.FishDefinition.RareRainbowFishId);
                Assert(eco.Gems == beforeRainbowClaim + 40, $"Rainbow claim +40g, got {eco.Gems - beforeRainbowClaim}");
                eco.Grant(new Reward(RewardType.RareRainbowFish, 1), Placements.LuckySpin);
                Assert(!fish.CanClaim(CarpFlow.Data.FishDefinition.RareRainbowFishId) && fish.ActiveRareFishCapacityBonus == 2,
                    "2nd Rainbow buff adds +1 capacity without resetting Claim");

                // Daily task milestones sum == 60 & win streak chest cap == 25
                int milestoneSum = 0;
                for (int m = 0; m < daily.MilestoneCount; m++) milestoneSum += daily.GetMilestone(m).reward.amount;
                Assert(milestoneSum == 60, $"Daily milestone sum={milestoneSum}");
                Assert(daily.GetStreakChestGemReward(10) == 25, $"Streak chest #10 reward={daily.GetStreakChestGemReward(10)}");

                // 3. Visual captures of balanced Shop & Lucky Spin
                var scene = EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
                var router = FindMainRouter(scene);
                var mainCanvas = router.GetComponent<Canvas>();
                var home = router.GetComponentInChildren<HomeScreen>(true);
                var hso = new SerializedObject(home);
                var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar;

                SetAllViewsInactive(router.transform);
                home.gameObject.SetActive(true);
                var hcg = home.GetComponent<CanvasGroup>();
                if (hcg != null) hcg.alpha = 1f;
                SelectEditorTab(tabBar, "Shop");
                var shopView = home.GetComponentInChildren<ShopView>(true);
                shopView?.Refresh();
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "02_test_shop_balanced.png"), uiOnly: true, 856, 1852);

                var spinPopup = router.GetComponentInChildren<LuckySpinPopup>(true);
                spinPopup.gameObject.SetActive(true);
                spinPopup.transform.SetAsLastSibling();
                var scg = spinPopup.GetComponent<CanvasGroup>();
                if (scg != null) scg.alpha = 1f;
                spinPopup.RefreshUI();
                CaptureCanvas(mainCanvas, Path.Combine(outDir, "06_test_spin_balanced.png"), uiOnly: true, 856, 1852);

                Debug.Log("[V4Verify] ALL BALANCED ECONOMY ASSERTIONS & CAPTURES PASSED!");
            }
            finally
            {
                typeof(GameServices).GetProperty("Config", BindingFlags.Public | BindingFlags.Static).SetValue(null, prevCfg);
                if (prevSave != null) CarpFlow.Core.Services.Register(prevSave); else CarpFlow.Core.Services.Unregister<SaveService>();
                if (prevEco != null) { CarpFlow.Core.Services.Register<CarpFlow.Core.EconomyService>(prevEco); CarpFlow.Core.Services.Register<CarpFlow.EconomyService>(prevEco); }
                else { CarpFlow.Core.Services.Unregister<CarpFlow.Core.EconomyService>(); CarpFlow.Core.Services.Unregister<CarpFlow.EconomyService>(); }
                if (prevAds != null) CarpFlow.Core.Services.Register(prevAds); else CarpFlow.Core.Services.Unregister<AdService>();
                if (prevShop != null) CarpFlow.Core.Services.Register(prevShop); else CarpFlow.Core.Services.Unregister<ShopService>();
                if (prevSpin != null) CarpFlow.Core.Services.Register(prevSpin); else CarpFlow.Core.Services.Unregister<LuckySpinService>();
                if (prevDaily != null) CarpFlow.Core.Services.Register(prevDaily); else CarpFlow.Core.Services.Unregister<DailyTaskService>();
                if (prevFish != null) CarpFlow.Core.Services.Register(prevFish); else CarpFlow.Core.Services.Unregister<FishCollectionService>();
                if (prevProg != null) CarpFlow.Core.Services.Register(prevProg); else CarpFlow.Core.Services.Unregister<ProgressService>();
                if (prevCurve != null) CarpFlow.Core.Services.Register(prevCurve); else CarpFlow.Core.Services.Unregister<LevelCurveService>();
                Object.DestroyImmediate(memData);
                EditorSceneManager.OpenScene(V4MainPath, OpenSceneMode.Single);
            }
        }
    }
}
