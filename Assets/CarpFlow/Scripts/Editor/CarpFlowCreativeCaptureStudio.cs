#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Gameplay;
using CarpFlow.Localization;
using CarpFlow.Meta;
using CarpFlow.Tutorial;
using CarpFlow.UI;
using DG.Tweening;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Editor-only automated capture studio for Koi Flow V4 3D media kit.
    /// Renders directly from Main Camera (+ active HomeZenPond3DCam) into a 1080x1920 4xMSAA RenderTexture
    /// and pipes raw RGB24 frames to ffmpeg (60fps, H.264 High, CRF 17). Zero AdMob overlay banners,
    /// zero tutorial dimmers, zero GameView DX12 hang risk.
    /// </summary>
    [InitializeOnLoad]
    public static class CarpFlowCreativeCaptureStudio
    {
        private const string MainScenePath = "Assets/CarpFlow/Scenes/CarpFlow_Main_V4.unity";
        private const string OutputRoot = "Capture_V4_3D";
        private const string ScreenshotSubDir = "Screenshots_1080x1920";
        private const string VideoSubDir = "Videos_1080x1920_60fps";
        private const string FfmpegExe = @"C:\Users\Admin\AppData\Local\Python\pythoncore-3.14-64\Lib\site-packages\imageio_ffmpeg\binaries\ffmpeg-win-x86_64-v9.0.2.exe";

        private const int OutW = 1080;
        private const int OutH = 1920;

        private const string PrefArmed = "CarpFlow_Cap_Armed";
        private const string PrefEventsOnly = "CarpFlow_Cap_EventsOnly";
        private const string PrefTrailerUpdateOnly = "CarpFlow_Cap_TrailerUpdateOnly";
        private const string PrefEventsVideoOnly = "CarpFlow_Cap_EventsVideoOnly";
        private const string PrefHadSimulator = "CarpFlow_Cap_HadSimulator";
        private const string PrefRestorePending = "CarpFlow_Cap_RestorePending";
        private const string PrefOrigScene = "CarpFlow_Cap_OrigScene";
        private const string PrefOrigQuality = "CarpFlow_Cap_OrigQuality";
        private const string PrefOrigGvIndex = "CarpFlow_Cap_OrigGvIndex";
        private const string PrefOrigSave1Exists = "CarpFlow_Cap_OrigSave1Exists";
        private const string PrefOrigSave1 = "CarpFlow_Cap_OrigSave1";
        private const string PrefOrigSave2Exists = "CarpFlow_Cap_OrigSave2Exists";
        private const string PrefOrigSave2 = "CarpFlow_Cap_OrigSave2";
        private const string PrefOrigLangExists = "CarpFlow_Cap_OrigLangExists";
        private const string PrefOrigLang = "CarpFlow_Cap_OrigLang";

        private const string SaveKey1 = "cf.lut.cache.02";
        private const string SaveKey2 = "carpflow.save.v1";
        private const string LangKey = "carpflow.language";

        static CarpFlowCreativeCaptureStudio()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("CarpFlow/Creative Studio/Run Full 3D V4 Capture (1080x1920 60fps)")]
        public static void StartFullCapture() => ArmAndStartCapture(eventsOnly: false, trailerUpdateOnly: false);

        [MenuItem("CarpFlow/Creative Studio/Recapture 4 Clean Events Only")]
        public static void StartEventsOnlyCapture() => ArmAndStartCapture(eventsOnly: true, trailerUpdateOnly: false);

        [MenuItem("CarpFlow/Creative Studio/Recapture Trailer Clips (Interactive Events + Feed + Lv4-5 Upgrade)")]
        public static void StartTrailerUpdateCapture() => ArmAndStartCapture(eventsOnly: false, trailerUpdateOnly: true);

        [MenuItem("CarpFlow/Creative Studio/Recapture Events Video Only (No Auto-Events)")]
        public static void StartEventsVideoOnlyCapture() => ArmAndStartCapture(eventsOnly: false, trailerUpdateOnly: false, eventsVideoOnly: true);

        private static void ArmAndStartCapture(bool eventsOnly, bool trailerUpdateOnly = false, bool eventsVideoOnly = false)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[CaptureStudio] Already in Play Mode. Exit Play Mode before starting capture.");
                return;
            }

            if (!File.Exists(FfmpegExe))
            {
                Debug.LogError($"[CaptureStudio] ffmpeg not found at: {FfmpegExe}");
                return;
            }

            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.isDirty)
            {
                Debug.LogError($"[CaptureStudio] Active scene '{activeScene.path}' has unsaved changes. Save or discard first.");
                return;
            }

            // Backup state in EditorPrefs (survives domain reload)
            EditorPrefs.SetString(PrefOrigScene, activeScene.path);
            EditorPrefs.SetInt(PrefOrigQuality, QualitySettings.GetQualityLevel());
            EditorPrefs.SetInt(PrefOrigGvIndex, GetCurrentGameViewSizeIndex());

            bool hasS1 = PlayerPrefs.HasKey(SaveKey1);
            EditorPrefs.SetBool(PrefOrigSave1Exists, hasS1);
            EditorPrefs.SetString(PrefOrigSave1, hasS1 ? PlayerPrefs.GetString(SaveKey1, string.Empty) : string.Empty);

            bool hasS2 = PlayerPrefs.HasKey(SaveKey2);
            EditorPrefs.SetBool(PrefOrigSave2Exists, hasS2);
            EditorPrefs.SetString(PrefOrigSave2, hasS2 ? PlayerPrefs.GetString(SaveKey2, string.Empty) : string.Empty);

            bool hasLang = PlayerPrefs.HasKey(LangKey);
            EditorPrefs.SetBool(PrefOrigLangExists, hasLang);
            EditorPrefs.SetString(PrefOrigLang, hasLang ? PlayerPrefs.GetString(LangKey, "en") : "en");

            EditorPrefs.SetBool(PrefRestorePending, true);

            // Ensure output directories
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Directory.CreateDirectory(Path.Combine(projectRoot, OutputRoot, ScreenshotSubDir));
            Directory.CreateDirectory(Path.Combine(projectRoot, OutputRoot, VideoSubDir));

            string manifestPath = Path.Combine(projectRoot, OutputRoot, "capture_manifest.json");
            if (File.Exists(manifestPath)) File.Delete(manifestPath);

            // Open main scene
            if (!string.Equals(activeScene.path, MainScenePath, StringComparison.OrdinalIgnoreCase))
            {
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }

            // Close Device Simulator if open so Screen.width/height matches GameView 1080x1920 cleanly
            bool hadSim = false;
            var allWins = Resources.FindObjectsOfTypeAll<EditorWindow>();
            for (int i = 0; i < allWins.Length; i++)
            {
                var w = allWins[i];
                if (w != null && string.Equals(w.GetType().FullName, "UnityEditor.DeviceSimulation.SimulatorWindow", StringComparison.Ordinal))
                {
                    hadSim = true;
                    w.Close();
                }
            }
            EditorPrefs.SetBool(PrefHadSimulator, hadSim);

            // Force GameView portrait 1080x1920 so Screen.width/height and FitCamera match exactly
            SetGameViewFixedResolution(OutW, OutH, "Capture_1080x1920");
            GetGameViewWindow()?.Focus();

            EditorPrefs.SetBool(PrefEventsOnly, eventsOnly);
            EditorPrefs.SetBool(PrefTrailerUpdateOnly, trailerUpdateOnly);
            EditorPrefs.SetBool(PrefEventsVideoOnly, eventsVideoOnly);
            EditorPrefs.SetBool(PrefArmed, true);
            Debug.Log($"[CaptureStudio] Armed (eventsOnly={eventsOnly}, trailerUpdateOnly={trailerUpdateOnly}, eventsVideoOnly={eventsVideoOnly})! Entering Play Mode for direct RT 1080x1920 60fps capture...");
            EditorApplication.isPlaying = true;
        }

        private static EditorWindow GetGameViewWindow()
        {
            var gvType = Type.GetType("UnityEditor.GameView,UnityEditor");
            return gvType != null ? EditorWindow.GetWindow(gvType) : null;
        }

        private static int GetCurrentGameViewSizeIndex()
        {
            try
            {
                var gv = GetGameViewWindow();
                if (gv == null) return -1;
                var prop = gv.GetType().GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                return prop != null ? (int)prop.GetValue(gv) : -1;
            }
            catch { return -1; }
        }

        private static void SetGameViewSizeIndex(int index)
        {
            if (index < 0) return;
            try
            {
                var gv = GetGameViewWindow();
                if (gv == null) return;
                var gvType = gv.GetType();
                var prop = gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null) prop.SetValue(gv, index);
                var cb = gvType.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (cb != null) cb.Invoke(gv, new object[] { index, null });
                gv.Repaint();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CaptureStudio] Could not set GameView size index: {ex.Message}");
            }
        }

        private static void SetGameViewFixedResolution(int width, int height, string label)
        {
            try
            {
                var sizesType = Type.GetType("UnityEditor.GameViewSizes,UnityEditor");
                var singleType = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                var instance = singleType.GetProperty("instance").GetValue(null);
                var currentGroupProp = sizesType.GetProperty("currentGroup");
                var group = currentGroupProp.GetValue(instance);
                var groupType = group.GetType();

                var getBuiltin = groupType.GetMethod("GetBuiltinCount");
                var getCustom = groupType.GetMethod("GetCustomCount");
                var getSize = groupType.GetMethod("GetGameViewSize");

                int total = (int)getBuiltin.Invoke(group, null) + (int)getCustom.Invoke(group, null);
                int foundIndex = -1;
                for (int i = 0; i < total; i++)
                {
                    var sz = getSize.Invoke(group, new object[] { i });
                    int sw = (int)sz.GetType().GetProperty("width").GetValue(sz);
                    int sh = (int)sz.GetType().GetProperty("height").GetValue(sz);
                    if (sw == width && sh == height)
                    {
                        foundIndex = i;
                        break;
                    }
                }

                if (foundIndex < 0)
                {
                    var gvsType = Type.GetType("UnityEditor.GameViewSize,UnityEditor");
                    var gvsEnum = Type.GetType("UnityEditor.GameViewSizeType,UnityEditor");
                    var fixedEnum = Enum.Parse(gvsEnum, "FixedResolution");
                    var ctor = gvsType.GetConstructor(new[] { gvsEnum, typeof(int), typeof(int), typeof(string) });
                    var newSize = ctor.Invoke(new[] { fixedEnum, width, height, label });
                    groupType.GetMethod("AddCustomSize").Invoke(group, new[] { newSize });
                    foundIndex = total;
                }

                SetGameViewSizeIndex(foundIndex);
                Debug.Log($"[CaptureStudio] GameView set to {width}x{height} (index={foundIndex}).");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CaptureStudio] SetGameViewFixedResolution warning: {ex.Message}");
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (EditorPrefs.GetBool(PrefArmed, false))
                {
                    EditorPrefs.SetBool(PrefArmed, false);
                    var go = new GameObject("__CarpFlowCreativeCaptureRunner__");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    go.AddComponent<CaptureRunner>();
                }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                if (EditorPrefs.GetBool(PrefRestorePending, false))
                {
                    RestoreOriginalState();
                }
            }
        }

        private static void RestoreOriginalState()
        {
            try
            {
                Time.captureFramerate = 0;

                if (EditorPrefs.GetBool(PrefOrigSave1Exists, false))
                    PlayerPrefs.SetString(SaveKey1, EditorPrefs.GetString(PrefOrigSave1, string.Empty));
                else
                    PlayerPrefs.DeleteKey(SaveKey1);

                if (EditorPrefs.GetBool(PrefOrigSave2Exists, false))
                    PlayerPrefs.SetString(SaveKey2, EditorPrefs.GetString(PrefOrigSave2, string.Empty));
                else
                    PlayerPrefs.DeleteKey(SaveKey2);

                if (EditorPrefs.GetBool(PrefOrigLangExists, false))
                    PlayerPrefs.SetString(LangKey, EditorPrefs.GetString(PrefOrigLang, "en"));
                else
                    PlayerPrefs.DeleteKey(LangKey);

                PlayerPrefs.Save();

                int origQuality = EditorPrefs.GetInt(PrefOrigQuality, QualitySettings.GetQualityLevel());
                QualitySettings.SetQualityLevel(origQuality, true);

                int origGv = EditorPrefs.GetInt(PrefOrigGvIndex, -1);
                if (origGv >= 0) SetGameViewSizeIndex(origGv);

                if (EditorPrefs.GetBool(PrefHadSimulator, false))
                {
                    var simType = Type.GetType("UnityEditor.DeviceSimulation.SimulatorWindow,UnityEditor.DeviceSimulatorModule")
                                  ?? Type.GetType("UnityEditor.DeviceSimulation.SimulatorWindow,Unity.DeviceSimulator.Editor");
                    if (simType != null) EditorWindow.GetWindow(simType);
                }

                string origScene = EditorPrefs.GetString(PrefOrigScene, string.Empty);
                if (!string.IsNullOrEmpty(origScene) && File.Exists(origScene))
                {
                    var cur = EditorSceneManager.GetActiveScene().path;
                    if (!string.Equals(cur, origScene, StringComparison.OrdinalIgnoreCase))
                    {
                        EditorSceneManager.OpenScene(origScene, OpenSceneMode.Single);
                    }
                }

                Debug.Log("[CaptureStudio] Original scene, GameView size, quality, and PlayerPrefs save restored cleanly.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CaptureStudio] Restore warning: {ex.Message}");
            }
            finally
            {
                EditorPrefs.DeleteKey(PrefArmed);
                EditorPrefs.DeleteKey(PrefEventsOnly);
                EditorPrefs.DeleteKey(PrefTrailerUpdateOnly);
                EditorPrefs.DeleteKey(PrefEventsVideoOnly);
                EditorPrefs.DeleteKey(PrefHadSimulator);
                EditorPrefs.DeleteKey(PrefRestorePending);
                EditorPrefs.DeleteKey(PrefOrigScene);
                EditorPrefs.DeleteKey(PrefOrigQuality);
                EditorPrefs.DeleteKey(PrefOrigGvIndex);
                EditorPrefs.DeleteKey(PrefOrigSave1Exists);
                EditorPrefs.DeleteKey(PrefOrigSave1);
                EditorPrefs.DeleteKey(PrefOrigSave2Exists);
                EditorPrefs.DeleteKey(PrefOrigSave2);
                EditorPrefs.DeleteKey(PrefOrigLangExists);
                EditorPrefs.DeleteKey(PrefOrigLang);
            }
        }

        private sealed class CaptureRunner : MonoBehaviour
        {
            private string _projectRoot;
            private string _ssDir;
            private string _vidDir;
            private readonly List<string> _capturedScreenshots = new();
            private readonly List<string> _capturedVideos = new();
            private readonly Dictionary<string, float> _clipTimestamps = new();
            private bool _loggedTimingCheck;

            // Capture-only sleek touch indicator (destroyed on OnDestroy, never touches runtime scripts)
            private RectTransform _cursorCanvasRt;
            private RectTransform _cursorRoot;
            private RectTransform _cursorDotRt;
            private UnityEngine.UI.Image _cursorDotImg;
            private Sprite _cursorDotSprite;
            private Sprite _cursorRingSprite;
            private Texture2D _cursorDotTex;
            private Texture2D _cursorRingTex;
            private readonly List<GameObject> _cursorRipples = new();

            private RenderTexture _rt;
            private Texture2D _readTex;
            private Camera _mainCam;
            private Camera _zenCam;

            private Process _ffmpegProc;
            private Stream _ffmpegStdin;
            private bool _isRecordingMovie;
            private int _recordedFrames;
            private string _activeVideoPath;
            private string _activeVideoName;
            private string _lastFfmpegErr = string.Empty;

            private void Start()
            {
                _projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                _ssDir = Path.Combine(_projectRoot, OutputRoot, ScreenshotSubDir);
                _vidDir = Path.Combine(_projectRoot, OutputRoot, VideoSubDir);
                Directory.CreateDirectory(_ssDir);
                Directory.CreateDirectory(_vidDir);

                _rt = new RenderTexture(OutW, OutH, 24, RenderTextureFormat.ARGB32)
                {
                    antiAliasing = 4,
                    filterMode = FilterMode.Bilinear
                };
                _rt.Create();
                _readTex = new Texture2D(OutW, OutH, TextureFormat.RGB24, false);

                StartCoroutine(RunCaptureRoutine());
            }

            private void LateUpdate()
            {
                if (!_isRecordingMovie || _ffmpegStdin == null) return;
                if (!_loggedTimingCheck && _recordedFrames == 15)
                {
                    _loggedTimingCheck = true;
                    Debug.Log($"[CaptureStudio] Timing check: dt={Time.deltaTime:F5}, unscaledDt={Time.unscaledDeltaTime:F5}");
                }
                try
                {
                    if (RenderMainCameraToReadTex())
                    {
                        byte[] raw = _readTex.GetRawTextureData();
                        _ffmpegStdin.Write(raw, 0, raw.Length);
                        _recordedFrames++;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[CaptureStudio] Video pipe error ({_activeVideoName}): {ex.Message}");
                    ForceCloseFfmpeg();
                }
            }

            private void OnDestroy()
            {
                ForceCloseFfmpeg();
                DestroyTouchCursor();
                Time.captureFramerate = 0;
                if (_rt != null)
                {
                    _rt.Release();
                    Destroy(_rt);
                    _rt = null;
                }
                if (_readTex != null)
                {
                    Destroy(_readTex);
                    _readTex = null;
                }
            }

            private bool RenderMainCameraToReadTex()
            {
                if (_mainCam == null || !_mainCam.gameObject.activeInHierarchy)
                {
                    _mainCam = Camera.main;
                    if (_mainCam == null)
                    {
                        var cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                        for (int i = 0; i < cams.Length; i++)
                        {
                            if (cams[i].targetTexture == null)
                            {
                                _mainCam = cams[i];
                                break;
                            }
                        }
                    }
                }
                if (_mainCam == null) return false;

                if (_zenCam == null)
                {
                    var go = GameObject.Find("HomeZenPond3DCam");
                    if (go != null) _zenCam = go.GetComponent<Camera>();
                }
                if (_zenCam != null && _zenCam.gameObject.activeInHierarchy && _zenCam.targetTexture != null)
                {
                    _zenCam.Render();
                }

                var prevTarget = _mainCam.targetTexture;
                float prevAspect = _mainCam.aspect;
                var prevActive = RenderTexture.active;

                _mainCam.targetTexture = _rt;
                _mainCam.aspect = (float)OutW / OutH;
                Canvas.ForceUpdateCanvases();
                _mainCam.Render();

                RenderTexture.active = _rt;
                _readTex.ReadPixels(new Rect(0, 0, OutW, OutH), 0, 0, false);
                _readTex.Apply(false, false);

                RenderTexture.active = prevActive;
                _mainCam.targetTexture = prevTarget;
                _mainCam.aspect = prevAspect;
                return true;
            }

            private IEnumerator RunCaptureRoutine()
            {
                QualitySettings.SetQualityLevel(3, true);
                Application.targetFrameRate = 60;
                Application.runInBackground = true;
                Time.timeScale = 1f;

                float waitStart = Time.realtimeSinceStartup;
                while (!GameServices.Ready && Time.realtimeSinceStartup - waitStart < 20f)
                {
                    yield return null;
                }

                HomeScreen home = null;
                GameController gc = null;
                while ((home == null || gc == null) && Time.realtimeSinceStartup - waitStart < 25f)
                {
                    if (home == null) home = UnityEngine.Object.FindFirstObjectByType<HomeScreen>(FindObjectsInactive.Include);
                    if (gc == null) gc = Services.Get<GameController>();
                    yield return null;
                }

                if (home == null || gc == null)
                {
                    Debug.LogError("[CaptureStudio] Timed out waiting for HomeScreen or GameController.");
                    WriteManifest("FAILED: HomeScreen or GameController missing");
                    EditorApplication.isPlaying = false;
                    yield break;
                }

                bool eventsOnly = EditorPrefs.GetBool(PrefEventsOnly, false);
                bool trailerUpdateOnly = EditorPrefs.GetBool(PrefTrailerUpdateOnly, false);
                bool eventsVideoOnly = EditorPrefs.GetBool(PrefEventsVideoOnly, false);
                Debug.Log($"[CaptureStudio] Ready! Screen={Screen.width}x{Screen.height}, Quality={QualitySettings.GetQualityLevel()}, eventsOnly={eventsOnly}, trailerUpdateOnly={trailerUpdateOnly}, eventsVideoOnly={eventsVideoOnly}");

                LocalizationManager.Instance.SetLanguage(LocalizationManager.LANG_EN);
                if (trailerUpdateOnly)
                    ConfigureHomeTrailerShowcaseProfile();
                else
                    ConfigureShowcaseProfile();
                SuppressAdsAndTutorials();

                var themeSvc = Services.Get<ThemeService>();
                ApplyTheme(themeSvc, "default");

                if (eventsVideoOnly)
                {
                    LoadExistingTrailerTimestamps();
                    home.SwitchTab(HomeTab.Home);
                    home.Refresh();
                    yield return new WaitForSecondsRealtime(0.4f);

                    home.StartLevel(30);
                    yield return new WaitForSecondsRealtime(0.8f);
                    DismissBlockingOverlays(gc);
                    var hud = Services.Get<UIRouter>()?.Get<GameHUD>();
                    hud?.ApplyResponsiveLayout();
                    hud?.Refresh();
                    gc.FitCamera();
                    EnsureFullAspectCoverage(gc);

                    var evOnly = gc.ChallengeEvents;
                    if (evOnly != null)
                    {
                        SuppressAutoEventScheduler(evOnly);
                        yield return RecordInteractiveEventsVideo(gc, evOnly, "02_Events_Showcase_4Events_60fps");
                        evOnly.ResetImmediate();
                        SuppressAutoEventScheduler(evOnly);
                    }
                    WriteTrailerTimestamps();
                    WriteManifest("SUCCESS");
                    Debug.Log($"[CaptureStudio] EVENTS-VIDEO-ONLY COMPLETE! Videos={_capturedVideos.Count}");
                    EditorApplication.isPlaying = false;
                    yield break;
                }

                if (trailerUpdateOnly)
                {
                    yield return RunTrailerUpdateCapture(home, gc);
                    WriteTrailerTimestamps();
                    WriteManifest("SUCCESS");
                    Debug.Log($"[CaptureStudio] TRAILER UPDATE COMPLETE! Videos={_capturedVideos.Count}");
                    EditorApplication.isPlaying = false;
                    yield break;
                }

                if (!eventsOnly)
                {
                    home.SwitchTab(HomeTab.Home);
                    home.Refresh();
                    yield return new WaitForSeconds(1.8f);
                    SuppressAdsAndTutorials();

                    // =========================================================
                    // PASS 1: HOME ZEN 3D + FEED + KOIDEX + DRAGON LEAGUE
                    // =========================================================
                    Debug.Log("[CaptureStudio] === PASS 1: Home 3D Zen, Feed, Koidex, League ===");
                    yield return CapturePng("01_Home_Zen_3DKoi");

                    var feedCtrl = UnityEngine.Object.FindFirstObjectByType<HomeFeedModeController>(FindObjectsInactive.Include);
                    var tryFeedMethod = feedCtrl != null
                        ? typeof(HomeFeedModeController).GetMethod("TryFeedAtScreenPosition", BindingFlags.NonPublic | BindingFlags.Instance)
                        : null;

                    Vector2[] feedPoints =
                    {
                        new Vector2(Screen.width * 0.36f, Screen.height * 0.45f),
                        new Vector2(Screen.width * 0.62f, Screen.height * 0.48f),
                        new Vector2(Screen.width * 0.49f, Screen.height * 0.56f),
                        new Vector2(Screen.width * 0.34f, Screen.height * 0.53f),
                    };

                    home.OpenHomeFeedMode();
                    yield return new WaitForSeconds(0.9f);
                    if (tryFeedMethod != null)
                    {
                        tryFeedMethod.Invoke(feedCtrl, new object[] { feedPoints[0] });
                        yield return new WaitForSeconds(0.55f);
                        tryFeedMethod.Invoke(feedCtrl, new object[] { feedPoints[1] });
                        yield return new WaitForSeconds(0.55f);
                        tryFeedMethod.Invoke(feedCtrl, new object[] { feedPoints[2] });
                        yield return new WaitForSeconds(0.55f);
                    }
                    SuppressAdsAndTutorials();
                    yield return CapturePng("02_Home_Feed_3DKoi");

                    if (feedCtrl != null) feedCtrl.SetFeedMode(false);
                    yield return new WaitForSeconds(0.4f);

                    home.SwitchTab(HomeTab.KoiDex);
                    yield return new WaitForSeconds(1.8f);
                    SuppressAdsAndTutorials();
                    yield return CapturePng("11_Meta_KoiSanctuary_Koidex");

                    home.SwitchTab(HomeTab.League);
                    yield return new WaitForSeconds(1.8f);
                    SuppressAdsAndTutorials();
                    yield return CapturePng("12_Meta_DragonLeague_V4");

                    // Record Video 04: Home Cozy Feed 3D (~10s @ 60fps)
                    home.SwitchTab(HomeTab.Home);
                    yield return new WaitForSeconds(0.8f);
                    SuppressAdsAndTutorials();
                    StartMovie("04_Home_CozyFeed_3DKoi_60fps");
                    yield return new WaitForSeconds(1.5f);
                    home.OpenHomeFeedMode();
                    yield return new WaitForSeconds(0.8f);
                    if (tryFeedMethod != null)
                    {
                        for (int i = 0; i < feedPoints.Length; i++)
                        {
                            tryFeedMethod.Invoke(feedCtrl, new object[] { feedPoints[i] });
                            yield return new WaitForSeconds(1.05f);
                        }
                    }
                    if (feedCtrl != null) feedCtrl.SetFeedMode(false);
                    yield return new WaitForSeconds(0.5f);
                    home.SwitchTab(HomeTab.KoiDex);
                    yield return new WaitForSeconds(2.0f);
                    StopMovie();

                    home.SwitchTab(HomeTab.Home);
                    yield return new WaitForSeconds(0.4f);

                    // =========================================================
                    // PASS 2: GAMEPLAY 3D KOI + 3D CAVE + DRAGON STORM (WORLD 1)
                    // =========================================================
                    Debug.Log("[CaptureStudio] === PASS 2: Gameplay 3D Koi + 3D Cave + Dragon Storm ===");
                    home.StartLevel(30); // SuperHard: 2x 3D Caves + Bamboo Lock + 13 Clouds
                    yield return new WaitForSeconds(2.0f);
                    gc.FitCamera();
                    SuppressAdsAndTutorials();

                    yield return AutoPlayMoves(gc, 9, 0.44f);
                    yield return new WaitForSeconds(0.45f);
                    yield return CapturePng("03_Gameplay_W1_ClassicZen_3DCave");

                    // Record Video 01: Level 30 -> 3D Caves pop -> Dragon Storm climax (~11s @ 60fps)
                    gc.Restart();
                    yield return new WaitForSeconds(1.2f);
                    gc.FitCamera();
                    SuppressAdsAndTutorials();
                    StartMovie("01_Gameplay_3DKoi_3DCave_ClassicZen_60fps");
                    yield return new WaitForSeconds(0.9f);
                    yield return AutoPlayMoves(gc, 10, 0.45f);
                    yield return new WaitForSeconds(0.5f);
                    TryTriggerDragonStorm(gc);
                    yield return new WaitForSeconds(3.5f);
                    StopMovie();
                }
                else
                {
                    home.SwitchTab(HomeTab.Home);
                    home.Refresh();
                    yield return new WaitForSecondsRealtime(0.4f);

                    home.StartLevel(30);
                    yield return new WaitForSecondsRealtime(0.8f);
                    DismissBlockingOverlays(gc);
                    var hud = Services.Get<UIRouter>()?.Get<GameHUD>();
                    hud?.ApplyResponsiveLayout();
                    hud?.Refresh();
                    gc.FitCamera();
                    EnsureFullAspectCoverage(gc);
                }

                // =========================================================
                // PASS 3: 4 CHALLENGE EVENTS (ISOLATED CLEAN CAPTURES)
                // =========================================================
                Debug.Log("[CaptureStudio] === PASS 3: 4 Challenge Events (Clean Isolated) ===");
                var ev = gc.ChallengeEvents;
                if (ev != null)
                {
                    yield return CaptureIsolatedEvent(gc, ev, ChallengeEventKind.FrostCurrent, "07_Event_FrostCurrent_3D", 4, 1.2f);
                    yield return CaptureIsolatedEvent(gc, ev, ChallengeEventKind.ShrinkingPond, "08_Event_StormTailwind_3D", 4, 1.2f);
                    yield return CaptureIsolatedEvent(gc, ev, ChallengeEventKind.WhirlpoolSeal, "09_Event_WhirlpoolSeal_3D", 2, 1.15f);
                    yield return CaptureIsolatedEvent(gc, ev, ChallengeEventKind.ReverseGate, "10_Event_ReverseGate_3D", 4, 1.2f);

                    // Record Video 02: Interactive 4-event showcase with real swipe/tap clears
                    yield return RecordInteractiveEventsVideo(gc, ev, startMovieName: "02_Events_Showcase_4Events_60fps");
                    ev.ResetImmediate();
                }

                if (eventsOnly)
                {
                    WriteManifest("SUCCESS");
                    Debug.Log($"[CaptureStudio] EVENTS-ONLY COMPLETE! Screenshots={_capturedScreenshots.Count}, Videos={_capturedVideos.Count}");
                    EditorApplication.isPlaying = false;
                    yield break;
                }

                // =========================================================
                // PASS 4: 4 SEASONAL WORLDS LIVE 3D SHOWCASE
                // =========================================================
                Debug.Log("[CaptureStudio] === PASS 4: 4 Seasonal Worlds ===");
                gc.Restart();
                yield return new WaitForSeconds(1.0f);
                gc.FitCamera();
                SuppressAdsAndTutorials();
                ApplyTheme(themeSvc, "default");
                yield return AutoPlayMoves(gc, 6, 0.35f);

                ApplyTheme(themeSvc, "halloween");
                yield return new WaitForSeconds(1.0f);
                SuppressAdsAndTutorials();
                yield return CapturePng("04_Gameplay_W2_Halloween_3D");

                ApplyTheme(themeSvc, "christmas");
                yield return new WaitForSeconds(1.0f);
                SuppressAdsAndTutorials();
                yield return CapturePng("05_Gameplay_W3_Christmas_3D");

                ApplyTheme(themeSvc, "tet");
                yield return new WaitForSeconds(1.0f);
                SuppressAdsAndTutorials();
                yield return CapturePng("06_Gameplay_W4_LunarNY_3D");

                // Record Video 03: Live 4-World transitions (~12s @ 60fps)
                gc.Restart();
                yield return new WaitForSeconds(0.9f);
                gc.FitCamera();
                SuppressAdsAndTutorials();
                ApplyTheme(themeSvc, "default");
                yield return AutoPlayMoves(gc, 5, 0.34f);

                StartMovie("03_4Worlds_Transition_3D_60fps");
                yield return AutoPlayMoves(gc, 3, 0.55f);
                yield return new WaitForSeconds(1.0f);

                ApplyTheme(themeSvc, "halloween");
                yield return AutoPlayMoves(gc, 3, 0.55f);
                yield return new WaitForSeconds(1.1f);

                ApplyTheme(themeSvc, "christmas");
                yield return AutoPlayMoves(gc, 3, 0.55f);
                yield return new WaitForSeconds(1.1f);

                ApplyTheme(themeSvc, "tet");
                yield return AutoPlayMoves(gc, 3, 0.55f);
                yield return new WaitForSeconds(1.2f);
                StopMovie();

                ApplyTheme(themeSvc, "default");
                WriteManifest("SUCCESS");
                Debug.Log($"[CaptureStudio] COMPLETE! Screenshots={_capturedScreenshots.Count}, Videos={_capturedVideos.Count}");
                EditorApplication.isPlaying = false;
            }

            private IEnumerator CaptureIsolatedEvent(
                GameController gc,
                ChallengeEventController ev,
                ChallengeEventKind kind,
                string fileNoExt,
                int setupMoves,
                float waitSec)
            {
                ev.ResetImmediate();
                gc.Restart();
                yield return new WaitForSecondsRealtime(0.8f);
                DismissBlockingOverlays(gc);
                var hud = Services.Get<UIRouter>()?.Get<GameHUD>();
                hud?.ApplyResponsiveLayout();
                hud?.Refresh();
                gc.FitCamera();
                EnsureFullAspectCoverage(gc);

                if (setupMoves > 0)
                {
                    yield return AutoPlayMoves(gc, setupMoves, 0.36f);
                    ResetHintIdleTimer(gc);
                    yield return new WaitForSeconds(0.35f);
                }

                ResetHintIdleTimer(gc);
                ev.DebugTriggerEvent(kind);
                yield return new WaitForSeconds(waitSec);

                if (ev.ActiveKind != kind)
                {
                    Debug.LogWarning($"[CaptureStudio] {kind} ended early (active={ev.ActiveKind}); re-triggering once cleanly.");
                    ev.ResetImmediate();
                    yield return new WaitForSeconds(0.2f);
                    ev.DebugTriggerEvent(kind);
                    yield return new WaitForSeconds(1.0f);
                }

                ResetHintIdleTimer(gc);
                yield return WaitForNoGateFlyingFish(0.65f);
                ResetHintIdleTimer(gc);
                ClearAllFishFlashes();
                DismissBlockingOverlays(gc);
                EnsureFullAspectCoverage(gc);
                yield return CapturePng(fileNoExt);
                ev.ResetImmediate();
                yield return new WaitForSeconds(0.2f);
            }

            private static void ResetHintIdleTimer(GameController gc)
            {
                if (gc == null) return;
                var f = typeof(GameController).GetField("_idleTimer", BindingFlags.Instance | BindingFlags.NonPublic);
                if (f != null) f.SetValue(gc, 0f);
            }

            private static void ClearAllFishFlashes()
            {
                var tweenField = typeof(Fish).GetField("_flashTween", BindingFlags.Instance | BindingFlags.NonPublic);
                var fishes = UnityEngine.Object.FindObjectsByType<Fish>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < fishes.Length; i++)
                {
                    var fish = fishes[i];
                    if (fish == null) continue;
                    if (tweenField != null && tweenField.GetValue(fish) is Tween tw)
                    {
                        tw.Kill();
                        tweenField.SetValue(fish, null);
                    }
                    fish.SetFlash(0f);
                }
            }

            private static IEnumerator WaitForNoGateFlyingFish(float maxWaitSec = 0.65f)
            {
                float elapsed = 0f;
                while (elapsed < maxWaitSec)
                {
                    bool anyFlying = false;
                    var fishes = UnityEngine.Object.FindObjectsByType<Fish>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                    for (int i = 0; i < fishes.Length; i++)
                    {
                        if (fishes[i] != null && fishes[i].State == FishState.ToGate)
                        {
                            anyFlying = true;
                            break;
                        }
                    }
                    if (!anyFlying) yield break;
                    yield return new WaitForSeconds(0.05f);
                    elapsed += 0.05f;
                }
            }

            private static void EnsureFullAspectCoverage(GameController gc)
            {
                if (gc == null) return;
                var bgField = typeof(GameController).GetField("background", BindingFlags.Instance | BindingFlags.NonPublic);
                var camField = typeof(GameController).GetField("worldCamera", BindingFlags.Instance | BindingFlags.NonPublic);
                var bg = bgField?.GetValue(gc) as SpriteRenderer;
                var cam = camField?.GetValue(gc) as Camera;
                if (bg == null || bg.sprite == null || cam == null) return;

                float targetAspect = Mathf.Max((float)OutW / OutH, (float)Screen.width / Mathf.Max(1, Screen.height));
                float viewH = cam.orthographicSize * 2f;
                float viewW = viewH * targetAspect;
                float requiredH = viewH + Mathf.Abs(cam.transform.position.y - bg.transform.position.y) * 2f;
                var sz = bg.sprite.bounds.size;
                float s = Mathf.Max(viewW / Mathf.Max(0.01f, sz.x), requiredH / Mathf.Max(0.01f, sz.y), 1f);
                bg.transform.localScale = Vector3.one * s;
            }

            private static void DismissBlockingOverlays(GameController gc)
            {
                var router = Services.Get<UIRouter>();
                router?.Get<DifficultyBanner>()?.DismissImmediate();

                var views = UnityEngine.Object.FindObjectsByType<UIView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < views.Length; i++)
                {
                    var v = views[i];
                    if (v == null || v is HomeScreen || v is GameHUD) continue;
                    v.HideImmediate();
                }

                gc?.SetPaused(false);
                Time.timeScale = 1f;
                SuppressAdsAndTutorials();
            }

            private IEnumerator CapturePng(string nameNoExt)
            {
                yield return null;
                if (!RenderMainCameraToReadTex())
                {
                    Debug.LogError($"[CaptureStudio] RenderMainCameraToReadTex failed for {nameNoExt}");
                    yield break;
                }
                string fullPath = Path.Combine(_ssDir, nameNoExt + ".png");
                byte[] png = _readTex.EncodeToPNG();
                File.WriteAllBytes(fullPath, png);
                _capturedScreenshots.Add(fullPath);
                Debug.Log($"[CaptureStudio] PNG OK: {nameNoExt}.png ({png.Length / 1024} KB, {OutW}x{OutH})");
            }

            private void StartMovie(string nameNoExt)
            {
                ForceCloseFfmpeg();
                _activeVideoName = nameNoExt;
                _activeVideoPath = Path.Combine(_vidDir, nameNoExt + ".mp4");
                _recordedFrames = 0;
                _lastFfmpegErr = string.Empty;

                string args = $"-y -f rawvideo -vcodec rawvideo -pix_fmt rgb24 -s {OutW}x{OutH} -r 60 -i - -vf vflip -c:v libx264 -preset fast -crf 17 -pix_fmt yuv420p -movflags +faststart \"{_activeVideoPath}\"";
                var psi = new ProcessStartInfo
                {
                    FileName = FfmpegExe,
                    Arguments = args,
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                _ffmpegProc = new Process { StartInfo = psi };
                _ffmpegProc.ErrorDataReceived += (sender, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data)) _lastFfmpegErr = e.Data;
                };
                _ffmpegProc.Start();
                _ffmpegProc.BeginErrorReadLine();
                _ffmpegStdin = _ffmpegProc.StandardInput.BaseStream;

                Time.captureFramerate = 60;
                _isRecordingMovie = true;
                Debug.Log($"[CaptureStudio] Recording MP4 (60fps CRF17): {nameNoExt}.mp4");
            }

            private void StopMovie()
            {
                if (!_isRecordingMovie) return;
                string name = _activeVideoName;
                string path = _activeVideoPath;
                int frames = _recordedFrames;

                ForceCloseFfmpeg();
                Time.captureFramerate = 0;

                if (File.Exists(path))
                {
                    long len = new FileInfo(path).Length;
                    _capturedVideos.Add(path);
                    Debug.Log($"[CaptureStudio] MP4 OK: {name}.mp4 ({len / (1024f * 1024f):F2} MB, {frames} frames, {frames / 60f:F1}s)");
                }
                else
                {
                    Debug.LogError($"[CaptureStudio] MP4 missing: {path} | lastErr={_lastFfmpegErr}");
                }
            }

            private void ForceCloseFfmpeg()
            {
                _isRecordingMovie = false;
                try
                {
                    if (_ffmpegStdin != null)
                    {
                        _ffmpegStdin.Flush();
                        _ffmpegStdin.Close();
                        _ffmpegStdin = null;
                    }
                }
                catch { }
                try
                {
                    if (_ffmpegProc != null)
                    {
                        if (!_ffmpegProc.HasExited) _ffmpegProc.WaitForExit(15000);
                        _ffmpegProc.Dispose();
                        _ffmpegProc = null;
                    }
                }
                catch { }
            }

            private void ConfigureShowcaseProfile()
            {
                var save = Services.Get<SaveService>();
                if (save?.Data == null) return;
                var d = save.Data;

                d.level = 45;
                d.gems = 3850;
                d.hearts = 5;
                d.noAds = true;
                d.languageCode = LocalizationManager.LANG_EN;
                d.lastSeenFeatureUnlockLevel = 45;
                d.boosters = new[] { 8, 8, 8 };
                d.boosterUnlocked = new[] { true, true, true };
                d.unlockedThemeIds ??= new List<string>();
                foreach (var tid in new[] { "default", "halloween", "christmas", "tet" })
                {
                    if (!d.unlockedThemeIds.Contains(tid)) d.unlockedThemeIds.Add(tid);
                }

                EnsureBoolLen(ref d.fishClaimed, 29);
                EnsureBoolLen(ref d.fishUnlockSeen, 29);
                EnsureBoolLen(ref d.fishGrafted, 29);
                EnsureIntLen(ref d.fishBlessingSteps, 29);
                EnsureBoolLen(ref d.fishSummoned, 29);
                EnsureIntLen(ref d.fishLevels, 29);
                EnsureIntLen(ref d.fishExp, 29);

                for (int i = 0; i < 29; i++)
                {
                    d.fishSummoned[i] = false;
                    d.fishLevels[i] = 1;
                    d.fishExp[i] = 0;
                }
                for (int id = 0; id < 16; id++)
                {
                    d.fishClaimed[id] = true;
                    d.fishUnlockSeen[id] = true;
                    d.fishGrafted[id] = true;
                    d.fishBlessingSteps[id] = 3;
                }
                // Pond strictly holds 1 Lv.4 Kohaku Red (id 0, near-full EXP) + 6 Lv.1 Koi (id 1..6)
                for (int id = 0; id <= 6; id++)
                {
                    d.fishSummoned[id] = true;
                    d.fishLevels[id] = id == 0 ? 4 : 1;
                    d.fishExp[id] = id == 0 ? 115 : 0;
                }

                var feedSvc = Services.Get<KoiFeedService>();
                d.foodIds ??= new List<string>();
                d.foodCounts ??= new List<int>();
                d.foodIds.Clear();
                d.foodCounts.Clear();
                if (feedSvc?.Config?.foods != null && feedSvc.Config.foods.Count > 0)
                {
                    for (int i = 0; i < feedSvc.Config.foods.Count; i++)
                    {
                        var f = feedSvc.Config.foods[i];
                        if (f == null || string.IsNullOrEmpty(f.foodId)) continue;
                        d.foodIds.Add(f.foodId);
                        d.foodCounts.Add(50);
                    }
                    d.selectedFoodId = "shrimp";
                }

                d.tutorialsDone ??= new List<string>();
                var evCfg = GameServices.Config?.challengeEvents;
                if (evCfg?.events != null)
                {
                    for (int i = 0; i < evCfg.events.Count; i++)
                    {
                        var e = evCfg.events[i];
                        if (e != null && !string.IsNullOrEmpty(e.tutorial.tutorialId) && !d.tutorialsDone.Contains(e.tutorial.tutorialId))
                            d.tutorialsDone.Add(e.tutorial.tutorialId);
                    }
                }

                save.CommitAuthorizedMutation();
            }

            private static void SuppressAdsAndTutorials()
            {
                var dirs = UnityEngine.Object.FindObjectsByType<TutorialDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < dirs.Length; i++)
                {
                    dirs[i].StopAllCoroutines();
                    dirs[i].enabled = false;
                }

                var overlays = UnityEngine.Object.FindObjectsByType<TutorialOverlay>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < overlays.Length; i++)
                {
                    overlays[i].gameObject.SetActive(false);
                }

                // Hide AdMob test banner canvases & any ScreenSpaceOverlay popups
                var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < canvases.Length; i++)
                {
                    var cv = canvases[i];
                    if (cv != null && cv.isRootCanvas && cv.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        cv.gameObject.SetActive(false);
                    }
                }
            }

            private static void ApplyTheme(ThemeService themeSvc, string themeId)
            {
                if (themeSvc == null) return;
                themeSvc.SetTheme(themeId, false);
                themeSvc.SetV4Theme(themeId, false);
            }

            private IEnumerator AutoPlayMoves(GameController gc, int moves, float intervalSec)
            {
                if (gc == null || gc.Lanes == null || gc.Tasks == null || gc.Pond == null) yield break;

                int released = 0;
                int guard = 0;
                while (released < moves && guard < moves * 6)
                {
                    guard++;
                    if (gc.State != GameState.Playing) yield break;

                    if (gc.Pond.Count >= gc.Pond.Capacity - 1)
                    {
                        yield return new WaitForSeconds(0.4f);
                        continue;
                    }

                    Lane chosen = null;
                    for (int i = 0; i < gc.Lanes.Count; i++)
                    {
                        var l = gc.Lanes[i];
                        if (l != null && l.CanRelease && l.Head != null && gc.Tasks.AnyMatch(l.Head))
                        {
                            chosen = l;
                            break;
                        }
                    }

                    if (chosen == null)
                    {
                        for (int i = 0; i < gc.Lanes.Count; i++)
                        {
                            var l = gc.Lanes[i];
                            if (l != null && l.CanRelease && l.Hidden.Count > 0)
                            {
                                chosen = l;
                                break;
                            }
                        }
                    }

                    if (chosen == null)
                    {
                        for (int i = 0; i < gc.Lanes.Count; i++)
                        {
                            var l = gc.Lanes[i];
                            if (l != null && l.CanRelease)
                            {
                                chosen = l;
                                break;
                            }
                        }
                    }

                    if (chosen != null)
                    {
                        gc.TryRelease(chosen);
                        released++;
                    }
                    yield return new WaitForSeconds(intervalSec);
                }
            }

            private static void TryTriggerDragonStorm(GameController gc)
            {
                if (gc?.Tasks?.Slots == null) return;
                TaskSlot target = null;
                for (int i = 0; i < gc.Tasks.Slots.Count; i++)
                {
                    var s = gc.Tasks.Slots[i];
                    if (s != null && s.IsActive && s.Available > 0)
                    {
                        target = s;
                        break;
                    }
                }
                if (target != null)
                {
                    gc.BeginBooster(BoosterId.DragonStorm);
                    gc.CompleteSlotWithStorm(target);
                }
            }

            private void LoadExistingTrailerTimestamps()
            {
                _clipTimestamps.Clear();
                string path = Path.Combine(_projectRoot, OutputRoot, "trailer_clip_timestamps.json");
                if (!File.Exists(path)) return;
                try
                {
                    string[] lines = File.ReadAllLines(path);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string ln = lines[i].Trim().TrimEnd(',');
                        int colon = ln.IndexOf(':');
                        if (colon <= 0) continue;
                        string key = ln.Substring(0, colon).Trim().Trim('"');
                        string valStr = ln.Substring(colon + 1).Trim();
                        if (!string.IsNullOrEmpty(key) && float.TryParse(valStr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                        {
                            _clipTimestamps[key] = v;
                        }
                    }
                    Debug.Log($"[CaptureStudio] Loaded {_clipTimestamps.Count} existing timestamps from {path}");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CaptureStudio] Failed to load existing timestamps: {ex.Message}");
                }
            }

            private static void SuppressAutoEventScheduler(ChallengeEventController ev)
            {
                if (ev == null) return;
                var t = typeof(ChallengeEventController);
                t.GetField("_firstFishReleased", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(ev, true);
                t.GetField("_nextTriggerTime", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(ev, float.MaxValue);
            }

            private static IEnumerator WaitGuardedNoAutoEvent(ChallengeEventController ev, float seconds)
            {
                float elapsed = 0f;
                while (elapsed < seconds)
                {
                    SuppressAutoEventScheduler(ev);
                    yield return null;
                    elapsed += Time.deltaTime;
                }
                SuppressAutoEventScheduler(ev);
            }

            private void RecordTs(string key)
            {
                float t = _recordedFrames / 60f;
                _clipTimestamps[key] = t;
                Debug.Log($"[CaptureStudio] TS {key} = {t:F3}s (frame {_recordedFrames})");
            }

            private void WriteTrailerTimestamps()
            {
                string path = Path.Combine(_projectRoot, OutputRoot, "trailer_clip_timestamps.json");
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("{");
                int idx = 0;
                foreach (var kv in _clipTimestamps)
                {
                    string comma = (idx < _clipTimestamps.Count - 1) ? "," : "";
                    sb.AppendLine($"  \"{kv.Key}\": {kv.Value.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}{comma}");
                    idx++;
                }
                sb.AppendLine("}");
                File.WriteAllText(path, sb.ToString());
                Debug.Log($"[CaptureStudio] Wrote timestamps: {path}");
            }

            private void ConfigureHomeTrailerShowcaseProfile()
            {
                // Same clean showcase profile: 1x Lv.4 Kohaku Red (115/150 EXP) + 6x Lv.1 Koi, Shrimp selected
                ConfigureShowcaseProfile();
            }

            private void EnsureTouchCursor()
            {
                if (_cursorRoot != null) return;
                var router = Services.Get<UIRouter>();
                if (router == null) return;
                _cursorCanvasRt = router.transform as RectTransform;
                if (_cursorCanvasRt == null) return;

                _cursorDotSprite = CreateCursorSprite(isRing: false, out _cursorDotTex);
                _cursorRingSprite = CreateCursorSprite(isRing: true, out _cursorRingTex);

                var rootGo = new GameObject("__CaptureTouchCursor__", typeof(RectTransform), typeof(CanvasGroup));
                rootGo.layer = router.gameObject.layer;
                rootGo.transform.SetParent(_cursorCanvasRt, false);
                rootGo.transform.SetAsLastSibling();
                _cursorRoot = (RectTransform)rootGo.transform;
                _cursorRoot.anchorMin = Vector2.zero;
                _cursorRoot.anchorMax = Vector2.one;
                _cursorRoot.offsetMin = Vector2.zero;
                _cursorRoot.offsetMax = Vector2.zero;
                var cg = rootGo.GetComponent<CanvasGroup>();
                cg.blocksRaycasts = false;
                cg.interactable = false;

                var dotGo = new GameObject("TouchDot", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                dotGo.layer = router.gameObject.layer;
                dotGo.transform.SetParent(_cursorRoot, false);
                _cursorDotRt = (RectTransform)dotGo.transform;
                _cursorDotRt.sizeDelta = new Vector2(54f, 54f);
                _cursorDotImg = dotGo.GetComponent<UnityEngine.UI.Image>();
                _cursorDotImg.sprite = _cursorDotSprite;
                _cursorDotImg.raycastTarget = false;
                _cursorDotImg.color = new Color(1f, 0.98f, 0.90f, 0.88f);
                dotGo.SetActive(false);
            }

            private static Sprite CreateCursorSprite(bool isRing, out Texture2D tex)
            {
                const int size = 128;
                tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                float half = (size - 1) * 0.5f;
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - half) / half;
                        float dy = (y - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        Color c;
                        if (!isRing)
                        {
                            float core = Mathf.Clamp01((0.52f - r) * 14f);
                            float rim = Mathf.Exp(-Mathf.Pow((r - 0.68f) / 0.14f, 2f)) * 0.92f;
                            float glow = Mathf.Clamp01(1f - r) * 0.30f;
                            float a = Mathf.Clamp01(Mathf.Max(core, Mathf.Max(rim, glow)));
                            c = Color.Lerp(new Color(1f, 0.84f, 0.34f, a), new Color(1f, 1f, 1f, a), core);
                        }
                        else
                        {
                            float band = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.085f, 2f));
                            float fade = Mathf.Clamp01((1f - r) * 8f);
                            float a = Mathf.Clamp01(band * fade);
                            c = new Color(1f, 0.95f, 0.72f, a);
                        }
                        px[y * size + x] = c;
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }

            private Vector2 ScreenToCursorLocal(Vector2 screenPos)
            {
                if (_cursorCanvasRt == null) return Vector2.zero;
                var canvas = _cursorCanvasRt.GetComponent<Canvas>();
                Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_cursorCanvasRt, screenPos, uiCam, out Vector2 local);
                return local;
            }

            private void SetTouchDotScreenPos(Vector2 screenPos, bool visible, float scale = 1f)
            {
                EnsureTouchCursor();
                if (_cursorDotRt == null) return;
                _cursorRoot?.SetAsLastSibling();
                _cursorDotRt.gameObject.SetActive(visible);
                if (!visible) return;
                _cursorDotRt.anchoredPosition = ScreenToCursorLocal(screenPos);
                _cursorDotRt.localScale = Vector3.one * scale;
            }

            private void SpawnTouchTapRipple(Vector2 screenPos)
            {
                EnsureTouchCursor();
                if (_cursorRoot == null || _cursorRingSprite == null) return;
                _cursorRoot.SetAsLastSibling();
                var go = new GameObject("TouchRipple", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                go.layer = _cursorRoot.gameObject.layer;
                go.transform.SetParent(_cursorRoot, false);
                var rt = (RectTransform)go.transform;
                rt.anchoredPosition = ScreenToCursorLocal(screenPos);
                rt.sizeDelta = new Vector2(48f, 48f);
                var img = go.GetComponent<UnityEngine.UI.Image>();
                img.sprite = _cursorRingSprite;
                img.raycastTarget = false;
                img.color = new Color(1f, 0.96f, 0.78f, 0.92f);
                _cursorRipples.Add(go);

                var captured = go;
                DOTween.Sequence()
                    .Append(rt.DOSizeDelta(new Vector2(156f, 156f), 0.32f).SetEase(Ease.OutCubic))
                    .Join(img.DOFade(0f, 0.32f).SetEase(Ease.InQuad))
                    .OnComplete(() =>
                    {
                        _cursorRipples.Remove(captured);
                        if (captured != null) Destroy(captured);
                    });
            }

            private void HideTouchCursor()
            {
                if (_cursorDotRt != null) _cursorDotRt.gameObject.SetActive(false);
            }

            private void DestroyTouchCursor()
            {
                for (int i = _cursorRipples.Count - 1; i >= 0; i--)
                {
                    if (_cursorRipples[i] != null) Destroy(_cursorRipples[i]);
                }
                _cursorRipples.Clear();
                if (_cursorRoot != null)
                {
                    Destroy(_cursorRoot.gameObject);
                    _cursorRoot = null;
                    _cursorDotRt = null;
                    _cursorDotImg = null;
                }
                if (_cursorDotSprite != null) { Destroy(_cursorDotSprite); _cursorDotSprite = null; }
                if (_cursorRingSprite != null) { Destroy(_cursorRingSprite); _cursorRingSprite = null; }
                if (_cursorDotTex != null) { Destroy(_cursorDotTex); _cursorDotTex = null; }
                if (_cursorRingTex != null) { Destroy(_cursorRingTex); _cursorRingTex = null; }
            }

            private static Vector2 WorldToCaptureScreen(GameController gc, Vector3 worldPos)
            {
                Camera cam = (gc != null && gc.WorldCamera != null) ? gc.WorldCamera : Camera.main;
                return cam != null ? (Vector2)cam.WorldToScreenPoint(worldPos) : Vector2.zero;
            }

            private IEnumerator RunTrailerUpdateCapture(HomeScreen home, GameController gc)
            {
                _clipTimestamps.Clear();
                _loggedTimingCheck = false;

                // --- PART A: Interactive 4 Challenge Events (02_Events_Showcase_4Events_60fps.mp4) ---
                Debug.Log("[CaptureStudio] === TRAILER UPDATE A: Interactive 4 Events ===");
                home.SwitchTab(HomeTab.Home);
                home.Refresh();
                yield return new WaitForSecondsRealtime(0.4f);

                home.StartLevel(30);
                yield return new WaitForSecondsRealtime(0.8f);
                DismissBlockingOverlays(gc);
                var hud = Services.Get<UIRouter>()?.Get<GameHUD>();
                hud?.ApplyResponsiveLayout();
                hud?.Refresh();
                gc.FitCamera();
                EnsureFullAspectCoverage(gc);

                var ev = gc.ChallengeEvents;
                if (ev != null)
                {
                    yield return RecordInteractiveEventsVideo(gc, ev, "02_Events_Showcase_4Events_60fps");
                    ev.ResetImmediate();
                }

                // --- PART B: Post-fix Smooth Home Feed (1x Lv.4 + 6x Lv.1) + KoiDex Lv.4->Lv.5 Upgrade ---
                Debug.Log("[CaptureStudio] === TRAILER UPDATE B: Smooth Home Feed + Lv.4->5 Upgrade ===");
                ConfigureHomeTrailerShowcaseProfile();
                var router = Services.Get<UIRouter>();
                router?.Hide<GameHUD>();
                gc.ClearBoard();
                router?.Show<HomeScreen>();
                yield return null;

                var feedCtrl = UnityEngine.Object.FindFirstObjectByType<HomeFeedModeController>(FindObjectsInactive.Include);
                home.SwitchTab(HomeTab.Home);
                home.Refresh();
                home.OpenHomeFeedMode();
                yield return new WaitForSeconds(1.4f);
                SuppressAdsAndTutorials();
                HideTouchCursor();

                StartMovie("04_Home_CozyFeed_3DKoi_60fps");
                RecordTs("feed_start");
                yield return new WaitForSeconds(0.45f);

                var tryFeedMethod = feedCtrl != null
                    ? typeof(HomeFeedModeController).GetMethod("TryFeedAtScreenPosition", BindingFlags.NonPublic | BindingFlags.Instance)
                    : null;

                if (tryFeedMethod != null)
                {
                    Vector2 pt1 = GetSwimmerAimScreenPos(home, targetFishId: 0, leadPx: 95f);
                    SetTouchDotScreenPos(pt1, true, 0.90f);
                    SpawnTouchTapRipple(pt1);
                    tryFeedMethod.Invoke(feedCtrl, new object[] { pt1 });
                    RecordTs("feed_tap1");
                    yield return new WaitForSeconds(0.12f);
                    HideTouchCursor();
                    yield return new WaitForSeconds(0.93f);

                    Vector2 pt2 = GetSwimmerAimScreenPos(home, targetFishId: 0, leadPx: 85f);
                    SetTouchDotScreenPos(pt2, true, 0.90f);
                    SpawnTouchTapRipple(pt2);
                    tryFeedMethod.Invoke(feedCtrl, new object[] { pt2 });
                    RecordTs("feed_tap2");
                    yield return new WaitForSeconds(0.12f);
                    HideTouchCursor();
                    yield return new WaitForSeconds(0.98f);

                    Vector2 pt3 = new Vector2(Screen.width * 0.48f, Screen.height * 0.52f);
                    SetTouchDotScreenPos(pt3, true, 0.90f);
                    SpawnTouchTapRipple(pt3);
                    tryFeedMethod.Invoke(feedCtrl, new object[] { pt3 });
                    RecordTs("feed_tap3");
                    yield return new WaitForSeconds(0.12f);
                    HideTouchCursor();
                    yield return new WaitForSeconds(0.93f);
                }
                else
                {
                    yield return new WaitForSeconds(3.2f);
                }

                RecordTs("feed_end");

                // Safety check: guarantee Kohaku Red (id 0) is ready to upgrade Lv.4 -> Lv.5
                var feedSvc = Services.Get<KoiFeedService>();
                var saveSvc = Services.Get<SaveService>();
                if (feedSvc != null && !feedSvc.IsFishReadyToUpgrade(0) && saveSvc?.Data != null)
                {
                    int req = Mathf.Max(150, feedSvc.GetFishExpRequired(0));
                    saveSvc.Data.fishLevels[0] = 4;
                    saveSvc.Data.fishExp[0] = req;
                    saveSvc.CommitAuthorizedMutation();
                }

                if (feedCtrl != null) feedCtrl.SetFeedMode(false);
                home.SwitchTab(HomeTab.KoiDex);

                var sanctuary = UnityEngine.Object.FindFirstObjectByType<KoiSanctuaryTabView>(FindObjectsInactive.Include);
                Button blessBtn = null;
                if (sanctuary != null)
                {
                    var biField = typeof(KoiSanctuaryTabView).GetField("_showBiColor", BindingFlags.Instance | BindingFlags.NonPublic);
                    var selField = typeof(KoiSanctuaryTabView).GetField("_selectedFishId", BindingFlags.Instance | BindingFlags.NonPublic);
                    biField?.SetValue(sanctuary, false);
                    selField?.SetValue(sanctuary, 0);
                    sanctuary.Refresh();
                    var bField = typeof(KoiSanctuaryTabView).GetField("blessButton", BindingFlags.Instance | BindingFlags.NonPublic);
                    blessBtn = bField?.GetValue(sanctuary) as Button;
                }

                yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();
                RecordTs("koidex_start");
                yield return new WaitForSeconds(0.85f);

                if (blessBtn != null && blessBtn.gameObject.activeInHierarchy)
                {
                    var btnRt = blessBtn.transform as RectTransform;
                    var canvas = router != null ? router.GetComponent<Canvas>() : null;
                    Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                    Vector2 btnScreen = RectTransformUtility.WorldToScreenPoint(uiCam, btnRt.TransformPoint(btnRt.rect.center));

                    SetTouchDotScreenPos(btnScreen, true, 0.92f);
                    SpawnTouchTapRipple(btnScreen);
                    RecordTs("upgrade_click");
                    blessBtn.transform.DOPunchScale(Vector3.one * -0.07f, 0.14f, 2, 0.5f);
                    blessBtn.onClick.Invoke();
                    yield return new WaitForSeconds(0.12f);
                    HideTouchCursor();
                }
                else
                {
                    Debug.LogError("[CaptureStudio] blessButton not found or inactive in KoiSanctuaryTabView!");
                    RecordTs("upgrade_click");
                }

                yield return new WaitForSeconds(2.75f);
                RecordTs("koidex_end");

                if (feedSvc != null)
                {
                    Debug.Log($"[CaptureStudio] Post-upgrade check: Kohaku Red lv={feedSvc.GetFishLevel(0)}, isMax={feedSvc.IsFishMaxLevel(0)}");
                }
                StopMovie();
            }

            private IEnumerator RecordInteractiveEventsVideo(GameController gc, ChallengeEventController ev, string startMovieName)
            {
                ev.ResetImmediate();
                SuppressAutoEventScheduler(ev);
                gc.Restart();
                yield return new WaitForSecondsRealtime(0.8f);
                DismissBlockingOverlays(gc);
                var vidHud = Services.Get<UIRouter>()?.Get<GameHUD>();
                vidHud?.ApplyResponsiveLayout();
                vidHud?.Refresh();
                gc.FitCamera();
                EnsureFullAspectCoverage(gc);
                SuppressAutoEventScheduler(ev);
                yield return AutoPlayMoves(gc, 5, 0.34f);
                SuppressAutoEventScheduler(ev);
                ResetHintIdleTimer(gc);
                HideTouchCursor();

                StartMovie(startMovieName);

                // 1) Frost Current: 360 deg CCW pond swipe -> shatter burst
                RecordTs("frost_start");
                ev.DebugTriggerFrostCurrent();
                SuppressAutoEventScheduler(ev);
                yield return WaitGuardedNoAutoEvent(ev, 0.70f);
                {
                    bool recordedClear = false;
                    Vector2 prevSp = Vector2.zero;
                    const int totalFrames = 57;
                    for (int f = 0; f <= totalFrames; f++)
                    {
                        SuppressAutoEventScheduler(ev);
                        float t = f / (float)totalFrames;
                        float angRad = Mathf.Lerp(90f, 475f, t) * Mathf.Deg2Rad;
                        Vector2 worldPt = gc.Layout.pondCenter + new Vector2(
                            Mathf.Cos(angRad) * gc.Layout.ringRadius.x,
                            Mathf.Sin(angRad) * gc.Layout.ringRadius.y);
                        Vector2 sp = WorldToCaptureScreen(gc, worldPt);
                        Vector2 delta = f == 0 ? Vector2.zero : (sp - prevSp);
                        gc.Pond.NotifyPointerSwipe(sp, delta);
                        SetTouchDotScreenPos(sp, true, 1.0f);
                        if (f == 0) SpawnTouchTapRipple(sp);
                        prevSp = sp;

                        if (!recordedClear && ev.ActiveKind != ChallengeEventKind.FrostCurrent)
                        {
                            recordedClear = true;
                            RecordTs("frost_shatter");
                            SuppressAutoEventScheduler(ev);
                            // Continue gracefully 4 frames then lift finger
                            for (int tail = 0; tail < 4; tail++)
                            {
                                SuppressAutoEventScheduler(ev);
                                yield return null;
                                float ta = Mathf.Lerp(90f, 475f, Mathf.Min(1f, (f + tail + 1) / (float)totalFrames)) * Mathf.Deg2Rad;
                                Vector2 tw = gc.Layout.pondCenter + new Vector2(Mathf.Cos(ta) * gc.Layout.ringRadius.x, Mathf.Sin(ta) * gc.Layout.ringRadius.y);
                                SetTouchDotScreenPos(WorldToCaptureScreen(gc, tw), true, 1.0f);
                            }
                            break;
                        }
                        yield return null;
                    }
                    gc.Pond.ResetPointerSwipe();
                    SuppressAutoEventScheduler(ev);
                    HideTouchCursor();
                    if (!recordedClear) RecordTs("frost_shatter");
                    Debug.Log($"[CaptureStudio] FrostCurrent after swipe: active={ev.ActiveKind}, resolvedEarly={recordedClear}");
                }
                yield return WaitGuardedNoAutoEvent(ev, 0.95f);
                RecordTs("frost_end");

                // 2) Wind Storm: 3 clean directional swipes along bottom SwipeGuideArc -> golden burst + dragon pearls
                ev.ResetImmediate();
                SuppressAutoEventScheduler(ev);
                ResetHintIdleTimer(gc);
                if (gc.Pond.Count < 4)
                {
                    yield return AutoPlayMoves(gc, 4 - gc.Pond.Count, 0.25f);
                    SuppressAutoEventScheduler(ev);
                }
                yield return WaitGuardedNoAutoEvent(ev, 0.25f);

                RecordTs("storm_start");
                ev.DebugTriggerStormTailwind();
                SuppressAutoEventScheduler(ev);
                yield return WaitGuardedNoAutoEvent(ev, 0.65f);
                {
                    int flowDir = gc.Pond.SwimDirection >= 0 ? 1 : -1;
                    float aStart = flowDir > 0 ? 220f : 320f;
                    float aEnd = flowDir > 0 ? 320f : 220f;
                    bool recordedClear = false;
                    for (int stroke = 0; stroke < 4; stroke++)
                    {
                        if (ev.ActiveKind != ChallengeEventKind.ShrinkingPond) break;
                        Vector2 prevSp = Vector2.zero;
                        const int strokeFrames = 15;
                        for (int f = 0; f <= strokeFrames; f++)
                        {
                            SuppressAutoEventScheduler(ev);
                            float t = f / (float)strokeFrames;
                            float angRad = Mathf.Lerp(aStart, aEnd, t) * Mathf.Deg2Rad;
                            Vector2 worldPt = gc.Layout.pondCenter + new Vector2(
                                Mathf.Cos(angRad) * gc.Layout.ringRadius.x,
                                Mathf.Sin(angRad) * gc.Layout.ringRadius.y);
                            Vector2 sp = WorldToCaptureScreen(gc, worldPt);
                            Vector2 delta = f == 0 ? Vector2.zero : (sp - prevSp);
                            gc.Pond.NotifyPointerSwipe(sp, delta);
                            SetTouchDotScreenPos(sp, true, 1.0f);
                            if (f == 0) SpawnTouchTapRipple(sp);
                            prevSp = sp;
                            if (!recordedClear && ev.ActiveKind != ChallengeEventKind.ShrinkingPond)
                            {
                                recordedClear = true;
                                RecordTs("storm_clear");
                                SuppressAutoEventScheduler(ev);
                            }
                            yield return null;
                        }
                        gc.Pond.ResetPointerSwipe();
                        SuppressAutoEventScheduler(ev);
                        HideTouchCursor();
                        if (ev.ActiveKind != ChallengeEventKind.ShrinkingPond) break;
                        yield return WaitGuardedNoAutoEvent(ev, 0.20f);
                    }
                    if (!recordedClear) RecordTs("storm_clear");
                    Debug.Log($"[CaptureStudio] StormTailwind after swipes: active={ev.ActiveKind}, resolvedEarly={recordedClear}");
                }
                yield return WaitGuardedNoAutoEvent(ev, 1.05f);
                RecordTs("storm_end");

                // 3) Whirlpool Seal: 3 rapid taps on vortex -> explosive water geyser + freed koi jumps!
                ev.ResetImmediate();
                SuppressAutoEventScheduler(ev);
                ResetHintIdleTimer(gc);
                yield return WaitGuardedNoAutoEvent(ev, 0.25f);

                RecordTs("whirlpool_start");
                ev.DebugTriggerWhirlpoolSeal();
                SuppressAutoEventScheduler(ev);
                yield return WaitGuardedNoAutoEvent(ev, 0.60f);
                {
                    Lane sealedLane = null;
                    for (int i = 0; i < gc.Lanes.Count; i++)
                    {
                        if (ev.IsLaneSealed(gc.Lanes[i]))
                        {
                            sealedLane = gc.Lanes[i];
                            break;
                        }
                    }
                    Vector3 vortexPos = sealedLane != null
                        ? (sealedLane.Head != null ? sealedLane.Head.transform.position : sealedLane.SlotPos(0))
                        : new Vector3(gc.Layout.pondCenter.x, gc.Layout.pondCenter.y - 2.2f, 0f);
                    Vector2 vortexScreen = WorldToCaptureScreen(gc, vortexPos);

                    bool recordedClear = false;
                    for (int tap = 0; tap < 3; tap++)
                    {
                        SuppressAutoEventScheduler(ev);
                        SetTouchDotScreenPos(vortexScreen, true, 0.85f);
                        SpawnTouchTapRipple(vortexScreen);
                        ev.TryHandleTap(vortexPos, sealedLane);
                        SuppressAutoEventScheduler(ev);
                        if (tap == 2 || ev.ActiveKind != ChallengeEventKind.WhirlpoolSeal)
                        {
                            if (!recordedClear)
                            {
                                recordedClear = true;
                                RecordTs("whirlpool_clear");
                            }
                        }
                        yield return WaitGuardedNoAutoEvent(ev, 0.10f);
                        HideTouchCursor();
                        if (tap < 2) yield return WaitGuardedNoAutoEvent(ev, 0.24f);
                    }
                    Debug.Log($"[CaptureStudio] WhirlpoolSeal after taps: active={ev.ActiveKind}, resolvedEarly={ev.ActiveKind == ChallengeEventKind.None}");
                    yield return WaitGuardedNoAutoEvent(ev, 0.15f);
                    if (sealedLane != null && sealedLane.CanRelease && !gc.Pond.IsFull)
                    {
                        gc.TryRelease(sealedLane);
                        SuppressAutoEventScheduler(ev);
                    }
                }
                yield return WaitGuardedNoAutoEvent(ev, 0.85f);
                RecordTs("whirlpool_end");
                Debug.Log($"[CaptureStudio] Whirlpool tail check (MUST be None): active={ev.ActiveKind}");

                // 4) Reverse Gate: reverse directional swipe -> crimson fog dispel + fish dash into gate
                ev.ResetImmediate();
                SuppressAutoEventScheduler(ev);
                ResetHintIdleTimer(gc);
                if (gc.Pond.Count < 5)
                {
                    yield return AutoPlayMoves(gc, 5 - gc.Pond.Count, 0.22f);
                    SuppressAutoEventScheduler(ev);
                }
                yield return WaitGuardedNoAutoEvent(ev, 0.25f);

                RecordTs("reverse_start");
                ev.DebugTriggerReverseGate();
                SuppressAutoEventScheduler(ev);
                yield return WaitGuardedNoAutoEvent(ev, 0.75f);
                {
                    int reqDir = -gc.Pond.SwimDirection;
                    float aStart = reqDir < 0 ? 325f : 215f;
                    float aEnd = reqDir < 0 ? 210f : 330f;
                    bool recordedClear = false;
                    Vector2 prevSp = Vector2.zero;
                    const int revFrames = 19;
                    for (int f = 0; f <= revFrames; f++)
                    {
                        SuppressAutoEventScheduler(ev);
                        float t = f / (float)revFrames;
                        float angRad = Mathf.Lerp(aStart, aEnd, t) * Mathf.Deg2Rad;
                        Vector2 worldPt = gc.Layout.pondCenter + new Vector2(
                            Mathf.Cos(angRad) * gc.Layout.ringRadius.x,
                            Mathf.Sin(angRad) * gc.Layout.ringRadius.y);
                        Vector2 sp = WorldToCaptureScreen(gc, worldPt);
                        Vector2 delta = f == 0 ? Vector2.zero : (sp - prevSp);
                        gc.Pond.NotifyPointerSwipe(sp, delta);
                        SetTouchDotScreenPos(sp, true, 1.0f);
                        if (f == 0) SpawnTouchTapRipple(sp);
                        prevSp = sp;

                        if (!recordedClear && ev.ActiveKind != ChallengeEventKind.ReverseGate)
                        {
                            recordedClear = true;
                            RecordTs("reverse_clear");
                            SuppressAutoEventScheduler(ev);
                            for (int tail = 0; tail < 3; tail++)
                            {
                                SuppressAutoEventScheduler(ev);
                                yield return null;
                                float ta = Mathf.Lerp(aStart, aEnd, Mathf.Min(1f, (f + tail + 1) / (float)revFrames)) * Mathf.Deg2Rad;
                                Vector2 tw = gc.Layout.pondCenter + new Vector2(Mathf.Cos(ta) * gc.Layout.ringRadius.x, Mathf.Sin(ta) * gc.Layout.ringRadius.y);
                                SetTouchDotScreenPos(WorldToCaptureScreen(gc, tw), true, 1.0f);
                            }
                            break;
                        }
                        yield return null;
                    }
                    gc.Pond.ResetPointerSwipe();
                    SuppressAutoEventScheduler(ev);
                    HideTouchCursor();
                    if (!recordedClear) RecordTs("reverse_clear");
                    Debug.Log($"[CaptureStudio] ReverseGate after swipe: active={ev.ActiveKind}, resolvedEarly={recordedClear}");
                }
                yield return WaitGuardedNoAutoEvent(ev, 1.15f);
                RecordTs("reverse_end");
                Debug.Log($"[CaptureStudio] Reverse tail check (MUST be None): active={ev.ActiveKind}");

                StopMovie();
            }

            private static Vector2 GetSwimmerAimScreenPos(HomeScreen home, int targetFishId, float leadPx)
            {
                Vector2 fallback = new Vector2(Screen.width * 0.50f, Screen.height * 0.50f);
                if (home == null) return fallback;

                var swField = typeof(HomeScreen).GetField("_zenSwimmers", BindingFlags.Instance | BindingFlags.NonPublic);
                var pondField = typeof(HomeScreen).GetField("zenPondContainer", BindingFlags.Instance | BindingFlags.NonPublic);
                var pondRt = pondField?.GetValue(home) as RectTransform;
                var listObj = swField?.GetValue(home) as IList;
                if (pondRt == null || listObj == null) return fallback;

                Rect pr = pondRt.rect;
                float padX = pr.width * 0.15f;
                float padY = pr.height * 0.15f;
                for (int i = 0; i < listObj.Count; i++)
                {
                    object item = listObj[i];
                    if (item == null) continue;
                    var it = item.GetType();
                    int fid = (int)it.GetField("fishId").GetValue(item);
                    if (fid != targetFishId) continue;

                    Vector2 pos = (Vector2)it.GetField("pos").GetValue(item);
                    float headingDeg = (float)it.GetField("headingDeg").GetValue(item);
                    float rad = headingDeg * Mathf.Deg2Rad;
                    Vector2 aimLocal = pos + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * leadPx;
                    aimLocal.x = Mathf.Clamp(aimLocal.x, pr.xMin + padX, pr.xMax - padX);
                    aimLocal.y = Mathf.Clamp(aimLocal.y, pr.yMin + padY, pr.yMax - padY);

                    var canvas = home.GetComponentInParent<Canvas>(true);
                    Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                    Vector3 worldPt = pondRt.TransformPoint(aimLocal);
                    return RectTransformUtility.WorldToScreenPoint(uiCam, worldPt);
                }
                return fallback;
            }

            private void WriteManifest(string status)
            {
                string path = Path.Combine(_projectRoot, OutputRoot, "capture_manifest.json");
                string json =
                    "{\n" +
                    $"  \"status\": \"{status}\",\n" +
                    $"  \"timestamp\": \"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\",\n" +
                    $"  \"screenshots\": {_capturedScreenshots.Count},\n" +
                    $"  \"videos\": {_capturedVideos.Count}\n" +
                    "}\n";
                File.WriteAllText(path, json);
            }

            private static void EnsureBoolLen(ref bool[] arr, int len)
            {
                if (arr == null || arr.Length < len) Array.Resize(ref arr, len);
            }

            private static void EnsureIntLen(ref int[] arr, int len)
            {
                if (arr == null || arr.Length < len) Array.Resize(ref arr, len);
            }
        }
    }
}
#endif
