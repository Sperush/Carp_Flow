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
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
        public static void StartFullCapture()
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

            // Force GameView portrait 1080x1920 so Screen.width/height and FitCamera match exactly
            SetGameViewFixedResolution(OutW, OutH, "Capture_1080x1920");

            EditorPrefs.SetBool(PrefArmed, true);
            Debug.Log("[CaptureStudio] Armed! Entering Play Mode for direct RT 1080x1920 60fps capture...");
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

                Debug.Log($"[CaptureStudio] Ready! Screen={Screen.width}x{Screen.height}, Quality={QualitySettings.GetQualityLevel()}");

                LocalizationManager.Instance.SetLanguage(LocalizationManager.LANG_EN);
                ConfigureShowcaseProfile();
                SuppressAdsAndTutorials();

                var themeSvc = Services.Get<ThemeService>();
                ApplyTheme(themeSvc, "default");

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

                // =========================================================
                // PASS 3: 4 CHALLENGE EVENTS (3D GAMEPLAY + CUSTOM SHADERS)
                // =========================================================
                Debug.Log("[CaptureStudio] === PASS 3: 4 Challenge Events ===");
                var ev = gc.ChallengeEvents;
                if (ev != null)
                {
                    gc.Restart();
                    yield return new WaitForSeconds(1.1f);
                    gc.FitCamera();
                    SuppressAdsAndTutorials();
                    yield return AutoPlayMoves(gc, 6, 0.36f);
                    yield return new WaitForSeconds(0.35f);

                    ev.DebugTriggerFrostCurrent();
                    yield return new WaitForSeconds(1.4f);
                    SuppressAdsAndTutorials();
                    yield return CapturePng("07_Event_FrostCurrent_3D");

                    ev.DebugTriggerStormTailwind();
                    yield return new WaitForSeconds(1.4f);
                    SuppressAdsAndTutorials();
                    yield return CapturePng("08_Event_StormTailwind_3D");

                    ev.DebugTriggerWhirlpoolSeal();
                    yield return new WaitForSeconds(1.4f);
                    SuppressAdsAndTutorials();
                    yield return CapturePng("09_Event_WhirlpoolSeal_3D");

                    ev.DebugTriggerReverseGate();
                    yield return new WaitForSeconds(1.4f);
                    SuppressAdsAndTutorials();
                    yield return CapturePng("10_Event_ReverseGate_3D");

                    // Record Video 02: Dynamic 4-event showcase (~13s @ 60fps)
                    gc.Restart();
                    yield return new WaitForSeconds(1.0f);
                    gc.FitCamera();
                    SuppressAdsAndTutorials();
                    yield return AutoPlayMoves(gc, 6, 0.35f);
                    StartMovie("02_Events_Showcase_4Events_60fps");

                    ev.DebugTriggerFrostCurrent();
                    yield return new WaitForSeconds(1.0f);
                    yield return AutoPlayMoves(gc, 2, 0.55f);
                    yield return new WaitForSeconds(1.1f);

                    ev.DebugTriggerStormTailwind();
                    yield return new WaitForSeconds(1.0f);
                    yield return AutoPlayMoves(gc, 2, 0.55f);
                    yield return new WaitForSeconds(1.1f);

                    ev.DebugTriggerWhirlpoolSeal();
                    yield return new WaitForSeconds(1.0f);
                    yield return AutoPlayMoves(gc, 2, 0.55f);
                    yield return new WaitForSeconds(1.1f);

                    ev.DebugTriggerReverseGate();
                    yield return new WaitForSeconds(1.0f);
                    yield return AutoPlayMoves(gc, 2, 0.55f);
                    yield return new WaitForSeconds(1.1f);

                    StopMovie();
                    ev.ResetImmediate();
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

                for (int i = 0; i < 29; i++) d.fishSummoned[i] = false;
                int[] showcaseKoi = { 28, 0, 1, 2, 3, 7, 12 };
                for (int i = 0; i < showcaseKoi.Length; i++)
                {
                    int id = showcaseKoi[i];
                    if (id < 0 || id >= 29) continue;
                    d.fishClaimed[id] = true;
                    d.fishUnlockSeen[id] = true;
                    d.fishGrafted[id] = true;
                    d.fishBlessingSteps[id] = 3;
                    d.fishSummoned[id] = true;
                    d.fishLevels[id] = 2;
                    d.fishExp[id] = 35;
                }
                for (int id = 0; id < 16; id++)
                {
                    d.fishClaimed[id] = true;
                    d.fishUnlockSeen[id] = true;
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
                    d.selectedFoodId = feedSvc.Config.foods[0].foodId;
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
