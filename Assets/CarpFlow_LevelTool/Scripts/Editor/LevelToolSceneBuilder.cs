using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarpFlow.LevelTool.Editor
{
    /// <summary>
    /// Builds the complete static UI hierarchy and inactive templates directly inside
    /// Assets/CarpFlow_LevelTool/Scenes/CarpFlow_LevelTool.unity and wires all SerializeFields.
    /// Zero UI objects are created by runtime code.
    /// </summary>
    public static class LevelToolSceneBuilder
    {
        public const string ScenePath = "Assets/CarpFlow_LevelTool/Scenes/CarpFlow_LevelTool.unity";

        private const string KoiPalettePath = "Assets/CarpFlow/Data/KoiPalette.asset";
        private const string LevelDbPath = "Assets/CarpFlow/Data/LevelDatabase.asset";
        private const string FontPath = "Assets/CarpFlow/Art/Fonts/PANTON-SPERUSH SDF.asset";
        private const string RoundedSpritePath = "Assets/CarpFlow/Art/UI_V4/Common/v4_solid_rounded.png";
        private const string CircleSpritePath = "Assets/CarpFlow/Art/UI_V4/Common/v4_solid_white_circle.png";
        private const string KoiSpritePath = "Assets/CarpFlow/Art/Gameplay/Koi_Frame/frame_045.png";
        private const string KoiMatPath = "Assets/CarpFlow/Shaders/CarpFlow_UI_KoiTintUI.mat";

        [MenuItem("CarpFlow/Level Tool/Build & Open Level Tool Scene")]
        public static Scene BuildAndOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("CarpFlow Level Tool", "Hãy thoát Play Mode trước khi Build lại Scene.", "OK");
                return SceneManager.GetActiveScene();
            }

            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Load project assets
            var palette = AssetDatabase.LoadAssetAtPath<KoiPalette>(KoiPalettePath);
            var levelDb = AssetDatabase.LoadAssetAtPath<LevelDatabase>(LevelDbPath);
            var koiMat = AssetDatabase.LoadAssetAtPath<Material>(KoiMatPath);
            var theme = new ToolTheme
            {
                Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath),
                RoundedRect = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath),
                Circle = AssetDatabase.LoadAssetAtPath<Sprite>(CircleSpritePath),
                KoiSprite = AssetDatabase.LoadAssetAtPath<Sprite>(KoiSpritePath),
                KoiUiMaterial = koiMat,
                Palette = palette
            };

            // 1. Main Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ToolTheme.BgCanvas;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            var urpCamType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpCamType != null && camGo.GetComponent(urpCamType) == null)
                camGo.AddComponent(urpCamType);

            // 2. EventSystem (Legacy Input compatible)
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            // 3. LevelToolCanvas
            var canvasGo = new GameObject("LevelToolCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var canvasRt = canvasGo.GetComponent<RectTransform>();
            var app = canvasGo.AddComponent<LevelToolApp>();
            app.ConfigureAssets(palette, levelDb, koiMat);

            // 4. Build Complete UI Tree inside Scene
            var backdrop = EditorUIBuilder.CreatePanel("Backdrop", canvasRt, theme, ToolTheme.BgCanvas, sliced: false, raycast: false);
            EditorUIBuilder.Stretch(backdrop.rectTransform);

            var shell = EditorUIBuilder.CreateRect("Shell", canvasRt);
            EditorUIBuilder.Stretch(shell, 10f, 10f, 10f, 10f);
            var shellVlg = shell.gameObject.AddComponent<VerticalLayoutGroup>();
            shellVlg.spacing = 10f;
            shellVlg.childControlWidth = true;
            shellVlg.childControlHeight = true;
            shellVlg.childForceExpandWidth = true;
            shellVlg.childForceExpandHeight = false;

            var toolbar = BuildTopToolbar(shell, theme);

            var bodyRow = EditorUIBuilder.CreateRect("BodyRow", shell);
            EditorUIBuilder.AddLayout(bodyRow, minH: 300f, flexH: 1f);

            var centerCol = EditorUIBuilder.CreateRect("CenterColumn", bodyRow);
            centerCol.anchorMin = Vector2.zero;
            centerCol.anchorMax = Vector2.one;
            centerCol.offsetMin = Vector2.zero;
            centerCol.offsetMax = new Vector2(-368f, 0f);
            var cVlg = centerCol.gameObject.AddComponent<VerticalLayoutGroup>();
            cVlg.spacing = 10f;
            cVlg.childControlWidth = true;
            cVlg.childControlHeight = true;
            cVlg.childForceExpandWidth = true;
            cVlg.childForceExpandHeight = false;

            var dragLayer = EditorUIBuilder.CreateRect("DragOverlayLayer", canvasRt);
            EditorUIBuilder.Stretch(dragLayer);

            var taskQueue = BuildTaskQueue(centerCol, theme);
            var playtestOverlay = BuildPlaytestOverlay(centerCol, theme);
            var laneBoard = BuildLaneBoard(centerCol, dragLayer, theme);
            var inspector = BuildInspector(bodyRow, theme);

            var inspRt = (RectTransform)inspector.transform;
            inspRt.anchorMin = new Vector2(1f, 0f);
            inspRt.anchorMax = new Vector2(1f, 1f);
            inspRt.pivot = new Vector2(1f, 0.5f);
            inspRt.offsetMin = new Vector2(-356f, 0f);
            inspRt.offsetMax = Vector2.zero;

            var scrimImg = EditorUIBuilder.CreatePanel("DrawerScrim", bodyRow, theme, new Color(0.03f, 0.06f, 0.11f, 0.58f), sliced: false, raycast: true);
            EditorUIBuilder.Stretch(scrimImg.rectTransform);
            var drawerScrim = scrimImg.gameObject.AddComponent<Button>();
            drawerScrim.targetGraphic = scrimImg;
            scrimImg.gameObject.SetActive(false);

            dragLayer.SetAsLastSibling();
            var modals = BuildModalsAndToast(canvasRt, theme);

            app.WireSceneViews(centerCol, toolbar, taskQueue, playtestOverlay, laneBoard, inspector, drawerScrim, modals);

            EditorUtility.SetDirty(canvasGo);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            Debug.Log($"[CarpFlow LevelTool] Baked full UI hierarchy & saved scene: {ScenePath}");
            return scene;
        }

        private static KoiIconWidget CreateKoiWidget(string name, Transform parent, ToolTheme theme, float rotationDeg = 0f)
        {
            var rt = EditorUIBuilder.CreateRect(name, parent);
            var widget = rt.gameObject.AddComponent<KoiIconWidget>();

            var imgRt = EditorUIBuilder.CreateRect("KoiImg", rt);
            EditorUIBuilder.Stretch(imgRt);
            imgRt.localRotation = Quaternion.Euler(0f, 0f, rotationDeg);

            var img = imgRt.gameObject.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (theme != null && theme.KoiSprite != null)
                img.sprite = theme.KoiSprite;

            widget.Wire(img);
            return widget;
        }

        private static TopToolbarView BuildTopToolbar(Transform parent, ToolTheme theme)
        {
            var bg = EditorUIBuilder.CreatePanel("TopToolbar", parent, theme, ToolTheme.SurfacePanel, sliced: true, ppuMult: 3f, raycast: true);
            var le = EditorUIBuilder.AddLayout(bg, minH: 58f, prefH: 58f);
            var view = bg.gameObject.AddComponent<TopToolbarView>();

            // Left group
            var leftGroup = EditorUIBuilder.CreateRect("LeftGroup", bg.transform);
            var leftHlg = leftGroup.gameObject.AddComponent<HorizontalLayoutGroup>();
            leftHlg.spacing = 6f;
            leftHlg.childAlignment = TextAnchor.MiddleLeft;
            leftHlg.childControlWidth = true;
            leftHlg.childControlHeight = true;
            leftHlg.childForceExpandWidth = false;
            leftHlg.childForceExpandHeight = false;

            var prevBtn = EditorUIBuilder.CreateButton("PrevBtn", leftGroup, theme, "<", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontHeader);
            EditorUIBuilder.AddLayout(prevBtn, minW: 36f, prefW: 36f, prefH: 38f);

            var pickerBtn = EditorUIBuilder.CreateButton("PickerBtn", leftGroup, theme, "Level_001", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontHeader);
            EditorUIBuilder.AddLayout(pickerBtn, minW: 145f, prefW: 165f, prefH: 38f);
            var pickerTxt = pickerBtn.GetComponentInChildren<TMP_Text>(true);

            var nextBtn = EditorUIBuilder.CreateButton("NextBtn", leftGroup, theme, ">", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontHeader);
            EditorUIBuilder.AddLayout(nextBtn, minW: 36f, prefW: 36f, prefH: 38f);

            var newBtn = EditorUIBuilder.CreateButton("NewBtn", leftGroup, theme, "+ Mới", ToolTheme.SurfaceCard, ToolTheme.AccentPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(newBtn, minW: 70f, prefW: 74f, prefH: 38f);

            // Center group
            var centerGroup = EditorUIBuilder.CreateRect("CenterGroup", bg.transform);
            var centerHlg = centerGroup.gameObject.AddComponent<HorizontalLayoutGroup>();
            centerHlg.spacing = 8f;
            centerHlg.childAlignment = TextAnchor.MiddleCenter;
            centerHlg.childControlWidth = true;
            centerHlg.childControlHeight = true;
            centerHlg.childForceExpandWidth = false;
            centerHlg.childForceExpandHeight = false;

            var statusBg = EditorUIBuilder.CreatePanel("StatusPill", centerGroup, theme, ToolTheme.SuccessBg, sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(statusBg, minW: 175f, prefW: 215f, prefH: 36f);
            var statusTxt = EditorUIBuilder.CreateLabel("StatusText", statusBg.transform, theme, "Hợp lệ • 12 cá", ToolTheme.FontSmall, ToolTheme.Success, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(statusTxt.rectTransform, 10f, 2f, 10f, 2f);

            var quickFixBtn = EditorUIBuilder.CreateButton("QuickFixBtn", centerGroup, theme, "Cân bằng", ToolTheme.Warning, ToolTheme.AccentPrimaryDark, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(quickFixBtn, minW: 88f, prefW: 94f, prefH: 36f);
            quickFixBtn.gameObject.SetActive(false);

            // Right group
            var rightGroup = EditorUIBuilder.CreateRect("RightGroup", bg.transform);
            var rightHlg = rightGroup.gameObject.AddComponent<HorizontalLayoutGroup>();
            rightHlg.spacing = 6f;
            rightHlg.childAlignment = TextAnchor.MiddleRight;
            rightHlg.childControlWidth = true;
            rightHlg.childControlHeight = true;
            rightHlg.childForceExpandWidth = false;
            rightHlg.childForceExpandHeight = false;

            var undoBtn = EditorUIBuilder.CreateButton("UndoBtn", rightGroup, theme, "Undo", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(undoBtn, minW: 54f, prefW: 56f, prefH: 38f);

            var redoBtn = EditorUIBuilder.CreateButton("RedoBtn", rightGroup, theme, "Redo", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(redoBtn, minW: 54f, prefW: 56f, prefH: 38f);

            var importBtn = EditorUIBuilder.CreateButton("ImportBtn", rightGroup, theme, "Nhập", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(importBtn, minW: 62f, prefW: 66f, prefH: 38f);

            var exportBtn = EditorUIBuilder.CreateButton("ExportBtn", rightGroup, theme, "Xuất", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(exportBtn, minW: 62f, prefW: 66f, prefH: 38f);

            var codeBtn = EditorUIBuilder.CreateButton("CodeBtn", rightGroup, theme, "Mã CF1", ToolTheme.SurfaceCard, ToolTheme.AccentSecondary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(codeBtn, minW: 68f, prefW: 72f, prefH: 38f);

            var saveBtn = EditorUIBuilder.CreateButton("SaveBtn", rightGroup, theme, "Lưu", ToolTheme.AccentSecondary, ToolTheme.AccentPrimaryDark, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(saveBtn, minW: 58f, prefW: 62f, prefH: 38f);

            var playtestBtn = EditorUIBuilder.CreateButton("PlaytestBtn", rightGroup, theme, "Chơi thử", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(playtestBtn, minW: 96f, prefW: 102f, prefH: 38f);
            var playtestTxt = playtestBtn.GetComponentInChildren<TMP_Text>(true);

            var inspToggle = EditorUIBuilder.CreateButton("InspectorToggleBtn", rightGroup, theme, "Bảng", ToolTheme.SurfaceCard, ToolTheme.AccentSecondary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(inspToggle, minW: 60f, prefW: 64f, prefH: 38f);
            inspToggle.gameObject.SetActive(false);

            view.Wire(le, leftGroup, centerGroup, rightGroup, prevBtn, pickerBtn, pickerTxt, nextBtn, newBtn, statusBg, statusTxt, quickFixBtn, undoBtn, redoBtn, importBtn, exportBtn, codeBtn, saveBtn, playtestBtn, playtestTxt, inspToggle);
            view.ApplyLayoutMode(isPortrait: false);
            return view;
        }

        private static TaskQueueView BuildTaskQueue(Transform parent, ToolTheme theme)
        {
            var bg = EditorUIBuilder.CreatePanel("TaskQueuePanel", parent, theme, ToolTheme.SurfacePanel, sliced: true, ppuMult: 3f, raycast: true);
            EditorUIBuilder.AddLayout(bg, minH: 152f, prefH: 152f);
            var view = bg.gameObject.AddComponent<TaskQueueView>();

            var vlg = bg.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 8, 10);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var header = EditorUIBuilder.CreateRect("Header", bg.transform);
            EditorUIBuilder.AddLayout(header, minH: 30f, prefH: 30f);

            var headerTitle = EditorUIBuilder.CreateLabel("Title", header, theme, "Hàng Nhiệm Vụ", ToolTheme.FontHeader, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            headerTitle.rectTransform.anchorMin = new Vector2(0f, 0f);
            headerTitle.rectTransform.anchorMax = new Vector2(0.55f, 1f);
            headerTitle.rectTransform.offsetMin = Vector2.zero;
            headerTitle.rectTransform.offsetMax = Vector2.zero;

            var selActions = EditorUIBuilder.CreateRect("SelectedActions", header);
            selActions.anchorMin = new Vector2(0.55f, 0f);
            selActions.anchorMax = new Vector2(1f, 1f);
            selActions.offsetMin = Vector2.zero;
            selActions.offsetMax = Vector2.zero;

            var actHlg = selActions.gameObject.AddComponent<HorizontalLayoutGroup>();
            actHlg.spacing = 6f;
            actHlg.childAlignment = TextAnchor.MiddleRight;
            actHlg.childControlWidth = true;
            actHlg.childControlHeight = true;
            actHlg.childForceExpandWidth = false;
            actHlg.childForceExpandHeight = false;

            var selLabel = EditorUIBuilder.CreateLabel("SelInfo", selActions, theme, "Task #1:", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineRight);
            EditorUIBuilder.AddLayout(selLabel, minW: 64f, prefW: 72f, prefH: 28f);

            var moveLeft = EditorUIBuilder.CreateButton("MoveLeft", selActions, theme, "<", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(moveLeft, minW: 32f, prefW: 32f, prefH: 28f);

            var moveRight = EditorUIBuilder.CreateButton("MoveRight", selActions, theme, ">", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(moveRight, minW: 32f, prefW: 32f, prefH: 28f);

            var paintSel = EditorUIBuilder.CreateButton("PaintSel", selActions, theme, "Gán màu cọ", ToolTheme.SurfaceCard, ToolTheme.AccentPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(paintSel, minW: 96f, prefW: 102f, prefH: 28f);

            var deleteSel = EditorUIBuilder.CreateButton("DeleteSel", selActions, theme, "Xóa", ToolTheme.DangerBg, ToolTheme.Danger, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(deleteSel, minW: 52f, prefW: 54f, prefH: 28f);

            var scroll = EditorUIBuilder.CreateHorizontalScrollView("TaskScroll", bg.transform, out var content, spacing: 8f, padding: new RectOffset(2, 2, 2, 2));
            EditorUIBuilder.AddLayout(scroll, minH: 98f, prefH: 98f, flexH: 1f);

            var addTaskBtn = EditorUIBuilder.CreateButton("AddTaskBtn", content, theme, "+ Thêm\nTask", ToolTheme.SurfaceCard, ToolTheme.AccentPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(addTaskBtn, minW: 78f, prefW: 78f);

            // Inactive TaskCardTemplate stored cleanly outside scrollContent
            var cardTemplate = BuildTaskCardTemplate(bg.transform, theme);

            view.Wire(headerTitle, selActions.gameObject, selLabel, moveLeft, moveRight, paintSel, deleteSel, content, cardTemplate, addTaskBtn);
            return view;
        }

        private static TaskCardView BuildTaskCardTemplate(Transform parent, ToolTheme theme)
        {
            var bg = EditorUIBuilder.CreatePanel("TaskCardTemplate", parent, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 4f, raycast: true);
            EditorUIBuilder.AddLayout(bg, minW: 112f, prefW: 112f);

            var cardBtn = bg.gameObject.AddComponent<Button>();
            cardBtn.targetGraphic = bg;

            var accent = EditorUIBuilder.CreatePanel("Accent", bg.transform, theme, ToolTheme.Border, sliced: false, raycast: false);
            accent.rectTransform.anchorMin = new Vector2(0f, 1f);
            accent.rectTransform.anchorMax = new Vector2(1f, 1f);
            accent.rectTransform.pivot = new Vector2(0.5f, 1f);
            accent.rectTransform.anchoredPosition = Vector2.zero;
            accent.rectTransform.sizeDelta = new Vector2(0f, 4f);

            var idxText = EditorUIBuilder.CreateLabel("Index", bg.transform, theme, "#1", ToolTheme.FontBadge, ToolTheme.TextSecondary, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            idxText.rectTransform.anchorMin = new Vector2(0f, 1f);
            idxText.rectTransform.anchorMax = new Vector2(0.45f, 1f);
            idxText.rectTransform.offsetMin = new Vector2(8f, -22f);
            idxText.rectTransform.offsetMax = new Vector2(0f, -6f);

            var bambooText = EditorUIBuilder.CreateLabel("Bamboo", bg.transform, theme, "Tre R1", ToolTheme.FontBadge, ToolTheme.Success, TextAlignmentOptions.TopRight, FontStyles.Bold);
            bambooText.rectTransform.anchorMin = new Vector2(0.4f, 1f);
            bambooText.rectTransform.anchorMax = new Vector2(1f, 1f);
            bambooText.rectTransform.offsetMin = new Vector2(0f, -22f);
            bambooText.rectTransform.offsetMax = new Vector2(-7f, -6f);
            bambooText.gameObject.SetActive(false);

            var koi = CreateKoiWidget("Koi", bg.transform, theme);
            var koiRt = (RectTransform)koi.transform;
            koiRt.anchorMin = new Vector2(0.08f, 0.28f);
            koiRt.anchorMax = new Vector2(0.92f, 0.78f);
            koiRt.offsetMin = Vector2.zero;
            koiRt.offsetMax = Vector2.zero;

            var deltaBg = EditorUIBuilder.CreatePanel("DeltaBadge", bg.transform, theme, ToolTheme.WarningBg, sliced: true, ppuMult: 4f, raycast: false);
            deltaBg.rectTransform.anchorMin = new Vector2(1f, 0.34f);
            deltaBg.rectTransform.anchorMax = new Vector2(1f, 0.34f);
            deltaBg.rectTransform.pivot = new Vector2(1f, 0f);
            deltaBg.rectTransform.anchoredPosition = new Vector2(-5f, 0f);
            deltaBg.rectTransform.sizeDelta = new Vector2(30f, 18f);
            var deltaTxt = EditorUIBuilder.CreateLabel("DeltaTxt", deltaBg.transform, theme, "+1", ToolTheme.FontBadge, ToolTheme.Warning, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(deltaTxt.rectTransform, 2f, 0f, 2f, 0f);
            deltaBg.gameObject.SetActive(false);

            var bottom = EditorUIBuilder.CreateRect("StepperRow", bg.transform);
            bottom.anchorMin = new Vector2(0f, 0f);
            bottom.anchorMax = new Vector2(1f, 0f);
            bottom.pivot = new Vector2(0.5f, 0f);
            bottom.anchoredPosition = new Vector2(0f, 6f);
            bottom.sizeDelta = new Vector2(-12f, 26f);

            var hlg = bottom.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            var minusBtn = EditorUIBuilder.CreateButton("Minus", bottom, theme, "-", ToolTheme.SurfacePanel, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(minusBtn, minW: 26f, prefW: 26f);

            var countTxt = EditorUIBuilder.CreateLabel("Count", bottom, theme, "×3", ToolTheme.FontBody, ToolTheme.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.AddLayout(countTxt, flexW: 1f);

            var plusBtn = EditorUIBuilder.CreateButton("Plus", bottom, theme, "+", ToolTheme.SurfacePanel, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(plusBtn, minW: 26f, prefW: 26f);

            var cardView = bg.gameObject.AddComponent<TaskCardView>();
            cardView.Wire(bg.rectTransform, bg, accent, cardBtn, idxText, bambooText, koi, deltaBg, deltaTxt, minusBtn, countTxt, plusBtn);
            bg.gameObject.SetActive(false);
            return cardView;
        }

        private static PlaytestOverlayView BuildPlaytestOverlay(Transform parent, ToolTheme theme)
        {
            var bg = EditorUIBuilder.CreatePanel("PlaytestOverlay", parent, theme, ToolTheme.SurfacePanel, sliced: true, ppuMult: 3f, raycast: true);
            EditorUIBuilder.AddLayout(bg, minH: 112f, prefH: 112f);
            var view = bg.gameObject.AddComponent<PlaytestOverlayView>();

            var vlg = bg.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 8, 8);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var row1 = EditorUIBuilder.CreateRect("TopRow", bg.transform);
            EditorUIBuilder.AddLayout(row1, minH: 34f, prefH: 34f);
            var r1Hlg = row1.gameObject.AddComponent<HorizontalLayoutGroup>();
            r1Hlg.spacing = 8f;
            r1Hlg.childAlignment = TextAnchor.MiddleLeft;
            r1Hlg.childControlWidth = true;
            r1Hlg.childControlHeight = true;
            r1Hlg.childForceExpandWidth = false;
            r1Hlg.childForceExpandHeight = false;

            var pondLabel = EditorUIBuilder.CreateLabel("PondLabel", row1, theme, "Hồ: 0 / 12", ToolTheme.FontHeader, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(pondLabel, minW: 105f, prefW: 112f, prefH: 32f);

            var barTrack = EditorUIBuilder.CreatePanel("PondBarTrack", row1, theme, ToolTheme.BgCanvas, sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(barTrack, minW: 110f, flexW: 1f, prefH: 18f);
            var pondBarFill = EditorUIBuilder.CreatePanel("Fill", barTrack.transform, theme, ToolTheme.AccentPrimary, sliced: true, ppuMult: 4f, raycast: false);
            pondBarFill.rectTransform.anchorMin = Vector2.zero;
            pondBarFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            pondBarFill.rectTransform.offsetMin = Vector2.zero;
            pondBarFill.rectTransform.offsetMax = Vector2.zero;

            var undoBtn = EditorUIBuilder.CreateButton("UndoStepBtn", row1, theme, "← Lùi", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(undoBtn, minW: 68f, prefW: 72f, prefH: 32f);

            var resetBtn = EditorUIBuilder.CreateButton("ResetBtn", row1, theme, "Chơi lại", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(resetBtn, minW: 80f, prefW: 84f, prefH: 32f);

            var hintBtn = EditorUIBuilder.CreateButton("HintBtn", row1, theme, "Gợi ý", ToolTheme.SurfaceCard, ToolTheme.AccentSecondary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(hintBtn, minW: 68f, prefW: 72f, prefH: 32f);

            var autoBtn = EditorUIBuilder.CreateButton("AutoRunBtn", row1, theme, "Tự chạy", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(autoBtn, minW: 84f, prefW: 88f, prefH: 32f);
            var autoTxt = autoBtn.GetComponentInChildren<TMP_Text>(true);

            var row2 = EditorUIBuilder.CreateRect("BottomRow", bg.transform);
            EditorUIBuilder.AddLayout(row2, minH: 48f, prefH: 48f);
            var r2Hlg = row2.gameObject.AddComponent<HorizontalLayoutGroup>();
            r2Hlg.spacing = 10f;
            r2Hlg.childAlignment = TextAnchor.MiddleLeft;
            r2Hlg.childControlWidth = true;
            r2Hlg.childControlHeight = true;
            r2Hlg.childForceExpandWidth = false;
            r2Hlg.childForceExpandHeight = false;

            var taskProgRow = EditorUIBuilder.CreateRect("ActiveTasks", row2);
            EditorUIBuilder.AddLayout(taskProgRow, minW: 220f, prefW: 360f, prefH: 44f);
            var tpHlg = taskProgRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            tpHlg.spacing = 6f;
            tpHlg.childControlWidth = true;
            tpHlg.childControlHeight = true;
            tpHlg.childForceExpandWidth = false;
            tpHlg.childForceExpandHeight = false;

            var tBgs = new Image[4];
            var tKois = new KoiIconWidget[4];
            var tTexts = new TMP_Text[4];

            for (int i = 0; i < 4; i++)
            {
                var pill = EditorUIBuilder.CreatePanel($"TaskProg_{i}", taskProgRow, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 4f, raycast: false);
                EditorUIBuilder.AddLayout(pill, minW: 84f, prefW: 88f, prefH: 40f);
                var pHlg = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
                pHlg.padding = new RectOffset(6, 6, 3, 3);
                pHlg.spacing = 4f;
                pHlg.childAlignment = TextAnchor.MiddleCenter;
                pHlg.childControlWidth = true;
                pHlg.childControlHeight = true;
                pHlg.childForceExpandWidth = false;

                var koi = CreateKoiWidget("Koi", pill.transform, theme);
                EditorUIBuilder.AddLayout(koi, minW: 34f, prefW: 34f, prefH: 24f);
                var txt = EditorUIBuilder.CreateLabel("Txt", pill.transform, theme, "0/3", ToolTheme.FontSmall, ToolTheme.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
                EditorUIBuilder.AddLayout(txt, flexW: 1f);

                tBgs[i] = pill;
                tKois[i] = koi;
                tTexts[i] = txt;
            }

            var pondFishRow = EditorUIBuilder.CreateRect("PondFishChips", row2);
            EditorUIBuilder.AddLayout(pondFishRow, flexW: 1f, prefH: 44f);
            var pfHlg = pondFishRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            pfHlg.spacing = 4f;
            pfHlg.childAlignment = TextAnchor.MiddleLeft;
            pfHlg.childControlWidth = true;
            pfHlg.childControlHeight = true;
            pfHlg.childForceExpandWidth = false;

            var pondKoiTemplate = CreateKoiWidget("PondKoiTemplate", bg.transform, theme);
            EditorUIBuilder.AddLayout(pondKoiTemplate, minW: 34f, prefW: 34f, prefH: 26f);
            pondKoiTemplate.gameObject.SetActive(false);

            var resBanner = EditorUIBuilder.CreatePanel("ResultBanner", row2, theme, ToolTheme.SuccessBg, sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(resBanner, minW: 180f, flexW: 1f, prefH: 40f);
            var resTxt = EditorUIBuilder.CreateLabel("ResultTxt", resBanner.transform, theme, "THẮNG!", ToolTheme.FontHeader, ToolTheme.Success, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(resTxt.rectTransform, 8f, 2f, 8f, 2f);
            resBanner.gameObject.SetActive(false);

            view.Wire(pondLabel, pondBarFill, pondFishRow, pondKoiTemplate, tBgs, tKois, tTexts, undoBtn, resetBtn, hintBtn, autoBtn, autoTxt, resBanner, resTxt);
            bg.gameObject.SetActive(false);
            return view;
        }

        private static LaneBoardView BuildLaneBoard(Transform parent, RectTransform dragLayer, ToolTheme theme)
        {
            var root = EditorUIBuilder.CreateRect("LaneBoard", parent);
            EditorUIBuilder.AddLayout(root, minH: 260f, flexH: 1f);
            var view = root.gameObject.AddComponent<LaneBoardView>();

            var columnsRow = EditorUIBuilder.CreateRect("ColumnsRow", root);
            EditorUIBuilder.Stretch(columnsRow);
            var hlg = columnsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            var cols = new LaneColumnView[4];
            for (int i = 0; i < 4; i++)
                cols[i] = BuildLaneColumn(columnsRow, i, theme);

            var fishTemplate = BuildFishCardTemplate(root, theme);

            // DragGhost on DragOverlayLayer
            var ghostBg = EditorUIBuilder.CreatePanel("DragGhost", dragLayer, theme, ToolTheme.SurfaceSelected, sliced: true, ppuMult: 4f, raycast: false);
            ghostBg.rectTransform.sizeDelta = new Vector2(210f, 48f);
            var gHlg = ghostBg.gameObject.AddComponent<HorizontalLayoutGroup>();
            gHlg.padding = new RectOffset(10, 10, 4, 4);
            gHlg.spacing = 8f;
            gHlg.childAlignment = TextAnchor.MiddleLeft;
            gHlg.childControlWidth = true;
            gHlg.childControlHeight = true;
            gHlg.childForceExpandWidth = false;

            var ghostKoi = CreateKoiWidget("GhostKoi", ghostBg.transform, theme);
            EditorUIBuilder.AddLayout(ghostKoi, minW: 48f, prefW: 48f, prefH: 30f);

            var ghostLabel = EditorUIBuilder.CreateLabel("GhostLabel", ghostBg.transform, theme, "Đỏ", ToolTheme.FontBody, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(ghostLabel, flexW: 1f);
            ghostBg.gameObject.SetActive(false);

            view.Wire(cols, fishTemplate, dragLayer, ghostBg.rectTransform, ghostKoi, ghostLabel);
            return view;
        }

        private static LaneColumnView BuildLaneColumn(Transform parent, int laneIdx, ToolTheme theme)
        {
            var colBg = EditorUIBuilder.CreatePanel($"LaneCol_{laneIdx}", parent, theme, ToolTheme.SurfacePanel, sliced: true, ppuMult: 3f, raycast: true);
            EditorUIBuilder.AddLayout(colBg, minW: 140f, flexW: 1f);
            var colView = colBg.gameObject.AddComponent<LaneColumnView>();

            var vlg = colBg.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var header = EditorUIBuilder.CreateRect("LaneHeader", colBg.transform);
            EditorUIBuilder.AddLayout(header, minH: 36f, prefH: 36f);
            var hHlg = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            hHlg.spacing = 6f;
            hHlg.childAlignment = TextAnchor.MiddleLeft;
            hHlg.childControlWidth = true;
            hHlg.childControlHeight = true;
            hHlg.childForceExpandWidth = false;
            hHlg.childForceExpandHeight = false;

            var title = EditorUIBuilder.CreateLabel("Title", header, theme, $"Rãnh {laneIdx + 1}", ToolTheme.FontHeader, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(title, minW: 58f, flexW: 1f, prefH: 32f);

            var countTxt = EditorUIBuilder.CreateLabel("Count", header, theme, "0 cá", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineRight);
            EditorUIBuilder.AddLayout(countTxt, minW: 42f, prefW: 48f, prefH: 32f);

            var mechRow = EditorUIBuilder.CreateRect("MechRow", colBg.transform);
            EditorUIBuilder.AddLayout(mechRow, minH: 30f, prefH: 30f);
            var mHlg = mechRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            mHlg.spacing = 6f;
            mHlg.childControlWidth = true;
            mHlg.childControlHeight = true;
            mHlg.childForceExpandWidth = true;
            mHlg.childForceExpandHeight = true;

            var caveBtn = EditorUIBuilder.CreateButton("CaveBtn", mechRow, theme, "Hang: 0", ToolTheme.SurfaceCard, ToolTheme.TextSecondary, ToolTheme.FontSmall);
            var caveTxt = caveBtn.GetComponentInChildren<TMP_Text>(true);

            var bambooBtn = EditorUIBuilder.CreateButton("BambooBtn", mechRow, theme, "Tre: —", ToolTheme.SurfaceCard, ToolTheme.TextSecondary, ToolTheme.FontSmall);
            var bambooTxt = bambooBtn.GetComponentInChildren<TMP_Text>(true);

            var headHint = EditorUIBuilder.CreateRect("HeadHint", colBg.transform);
            EditorUIBuilder.AddLayout(headHint, minH: 20f, prefH: 20f);
            var headLbl = EditorUIBuilder.CreateLabel("Lbl", headHint, theme, "▲ Đầu rãnh (ra hồ trước)", ToolTheme.FontBadge, ToolTheme.AccentPrimary, TextAlignmentOptions.MidlineLeft);
            EditorUIBuilder.Stretch(headLbl.rectTransform, 2f, 0f, 2f, 0f);

            var lockBanner = EditorUIBuilder.CreatePanel("LockBanner", colBg.transform, theme, ToolTheme.WarningBg, sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(lockBanner, minH: 28f, prefH: 28f);
            var lockTxt = EditorUIBuilder.CreateLabel("LockTxt", lockBanner.transform, theme, "Khóa Tre", ToolTheme.FontBadge, ToolTheme.Warning, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(lockTxt.rectTransform, 6f, 2f, 6f, 2f);
            lockBanner.gameObject.SetActive(false);

            var scroll = EditorUIBuilder.CreateVerticalScrollView($"LaneScroll_{laneIdx}", colBg.transform, out var content, spacing: 6f, padding: new RectOffset(2, 2, 2, 2));
            EditorUIBuilder.AddLayout(scroll, minH: 140f, flexH: 1f);

            var caveDiv = EditorUIBuilder.CreatePanel("CaveDivider", content, theme, ToolTheme.SurfaceCaveTint, sliced: true, ppuMult: 4f, raycast: true);
            EditorUIBuilder.AddLayout(caveDiv, minH: 28f, prefH: 28f);
            var cdHlg = caveDiv.gameObject.AddComponent<HorizontalLayoutGroup>();
            cdHlg.padding = new RectOffset(4, 4, 2, 2);
            cdHlg.spacing = 4f;
            cdHlg.childAlignment = TextAnchor.MiddleCenter;
            cdHlg.childControlWidth = true;
            cdHlg.childControlHeight = true;
            cdHlg.childForceExpandWidth = false;

            var caveUpBtn = EditorUIBuilder.CreateButton("CaveUpBtn", caveDiv.transform, theme, "▲", ToolTheme.SurfaceCard, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(caveUpBtn, minW: 26f, prefW: 26f, prefH: 22f);
            var upTxt = caveUpBtn.GetComponentInChildren<TMP_Text>(true);
            if (upTxt != null) EditorUIBuilder.Stretch(upTxt.rectTransform, 1f, 0f, 1f, 0f);

            var caveDivTxt = EditorUIBuilder.CreateLabel("DivTxt", caveDiv.transform, theme, "Hang (0)", ToolTheme.FontBadge, ToolTheme.AccentSecondary, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.AddLayout(caveDivTxt, flexW: 1f, prefH: 22f);

            var caveDownBtn = EditorUIBuilder.CreateButton("CaveDownBtn", caveDiv.transform, theme, "▼", ToolTheme.SurfaceCard, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(caveDownBtn, minW: 26f, prefW: 26f, prefH: 22f);
            var downTxt = caveDownBtn.GetComponentInChildren<TMP_Text>(true);
            if (downTxt != null) EditorUIBuilder.Stretch(downTxt.rectTransform, 1f, 0f, 1f, 0f);
            caveDiv.gameObject.SetActive(false);

            var caveEndDiv = EditorUIBuilder.CreatePanel("CaveEndDivider", content, theme, new Color(0.18f, 0.25f, 0.36f, 0.55f), sliced: true, ppuMult: 4f, raycast: true);
            EditorUIBuilder.AddLayout(caveEndDiv, minH: 22f, prefH: 22f);
            var caveEndDivTxt = EditorUIBuilder.CreateLabel("EndDivTxt", caveEndDiv.transform, theme, "Phía sau Hang", ToolTheme.FontBadge, ToolTheme.TextSecondary, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(caveEndDivTxt.rectTransform, 6f, 0f, 6f, 0f);
            caveEndDiv.gameObject.SetActive(false);

            var addBtn = EditorUIBuilder.CreateButton("AddFishBtn", colBg.transform, theme, "+ Thêm cá", ToolTheme.SurfaceCard, ToolTheme.AccentPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(addBtn, minH: 38f, prefH: 38f);

            var ptTapBtn = EditorUIBuilder.CreateButton("PlaytestTapBtn", colBg.transform, theme, "Thả cá đầu rãnh", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(ptTapBtn, minH: 40f, prefH: 40f);
            var ptTapTxt = ptTapBtn.GetComponentInChildren<TMP_Text>(true);
            ptTapBtn.gameObject.SetActive(false);

            colView.Wire(colBg.rectTransform, colBg, title, countTxt, caveBtn, caveTxt, bambooBtn, bambooTxt, lockBanner.gameObject, lockTxt, content, caveDiv.rectTransform, caveDivTxt, caveUpBtn, caveDownBtn, caveEndDiv.rectTransform, caveEndDivTxt, addBtn, ptTapBtn, ptTapTxt);
            return colView;
        }

        private static FishCardView BuildFishCardTemplate(Transform parent, ToolTheme theme)
        {
            var bg = EditorUIBuilder.CreatePanel("FishCardTemplate", parent, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 4f, raycast: true);
            EditorUIBuilder.AddLayout(bg, minH: 50f, prefH: 50f);

            var hlg = bg.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 4, 4);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var idxTxt = EditorUIBuilder.CreateLabel("Idx", bg.transform, theme, "#1", ToolTheme.FontSmall, ToolTheme.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(idxTxt, minW: 28f, prefW: 30f, prefH: 32f);

            var koi = CreateKoiWidget("Koi", bg.transform, theme);
            EditorUIBuilder.AddLayout(koi, minW: 48f, prefW: 52f, prefH: 34f);

            var nameTxt = EditorUIBuilder.CreateLabel("ColorName", bg.transform, theme, "Đỏ-Vàng", ToolTheme.FontBody, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(nameTxt, minW: 50f, flexW: 1f, prefH: 32f);

            var cloudBg = EditorUIBuilder.CreatePanel("CloudBadge", bg.transform, theme, new Color(0.58f, 0.64f, 0.72f, 0.25f), sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(cloudBg, minW: 38f, prefW: 38f, prefH: 24f);
            var cloudTxt = EditorUIBuilder.CreateLabel("Txt", cloudBg.transform, theme, "Mây", ToolTheme.FontBadge, ToolTheme.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(cloudTxt.rectTransform, 2f, 0f, 2f, 0f);
            cloudBg.gameObject.SetActive(false);

            var schoolBg = EditorUIBuilder.CreatePanel("SchoolBadge", bg.transform, theme, new Color(0.22f, 0.74f, 0.97f, 0.22f), sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(schoolBg, minW: 34f, prefW: 34f, prefH: 24f);
            var schoolTxt = EditorUIBuilder.CreateLabel("Txt", schoolBg.transform, theme, "×3", ToolTheme.FontBadge, ToolTheme.AccentSecondary, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(schoolTxt.rectTransform, 2f, 0f, 2f, 0f);
            schoolBg.gameObject.SetActive(false);

            var caveBg = EditorUIBuilder.CreatePanel("CaveBadge", bg.transform, theme, new Color(0.98f, 0.75f, 0.14f, 0.16f), sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(caveBg, minW: 40f, prefW: 40f, prefH: 24f);
            var caveTxt = EditorUIBuilder.CreateLabel("Txt", caveBg.transform, theme, "Hang", ToolTheme.FontBadge, ToolTheme.Warning, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(caveTxt.rectTransform, 2f, 0f, 2f, 0f);
            caveBg.gameObject.SetActive(false);

            var card = bg.gameObject.AddComponent<FishCardView>();
            card.Wire(bg.rectTransform, bg, idxTxt, koi, nameTxt, cloudBg.gameObject, schoolBg.gameObject, schoolTxt, caveBg.gameObject);
            bg.gameObject.SetActive(false);
            return card;
        }

        private static InspectorPanelView BuildInspector(Transform parent, ToolTheme theme)
        {
            var bg = EditorUIBuilder.CreatePanel("InspectorPanel", parent, theme, ToolTheme.SurfacePanel, sliced: true, ppuMult: 3f, raycast: true);
            EditorUIBuilder.AddLayout(bg, minW: 340f, prefW: 356f);
            var view = bg.gameObject.AddComponent<InspectorPanelView>();

            var vlg = bg.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 12, 12);
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var tabBar = EditorUIBuilder.CreatePanel("TabBar", bg.transform, theme, ToolTheme.BgCanvas, sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(tabBar, minH: 40f, prefH: 40f);
            var tHlg = tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            tHlg.padding = new RectOffset(4, 4, 4, 4);
            tHlg.spacing = 4f;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;
            tHlg.childForceExpandWidth = true;
            tHlg.childForceExpandHeight = true;

            var tabBrushBtn = EditorUIBuilder.CreateButton("TabBrush", tabBar.transform, theme, "Cọ vẽ", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontBadge);
            var tabSettingsBtn = EditorUIBuilder.CreateButton("TabSettings", tabBar.transform, theme, "Cài đặt", ToolTheme.BgCanvas, ToolTheme.TextSecondary, ToolTheme.FontBadge);
            var tabGenBtn = EditorUIBuilder.CreateButton("TabGen", tabBar.transform, theme, "Sinh màn", ToolTheme.BgCanvas, ToolTheme.TextSecondary, ToolTheme.FontBadge);
            var tabDiagBtn = EditorUIBuilder.CreateButton("TabDiag", tabBar.transform, theme, "Kiểm tra", ToolTheme.BgCanvas, ToolTheme.TextSecondary, ToolTheme.FontBadge);

            var pages = EditorUIBuilder.CreateRect("Pages", bg.transform);
            EditorUIBuilder.AddLayout(pages, minH: 200f, flexH: 1f);

            // --- Page 1: Brush ---
            var brushScroll = EditorUIBuilder.CreateVerticalScrollView("BrushScroll", pages, out var bContent, spacing: 10f, padding: new RectOffset(2, 2, 2, 6));
            EditorUIBuilder.Stretch(brushScroll.GetComponent<RectTransform>());

            EditorUIBuilder.AddLayout(EditorUIBuilder.CreateLabel("LblMode", bContent, theme, "Công cụ thao tác", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold), prefH: 20f);

            var row1 = EditorUIBuilder.CreateRect("BrushRow1", bContent);
            EditorUIBuilder.AddLayout(row1, minH: 36f, prefH: 36f);
            var h1 = row1.gameObject.AddComponent<HorizontalLayoutGroup>();
            h1.spacing = 6f;
            h1.childControlWidth = true;
            h1.childControlHeight = true;
            h1.childForceExpandWidth = true;
            h1.childForceExpandHeight = true;

            var brushPaintBtn = EditorUIBuilder.CreateButton("PaintBtn", row1, theme, "Sơn màu (Q)", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontBadge);
            var brushCloudBtn = EditorUIBuilder.CreateButton("CloudBtn", row1, theme, "Mây (W)", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontBadge);
            var brushSchoolBtn = EditorUIBuilder.CreateButton("SchoolBtn", row1, theme, "Đàn ×3/4 (E)", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontBadge);

            var row2 = EditorUIBuilder.CreateRect("BrushRow2", bContent);
            EditorUIBuilder.AddLayout(row2, minH: 34f, prefH: 34f);
            var h2 = row2.gameObject.AddComponent<HorizontalLayoutGroup>();
            h2.spacing = 6f;
            h2.childControlWidth = true;
            h2.childControlHeight = true;
            h2.childForceExpandWidth = true;
            h2.childForceExpandHeight = true;

            var brushEraseBtn = EditorUIBuilder.CreateButton("EraseBtn", row2, theme, "Xóa cá (R)", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontBadge);
            var brushSelectBtn = EditorUIBuilder.CreateButton("SelectBtn", row2, theme, "Chọn / Kéo thả", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontBadge);

            var previewBg = EditorUIBuilder.CreatePanel("ActiveColorCard", bContent, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(previewBg, minH: 46f, prefH: 46f);
            var pHlg = previewBg.gameObject.AddComponent<HorizontalLayoutGroup>();
            pHlg.padding = new RectOffset(10, 10, 4, 4);
            pHlg.spacing = 10f;
            pHlg.childAlignment = TextAnchor.MiddleLeft;
            pHlg.childControlWidth = true;
            pHlg.childControlHeight = true;
            pHlg.childForceExpandWidth = false;

            var activeColorKoi = CreateKoiWidget("PreviewKoi", previewBg.transform, theme);
            EditorUIBuilder.AddLayout(activeColorKoi, minW: 52f, prefW: 52f, prefH: 34f);
            var activeColorName = EditorUIBuilder.CreateLabel("PreviewName", previewBg.transform, theme, "Đang chọn: Đỏ (Đơn sắc)", ToolTheme.FontBody, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(activeColorName, flexW: 1f);

            EditorUIBuilder.AddLayout(EditorUIBuilder.CreateLabel("LblMono", bContent, theme, "Đơn sắc (Phím 1-7)", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold), prefH: 20f);

            var monoRow = EditorUIBuilder.CreateRect("MonoSwatches", bContent);
            EditorUIBuilder.AddLayout(monoRow, minH: 40f, prefH: 40f);
            var mHlg = monoRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            mHlg.spacing = 6f;
            mHlg.childAlignment = TextAnchor.MiddleCenter;
            mHlg.childControlWidth = true;
            mHlg.childControlHeight = true;
            mHlg.childForceExpandWidth = true;
            mHlg.childForceExpandHeight = true;

            var monoButtons = new Button[7];
            var monoRings = new Image[7];
            for (int i = 0; i < 7; i++)
            {
                var ring = EditorUIBuilder.CreatePanel($"MonoRing_{i}", monoRow, theme, i == 0 ? ToolTheme.AccentPrimary : ToolTheme.Border, sliced: true, ppuMult: 4f, raycast: false);
                var fill = EditorUIBuilder.CreatePanel("Fill", ring.transform, theme, theme.GetBaseColor(i), sliced: true, ppuMult: 4f, raycast: true);
                EditorUIBuilder.Stretch(fill.rectTransform, 3f, 3f, 3f, 3f);

                var btn = fill.gameObject.AddComponent<Button>();
                btn.targetGraphic = fill;

                var numLbl = EditorUIBuilder.CreateLabel("Num", fill.transform, theme, (i + 1).ToString(), ToolTheme.FontBadge, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                EditorUIBuilder.Stretch(numLbl.rectTransform);

                monoRings[i] = ring;
                monoButtons[i] = btn;
            }

            var biHeader = EditorUIBuilder.CreateRect("BiHeader", bContent);
            EditorUIBuilder.AddLayout(biHeader, minH: 26f, prefH: 26f);
            var bhHlg = biHeader.gameObject.AddComponent<HorizontalLayoutGroup>();
            bhHlg.spacing = 6f;
            bhHlg.childControlWidth = true;
            bhHlg.childControlHeight = true;
            bhHlg.childForceExpandWidth = false;

            var biLbl = EditorUIBuilder.CreateLabel("LblBi", biHeader, theme, "Nhị sắc", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(biLbl, flexW: 1f);

            var biFilterBtn = EditorUIBuilder.CreateButton("BiFilterBtn", biHeader, theme, "Trong màn (0)", ToolTheme.SurfaceCard, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(biFilterBtn, minW: 118f, prefW: 122f, prefH: 26f);
            var biFilterBtnText = biFilterBtn.GetComponentInChildren<TMP_Text>(true);

            var biGrid = EditorUIBuilder.CreateRect("BiGrid", bContent);
            var grid = biGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(158f, 42f);
            grid.spacing = new Vector2(6f, 6f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            var gridFitter = biGrid.gameObject.AddComponent<ContentSizeFitter>();
            gridFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var biSwatches = new BiSwatchView[21];
            int biIdx = 0;
            for (int a = 0; a < 7; a++)
            {
                for (int b = a + 1; b < 7; b++)
                {
                    var kc = KoiColor.Bi(a, b);
                    var swBg = EditorUIBuilder.CreatePanel($"Bi_{a}_{b}", biGrid, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 4f, raycast: true);
                    var btn = swBg.gameObject.AddComponent<Button>();
                    btn.targetGraphic = swBg;

                    var hlg = swBg.gameObject.AddComponent<HorizontalLayoutGroup>();
                    hlg.padding = new RectOffset(5, 5, 3, 3);
                    hlg.spacing = 4f;
                    hlg.childAlignment = TextAnchor.MiddleLeft;
                    hlg.childControlWidth = true;
                    hlg.childControlHeight = true;
                    hlg.childForceExpandWidth = false;

                    var koi = CreateKoiWidget("Koi", swBg.transform, theme);
                    EditorUIBuilder.AddLayout(koi, minW: 36f, prefW: 36f, prefH: 26f);

                    var lbl = EditorUIBuilder.CreateLabel("Lbl", swBg.transform, theme, ToolTheme.GetColorShortName(kc), ToolTheme.FontBadge, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                    EditorUIBuilder.AddLayout(lbl, flexW: 1f);

                    var sw = swBg.gameObject.AddComponent<BiSwatchView>();
                    sw.Wire(kc, btn, swBg, koi, lbl);
                    biSwatches[biIdx++] = sw;
                }
            }

            EditorUIBuilder.AddLayout(EditorUIBuilder.CreateLabel("LblHelpers", bContent, theme, "Tiện ích tự động", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold), prefH: 22f);

            var syncTasksBtn = EditorUIBuilder.CreateButton("SyncTasksBtn", bContent, theme, "Đồng bộ Task theo Cá trên rãnh", ToolTheme.SurfaceCard, ToolTheme.AccentPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(syncTasksBtn, minH: 36f, prefH: 36f);

            var fillFishBtn = EditorUIBuilder.CreateButton("FillFishBtn", bContent, theme, "Bù / Cắt Cá cho khớp Task", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(fillFishBtn, minH: 36f, prefH: 36f);

            var shuffleBtn = EditorUIBuilder.CreateButton("ShuffleBtn", bContent, theme, "Xáo trộn vị trí cá (giữ số lượng)", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(shuffleBtn, minH: 36f, prefH: 36f);

            // --- Page 2: Settings ---
            var settingsScroll = EditorUIBuilder.CreateVerticalScrollView("SettingsScroll", pages, out var sContent, spacing: 10f, padding: new RectOffset(2, 2, 2, 6));
            EditorUIBuilder.Stretch(settingsScroll.GetComponent<RectTransform>());

            var levelNumStepper = BuildStepperRow(sContent, theme, "Số màn (Level)", "1");

            EditorUIBuilder.AddLayout(EditorUIBuilder.CreateLabel("LblDiff", sContent, theme, "Độ khó", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold), prefH: 20f);
            var diffRow = EditorUIBuilder.CreateRect("DiffRow", sContent);
            EditorUIBuilder.AddLayout(diffRow, minH: 34f, prefH: 34f);
            var dHlg = diffRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            dHlg.spacing = 4f;
            dHlg.childControlWidth = true;
            dHlg.childControlHeight = true;
            dHlg.childForceExpandWidth = true;
            dHlg.childForceExpandHeight = true;

            var diffBtns = new Button[4];
            var diffNames = new[] { "Normal", "Bonus", "Hard", "Super" };
            for (int i = 0; i < 4; i++)
                diffBtns[i] = EditorUIBuilder.CreateButton($"Diff_{diffNames[i]}", diffRow, theme, diffNames[i], ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontBadge);

            var pondCapStepper = BuildStepperRow(sContent, theme, "Sức chứa Hồ (6–20)", "12");

            EditorUIBuilder.AddLayout(EditorUIBuilder.CreateLabel("LblSlots", sContent, theme, "Số ô Task hoạt động (2–4)", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold), prefH: 20f);
            var slotRow = EditorUIBuilder.CreateRect("SlotRow", sContent);
            EditorUIBuilder.AddLayout(slotRow, minH: 34f, prefH: 34f);
            var sHlg = slotRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            sHlg.spacing = 6f;
            sHlg.childControlWidth = true;
            sHlg.childControlHeight = true;
            sHlg.childForceExpandWidth = true;
            sHlg.childForceExpandHeight = true;

            var slotBtns = new Button[3];
            for (int i = 0; i < 3; i++)
                slotBtns[i] = EditorUIBuilder.CreateButton($"Slot_{i + 2}", slotRow, theme, $"{i + 2} ô", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontSmall);

            EditorUIBuilder.AddLayout(EditorUIBuilder.CreateLabel("LblLanes", sContent, theme, "Số rãnh cá (1–4)", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold), prefH: 20f);
            var laneRow = EditorUIBuilder.CreateRect("LaneCountRow", sContent);
            EditorUIBuilder.AddLayout(laneRow, minH: 34f, prefH: 34f);
            var lHlg = laneRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            lHlg.spacing = 6f;
            lHlg.childControlWidth = true;
            lHlg.childControlHeight = true;
            lHlg.childForceExpandWidth = true;
            lHlg.childForceExpandHeight = true;

            var laneCountBtns = new Button[4];
            for (int i = 0; i < 4; i++)
                laneCountBtns[i] = EditorUIBuilder.CreateButton($"Lanes_{i + 1}", laneRow, theme, $"{i + 1} rãnh", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontSmall);

            var gemsStepper = BuildStepperRow(sContent, theme, "Thưởng Gem", "50");

            EditorUIBuilder.AddLayout(EditorUIBuilder.CreateLabel("LblNote", sContent, theme, "Ghi chú thiết kế", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold), prefH: 20f);
            var noteInput = EditorUIBuilder.CreateInputField("NoteInput", sContent, theme, "Nhập ghi chú màn chơi...", ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(noteInput, minH: 46f, prefH: 46f);

            var openGenTabBtn = EditorUIBuilder.CreateButton("OpenGenTabBtn", sContent, theme, "Mở tab Sinh màn & Auto-Tune WR...", ToolTheme.AccentSecondary, ToolTheme.AccentPrimaryDark, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(openGenTabBtn, minH: 38f, prefH: 38f);

            settingsScroll.gameObject.SetActive(false);

            // --- Page 3: Dual-Mode Quick Generator ---
            var (genRoot, quickGenPanel) = BuildQuickGenPage(pages, theme);
            genRoot.SetActive(false);

            // --- Page 4: Diagnostics ---
            var diagScroll = EditorUIBuilder.CreateVerticalScrollView("DiagScroll", pages, out var dContent, spacing: 10f, padding: new RectOffset(2, 2, 2, 6));
            EditorUIBuilder.Stretch(diagScroll.GetComponent<RectTransform>());

            var valBanner = EditorUIBuilder.CreatePanel("ValBanner", dContent, theme, ToolTheme.SuccessBg, sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(valBanner, minH: 42f, prefH: 42f);
            var valTitle = EditorUIBuilder.CreateLabel("ValTitle", valBanner.transform, theme, "Cấu trúc hợp lệ", ToolTheme.FontBody, ToolTheme.Success, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(valTitle.rectTransform, 10f, 4f, 10f, 4f);

            EditorUIBuilder.AddLayout(EditorUIBuilder.CreateLabel("LblBalance", dContent, theme, "Cân bằng màu (Task / Cá trên rãnh)", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold), prefH: 22f);

            var balRoot = EditorUIBuilder.CreateRect("BalanceList", dContent);
            var bVlg = balRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            bVlg.spacing = 4f;
            bVlg.childControlWidth = true;
            bVlg.childControlHeight = true;
            bVlg.childForceExpandWidth = true;
            bVlg.childForceExpandHeight = false;
            var bFit = balRoot.gameObject.AddComponent<ContentSizeFitter>();
            bFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var balTemplate = BuildBalanceRowTemplate(diagScroll.transform, theme);

            var solveBtn = EditorUIBuilder.CreateButton("SolveBtn", dContent, theme, "Giải thử & Đánh giá độ khó", ToolTheme.AccentSecondary, ToolTheme.AccentPrimaryDark, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(solveBtn, minH: 40f, prefH: 40f);

            var slvCardBg = EditorUIBuilder.CreatePanel("SolverCard", dContent, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 3f, raycast: false);
            var sVlg = slvCardBg.gameObject.AddComponent<VerticalLayoutGroup>();
            sVlg.padding = new RectOffset(10, 10, 10, 10);
            sVlg.spacing = 6f;
            sVlg.childControlWidth = true;
            sVlg.childControlHeight = true;
            sVlg.childForceExpandWidth = true;
            sVlg.childForceExpandHeight = false;

            var slvSummary = EditorUIBuilder.CreateLabel("SolverSummary", slvCardBg.transform, theme, "Bấm nút trên để kiểm tra khả năng giải thắng của màn.", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.TopLeft);
            slvSummary.textWrappingMode = TextWrappingModes.Normal;
            slvSummary.overflowMode = TextOverflowModes.Overflow;
            EditorUIBuilder.AddLayout(slvSummary, minH: 36f);

            var slvMoves = EditorUIBuilder.CreateLabel("SolverMoves", slvCardBg.transform, theme, "", ToolTheme.FontBadge, ToolTheme.TextMuted, TextAlignmentOptions.TopLeft);
            slvMoves.textWrappingMode = TextWrappingModes.Normal;
            slvMoves.overflowMode = TextOverflowModes.Overflow;
            slvMoves.gameObject.SetActive(false);

            var autoPlaySolBtn = EditorUIBuilder.CreateButton("AutoPlaySolBtn", slvCardBg.transform, theme, "Chơi thử theo lời giải này", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(autoPlaySolBtn, minH: 36f, prefH: 36f);
            autoPlaySolBtn.gameObject.SetActive(false);

            diagScroll.gameObject.SetActive(false);

            view.Wire(
                tabBrushBtn, tabSettingsBtn, tabGenBtn, tabDiagBtn,
                brushScroll.gameObject, settingsScroll.gameObject, genRoot, diagScroll.gameObject,
                quickGenPanel,
                brushPaintBtn, brushCloudBtn, brushSchoolBtn, brushEraseBtn, brushSelectBtn,
                activeColorKoi, activeColorName, monoButtons, monoRings,
                biFilterBtn, biFilterBtnText, biSwatches,
                syncTasksBtn, fillFishBtn, shuffleBtn,
                levelNumStepper, diffBtns, pondCapStepper, slotBtns, laneCountBtns, gemsStepper, noteInput,
                openGenTabBtn,
                valBanner, valTitle, balRoot, balTemplate, solveBtn, slvCardBg, slvSummary, slvMoves, autoPlaySolBtn);

            return view;
        }

        private static (GameObject genRoot, QuickGenPanelView panel) BuildQuickGenPage(Transform pages, ToolTheme theme)
        {
            var genRoot = EditorUIBuilder.CreateRect("GenPageRoot", pages);
            EditorUIBuilder.Stretch(genRoot);
            var rootVlg = genRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            rootVlg.spacing = 6f;
            rootVlg.childControlWidth = true;
            rootVlg.childControlHeight = true;
            rootVlg.childForceExpandWidth = true;
            rootVlg.childForceExpandHeight = false;

            var panel = genRoot.gameObject.AddComponent<QuickGenPanelView>();

            // Child 1: Mode Switcher
            var modeSwitchRow = EditorUIBuilder.CreateRect("ModeSwitchRow", genRoot);
            EditorUIBuilder.AddLayout(modeSwitchRow, minH: 34f, prefH: 34f);
            var msHlg = modeSwitchRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            msHlg.spacing = 6f;
            msHlg.childControlWidth = true;
            msHlg.childControlHeight = true;
            msHlg.childForceExpandWidth = true;
            msHlg.childForceExpandHeight = true;

            var modeTargetWrBtn = EditorUIBuilder.CreateButton("ModeTargetWrBtn", modeSwitchRow, theme, "Theo Target WR", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontBadge);
            var modeManualBtn = EditorUIBuilder.CreateButton("ModeManualBtn", modeSwitchRow, theme, "Theo chỉ số đặt", ToolTheme.SurfacePanel, ToolTheme.TextSecondary, ToolTheme.FontBadge);

            // Child 2: Flexible Scroll Area
            var genScroll = EditorUIBuilder.CreateVerticalScrollView("GenScroll", genRoot, out var gContent, spacing: 8f, padding: new RectOffset(2, 2, 2, 6));
            EditorUIBuilder.AddLayout(genScroll, minH: 120f, flexH: 1f);

            // Mode A Section: Theo Target WR
            var targetWrSection = EditorUIBuilder.CreateRect("TargetWrSection", gContent);
            var twVlg = targetWrSection.gameObject.AddComponent<VerticalLayoutGroup>();
            twVlg.spacing = 8f;
            twVlg.childControlWidth = true;
            twVlg.childControlHeight = true;
            twVlg.childForceExpandWidth = true;
            twVlg.childForceExpandHeight = false;

            var wrCard = CreateGenSectionCard("TargetWrCard", targetWrSection, theme, "1. MỤC TIÊU WINRATE");
            var wrCaption = EditorUIBuilder.CreateLabel("WrCaption", wrCard, theme, "Chọn Winrate mong muốn. Tool tự đặt số cá, màu, rãnh, hồ, chướng ngại và Auto-Tune.", ToolTheme.FontBadge, ToolTheme.TextSecondary, TextAlignmentOptions.TopLeft);
            wrCaption.textWrappingMode = TextWrappingModes.Normal;
            wrCaption.overflowMode = TextOverflowModes.Overflow;
            EditorUIBuilder.AddLayout(wrCaption, minH: 30f);

            var targetWrStepper = BuildCompactStepperRow(wrCard, theme, "Target Smart WR", "80%");

            var wrPreRow = EditorUIBuilder.CreateRect("WrPresets", wrCard);
            EditorUIBuilder.AddLayout(wrPreRow, minH: 28f, prefH: 28f);
            var wpHlg = wrPreRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            wpHlg.spacing = 4f;
            wpHlg.childControlWidth = true;
            wpHlg.childControlHeight = true;
            wpHlg.childForceExpandWidth = true;
            wpHlg.childForceExpandHeight = true;

            var wrPresetBtns = new Button[4];
            var wrLabels = new[] { "SH 38%", "Hard 58%", "Norm 85%", "Bn 97%" };
            for (int i = 0; i < 4; i++)
                wrPresetBtns[i] = EditorUIBuilder.CreateButton($"WrPre_{i}", wrPreRow, theme, wrLabels[i], ToolTheme.SurfacePanel, ToolTheme.TextSecondary, ToolTheme.FontBadge);

            var suggestWrBtn = EditorUIBuilder.CreateButton("SuggestWrBtn", wrCard, theme, "Gợi ý WR theo Level", ToolTheme.SurfacePanel, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(suggestWrBtn, minH: 30f, prefH: 30f);

            var simRunsStepper = BuildCompactStepperRow(wrCard, theme, "Số ván Bot (Runs)", "60");

            var autoProfCard = CreateGenSectionCard("AutoProfileCard", targetWrSection, theme, "2. BỘ CHỈ SỐ TỰ ĐẶT");
            var autoProfileTitleText = EditorUIBuilder.CreateLabel("AutoProfTitle", autoProfCard, theme, "Dự kiến tự đặt cho Target 80%:", ToolTheme.FontBadge, ToolTheme.AccentPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(autoProfileTitleText, minH: 20f);

            var autoProfileSummaryText = EditorUIBuilder.CreateLabel("AutoProfSummary", autoProfCard, theme, "Độ khó: Normal", ToolTheme.FontBadge, ToolTheme.TextPrimary, TextAlignmentOptions.TopLeft);
            autoProfileSummaryText.textWrappingMode = TextWrappingModes.Normal;
            autoProfileSummaryText.overflowMode = TextOverflowModes.Overflow;
            EditorUIBuilder.AddLayout(autoProfileSummaryText, minH: 76f);

            var switchToManualBtn = EditorUIBuilder.CreateButton("SwitchToManualBtn", autoProfCard, theme, "Chỉnh tay bộ chỉ số này >", ToolTheme.SurfacePanel, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(switchToManualBtn, minH: 30f, prefH: 30f);

            // Mode B Section: Theo Chi So Dat
            var manualSection = EditorUIBuilder.CreateRect("ManualSection", gContent);
            var manVlg = manualSection.gameObject.AddComponent<VerticalLayoutGroup>();
            manVlg.spacing = 8f;
            manVlg.childControlWidth = true;
            manVlg.childControlHeight = true;
            manVlg.childForceExpandWidth = true;
            manVlg.childForceExpandHeight = false;

            var blueprintBtn = EditorUIBuilder.CreateButton("BlueprintBtn", manualSection, theme, "Điền chuẩn theo Level (Blueprint V5)", ToolTheme.AccentSecondary, ToolTheme.AccentPrimaryDark, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(blueprintBtn, minH: 32f, prefH: 32f);

            var stCard = CreateGenSectionCard("StructCard", manualSection, theme, "1. CẤU TRÚC & SỐ CÁ");
            var fishCountStepper = BuildCompactStepperRow(stCard, theme, "Tổng số cá", "45");
            var taskSizeStepper = BuildCompactStepperRow(stCard, theme, "Cá mỗi Task", "×3");

            var seedRow = EditorUIBuilder.CreateRect("SeedRow", stCard);
            EditorUIBuilder.AddLayout(seedRow, minH: 32f, prefH: 32f);
            var sdHlg = seedRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            sdHlg.spacing = 4f;
            sdHlg.childAlignment = TextAnchor.MiddleLeft;
            sdHlg.childControlWidth = true;
            sdHlg.childControlHeight = true;
            sdHlg.childForceExpandWidth = false;
            sdHlg.childForceExpandHeight = false;

            var sdLbl = EditorUIBuilder.CreateLabel("Lbl", seedRow, theme, "Seed", ToolTheme.FontBadge, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            EditorUIBuilder.AddLayout(sdLbl, minW: 36f, prefW: 38f, prefH: 30f);
            var sdMinus = EditorUIBuilder.CreateButton("Minus", seedRow, theme, "-", ToolTheme.SurfacePanel, ToolTheme.TextPrimary, ToolTheme.FontHeader);
            EditorUIBuilder.AddLayout(sdMinus, minW: 28f, prefW: 28f, prefH: 30f);
            var sdValInput = CreateCenteredNumericInput("ValInput", seedRow, theme, "30100", ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(sdValInput, flexW: 1f, prefH: 30f);
            var sdPlus = EditorUIBuilder.CreateButton("Plus", seedRow, theme, "+", ToolTheme.SurfacePanel, ToolTheme.TextPrimary, ToolTheme.FontHeader);
            EditorUIBuilder.AddLayout(sdPlus, minW: 28f, prefW: 28f, prefH: 30f);
            var rndSeedBtn = EditorUIBuilder.CreateButton("RndBtn", seedRow, theme, "Ngẫu nhiên", ToolTheme.SurfacePanel, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(rndSeedBtn, minW: 86f, prefW: 88f, prefH: 30f);
            var seedStepper = new StepperBinding { minusBtn = sdMinus, plusBtn = sdPlus, valueText = sdValInput.textComponent, inputField = sdValInput };

            var laneRow = EditorUIBuilder.CreateRect("GenLaneRow", stCard);
            EditorUIBuilder.AddLayout(laneRow, minH: 28f, prefH: 28f);
            var glHlg = laneRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            glHlg.spacing = 4f;
            glHlg.childControlWidth = true;
            glHlg.childControlHeight = true;
            glHlg.childForceExpandWidth = true;
            glHlg.childForceExpandHeight = true;
            var laneBtns = new Button[3];
            for (int i = 0; i < 3; i++)
                laneBtns[i] = EditorUIBuilder.CreateButton($"GLane_{i + 2}", laneRow, theme, $"{i + 2} rãnh", ToolTheme.SurfacePanel, ToolTheme.TextPrimary, ToolTheme.FontBadge);

            var slotRow = EditorUIBuilder.CreateRect("GenSlotRow", stCard);
            EditorUIBuilder.AddLayout(slotRow, minH: 28f, prefH: 28f);
            var gsHlg = slotRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            gsHlg.spacing = 4f;
            gsHlg.childControlWidth = true;
            gsHlg.childControlHeight = true;
            gsHlg.childForceExpandWidth = true;
            gsHlg.childForceExpandHeight = true;
            var slotBtns = new Button[3];
            for (int i = 0; i < 3; i++)
                slotBtns[i] = EditorUIBuilder.CreateButton($"GSlot_{i + 2}", slotRow, theme, $"{i + 2} ô Task", ToolTheme.SurfacePanel, ToolTheme.TextPrimary, ToolTheme.FontBadge);

            var pondCapStepper = BuildCompactStepperRow(stCard, theme, "Sức chứa Hồ (6-20)", "12");

            var colCard = CreateGenSectionCard("ColorCard", manualSection, theme, "2. MÀU SẮC & TỶ LỆ ĐƠN / NHỊ");

            var modeRow = EditorUIBuilder.CreateRect("ColorModeRow", colCard);
            EditorUIBuilder.AddLayout(modeRow, minH: 30f, prefH: 30f);
            var cmHlg = modeRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            cmHlg.spacing = 6f;
            cmHlg.childControlWidth = true;
            cmHlg.childControlHeight = true;
            cmHlg.childForceExpandWidth = true;
            cmHlg.childForceExpandHeight = true;
            var colorModeAutoBtn = EditorUIBuilder.CreateButton("ModeAuto", modeRow, theme, "Số lượng tự động", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontBadge);
            var colorModeCustomBtn = EditorUIBuilder.CreateButton("ModeCustom", modeRow, theme, "Chọn màu cụ thể", ToolTheme.SurfacePanel, ToolTheme.TextSecondary, ToolTheme.FontBadge);

            var autoColorGroup = EditorUIBuilder.CreateRect("AutoColorGroup", colCard);
            var acVlg = autoColorGroup.gameObject.AddComponent<VerticalLayoutGroup>();
            acVlg.spacing = 6f;
            acVlg.childControlWidth = true;
            acVlg.childControlHeight = true;
            acVlg.childForceExpandWidth = true;
            acVlg.childForceExpandHeight = false;
            var monoCountStepper = BuildCompactStepperRow(autoColorGroup, theme, "Màu Đơn sắc (0-7)", "2");
            var biCountStepper = BuildCompactStepperRow(autoColorGroup, theme, "Loại Nhị sắc (0-21)", "0");

            var customColorGroup = EditorUIBuilder.CreateRect("CustomColorGroup", colCard);
            var ccVlg = customColorGroup.gameObject.AddComponent<VerticalLayoutGroup>();
            ccVlg.spacing = 6f;
            ccVlg.childControlWidth = true;
            ccVlg.childControlHeight = true;
            ccVlg.childForceExpandWidth = true;
            ccVlg.childForceExpandHeight = false;

            var pickRow = EditorUIBuilder.CreateRect("PickRow", customColorGroup);
            EditorUIBuilder.AddLayout(pickRow, minH: 26f, prefH: 26f);
            var pkHlg = pickRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            pkHlg.spacing = 4f;
            pkHlg.childControlWidth = true;
            pkHlg.childControlHeight = true;
            pkHlg.childForceExpandWidth = true;
            pkHlg.childForceExpandHeight = true;
            var pickFromLevelBtn = EditorUIBuilder.CreateButton("PickFromLevel", pickRow, theme, "Từ màn", ToolTheme.SurfacePanel, ToolTheme.AccentPrimary, ToolTheme.FontBadge);
            var pickFromLvPlanBtn = EditorUIBuilder.CreateButton("PickFromPlan", pickRow, theme, "Chuẩn Lv", ToolTheme.SurfacePanel, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            var clearColorsBtn = EditorUIBuilder.CreateButton("ClearCols", pickRow, theme, "Bỏ chọn", ToolTheme.SurfacePanel, ToolTheme.Danger, ToolTheme.FontBadge);

            EditorUIBuilder.AddLayout(EditorUIBuilder.CreateLabel("LblMonoPick", customColorGroup, theme, "Chọn màu Đơn sắc (bật/tắt):", ToolTheme.FontBadge, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineLeft), prefH: 18f);

            var monoTogRow = EditorUIBuilder.CreateRect("MonoToggleRow", customColorGroup);
            EditorUIBuilder.AddLayout(monoTogRow, minH: 34f, prefH: 34f);
            var mtHlg = monoTogRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            mtHlg.spacing = 4f;
            mtHlg.childControlWidth = true;
            mtHlg.childControlHeight = true;
            mtHlg.childForceExpandWidth = true;
            mtHlg.childForceExpandHeight = true;

            var monoToggleBtns = new Button[7];
            var monoToggleRings = new Image[7];
            var monoToggleFills = new Image[7];
            for (int i = 0; i < 7; i++)
            {
                var ring = EditorUIBuilder.CreatePanel($"GenMonoRing_{i}", monoTogRow, theme, ToolTheme.Border, sliced: true, ppuMult: 4f, raycast: false);
                var fill = EditorUIBuilder.CreatePanel("Fill", ring.transform, theme, theme.GetBaseColor(i), sliced: true, ppuMult: 4f, raycast: true);
                EditorUIBuilder.Stretch(fill.rectTransform, 3f, 3f, 3f, 3f);
                var btn = fill.gameObject.AddComponent<Button>();
                btn.targetGraphic = fill;
                var num = EditorUIBuilder.CreateLabel("Num", fill.transform, theme, (i + 1).ToString(), ToolTheme.FontBadge, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                EditorUIBuilder.Stretch(num.rectTransform);
                monoToggleRings[i] = ring;
                monoToggleFills[i] = fill;
                monoToggleBtns[i] = btn;
            }

            var biToggleFoldBtn = EditorUIBuilder.CreateButton("BiFoldBtn", customColorGroup, theme, "Chọn màu Nhị sắc (0/21) ▼", ToolTheme.SurfacePanel, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(biToggleFoldBtn, minH: 28f, prefH: 28f);
            var biToggleFoldText = biToggleFoldBtn.GetComponentInChildren<TMP_Text>(true);

            var biGridRoot = EditorUIBuilder.CreateRect("GenBiGrid", customColorGroup);
            var bgGrid = biGridRoot.gameObject.AddComponent<GridLayoutGroup>();
            bgGrid.cellSize = new Vector2(148f, 34f);
            bgGrid.spacing = new Vector2(6f, 5f);
            bgGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            bgGrid.constraintCount = 2;
            var bgFitter = biGridRoot.gameObject.AddComponent<ContentSizeFitter>();
            bgFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var biToggles = new BiSwatchView[21];
            for (int i = 0; i < LevelToolAutoGenerator.Ordered21BiColors.Length; i++)
            {
                var kc = LevelToolAutoGenerator.Ordered21BiColors[i];
                var swBg = EditorUIBuilder.CreatePanel($"GenBi_{kc.a}_{kc.b}", biGridRoot, theme, ToolTheme.SurfacePanel, sliced: true, ppuMult: 4f, raycast: true);
                var btn = swBg.gameObject.AddComponent<Button>();
                btn.targetGraphic = swBg;
                var hlg = swBg.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(4, 4, 2, 2);
                hlg.spacing = 4f;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;

                var koi = CreateKoiWidget("Koi", swBg.transform, theme);
                EditorUIBuilder.AddLayout(koi, minW: 32f, prefW: 32f, prefH: 22f);
                var lbl = EditorUIBuilder.CreateLabel("Lbl", swBg.transform, theme, ToolTheme.GetColorShortName(kc), ToolTheme.FontBadge, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                EditorUIBuilder.AddLayout(lbl, flexW: 1f);

                var sw = swBg.gameObject.AddComponent<BiSwatchView>();
                sw.Wire(kc, btn, swBg, koi, lbl);
                biToggles[i] = sw;
            }
            biGridRoot.gameObject.SetActive(false);
            customColorGroup.gameObject.SetActive(false);

            var biShareStepper = BuildCompactStepperRow(colCard, theme, "Tỷ lệ Task Nhị sắc", "0%");
            var breakdownText = EditorUIBuilder.CreateLabel("BreakdownTxt", colCard, theme, "Dự kiến: 15 Task", ToolTheme.FontBadge, ToolTheme.TextSecondary, TextAlignmentOptions.TopLeft);
            breakdownText.textWrappingMode = TextWrappingModes.Normal;
            breakdownText.overflowMode = TextOverflowModes.Overflow;
            EditorUIBuilder.AddLayout(breakdownText, minH: 32f);

            var mechCard = CreateGenSectionCard("MechCard", manualSection, theme, null);
            var mechFoldBtn = EditorUIBuilder.CreateButton("MechFoldBtn", mechCard, theme, "Chướng ngại & Noise ▼", ToolTheme.SurfacePanel, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(mechFoldBtn, minH: 28f, prefH: 28f);
            var mechFoldText = mechFoldBtn.GetComponentInChildren<TMP_Text>(true);

            var mechGroup = EditorUIBuilder.CreateRect("MechGroup", mechCard);
            var mgVlg = mechGroup.gameObject.AddComponent<VerticalLayoutGroup>();
            mgVlg.spacing = 6f;
            mgVlg.childControlWidth = true;
            mgVlg.childControlHeight = true;
            mgVlg.childForceExpandWidth = true;
            mgVlg.childForceExpandHeight = false;

            var cloudStepper = BuildCompactStepperRow(mechGroup, theme, "Mây che (Cloud)", "0");
            var caveCountStepper = BuildCompactStepperRow(mechGroup, theme, "Số Hang ngầm (Cave)", "0");
            var caveSizeStepper = BuildCompactStepperRow(mechGroup, theme, "Số cá mỗi Hang", "4");
            var bambooStepper = BuildCompactStepperRow(mechGroup, theme, "Khóa Tre (Bamboo)", "0");
            var magnetStepper = BuildCompactStepperRow(mechGroup, theme, "Đàn Cá (Magnetic)", "0");
            var noiseStepper = BuildCompactStepperRow(mechGroup, theme, "Độ nhiễu (Noise)", "10%");
            var maxWaitStepper = BuildCompactStepperRow(mechGroup, theme, "Chờ tối đa (MaxWait)", "2");
            mechGroup.gameObject.SetActive(false);

            var manualBotCard = CreateGenSectionCard("ManualBotCard", manualSection, theme, null);
            var manualSimRunsStepper = BuildCompactStepperRow(manualBotCard, theme, "Số ván Bot đánh giá", "60");

            manualSection.gameObject.SetActive(false);

            // Child 3: Pinned Bottom Footer (Actions + EvalCard)
            var footer = EditorUIBuilder.CreatePanel("GenFooter", genRoot, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 3f, raycast: false);
            var fVlg = footer.gameObject.AddComponent<VerticalLayoutGroup>();
            fVlg.padding = new RectOffset(8, 8, 8, 8);
            fVlg.spacing = 6f;
            fVlg.childControlWidth = true;
            fVlg.childControlHeight = true;
            fVlg.childForceExpandWidth = true;
            fVlg.childForceExpandHeight = false;

            var targetWrActionsGroup = EditorUIBuilder.CreateRect("TargetWrActions", footer.transform);
            var twaVlg = targetWrActionsGroup.gameObject.AddComponent<VerticalLayoutGroup>();
            twaVlg.spacing = 5f;
            twaVlg.childControlWidth = true;
            twaVlg.childControlHeight = true;
            twaVlg.childForceExpandWidth = true;
            twaVlg.childForceExpandHeight = false;

            var genByTargetWrBtn = EditorUIBuilder.CreateButton("GenByTargetWrBtn", targetWrActionsGroup, theme, "Sinh màn theo Target WR", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(genByTargetWrBtn, minH: 38f, prefH: 38f);
            var evalInTargetBtn = EditorUIBuilder.CreateButton("EvalInTargetBtn", targetWrActionsGroup, theme, "Đánh giá WR màn hiện tại", ToolTheme.SurfacePanel, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(evalInTargetBtn, minH: 30f, prefH: 30f);

            var manualActionsGroup = EditorUIBuilder.CreateRect("ManualActions", footer.transform);
            var maVlg = manualActionsGroup.gameObject.AddComponent<VerticalLayoutGroup>();
            maVlg.spacing = 5f;
            maVlg.childControlWidth = true;
            maVlg.childControlHeight = true;
            maVlg.childForceExpandWidth = true;
            maVlg.childForceExpandHeight = false;

            var manBtnRow = EditorUIBuilder.CreateRect("ManualBtnRow", manualActionsGroup);
            EditorUIBuilder.AddLayout(manBtnRow, minH: 36f, prefH: 36f);
            var mbrHlg = manBtnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            mbrHlg.spacing = 6f;
            mbrHlg.childControlWidth = true;
            mbrHlg.childControlHeight = true;
            mbrHlg.childForceExpandWidth = false;
            mbrHlg.childForceExpandHeight = true;

            var genManualBtn = EditorUIBuilder.CreateButton("GenManualBtn", manBtnRow, theme, "Sinh theo chỉ số đặt", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(genManualBtn, flexW: 1.25f);
            var genManualRndSeedBtn = EditorUIBuilder.CreateButton("GenManualRndSeedBtn", manBtnRow, theme, "Đổi Seed & Sinh", ToolTheme.AccentSecondary, ToolTheme.AccentPrimaryDark, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(genManualRndSeedBtn, flexW: 1f);

            var evalInManualBtn = EditorUIBuilder.CreateButton("EvalInManualBtn", manualActionsGroup, theme, "Đánh giá WR màn hiện tại", ToolTheme.SurfacePanel, ToolTheme.AccentSecondary, ToolTheme.FontBadge);
            EditorUIBuilder.AddLayout(evalInManualBtn, minH: 30f, prefH: 30f);
            manualActionsGroup.gameObject.SetActive(false);

            var evalCardBg = EditorUIBuilder.CreatePanel("EvalCard", footer.transform, theme, ToolTheme.SurfacePanel, sliced: true, ppuMult: 3f, raycast: false);
            var evVlg = evalCardBg.gameObject.AddComponent<VerticalLayoutGroup>();
            evVlg.padding = new RectOffset(8, 8, 6, 6);
            evVlg.spacing = 3f;
            evVlg.childControlWidth = true;
            evVlg.childControlHeight = true;
            evVlg.childForceExpandWidth = true;
            evVlg.childForceExpandHeight = false;

            var evalTitleText = EditorUIBuilder.CreateLabel("EvalTitle", evalCardBg.transform, theme, "Chưa đánh giá WR màn hiện tại", ToolTheme.FontBadge, ToolTheme.TextSecondary, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            evalTitleText.textWrappingMode = TextWrappingModes.Normal;
            evalTitleText.overflowMode = TextOverflowModes.Overflow;
            var evalDetailText = EditorUIBuilder.CreateLabel("EvalDetail", evalCardBg.transform, theme, "Bấm Sinh màn theo Target WR để tự đặt chỉ số & Auto-Tune.", ToolTheme.FontBadge, ToolTheme.TextSecondary, TextAlignmentOptions.TopLeft);
            evalDetailText.textWrappingMode = TextWrappingModes.Normal;
            evalDetailText.overflowMode = TextOverflowModes.Overflow;

            panel.Wire(
                genScroll, gContent,
                modeTargetWrBtn, modeManualBtn, targetWrSection.gameObject, manualSection.gameObject,
                targetWrStepper, wrPresetBtns, suggestWrBtn, simRunsStepper,
                autoProfileTitleText, autoProfileSummaryText, switchToManualBtn,
                blueprintBtn,
                fishCountStepper, taskSizeStepper, seedStepper, rndSeedBtn, laneBtns, slotBtns, pondCapStepper,
                colorModeAutoBtn, colorModeCustomBtn, autoColorGroup.gameObject,
                monoCountStepper, biCountStepper, customColorGroup.gameObject,
                pickFromLevelBtn, pickFromLvPlanBtn, clearColorsBtn,
                monoToggleBtns, monoToggleRings, monoToggleFills,
                biToggleFoldBtn, biToggleFoldText, biGridRoot.gameObject, biToggles,
                biShareStepper, breakdownText,
                mechFoldBtn, mechFoldText, mechGroup.gameObject,
                cloudStepper, caveCountStepper, caveSizeStepper, bambooStepper, magnetStepper, noiseStepper, maxWaitStepper,
                manualSimRunsStepper,
                targetWrActionsGroup.gameObject, genByTargetWrBtn, evalInTargetBtn,
                manualActionsGroup.gameObject, genManualBtn, genManualRndSeedBtn, evalInManualBtn,
                evalCardBg, evalTitleText, evalDetailText);

            return (genRoot.gameObject, panel);
        }

        private static Transform CreateGenSectionCard(string name, Transform parent, ToolTheme theme, string title)
        {
            var card = EditorUIBuilder.CreatePanel(name, parent, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 3f, raycast: false);
            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 8, 8);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            if (!string.IsNullOrEmpty(title))
                EditorUIBuilder.AddLayout(EditorUIBuilder.CreateLabel("Title", card.transform, theme, title, ToolTheme.FontBadge, ToolTheme.AccentSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold), prefH: 20f);
            return card.transform;
        }

        private static TMP_InputField CreateCenteredNumericInput(string name, Transform parent, ToolTheme theme, string initialVal, float fontSize)
        {
            var bg = EditorUIBuilder.CreatePanel(name, parent, theme, ToolTheme.BgCanvas, sliced: true, ppuMult: 4f, raycast: true);
            var viewport = EditorUIBuilder.CreateRect("Viewport", bg.transform);
            EditorUIBuilder.Stretch(viewport, 4f, 2f, 4f, 2f);
            viewport.gameObject.AddComponent<RectMask2D>();

            var textComp = EditorUIBuilder.CreateLabel("Text", viewport, theme, initialVal, fontSize, ToolTheme.AccentPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(textComp.rectTransform);
            textComp.textWrappingMode = TextWrappingModes.NoWrap;

            var input = bg.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = viewport;
            input.textComponent = textComp;
            input.fontAsset = theme != null ? theme.Font : null;
            input.pointSize = fontSize;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.text = initialVal;
            input.caretColor = ToolTheme.AccentPrimary;
            input.selectionColor = new Color(0.18f, 0.83f, 0.75f, 0.3f);
            return input;
        }

        private static StepperBinding BuildCompactStepperRow(Transform parent, ToolTheme theme, string label, string initialVal)
        {
            var row = EditorUIBuilder.CreateRect($"Row_{label}", parent);
            EditorUIBuilder.AddLayout(row, minH: 30f, prefH: 30f);
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var lbl = EditorUIBuilder.CreateLabel("Label", row, theme, label, ToolTheme.FontBadge, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            EditorUIBuilder.AddLayout(lbl, flexW: 1f, prefH: 28f);

            var minus = EditorUIBuilder.CreateButton("Minus", row, theme, "-", ToolTheme.SurfacePanel, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(minus, minW: 28f, prefW: 28f, prefH: 28f);

            var valInput = CreateCenteredNumericInput("ValueInput", row, theme, initialVal, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(valInput, minW: 58f, prefW: 62f, prefH: 28f);

            var plus = EditorUIBuilder.CreateButton("Plus", row, theme, "+", ToolTheme.SurfacePanel, ToolTheme.TextPrimary, ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(plus, minW: 28f, prefW: 28f, prefH: 28f);

            return new StepperBinding
            {
                minusBtn = minus,
                plusBtn = plus,
                valueText = valInput.textComponent,
                inputField = valInput
            };
        }

        private static StepperBinding BuildStepperRow(Transform parent, ToolTheme theme, string label, string initialVal)
        {
            var row = EditorUIBuilder.CreateRect($"Row_{label}", parent);
            EditorUIBuilder.AddLayout(row, minH: 36f, prefH: 36f);
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var lbl = EditorUIBuilder.CreateLabel("Label", row, theme, label, ToolTheme.FontSmall, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            EditorUIBuilder.AddLayout(lbl, flexW: 1f, prefH: 32f);

            var minus = EditorUIBuilder.CreateButton("Minus", row, theme, "-", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontHeader);
            EditorUIBuilder.AddLayout(minus, minW: 32f, prefW: 32f, prefH: 34f);

            var valInput = CreateCenteredNumericInput("ValueInput", row, theme, initialVal, ToolTheme.FontBody);
            EditorUIBuilder.AddLayout(valInput, minW: 72f, prefW: 78f, prefH: 34f);

            var plus = EditorUIBuilder.CreateButton("Plus", row, theme, "+", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontHeader);
            EditorUIBuilder.AddLayout(plus, minW: 32f, prefW: 32f, prefH: 34f);

            return new StepperBinding
            {
                minusBtn = minus,
                plusBtn = plus,
                valueText = valInput.textComponent,
                inputField = valInput
            };
        }

        private static BalanceRowView BuildBalanceRowTemplate(Transform parent, ToolTheme theme)
        {
            var bg = EditorUIBuilder.CreatePanel("BalanceRowTemplate", parent, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 4f, raycast: false);
            EditorUIBuilder.AddLayout(bg, minH: 32f, prefH: 32f);

            var hlg = bg.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 2, 2);
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            var koi = CreateKoiWidget("Koi", bg.transform, theme);
            EditorUIBuilder.AddLayout(koi, minW: 34f, prefW: 34f, prefH: 22f);

            var nameTxt = EditorUIBuilder.CreateLabel("Name", bg.transform, theme, "Đỏ", ToolTheme.FontSmall, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(nameTxt, minW: 72f, prefW: 84f);

            var cntTxt = EditorUIBuilder.CreateLabel("Count", bg.transform, theme, "Task 6 / Cá 6", ToolTheme.FontBadge, ToolTheme.Success, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            EditorUIBuilder.AddLayout(cntTxt, flexW: 1f);

            var row = bg.gameObject.AddComponent<BalanceRowView>();
            row.Wire(koi, nameTxt, cntTxt);
            bg.gameObject.SetActive(false);
            return row;
        }

        private static ModalAndToastView BuildModalsAndToast(Transform canvasRoot, ToolTheme theme)
        {
            var root = EditorUIBuilder.CreateRect("ModalsAndToast", canvasRoot);
            EditorUIBuilder.Stretch(root);
            var view = root.gameObject.AddComponent<ModalAndToastView>();

            // Toast Pill
            var toastBg = EditorUIBuilder.CreatePanel("ToastPill", root, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 4f, raycast: false);
            toastBg.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            toastBg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            toastBg.rectTransform.pivot = new Vector2(0.5f, 1f);
            toastBg.rectTransform.anchoredPosition = new Vector2(0f, -72f);
            toastBg.rectTransform.sizeDelta = new Vector2(440f, 38f);

            var toastTxt = EditorUIBuilder.CreateLabel("ToastTxt", toastBg.transform, theme, "", ToolTheme.FontBody, ToolTheme.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            EditorUIBuilder.Stretch(toastTxt.rectTransform, 14f, 4f, 14f, 4f);
            toastBg.gameObject.SetActive(false);

            // Picker Modal
            var pickerOverlay = EditorUIBuilder.CreatePanel("PickerModal", root, theme, new Color(0.03f, 0.06f, 0.11f, 0.78f), sliced: false, raycast: true);
            EditorUIBuilder.Stretch(pickerOverlay.rectTransform);

            var pickerCard = EditorUIBuilder.CreatePanel("PickerCard", pickerOverlay.transform, theme, ToolTheme.SurfacePanel, sliced: true, ppuMult: 3f, raycast: true);
            pickerCard.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            pickerCard.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            pickerCard.rectTransform.sizeDelta = new Vector2(540f, 620f);

            var pVlg = pickerCard.gameObject.AddComponent<VerticalLayoutGroup>();
            pVlg.padding = new RectOffset(16, 16, 14, 14);
            pVlg.spacing = 10f;
            pVlg.childControlWidth = true;
            pVlg.childControlHeight = true;
            pVlg.childForceExpandWidth = true;
            pVlg.childForceExpandHeight = false;

            var header = EditorUIBuilder.CreateRect("Header", pickerCard.transform);
            EditorUIBuilder.AddLayout(header, minH: 36f, prefH: 36f);
            var hHlg = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            hHlg.spacing = 8f;
            hHlg.childControlWidth = true;
            hHlg.childControlHeight = true;
            hHlg.childForceExpandWidth = false;
            hHlg.childForceExpandHeight = false;

            var pTitle = EditorUIBuilder.CreateLabel("Title", header, theme, "Chọn Màn Chơi Có Sẵn", ToolTheme.FontTitle, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(pTitle, flexW: 1f);

            var closeBtn = EditorUIBuilder.CreateButton("CloseBtn", header, theme, "X", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontHeader);
            EditorUIBuilder.AddLayout(closeBtn, minW: 36f, prefW: 36f, prefH: 34f);

            var searchInput = EditorUIBuilder.CreateInputField("SearchInput", pickerCard.transform, theme, "Tìm theo số màn hoặc độ khó (vd: 10, Hard)...", ToolTheme.FontSmall);
            EditorUIBuilder.AddLayout(searchInput, minH: 40f, prefH: 40f);

            var scroll = EditorUIBuilder.CreateVerticalScrollView("PickerScroll", pickerCard.transform, out var pickerContent, spacing: 6f, padding: new RectOffset(2, 2, 2, 2));
            EditorUIBuilder.AddLayout(scroll, minH: 200f, flexH: 1f);

            var pickerRowTemplate = BuildPickerRowTemplate(pickerCard.transform, theme);
            pickerOverlay.gameObject.SetActive(false);

            // Confirm Modal
            var confirmOverlay = EditorUIBuilder.CreatePanel("ConfirmModal", root, theme, new Color(0.03f, 0.06f, 0.11f, 0.78f), sliced: false, raycast: true);
            EditorUIBuilder.Stretch(confirmOverlay.rectTransform);

            var confirmCard = EditorUIBuilder.CreatePanel("ConfirmCard", confirmOverlay.transform, theme, ToolTheme.SurfacePanel, sliced: true, ppuMult: 3f, raycast: true);
            confirmCard.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            confirmCard.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            confirmCard.rectTransform.sizeDelta = new Vector2(440f, 210f);

            var cVlg = confirmCard.gameObject.AddComponent<VerticalLayoutGroup>();
            cVlg.padding = new RectOffset(18, 18, 16, 16);
            cVlg.spacing = 12f;
            cVlg.childControlWidth = true;
            cVlg.childControlHeight = true;
            cVlg.childForceExpandWidth = true;
            cVlg.childForceExpandHeight = false;

            var cTitle = EditorUIBuilder.CreateLabel("Title", confirmCard.transform, theme, "Xác nhận", ToolTheme.FontTitle, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(cTitle, prefH: 28f);

            var cBody = EditorUIBuilder.CreateLabel("Body", confirmCard.transform, theme, "", ToolTheme.FontBody, ToolTheme.TextSecondary, TextAlignmentOptions.TopLeft);
            cBody.textWrappingMode = TextWrappingModes.Normal;
            cBody.overflowMode = TextOverflowModes.Overflow;
            EditorUIBuilder.AddLayout(cBody, flexH: 1f);

            var btnRow = EditorUIBuilder.CreateRect("BtnRow", confirmCard.transform);
            EditorUIBuilder.AddLayout(btnRow, minH: 40f, prefH: 40f);
            var bHlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 10f;
            bHlg.childAlignment = TextAnchor.MiddleRight;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = true;

            var cancelBtn = EditorUIBuilder.CreateButton("CancelBtn", btnRow, theme, "Hủy", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontBody);
            var okBtn = EditorUIBuilder.CreateButton("OkBtn", btnRow, theme, "Đồng ý", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontBody);
            confirmOverlay.gameObject.SetActive(false);

            // Level Code Modal
            var codeOverlay = EditorUIBuilder.CreatePanel("CodeModal", root, theme, new Color(0.03f, 0.06f, 0.11f, 0.78f), sliced: false, raycast: true);
            EditorUIBuilder.Stretch(codeOverlay.rectTransform);

            var codeCard = EditorUIBuilder.CreatePanel("CodeCard", codeOverlay.transform, theme, ToolTheme.SurfacePanel, sliced: true, ppuMult: 3f, raycast: true);
            codeCard.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            codeCard.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            codeCard.rectTransform.sizeDelta = new Vector2(580f, 340f);

            var cdVlg = codeCard.gameObject.AddComponent<VerticalLayoutGroup>();
            cdVlg.padding = new RectOffset(18, 18, 16, 16);
            cdVlg.spacing = 10f;
            cdVlg.childControlWidth = true;
            cdVlg.childControlHeight = true;
            cdVlg.childForceExpandWidth = true;
            cdVlg.childForceExpandHeight = false;

            var cdHeader = EditorUIBuilder.CreateRect("Header", codeCard.transform);
            EditorUIBuilder.AddLayout(cdHeader, minH: 34f, prefH: 34f);
            var cdHlg = cdHeader.gameObject.AddComponent<HorizontalLayoutGroup>();
            cdHlg.spacing = 8f;
            cdHlg.childControlWidth = true;
            cdHlg.childControlHeight = true;
            cdHlg.childForceExpandWidth = false;

            var cdTitle = EditorUIBuilder.CreateLabel("Title", cdHeader, theme, "Mã Level LiveOps (CF1 Snapshot)", ToolTheme.FontTitle, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(cdTitle, flexW: 1f);

            var cdCloseBtn = EditorUIBuilder.CreateButton("CloseBtn", cdHeader, theme, "X", ToolTheme.SurfaceCard, ToolTheme.TextPrimary, ToolTheme.FontHeader);
            EditorUIBuilder.AddLayout(cdCloseBtn, minW: 36f, prefW: 36f, prefH: 34f);

            var cdHint = EditorUIBuilder.CreateLabel("Hint", codeCard.transform, theme, "Dán mã CF1 từ Firebase Remote Config hoặc sao chép mã hiện tại để đưa lên server (hỗ trợ cả màn gen và màn sửa tay).", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.TopLeft);
            cdHint.textWrappingMode = TextWrappingModes.Normal;
            EditorUIBuilder.AddLayout(cdHint, minH: 36f, prefH: 36f);

            var cdInput = EditorUIBuilder.CreateInputField("CodeInput", codeCard.transform, theme, "Dán chuỗi mã CF1... tại đây", ToolTheme.FontSmall);
            cdInput.lineType = TMP_InputField.LineType.MultiLineNewline;
            if (cdInput.textComponent != null)
            {
                cdInput.textComponent.textWrappingMode = TextWrappingModes.Normal;
                cdInput.textComponent.alignment = TextAlignmentOptions.TopLeft;
            }
            if (cdInput.placeholder is TMP_Text cdPh) cdPh.alignment = TextAlignmentOptions.TopLeft;
            EditorUIBuilder.AddLayout(cdInput, minH: 120f, flexH: 1f);

            var cdInfo = EditorUIBuilder.CreateLabel("Info", codeCard.transform, theme, "", ToolTheme.FontBadge, ToolTheme.AccentSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(cdInfo, minH: 22f, prefH: 22f);

            var cdBtnRow = EditorUIBuilder.CreateRect("CodeBtnRow", codeCard.transform);
            EditorUIBuilder.AddLayout(cdBtnRow, minH: 40f, prefH: 40f);
            var cdBtnHlg = cdBtnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            cdBtnHlg.spacing = 10f;
            cdBtnHlg.childControlWidth = true;
            cdBtnHlg.childControlHeight = true;
            cdBtnHlg.childForceExpandWidth = true;

            var cdCopyBtn = EditorUIBuilder.CreateButton("CopyBtn", cdBtnRow, theme, "Sao chép mã CF1", ToolTheme.SurfaceCard, ToolTheme.AccentSecondary, ToolTheme.FontBody);
            var cdImportBtn = EditorUIBuilder.CreateButton("ImportBtn", cdBtnRow, theme, "Nhập màn từ mã", ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark, ToolTheme.FontBody);
            codeOverlay.gameObject.SetActive(false);

            view.Wire(toastBg, toastTxt, pickerOverlay.gameObject, closeBtn, searchInput, pickerContent, pickerRowTemplate, confirmOverlay.gameObject, cTitle, cBody, cancelBtn, okBtn, codeOverlay.gameObject, cdCloseBtn, cdInput, cdInfo, cdCopyBtn, cdImportBtn);
            return view;
        }

        private static LevelPickerRowView BuildPickerRowTemplate(Transform parent, ToolTheme theme)
        {
            var bg = EditorUIBuilder.CreatePanel("PickerRowTemplate", parent, theme, ToolTheme.SurfaceCard, sliced: true, ppuMult: 4f, raycast: true);
            EditorUIBuilder.AddLayout(bg, minH: 42f, prefH: 42f);

            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;

            var hlg = bg.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(12, 12, 4, 4);
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            var title = EditorUIBuilder.CreateLabel("Title", bg.transform, theme, "Level_001", ToolTheme.FontBody, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            EditorUIBuilder.AddLayout(title, flexW: 1f);

            var meta = EditorUIBuilder.CreateLabel("Meta", bg.transform, theme, "36 cá", ToolTheme.FontSmall, ToolTheme.TextSecondary, TextAlignmentOptions.MidlineRight);
            EditorUIBuilder.AddLayout(meta, minW: 64f, prefW: 68f);

            var diff = EditorUIBuilder.CreateLabel("Diff", bg.transform, theme, "Normal", ToolTheme.FontSmall, ToolTheme.AccentSecondary, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            EditorUIBuilder.AddLayout(diff, minW: 86f, prefW: 90f);

            var row = bg.gameObject.AddComponent<LevelPickerRowView>();
            row.Wire(btn, bg, title, meta, diff);
            bg.gameObject.SetActive(false);
            return row;
        }
    }
}
