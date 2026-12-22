using CarpFlow.Localization;
using CarpFlow.Meta;
using UnityEngine;

namespace CarpFlow.Core
{
    /// <summary>
    /// Creates and registers every global service exactly once (from the Loading scene, or lazily when
    /// a gameplay scene is played directly in the Editor).
    /// </summary>
    public static class GameServices
    {
        public static bool Ready { get; private set; }
        public static GameConfig Config { get; private set; }
        private static bool _admobToAoaBridged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAdBridge() => _admobToAoaBridged = false;

#if UNITY_EDITOR
        public static void SetEditorConfig(GameConfig cfg) => Config = cfg;
#endif

        public static void EnsureInit()
        {
            if (Ready) return;
            var cfg = Resources.Load<GameConfig>("GameConfig");
#if UNITY_EDITOR
            if (cfg == null)
            {
                cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CarpFlow/Data/GameConfig.asset");
            }
#endif
            if (cfg != null) Init(cfg);
        }

        private static void ApplyTargetFrameRate()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
        }

        public static void Init(GameConfig config)
        {
            if (Ready) return;
            Config = config;
            ApplyTargetFrameRate();
            Input.multiTouchEnabled = false;
            Physics2D.simulationMode = SimulationMode2D.Script;
            Physics2D.autoSyncTransforms = false;

            var host = new GameObject("[CarpFlow Services]");
            if (Application.isPlaying) Object.DontDestroyOnLoad(host);
            host.AddComponent<ServicesHost>();
            if (Application.isPlaying)
            {
                if (!_admobToAoaBridged)
                {
                    _admobToAoaBridged = true;
                    Sperush.EventBus<Sperush.AdmobInitializedEvent>.Register(
                        new Sperush.EventBinding<Sperush.AdmobInitializedEvent>(() =>
                            Sperush.EventBus<Sperush.MaxInitializedEvent>.Raise(new Sperush.MaxInitializedEvent())));
                }

                if (Object.FindFirstObjectByType<Sperush.SperushGo>(FindObjectsInactive.Include) == null)
                    host.AddComponent<Sperush.SperushGo>();

                var fbType = System.Type.GetType("Sperush.Firebase.SperushFirebase, Sperush.Firebase");
                if (fbType != null && !Sperush.IFirebaseTracking.Exist && Object.FindFirstObjectByType(fbType, FindObjectsInactive.Include) == null)
                    host.AddComponent(fbType);

                var adType = System.Type.GetType("Sperush.Advertisement.Admob.SperushAd_Admob, Sperush.Advertisement.Admob");
                if (adType != null && !Sperush.IGlobalService<Sperush.IAdService>.Exist && Object.FindFirstObjectByType(adType, FindObjectsInactive.Include) == null)
                    host.AddComponent(adType);

                var aoaType = System.Type.GetType("Sperush.Advertisement.AdmobAoa.SperushAdsAoa, Sperush.Advertisement.AdmobAoa");
                if (aoaType != null && Object.FindFirstObjectByType(aoaType, FindObjectsInactive.Include) == null)
                    host.AddComponent(aoaType);
            }

#if !UNITY_EDITOR
            CarpFlow.Internal.VaultDataHydrator.EnsureHydrated(config);
            CarpFlow.Internal.VaultSpriteRestorer.Initialize(config);
#endif

            var save = new SaveService();
            save.Load(config.economy.startGems);
            SecurityRuntimeShield.AttachToHost(host, save);
            Services.Register(save);

            var loc = LocalizationManager.Instance;
            loc.EnsureInitialized(save);
            Services.Register(loc);

            var theme = new ThemeService(config, save, host.transform);
            Services.Register(theme);

            var eco = new EconomyService(save);
            Services.Register<EconomyService>(eco);
            Services.Register<CarpFlow.EconomyService>(eco);

            var ads = new AdService(save);
            Services.Register(ads);

            var feedback = host.AddComponent<FeedbackService>();
            feedback.Init(config.feedback, config.audio, save, config.soundPacks);
            Services.Register(feedback);
            Services.Register<IFeedbackService>(feedback);

            var feedbackRouter = host.AddComponent<FeedbackEventRouter>();
            feedbackRouter.Init(feedback);
            Services.Register(feedbackRouter);

            var audio = host.AddComponent<AudioService>();
            audio.Bind(feedback);
            audio.Init(config.audio, save);
            Services.Register(audio);

            var vfx = host.AddComponent<VfxService>();
            vfx.Init(config.vfx);
            Services.Register(vfx);

            var curves = new LevelCurveService(save, config);
            Services.Register(curves);
            var progress = new ProgressService(save, config, eco, curves);
            Services.Register(progress);
            Services.Register(new DailyTaskService(save, config.dailyTasks, eco));
            Services.Register(new LuckySpinService(save, config.luckySpin, eco));
            var fishSvc = new FishCollectionService(save, config.fishCollection, eco);
            Services.Register(fishSvc);

            var koiFoodCfg = config.koiFood;
            var chapterCfg = config.chapterMonetization;
#if UNITY_EDITOR
            if (koiFoodCfg == null)
                koiFoodCfg = UnityEditor.AssetDatabase.LoadAssetAtPath<Data.KoiFoodConfig>("Assets/CarpFlow/Data/KoiFoodConfig.asset");
            if (chapterCfg == null)
                chapterCfg = UnityEditor.AssetDatabase.LoadAssetAtPath<Data.ChapterMonetizationConfig>("Assets/CarpFlow/Data/ChapterMonetizationConfig.asset");
#endif
            Services.Register(new KoiFeedService(save, koiFoodCfg, eco, fishSvc));
            var chapterCosmetics = new ChapterCosmeticService(save, chapterCfg, eco, theme, feedback, progress, host.transform);
            Services.Register(chapterCosmetics);
            chapterCosmetics.SyncActiveThemeForProgress();

            var shop = new ShopService(save, config.shop, eco, ads);
            Services.Register(shop);

            var iap = new IAPService();
            iap.Init(config.shop, shop.Fulfill);
            Services.Register(iap);

            var tutorial = host.AddComponent<Tutorial.TutorialDirector>();
            tutorial.Init(config.tutorials, save);
            Services.Register(tutorial);

            // Remote Config + Analytics: the only two lines that pick concrete SDK adapters.
            RemoteConfig.Remote.SetSource(new RemoteConfig.FirebaseRemoteConfigSource());
            RemoteConfig.Remote.SetLayer(config.remoteConfig);
            var tracking = new Analytics.GatedTrackingBackend(CreateTrackingBackend(config.analytics), config.analytics);
            Services.Register(new Analytics.GameAnalytics(tracking, config.analytics));
            Services.Register(new Analytics.LevelSessionTracker(tracking, config.analytics));
            var cloud = new FirestoreCloudService();
            Services.Register(cloud);
            cloud.BindGameplayServices(
                save,
                () => progress.CurrentLevel,
                () => progress.GetTotalBestStars(),
                isGlobal => UI.DragonLeagueTabView.ComputeCurrentPlayerScore(isGlobal));
            _ = curves.CurrentId; // resolve once so the curve is tracked from the first session

            Ready = true;
        }

        /// <summary>Destinations come from GameConfig &gt; Analytics (AnalyticsConfig asset). No asset = Editor: Console, builds: Firebase (+ Console in dev).</summary>
        private static Analytics.ITrackingBackend CreateTrackingBackend(Analytics.AnalyticsConfig cfg)
        {
            bool firebase = cfg != null ? cfg.FirebaseEnabled : !Application.isEditor;
            bool console = cfg != null ? cfg.ConsoleEnabled : Application.isEditor || Debug.isDebugBuild;

            var list = new System.Collections.Generic.List<Analytics.ITrackingBackend>(2);
            if (firebase) list.Add(new Analytics.FirebaseTrackingBackend());
            if (console) list.Add(new Analytics.ConsoleTrackingBackend());
            return new Analytics.CompositeTrackingBackend(list.ToArray());
        }

        private class ServicesHost : MonoBehaviour
        {
            private const float ResumeAoaMinBackgroundSeconds = 3f;
            private float _pausedAtRealtime = float.NegativeInfinity;
            private Coroutine _resumeAoaRoutine;

            private void OnApplicationPause(bool paused)
            {
                EventBus<AppPausedEvent>.Raise(new AppPausedEvent { paused = paused });
                if (paused)
                {
                    _pausedAtRealtime = Time.realtimeSinceStartup;
                    Services.Get<SaveService>()?.Save();
                }
                else
                {
                    ApplyTargetFrameRate();
                    if (Time.realtimeSinceStartup - _pausedAtRealtime >= ResumeAoaMinBackgroundSeconds)
                    {
                        _ = RemoteConfig.Remote.RefreshAsync();
                        if (_resumeAoaRoutine != null) StopCoroutine(_resumeAoaRoutine);
                        _resumeAoaRoutine = StartCoroutine(TryShowAoaAfterResumeRoutine());
                    }
                }
            }

            private void OnApplicationFocus(bool hasFocus)
            {
                if (hasFocus) ApplyTargetFrameRate();
            }

            private System.Collections.IEnumerator TryShowAoaAfterResumeRoutine()
            {
                yield return new WaitForSecondsRealtime(0.15f);
                _resumeAoaRoutine = null;
                Services.Get<AdService>()?.TryShowAppOpenOnResume();
            }

            private void OnApplicationQuit()
            {
                EventBus<AppPausedEvent>.Raise(new AppPausedEvent { paused = true });
                Services.Get<SaveService>()?.Save();
            }
        }
    }
}
