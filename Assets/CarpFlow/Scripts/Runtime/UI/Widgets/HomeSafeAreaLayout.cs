using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.UI
{
    /// <summary>
    /// Adjusts HomeScreen (all 5 tabs, TabBar, and sibling CurrencyView) to respect Screen.safeArea
    /// while keeping background images and edge scrims bleeding to the physical screen edges.
    /// </summary>
    [DisallowMultipleComponent]
    public class HomeSafeAreaLayout : MonoBehaviour
    {
        [Header("Safe Area Weights")]
        [SerializeField, Range(0f, 1.5f)] private float topSafeAreaWeight = 1.0f;
        [SerializeField, Range(0f, 1.5f)] private float bottomSafeAreaWeight = 0.55f;

        private struct Baseline
        {
            public Vector2 anchoredPosition;
            public Vector2 sizeDelta;
            public Vector2 offsetMin;
            public Vector2 offsetMax;
        }

        private readonly Dictionary<RectTransform, Baseline> _baselines = new Dictionary<RectTransform, Baseline>();
        private readonly List<RectTransform> _tabSelectedArches = new List<RectTransform>();
        private bool _refsResolved;

        private Canvas _rootCanvas;
        private int _lastW = -1;
        private int _lastH = -1;
        private Rect _lastSafeArea;
        private float _lastCanvasH = -1f;

        // Cached references
        private RectTransform _homeTopBar;
        private RectTransform _homeTopBarImage;
        private RectTransform _homeWinStreakBar;
        private RectTransform _homeDiffPill;
        private RectTransform _homePlayButton;
        private RectTransform _homeModeSwitch;
        private RectTransform _homeFeedTopBanner;
        private RectTransform _homeBottomFeedTray;

        private RectTransform _shopHeaderBar;
        private RectTransform _shopTabs;
        private RectTransform _shopScroll;
        private RectTransform _shopFoodPanel;
        private RectTransform _shopThemePanel;
        private RectTransform _shopSfxPanel;

        private RectTransform _mapTopScrim;
        private RectTransform _mapBottomScrim;
        private RectTransform _mapChapterBanner;
        private RectTransform _mapSeasonBanner;
        private RectTransform _mapModeSwitcher;
        private RectTransform _mapCurrency;
        private RectTransform _mapBottomDock;
        private RectTransform _mapChallengeDock;

        private RectTransform _sanctuaryHeaderBar;
        private RectTransform _sanctuaryTabs;
        private RectTransform _sanctuaryCategoryTabs;
        private RectTransform _sanctuarySummonedTray;
        private RectTransform _sanctuaryGridScroll;
        private RectTransform _sanctuarySelectedInfoPanel;
        private RectTransform _sanctuaryThemesRoot;
        private RectTransform _sanctuarySfxRoot;

        private RectTransform _leagueBanner;
        private RectTransform _leagueModeSwitcher;
        private RectTransform _leaguePodiumGroup;
        private RectTransform _leagueTopNHeaderBar;
        private RectTransform _leagueRankScrollView;
        private RectTransform _leagueListBottomFade;
        private RectTransform _leagueDock;
        private RectTransform _leagueChallengeDockBtn;

        private RectTransform _tabBar;
        private RectTransform _tabDividers;
        private RectTransform _tabsContainer;
        private RectTransform _currencyOverlay;

        private RectTransform _spinHeader;
        private RectTransform _spinCloseBtn;
        private RectTransform _spinBonusChest;
        private RectTransform _spinPointer;
        private RectTransform _spinBottomBtn;
        private readonly List<RectTransform> _spinCenterGroup = new List<RectTransform>();

        public float CurrentTopInset { get; private set; }
        public float CurrentBottomPad { get; private set; }

        private void Awake()
        {
            ResolveAndCacheBaselines();
            ApplyFromScreen();
        }

        private void OnEnable()
        {
            ResolveAndCacheBaselines();
            ApplyFromScreen();
        }

        private void OnRectTransformDimensionsChange()
        {
            ApplyFromScreen();
        }

        private void Update()
        {
            var canvasRt = _rootCanvas != null ? _rootCanvas.transform as RectTransform : null;
            float curCanvasH = canvasRt != null ? canvasRt.rect.height : -1f;
            if (Screen.width != _lastW ||
                Screen.height != _lastH ||
                Screen.safeArea != _lastSafeArea ||
                Mathf.Abs(curCanvasH - _lastCanvasH) > 0.25f)
            {
                ApplyFromScreen();
            }
        }

        public void ApplyFromScreen()
        {
            int w = Screen.width > 0 ? Screen.width : 856;
            int h = Screen.height > 0 ? Screen.height : 1852;
            Rect sa = Screen.safeArea.width > 0f && Screen.safeArea.height > 0f
                ? Screen.safeArea
                : new Rect(0f, 0f, w, h);
            ApplyForMetrics(w, h, sa);
        }

        public void ApplyForMetrics(int screenW, int screenH, Rect safeArea)
        {
            ResolveAndCacheBaselines();

            _lastW = screenW;
            _lastH = screenH;
            _lastSafeArea = safeArea;

            var canvasRt = _rootCanvas != null ? _rootCanvas.transform as RectTransform : null;
            float canvasH = canvasRt != null && canvasRt.rect.height > 1f ? canvasRt.rect.height : 1852f;
            _lastCanvasH = canvasRt != null ? canvasRt.rect.height : -1f;

            bool valid = screenW > 0 && screenH > 0 && safeArea.width > 0f && safeArea.height > 0f;
            float topInset = valid ? Mathf.Max(0f, screenH - safeArea.yMax) / screenH * canvasH * topSafeAreaWeight : 0f;
            float bottomPad = valid ? Mathf.Max(0f, safeArea.yMin) / screenH * canvasH * bottomSafeAreaWeight : 0f;

            CurrentTopInset = topInset;
            CurrentBottomPad = bottomPad;

            // 1. HomeContent
            ShiftVertical(_homeTopBar, -topInset);
            if (_homeTopBarImage != null && _baselines.TryGetValue(_homeTopBarImage, out var bImg))
            {
                _homeTopBarImage.offsetMin = bImg.offsetMin;
                _homeTopBarImage.offsetMax = new Vector2(bImg.offsetMax.x, bImg.offsetMax.y + topInset);
            }
            ShiftVertical(_homeWinStreakBar, -topInset);
            ShiftVertical(_homeModeSwitch, -topInset);
            ShiftVertical(_homeFeedTopBanner, -topInset);
            ShiftVertical(_homeBottomFeedTray, bottomPad);
            ShiftVertical(_homeDiffPill, bottomPad);
            ShiftVertical(_homePlayButton, bottomPad);

            // 2. ShopContent
            ShiftVertical(_shopHeaderBar, -topInset);
            ShiftVertical(_shopTabs, -topInset);
            if (_shopScroll != null && _baselines.TryGetValue(_shopScroll, out var bShopScroll))
            {
                _shopScroll.offsetMin = new Vector2(bShopScroll.offsetMin.x, bShopScroll.offsetMin.y + bottomPad);
                _shopScroll.offsetMax = new Vector2(bShopScroll.offsetMax.x, bShopScroll.offsetMax.y - topInset);
            }
            ApplyStretchInsets(_shopFoodPanel, topInset, bottomPad);
            ApplyStretchInsets(_shopThemePanel, topInset, bottomPad);
            ApplyStretchInsets(_shopSfxPanel, topInset, bottomPad);

            // 3. MapContent
            if (_mapTopScrim != null && _baselines.TryGetValue(_mapTopScrim, out var bMapTop))
            {
                _mapTopScrim.sizeDelta = new Vector2(bMapTop.sizeDelta.x, bMapTop.sizeDelta.y + topInset);
            }
            if (_mapBottomScrim != null && _baselines.TryGetValue(_mapBottomScrim, out var bMapBot))
            {
                _mapBottomScrim.sizeDelta = new Vector2(bMapBot.sizeDelta.x, bMapBot.sizeDelta.y + bottomPad);
            }
            ShiftVertical(_mapChapterBanner, -topInset);
            ShiftVertical(_mapSeasonBanner, -topInset);
            ShiftVertical(_mapModeSwitcher, -topInset);
            ShiftVertical(_mapCurrency, -topInset);
            float wideDockCompact = -Mathf.Clamp01((1750f - canvasH) / 300f) * 50f;
            ShiftVertical(_mapBottomDock, bottomPad + wideDockCompact);
            ShiftVertical(_mapChallengeDock, bottomPad + wideDockCompact);

            // 4. KoiSanctuaryContent
            ShiftVertical(_sanctuaryHeaderBar, -topInset);
            ShiftVertical(_sanctuaryTabs, -topInset);
            ShiftVertical(_sanctuaryCategoryTabs, -topInset);
            ShiftVertical(_sanctuarySummonedTray, -topInset);
            if (_sanctuaryGridScroll != null && _baselines.TryGetValue(_sanctuaryGridScroll, out var bGridScroll))
            {
                _sanctuaryGridScroll.offsetMin = new Vector2(bGridScroll.offsetMin.x, bGridScroll.offsetMin.y + bottomPad);
                _sanctuaryGridScroll.offsetMax = new Vector2(bGridScroll.offsetMax.x, bGridScroll.offsetMax.y - topInset);
            }
            ShiftVertical(_sanctuarySelectedInfoPanel, bottomPad);
            ApplyStretchInsets(_sanctuaryThemesRoot, topInset, bottomPad);
            ApplyStretchInsets(_sanctuarySfxRoot, topInset, bottomPad);

            // 5. DragonLeagueContent
            ShiftVertical(_leagueBanner, -topInset);
            ShiftVertical(_leagueModeSwitcher, -topInset);
            ShiftVertical(_leaguePodiumGroup, -topInset);
            ShiftVertical(_leagueTopNHeaderBar, -topInset);
            ShiftVertical(_leagueDock, bottomPad);
            ShiftVertical(_leagueChallengeDockBtn, bottomPad);

            bool dockActive = _leagueDock != null && _leagueDock.gameObject.activeSelf;
            float dockBaseY = dockActive ? 500f : 184f;
            if (_leagueRankScrollView != null && _baselines.TryGetValue(_leagueRankScrollView, out var bRankScroll))
            {
                _leagueRankScrollView.offsetMin = new Vector2(bRankScroll.offsetMin.x, dockBaseY + bottomPad);
                _leagueRankScrollView.offsetMax = new Vector2(bRankScroll.offsetMax.x, bRankScroll.offsetMax.y - topInset);
            }
            if (_leagueListBottomFade != null && _baselines.TryGetValue(_leagueListBottomFade, out var bFade))
            {
                _leagueListBottomFade.anchoredPosition = new Vector2(bFade.anchoredPosition.x, dockBaseY + bottomPad);
            }

            // 6. TabBar
            if (_tabBar != null && _baselines.TryGetValue(_tabBar, out var bTabBar))
            {
                _tabBar.sizeDelta = new Vector2(bTabBar.sizeDelta.x, bTabBar.sizeDelta.y + bottomPad);
            }
            if (_tabsContainer != null && _baselines.TryGetValue(_tabsContainer, out var bTabsContainer))
            {
                _tabsContainer.offsetMin = new Vector2(bTabsContainer.offsetMin.x, bTabsContainer.offsetMin.y + bottomPad);
                _tabsContainer.offsetMax = bTabsContainer.offsetMax;
            }
            if (_tabDividers != null && _baselines.TryGetValue(_tabDividers, out var bTabDividers))
            {
                _tabDividers.offsetMin = new Vector2(bTabDividers.offsetMin.x, bTabDividers.offsetMin.y + bottomPad);
                _tabDividers.offsetMax = bTabDividers.offsetMax;
            }
            for (int i = 0; i < _tabSelectedArches.Count; i++)
            {
                var arch = _tabSelectedArches[i];
                if (arch != null && _baselines.TryGetValue(arch, out var bArch))
                {
                    arch.sizeDelta = new Vector2(bArch.sizeDelta.x, bArch.sizeDelta.y + bottomPad);
                    arch.anchoredPosition = new Vector2(bArch.anchoredPosition.x, bArch.anchoredPosition.y - bottomPad * 0.5f);
                }
            }

            // 7. Sibling CurrencyView overlay
            ShiftVertical(_currencyOverlay, -topInset);

            // 8. Sibling LuckySpinPopup overlay
            ShiftVertical(_spinHeader, -topInset);
            ShiftVertical(_spinCloseBtn, -topInset);
            ShiftVertical(_spinBonusChest, -topInset);

            float spinCenterShift = 0f;
            if ((topInset > 0.01f || bottomPad > 0.01f) &&
                _spinBonusChest != null && _spinPointer != null && _spinBottomBtn != null &&
                _baselines.TryGetValue(_spinBonusChest, out var bChest) &&
                _baselines.TryGetValue(_spinPointer, out var bPtr) &&
                _baselines.TryGetValue(_spinBottomBtn, out var bBot))
            {
                float chestBottomFromCenter = (canvasH * 0.5f) + (bChest.offsetMin.y - topInset);
                float safeBottomFromCenter = -(canvasH * 0.5f) + bottomPad;
                float ptrTopY = bPtr.offsetMax.y;
                float botBtnY = bBot.offsetMin.y;
                const float minGap = 28f;
                float maxShiftForTop = (chestBottomFromCenter - minGap) - ptrTopY;
                float minShiftForBottom = (safeBottomFromCenter + minGap) - botBtnY;
                float desiredShift = (-topInset + bottomPad) * 0.5f;
                spinCenterShift = minShiftForBottom <= maxShiftForTop
                    ? Mathf.Clamp(desiredShift, minShiftForBottom, maxShiftForTop)
                    : ((chestBottomFromCenter + safeBottomFromCenter) * 0.5f - (ptrTopY + botBtnY) * 0.5f);
            }
            for (int i = 0; i < _spinCenterGroup.Count; i++)
            {
                ShiftVertical(_spinCenterGroup[i], spinCenterShift);
            }
        }

        private void ShiftVertical(RectTransform rt, float dy)
        {
            if (rt == null || !_baselines.TryGetValue(rt, out var b)) return;
            rt.offsetMin = new Vector2(b.offsetMin.x, b.offsetMin.y + dy);
            rt.offsetMax = new Vector2(b.offsetMax.x, b.offsetMax.y + dy);
        }

        private void ApplyStretchInsets(RectTransform rt, float topInset, float bottomPad)
        {
            if (rt == null || !_baselines.TryGetValue(rt, out var b)) return;
            rt.offsetMin = new Vector2(b.offsetMin.x, b.offsetMin.y + bottomPad);
            rt.offsetMax = new Vector2(b.offsetMax.x, b.offsetMax.y - topInset);
        }

        private void ResolveAndCacheBaselines()
        {
            if (_rootCanvas == null)
            {
                var c = GetComponentInParent<Canvas>();
                _rootCanvas = c != null ? c.rootCanvas : null;
            }

            if (_refsResolved) return;
            _refsResolved = true;

            _homeTopBar = Cache("HomeContent/TopBar");
            _homeTopBarImage = Cache("HomeContent/TopBar/Image");
            _homeWinStreakBar = Cache("HomeContent/WinStreakBar");
            _homeModeSwitch = Cache("HomeContent/HomeModeSwitch");
            _homeFeedTopBanner = Cache("HomeContent/FeedModeTopBanner");
            _homeBottomFeedTray = Cache("HomeContent/BottomFeedTray");
            _homeDiffPill = Cache("HomeContent/LevelDifficultyPill");
            _homePlayButton = Cache("HomeContent/PlayButton");

            _shopHeaderBar = Cache("ShopContent/HeaderBar");
            _shopTabs = Cache("ShopContent/ShopTabs");
            _shopScroll = Cache("ShopContent/Scroll");
            _shopFoodPanel = Cache("ShopContent/FoodTabPanel");
            _shopThemePanel = Cache("ShopContent/ThemeTabPanel");
            _shopSfxPanel = Cache("ShopContent/SfxTabPanel");

            _mapTopScrim = Cache("MapContent/TopScrim");
            _mapBottomScrim = Cache("MapContent/BottomScrim");
            _mapChapterBanner = Cache("MapContent/ChapterBanner");
            _mapSeasonBanner = Cache("MapContent/ChallengeSeasonBanner");
            _mapModeSwitcher = Cache("MapContent/MapModeSwitcher");
            _mapCurrency = Cache("MapContent/Currency");
            _mapBottomDock = Cache("MapContent/BottomDock");
            _mapChallengeDock = Cache("MapContent/ChallengeBottomDock");

            _sanctuaryHeaderBar = Cache("KoiSanctuaryContent/HeaderBar");
            _sanctuaryTabs = Cache("KoiSanctuaryContent/CollectionTabs");
            _sanctuaryCategoryTabs = Cache("KoiSanctuaryContent/CategoryTabs") ?? Cache("KoiSanctuaryContent/KoiTabRoot/CategoryTabs");
            _sanctuarySummonedTray = Cache("KoiSanctuaryContent/SummonedTray") ?? Cache("KoiSanctuaryContent/KoiTabRoot/SummonedTray");
            _sanctuaryGridScroll = Cache("KoiSanctuaryContent/GridScroll") ?? Cache("KoiSanctuaryContent/KoiTabRoot/GridScroll");
            _sanctuarySelectedInfoPanel = Cache("KoiSanctuaryContent/SelectedInfoPanel") ?? Cache("KoiSanctuaryContent/KoiTabRoot/SelectedInfoPanel");
            _sanctuaryThemesRoot = Cache("KoiSanctuaryContent/ThemesTabRoot");
            _sanctuarySfxRoot = Cache("KoiSanctuaryContent/SfxTabRoot");

            _leagueBanner = Cache("DragonLeagueContent/LeagueBanner");
            _leagueModeSwitcher = Cache("DragonLeagueContent/ModeSwitcher");
            _leaguePodiumGroup = Cache("DragonLeagueContent/PodiumGroup");
            _leagueTopNHeaderBar = Cache("DragonLeagueContent/TopNHeaderBar");
            _leagueRankScrollView = Cache("DragonLeagueContent/RankScrollView");
            _leagueListBottomFade = Cache("DragonLeagueContent/ListBottomScrollFade");
            _leagueDock = Cache("DragonLeagueContent/PinnedMyRankDock");
            _leagueChallengeDockBtn = Cache("DragonLeagueContent/PlayChallengeDockBtn");

            _tabBar = Cache("TabBar");
            _tabDividers = Cache("TabBar/Dividers");
            _tabsContainer = Cache("TabBar/TabsContainer");
            _tabSelectedArches.Clear();
            if (_tabsContainer != null)
            {
                for (int i = 0; i < _tabsContainer.childCount; i++)
                {
                    var sel = _tabsContainer.GetChild(i).Find("Selected") as RectTransform;
                    if (sel != null)
                    {
                        CacheRect(sel);
                        _tabSelectedArches.Add(sel);
                    }
                }
            }

            if (transform.parent != null)
            {
                var cvRt = transform.parent.Find("CurrencyView") as RectTransform;
                if (cvRt != null)
                {
                    CacheRect(cvRt);
                    _currencyOverlay = cvRt;
                }

                var spinPanel = transform.parent.Find("LuckySpinPopup/Panel") as RectTransform;
                if (spinPanel != null)
                {
                    _spinHeader = CacheChild(spinPanel, "Header");
                    _spinCloseBtn = CacheChild(spinPanel, "CloseBtn");
                    _spinBonusChest = CacheChild(spinPanel, "BonusChestBox");

                    _spinCenterGroup.Clear();
                    string[] centerNames =
                    {
                        "WheelOuterGlow",
                        "WheelPedestalShadow",
                        "WheelRim",
                        "Wheel",
                        "WheelHub",
                        "Pointer",
                        "ResetTimerPill",
                        "SpinFreeBtn",
                        "SpinGemBtn",
                        "SpinAdBtn"
                    };
                    for (int i = 0; i < centerNames.Length; i++)
                    {
                        var rt = CacheChild(spinPanel, centerNames[i]);
                        if (rt != null) _spinCenterGroup.Add(rt);
                    }
                    _spinPointer = CacheChild(spinPanel, "Pointer");
                    _spinBottomBtn = CacheChild(spinPanel, "SpinAdBtn");
                }
            }
        }

        private RectTransform CacheChild(Transform parent, string path)
        {
            var rt = parent != null ? parent.Find(path) as RectTransform : null;
            if (rt != null) CacheRect(rt);
            return rt;
        }

        private RectTransform Cache(string relativePath)
        {
            var rt = transform.Find(relativePath) as RectTransform;
            if (rt != null) CacheRect(rt);
            return rt;
        }

        private void CacheRect(RectTransform rt)
        {
            if (rt == null || _baselines.ContainsKey(rt)) return;
            _baselines[rt] = new Baseline
            {
                anchoredPosition = rt.anchoredPosition,
                sizeDelta = rt.sizeDelta,
                offsetMin = rt.offsetMin,
                offsetMax = rt.offsetMax
            };
        }
    }
}
