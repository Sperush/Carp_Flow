using System;
using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Localization;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Controls the Home Lobby Play / Feed Koi mode switcher, FeedModeTopBanner ("Tap pond to feed"),
    /// BottomFeedTray (4 pouch slots driven by <see cref="KoiFeedService"/>), and pond sprinkle EXP VFX.
    /// Designed to align 1:1 with Figma 02 / 02c / 30 across all 4 seasonal themes and screen sizes.
    /// </summary>
    public class HomeFeedModeController : MonoBehaviour
    {
        [Serializable]
        public class FoodSlotUI
        {
            public string foodId;
            public Button slotButton;
            public Image borderImage;
            public Image backgroundImage;
            public Image iconImage;
            public TMP_Text nameText;
            public TMP_Text countText;
            public GameObject selectedBadge;
            public TMP_Text selectedBadgeText;
            public Button plusShopButton;
        }

        [Header("Core Dependencies (Scene Refs)")]
        [SerializeField] private HomeScreen homeScreen;
        [SerializeField] private RectTransform zenPondContainer;

        [Header("HomeModeSwitch (Play | Feed)")]
        [SerializeField] private RectTransform modeSwitchRoot;
        [SerializeField] private Image modeSwitchTrackBg;
        [SerializeField] private Button playModeButton;
        [SerializeField] private Image playModePillBg;
        [SerializeField] private TMP_Text playModeLabel;
        [SerializeField] private Button feedModeButton;
        [SerializeField] private Image feedModePillBg;
        [SerializeField] private TMP_Text feedModeLabel;
        [SerializeField] private GameObject feedModeCountPill;
        [SerializeField] private TMP_Text feedModeCountText;

        [Header("Play-Mode Groups Hidden During Feed Mode")]
        [SerializeField] private GameObject[] playModeObjects;

        [Header("Feed-Mode Overlays (02c / 30)")]
        [SerializeField] private RectTransform feedModeTopBanner;
        [SerializeField] private Image feedModeTopBannerBg;
        [SerializeField] private TMP_Text feedModeTopBannerLabel;
        [SerializeField] private RectTransform bottomFeedTray;
        [SerializeField] private Image bottomFeedTrayBg;
        [SerializeField] private TMP_Text feedBagTitleText;
        [SerializeField] private FoodSlotUI[] foodSlots;
        [SerializeField] private RectTransform sprinkleFxLayer;
        [SerializeField] private RectTransform foodUnderWaterLayer;

        [Header("Themeable Sprites")]
        [SerializeField] private Sprite selectedSlotBorderSprite;
        [SerializeField] private Sprite normalSlotBorderSprite;
        [SerializeField] private Sprite switchTrackSprite;
        [SerializeField] private Sprite switchActiveTabSprite;
        [SerializeField] private Sprite feedBannerSprite;
        [SerializeField] private Sprite feedTraySprite;
        [SerializeField] private Sprite selectedBadgeSprite;
        [SerializeField] private Sprite plusGoldSprite;
        [SerializeField] private Sprite[] slotDefaultSprites;
        [SerializeField] private Sprite slotSelectedSprite;

        private class FloatingFoodPiece
        {
            public int pieceId;
            public GameObject rootGo;
            public RectTransform rootRt;
            public RectTransform spriteRt;
            public Image spriteImg;
            public RectTransform shadowRt;
            public Image shadowImg;
            public Vector2 pondLocalPos;
            public Vector2 fxBaseLocalPos;
            public int expValue;
            public Color accentColor;
            public float bobPhase;
            public float baseRotZ;
            public bool isLanded;
            public bool isEaten;
        }

        private const int MaxActiveFoodPieces = 45;

        private bool _feedMode;
        private int _nextFoodPieceId = 1;
        private readonly List<int> _targetIds = new(8);
        private readonly List<FloatingFoodPiece> _activeFoodPieces = new(32);
        private readonly Dictionary<int, int> _claimedFoodByFish = new(8);
        private readonly List<int> _claimRemoveKeys = new(8);
        private readonly Dictionary<int, Tween> _chompTweens = new(8);
        private float _lastTapFeedTime = -10f;
        private Canvas _rootCanvas;
        private TMP_FontAsset _sharedFont;
        private Material _floatTextOutlineMat;
        private Sprite _softRingSprite;
        private Sprite _softShadowSprite;
        private Texture2D _softRingTex;
        private Texture2D _softShadowTex;
        private bool _isRefreshingTabFit;

        public bool IsFeedMode => _feedMode;

        private void Awake()
        {
            _rootCanvas = GetComponentInParent<Canvas>(true);
            if (homeScreen == null) homeScreen = GetComponentInParent<HomeScreen>(true);
            EnsureFoodUnderWaterLayer();
            if (playModeButton != null) playModeButton.onClick.AddListener(() => SetFeedMode(false));
            if (feedModeButton != null) feedModeButton.onClick.AddListener(() => SetFeedMode(true));

            if (foodSlots != null)
            {
                for (int i = 0; i < foodSlots.Length; i++)
                {
                    var slot = foodSlots[i];
                    if (slot == null) continue;
                    string capturedId = slot.foodId;
                    if (slot.slotButton != null)
                    {
                        slot.slotButton.onClick.AddListener(() => OnFoodSlotClicked(capturedId));
                    }
                    if (slot.plusShopButton != null)
                    {
                        slot.plusShopButton.onClick.AddListener(OpenFoodShop);
                    }
                }
            }
        }

        private void OnEnable()
        {
            EventBus<KoiFoodChangedEvent>.Subscribe(OnFoodChanged);
            EventBus<KoiExpChangedEvent>.Subscribe(OnExpChanged);
            EventBus<FishCollectionChangedEvent>.Subscribe(OnFishChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            EnsureFoodUnderWaterLayer();
            Refresh();
        }

        private void OnDisable()
        {
            EventBus<KoiFoodChangedEvent>.Unsubscribe(OnFoodChanged);
            EventBus<KoiExpChangedEvent>.Unsubscribe(OnExpChanged);
            EventBus<FishCollectionChangedEvent>.Unsubscribe(OnFishChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;

            foreach (var kv in _chompTweens)
                kv.Value?.Kill();
            _chompTweens.Clear();

            ResolveAllPendingFoodAndClear();
        }

        private void OnDestroy()
        {
            if (_softRingSprite != null) Destroy(_softRingSprite);
            if (_softShadowSprite != null) Destroy(_softShadowSprite);
            if (_softRingTex != null) Destroy(_softRingTex);
            if (_softShadowTex != null) Destroy(_softShadowTex);
            if (_floatTextOutlineMat != null) Destroy(_floatTextOutlineMat);
            _softRingSprite = null;
            _softShadowSprite = null;
            _softRingTex = null;
            _softShadowTex = null;
            _floatTextOutlineMat = null;
        }

        private void OnFoodChanged(KoiFoodChangedEvent _) => Refresh();
        private void OnExpChanged(KoiExpChangedEvent _) => Refresh();
        private void OnFishChanged(FishCollectionChangedEvent _) => Refresh();
        private void OnThemeChanged(ThemeChangedEvent _) => Refresh();
        private void OnLanguageChanged(string _) => Refresh();

        private void OnRectTransformDimensionsChange()
        {
            if (!isActiveAndEnabled || _isRefreshingTabFit) return;
            RefreshModeSwitchSlicing(V4ThemePaletteHelper.GetActiveTheme(gameObject.scene));
        }

        private void RefreshModeSwitchSlicing(ThemeDefinition theme)
        {
            if (_isRefreshingTabFit) return;
            _isRefreshingTabFit = true;
            try
            {
                if (modeSwitchTrackBg != null)
                {
                    if (switchTrackSprite != null || V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_tab_track", null) != null)
                        V4ThemePaletteHelper.ApplyThemedSprite(modeSwitchTrackBg, theme, "v4_meta_tab_track", switchTrackSprite);
                    else
                        modeSwitchTrackBg.color = V4ThemePaletteHelper.GetTrackFillColor(theme);
                }

                if (modeSwitchRoot != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(modeSwitchRoot);
                }

                Sprite resolvedTabActive = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_tab_active", switchActiveTabSprite);
                if (resolvedTabActive != null)
                {
                    if (playModePillBg != null) V4ThemePaletteHelper.ApplySlicedFit(playModePillBg, resolvedTabActive);
                    if (feedModePillBg != null) V4ThemePaletteHelper.ApplySlicedFit(feedModePillBg, resolvedTabActive);
                }
            }
            finally
            {
                _isRefreshingTabFit = false;
            }
        }

        private void Update()
        {
            if (_activeFoodPieces.Count > 0)
                UpdateFloatingFoodBob(Time.unscaledDeltaTime);

            if (!_feedMode || homeScreen == null || !homeScreen.IsVisible) return;
            if (!Input.GetMouseButtonDown(0)) return;
            if (Time.unscaledTime - _lastTapFeedTime < 0.14f) return;

            var router = Services.Get<UIRouter>();
            if (router != null && router.AnyPopupOpen()) return;

            Vector2 screenPos = Input.mousePosition;
            if (IsPointerOverUi(screenPos)) return;

            TryFeedAtScreenPosition(screenPos);
        }

        public void SetFeedMode(bool active)
        {
            if (_feedMode != active)
            {
                _feedMode = active;
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_SWITCH);
                EventBus<HomeFeedModeChangedEvent>.Raise(new HomeFeedModeChangedEvent { feedMode = active });
            }
            ApplyModeVisibility();
            Refresh();
        }

        private void ApplyModeVisibility()
        {
            if (playModeObjects != null)
            {
                for (int i = 0; i < playModeObjects.Length; i++)
                {
                    if (playModeObjects[i] != null)
                        playModeObjects[i].SetActive(!_feedMode);
                }
            }
            if (feedModeTopBanner != null) feedModeTopBanner.gameObject.SetActive(_feedMode);
            if (bottomFeedTray != null) bottomFeedTray.gameObject.SetActive(_feedMode);
        }

        public void Refresh()
        {
            ApplyModeVisibility();

            var feedSvc = Services.Get<KoiFeedService>();
            var fishSvc = Services.Get<FishCollectionService>();
            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);

            // Switch track & pills styling
            RefreshModeSwitchSlicing(theme);

            Color activeOrange = new Color32(246, 134, 34, 255);
            Color inactiveClear = new Color(1f, 1f, 1f, 0f);
            Color mutedTxt = V4ThemePaletteHelper.GetMutedTextColor(theme);
            Sprite resolvedTabActive = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_tab_active", switchActiveTabSprite);

            if (playModePillBg != null)
                playModePillBg.color = resolvedTabActive != null ? (!_feedMode ? Color.white : inactiveClear) : (!_feedMode ? activeOrange : inactiveClear);
            if (feedModePillBg != null)
                feedModePillBg.color = resolvedTabActive != null ? (_feedMode ? Color.white : inactiveClear) : (_feedMode ? activeOrange : inactiveClear);

            if (playModeLabel != null)
            {
                LocalizationManager.SetText(playModeLabel, "ui.feed.tab_play", "Play");
                playModeLabel.color = !_feedMode ? Color.white : mutedTxt;
            }
            if (feedModeLabel != null)
            {
                LocalizationManager.SetText(feedModeLabel, "ui.feed.tab_feed", "Feed");
                feedModeLabel.color = _feedMode ? Color.white : mutedTxt;
            }

            int totalBag = feedSvc != null ? feedSvc.TotalFoodCount : 0;
            if (feedModeCountText != null)
                feedModeCountText.text = $"{totalBag}";

            V4ThemePaletteHelper.ApplyThemedSprite(feedModeTopBannerBg, theme, "v4_meta_feed_banner", feedBannerSprite);
            V4ThemePaletteHelper.ApplyThemedSprite(bottomFeedTrayBg, theme, "v4_meta_feed_tray", feedTraySprite);

            if (feedBagTitleText != null)
            {
                LocalizationManager.SetText(feedBagTitleText, "ui.feed.bag_title_fmt", $"FEED BAG ({totalBag})", totalBag);
                feedBagTitleText.color = V4ThemePaletteHelper.GetMutedTextColor(theme);
            }

            if (feedModeTopBannerLabel != null)
            {
                bool hasBlessed = fishSvc != null && fishSvc.GraftedCount > 0;
                if (hasBlessed)
                    LocalizationManager.SetText(feedModeTopBannerLabel, "ui.feed.tap_pond", "Tap pond to feed");
                else
                    LocalizationManager.SetText(feedModeTopBannerLabel, "ui.feed.bless_first_banner", "Bless Koi 3/3 first!");
            }

            string selectedId = feedSvc != null ? feedSvc.SelectedFoodId : "pellets";
            var foods = feedSvc?.Config?.foods;

            if (foodSlots != null)
            {
                for (int i = 0; i < foodSlots.Length; i++)
                {
                    var slot = foodSlots[i];
                    if (slot == null) continue;

                    var def = foods != null && i < foods.Count ? foods[i] : feedSvc?.Config?.GetFood(slot.foodId);
                    if (def == null)
                    {
                        if (slot.slotButton != null) slot.slotButton.gameObject.SetActive(false);
                        continue;
                    }

                    if (slot.slotButton != null) slot.slotButton.gameObject.SetActive(true);
                    slot.foodId = def.foodId;
                    int count = feedSvc != null ? feedSvc.GetFoodCount(def.foodId) : 0;
                    bool isSelected = string.Equals(selectedId, def.foodId, StringComparison.OrdinalIgnoreCase);

                    if (slot.iconImage != null && def.icon != null)
                    {
                        slot.iconImage.sprite = def.icon;
                        slot.iconImage.color = count > 0 ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                    }
                    if (slot.nameText != null)
                    {
                        slot.nameText.text = def.GetLocalizedShortName();
                        LocalizationManager.Instance?.ApplyFontAndMaterial(slot.nameText);
                        slot.nameText.color = count > 0 ? Color.white : V4ThemePaletteHelper.GetDisabledTextColor(theme);
                    }
                    if (slot.countText != null)
                    {
                        slot.countText.text = $"×{count}";
                        slot.countText.color = count > 0 ? def.accentColor : new Color32(255, 198, 92, 255);
                    }
                    if (slot.selectedBadge != null)
                    {
                        slot.selectedBadge.SetActive(isSelected);
                        if (isSelected)
                            V4ThemePaletteHelper.ApplyThemedSprite(slot.selectedBadge.GetComponent<Image>(), theme, "v4_meta_feed_selected_pill", selectedBadgeSprite);
                    }
                    LocalizationManager.SetText(slot.selectedBadgeText, "ui.feed.selected", "SELECTED");
                    if (slot.plusShopButton != null)
                    {
                        slot.plusShopButton.gameObject.SetActive(count <= 0);
                        V4ThemePaletteHelper.ApplyThemedSprite(slot.plusShopButton.image, theme, "v4_meta_plus_gold", plusGoldSprite, slicedFit: false);
                    }

                    string slotKey = isSelected
                        ? "v4_meta_feed_slot_shrimp"
                        : def.foodId switch
                        {
                            "spirulina" => "v4_meta_feed_slot_spirulina",
                            "silkworm" => "v4_meta_feed_slot_silkworm",
                            _ => "v4_meta_feed_slot_pellets"
                        };
                    Sprite slotFb = isSelected
                        ? slotSelectedSprite
                        : (slotDefaultSprites != null && i < slotDefaultSprites.Length ? slotDefaultSprites[i] : normalSlotBorderSprite);
                    if (slot.borderImage != null)
                    {
                        V4ThemePaletteHelper.ApplyThemedSprite(slot.borderImage, theme, slotKey, slotFb);
                    }
                    if (slot.backgroundImage != null)
                    {
                        slot.backgroundImage.color = new Color(1f, 1f, 1f, 0f);
                    }
                }
            }
        }

        private void OnFoodSlotClicked(string foodId)
        {
            var feedSvc = Services.Get<KoiFeedService>();
            if (feedSvc == null) return;

            int count = feedSvc.GetFoodCount(foodId);
            feedSvc.SelectFood(foodId);
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            if (count <= 0)
            {
                OpenFoodShop();
            }
            Refresh();
        }

        private void OpenFoodShop()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            if (homeScreen != null)
            {
                homeScreen.OpenShopTab(ShopTabId.Food);
            }
        }

        private bool IsPointerOverUi(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var evt = new PointerEventData(es) { position = screenPos };
            var results = new List<RaycastResult>(12);
            es.RaycastAll(evt, results);

            for (int i = 0; i < results.Count; i++)
            {
                var go = results[i].gameObject;
                if (go == null) continue;
                // Only HomeContent Bg/water/pond/food layers are allowed to trigger pond feeding
                if ((go.name == "Bg" || string.Equals(go.name, "water", StringComparison.OrdinalIgnoreCase)) &&
                    go.transform.parent != null && go.transform.parent.name == "HomeContent")
                    continue;
                if (go.name == "InteractiveZenPond" ||
                    (zenPondContainer != null && go.transform.IsChildOf(zenPondContainer)) ||
                    (foodUnderWaterLayer != null && go.transform.IsChildOf(foodUnderWaterLayer)))
                    continue;
                return true;
            }
            return false;
        }

        private void TryFeedAtScreenPosition(Vector2 screenPos)
        {
            _lastTapFeedTime = Time.unscaledTime;
            var feedSvc = Services.Get<KoiFeedService>();
            var fishSvc = Services.Get<FishCollectionService>();
            if (feedSvc == null || fishSvc == null) return;

            if (fishSvc.GraftedCount <= 0)
            {
                Toast.Show("ui.feed.toast_bless_first");
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                return;
            }

            if (homeScreen == null || homeScreen.ActiveZenSwimmerCount <= 0)
            {
                Toast.Show("ui.feed.toast_summon_first");
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                return;
            }

            if (_activeFoodPieces.Count >= MaxActiveFoodPieces)
            {
                Toast.Show("ui.feed.toast_wait_eat");
                return;
            }

            string foodId = feedSvc.SelectedFoodId;
            if (feedSvc.GetFoodCount(foodId) <= 0)
            {
                // Pick first non-empty pouch or send to shop
                string fallbackId = null;
                var foods = feedSvc.Config?.foods;
                if (foods != null)
                {
                    for (int i = 0; i < foods.Count; i++)
                    {
                        if (foods[i] != null && feedSvc.GetFoodCount(foods[i].foodId) > 0)
                        {
                            fallbackId = foods[i].foodId;
                            break;
                        }
                    }
                }
                if (fallbackId == null)
                {
                    Toast.Show("ui.feed.toast_empty_bag");
                    OpenFoodShop();
                    return;
                }
                foodId = fallbackId;
                feedSvc.SelectFood(foodId);
            }

            _targetIds.Clear();
            homeScreen.GetSummonedKoiIds(_targetIds);

            if (!feedSvc.HasAnyEligibleFishNeedingExp(_targetIds))
            {
                SpawnFloatingText(screenPos, "EXP MAX", new Color32(255, 118, 186, 255));
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_ZEN_POND_TOUCH);
                return;
            }

            var foodDef = feedSvc.Config?.GetFood(foodId);
            if (foodDef == null || !feedSvc.TryConsumeFood(foodDef.foodId, 1))
                return;

            if (_rootCanvas == null) _rootCanvas = GetComponentInParent<Canvas>(true);
            Camera uiCam = _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _rootCanvas.worldCamera
                : null;

            Vector2 pondPt = Vector2.zero;
            if (zenPondContainer != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(zenPondContainer, screenPos, uiCam, out pondPt);
                pondPt = ClampToPondSwimBounds(pondPt);
            }

            int pieces = Mathf.Max(1, foodDef.piecesPerTap);
            int totalExp = Mathf.Max(1, foodDef.expPerFeed);
            int baseExp = totalExp / pieces;
            int rem = totalExp % pieces;

            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_ZEN_POND_TOUCH);
            SpawnPersistentFoodCluster(pondPt, foodDef, pieces, baseExp, rem);
            Refresh();
        }

        public bool TryGetNearestFoodTargetForFish(Vector2 fishPondPos, int fishId, out Vector2 targetPondPos)
        {
            int unusedLockedId = -1;
            return TryGetNearestFoodTargetForFish(fishPondPos, Vector2.right, fishId, ref unusedLockedId, out targetPondPos);
        }

        public bool TryGetNearestFoodTargetForFish(
            Vector2 fishPondPos,
            Vector2 fishForward,
            int fishId,
            ref int lockedFoodId,
            out Vector2 targetPondPos)
        {
            targetPondPos = default;
            if (_activeFoodPieces.Count == 0)
            {
                _claimedFoodByFish.Clear();
                lockedFoodId = -1;
                return false;
            }

            var feedSvc = Services.Get<KoiFeedService>();
            bool thisNeedsExp = fishId >= 0 && feedSvc != null && feedSvc.IsFishNeedingExp(fishId);
            if (!thisNeedsExp && homeScreen != null && homeScreen.HasAnyActiveSwimmerNeedingExp(feedSvc))
            {
                _claimedFoodByFish.Remove(fishId);
                lockedFoodId = -1;
                return false;
            }

            Vector2 fwd = fishForward.sqrMagnitude > 0.0001f ? fishForward.normalized : Vector2.right;
            FloatingFoodPiece best = null;
            float bestCost = float.MaxValue;
            FloatingFoodPiece locked = null;
            float lockedCost = float.MaxValue;

            for (int i = 0; i < _activeFoodPieces.Count; i++)
            {
                var p = _activeFoodPieces[i];
                if (p == null || p.isEaten) continue;

                Vector2 toPellet = p.pondLocalPos - fishPondPos;
                float dist = toPellet.magnitude;
                float dot = dist > 1f ? Vector2.Dot(fwd, toPellet / dist) : 1f;
                float turnPenalty = Mathf.Lerp(1.65f, 0.85f, (dot + 1f) * 0.5f);
                float unlandedBias = p.isLanded ? 0f : 45f;
                int otherClaims = 0;
                foreach (var kv in _claimedFoodByFish)
                {
                    if (kv.Key != fishId && kv.Value == p.pieceId)
                        otherClaims++;
                }
                float cost = dist * turnPenalty + unlandedBias + 85f * otherClaims;

                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = p;
                }
                if (lockedFoodId >= 0 && p.pieceId == lockedFoodId)
                {
                    locked = p;
                    lockedCost = cost;
                }
            }

            // Hysteresis: keep current locked pellet unless another pellet is substantially better
            FloatingFoodPiece chosen = (locked != null && bestCost >= lockedCost * 0.68f) ? locked : best;
            if (chosen == null)
            {
                _claimedFoodByFish.Remove(fishId);
                lockedFoodId = -1;
                return false;
            }
            lockedFoodId = chosen.pieceId;
            if (fishId >= 0) _claimedFoodByFish[fishId] = chosen.pieceId;
            targetPondPos = chosen.pondLocalPos;
            return true;
        }

        public void CheckAndEatFoodAt(int fishId, Vector2 bodyPondPos, Vector2 headPondPos, RectTransform fishRt, float baseScale = 1f)
        {
            if (_activeFoodPieces.Count == 0) return;

            float scaleFactor = Mathf.Clamp(baseScale, 1f, 2f);
            float headEatR = 54f * (0.75f + 0.25f * scaleFactor);
            float bodyEatR = 60f * (0.70f + 0.30f * scaleFactor);
            float headEatSq = headEatR * headEatR;
            float bodyEatSq = bodyEatR * bodyEatR;

            for (int i = _activeFoodPieces.Count - 1; i >= 0; i--)
            {
                var piece = _activeFoodPieces[i];
                if (piece == null || piece.isEaten || !piece.isLanded) continue;

                float dHeadSq = (headPondPos - piece.pondLocalPos).sqrMagnitude;
                float dBodySq = (bodyPondPos - piece.pondLocalPos).sqrMagnitude;
                if (dHeadSq > headEatSq && dBodySq > bodyEatSq) continue;

                piece.isEaten = true;
                _activeFoodPieces.RemoveAt(i);
                _claimRemoveKeys.Clear();
                foreach (var kv in _claimedFoodByFish)
                {
                    if (kv.Value == piece.pieceId) _claimRemoveKeys.Add(kv.Key);
                }
                for (int k = 0; k < _claimRemoveKeys.Count; k++)
                {
                    _claimedFoodByFish.Remove(_claimRemoveKeys[k]);
                }

                var feedSvc = Services.Get<KoiFeedService>();
                KoiFeedService.FeedFishResult res = default;
                bool granted = false;
                if (feedSvc != null && piece.expValue > 0)
                {
                    granted = feedSvc.TryGrantExpToFish(fishId, piece.expValue, out res);
                    if (!granted)
                    {
                        _targetIds.Clear();
                        homeScreen?.GetSummonedKoiIds(_targetIds);
                        granted = feedSvc.TryGrantExpToAnyEligible(_targetIds, piece.expValue, out res);
                    }
                }

                RectTransform foodLayer = EnsureFoodUnderWaterLayer() ?? sprinkleFxLayer;
                Vector2 foodHeadPos = PondLocalToLayerLocal(foodLayer, headPondPos);
                Vector2 fxHeadPos = PondLocalToFxLocal(headPondPos);

                if (piece.rootRt != null)
                {
                    piece.rootRt.DOKill();
                    piece.spriteRt?.DOKill();
                    piece.shadowImg?.DOKill();

                    var eatenGo = piece.rootGo;
                    DOTween.Sequence().SetUpdate(true)
                        .Append(piece.rootRt.DOAnchorPos(foodHeadPos, 0.13f).SetEase(Ease.InQuad))
                        .Join(piece.rootRt.DOScale(0.12f, 0.13f).SetEase(Ease.InBack))
                        .OnComplete(() => { if (eatenGo != null) Destroy(eatenGo); });
                }
                else if (piece.rootGo != null)
                {
                    Destroy(piece.rootGo);
                }

                float targetScale = baseScale;
                bool grewThisBite = false;
                if (feedSvc != null && fishId >= 0)
                {
                    var fishDef = Services.Get<FishCollectionService>()?.GetFish(fishId);
                    if (fishDef != null && !fishDef.IsRainbow)
                    {
                        int lv = feedSvc.GetFishLevel(fishId);
                        int exp = feedSvc.GetFishExp(fishId);
                        int req = feedSvc.GetFishExpRequired(fishId);
                        bool isMax = feedSvc.IsFishMaxLevel(fishId);
                        targetScale = KoiLevelTierVisuals.GetPondScale(lv, exp, req, isMax, feedSvc.Config);
                        grewThisBite = granted && res.fishId == fishId && res.expGained > 0 && targetScale > baseScale + 0.0005f;
                    }
                }

                SpawnWaterRippleAtFxPos(fxHeadPos, 38f, 2.5f, 0.42f);
                Services.Get<IFeedbackService>()?.Play(
                    FeedbackId.SFX_META_ZEN_POND_TOUCH,
                    FeedbackContext.WithStep(UnityEngine.Random.Range(0, 5)));
                PlayKoiChomp(fishRt, targetScale, grewThisBite);
                homeScreen?.NotifyZenKoiChomp(fishId);

                if (granted && res.expGained > 0)
                {
                    if (res.reachedMaxExp)
                        SpawnFloatingTextAtFxLocal(fxHeadPos + new Vector2(0f, 30f), "EXP MAX", new Color32(255, 118, 186, 255));
                    else
                        SpawnFloatingTextAtFxLocal(fxHeadPos + new Vector2(0f, 30f), $"+{res.expGained} EXP", new Color32(255, 224, 92, 255));
                }
                else
                {
                    SpawnFloatingTextAtFxLocal(fxHeadPos + new Vector2(0f, 30f), "EXP MAX", new Color32(255, 118, 186, 255));
                }

                Refresh();
                break;
            }
        }

        public void ResolveAllPendingFoodAndClear()
        {
            if (_activeFoodPieces.Count == 0) return;

            var feedSvc = Services.Get<KoiFeedService>();
            _targetIds.Clear();
            homeScreen?.GetSummonedKoiIds(_targetIds);

            for (int i = 0; i < _activeFoodPieces.Count; i++)
            {
                var p = _activeFoodPieces[i];
                if (p == null) continue;
                if (!p.isEaten && p.expValue > 0 && feedSvc != null)
                {
                    feedSvc.TryGrantExpToAnyEligible(_targetIds, p.expValue, out _);
                }
                p.isEaten = true;
                p.rootRt?.DOKill();
                p.spriteRt?.DOKill();
                p.shadowImg?.DOKill();
                if (p.rootGo != null) Destroy(p.rootGo);
            }
            _activeFoodPieces.Clear();
            _claimedFoodByFish.Clear();
        }

        private void SpawnPersistentFoodCluster(
            Vector2 centerPondPos,
            KoiFoodConfig.KoiFoodDefinition foodDef,
            int count,
            int baseExp,
            int remainderExp)
        {
            RectTransform foodLayer = EnsureFoodUnderWaterLayer() ?? sprinkleFxLayer;
            if (foodLayer == null) return;
            EnsureProceduralSprites();

            Sprite spr = foodDef.dropSprite != null ? foodDef.dropSprite : foodDef.icon;
            float baseAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

            for (int i = 0; i < count; i++)
            {
                int expForPiece = baseExp + (i < remainderExp ? 1 : 0);
                float angle = baseAngle + i * (Mathf.PI * 2f / Mathf.Max(1, count)) + UnityEngine.Random.Range(-0.28f, 0.28f);
                float radius = UnityEngine.Random.Range(22f, 68f);
                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

                Vector2 pondPos = ClampToPondSwimBounds(centerPondPos + offset);
                Vector2 foodPos = PondLocalToLayerLocal(foodLayer, pondPos);
                Vector2 fxPos = PondLocalToFxLocal(pondPos);

                var pieceGo = new GameObject($"FoodPiece_{foodDef.foodId}_{i}", typeof(RectTransform));
                pieceGo.layer = foodLayer.gameObject.layer;
                pieceGo.transform.SetParent(foodLayer, false);
                var rootRt = (RectTransform)pieceGo.transform;
                rootRt.anchoredPosition = foodPos;
                rootRt.sizeDelta = new Vector2(48f, 48f);

                // Underwater shadow
                var shadowGo = new GameObject("Shadow", typeof(RectTransform), typeof(Image));
                shadowGo.layer = pieceGo.layer;
                shadowGo.transform.SetParent(pieceGo.transform, false);
                var shadowRt = (RectTransform)shadowGo.transform;
                shadowRt.anchoredPosition = new Vector2(4f, -10f);
                shadowRt.sizeDelta = new Vector2(36f, 18f);
                var shadowImg = shadowGo.GetComponent<Image>();
                shadowImg.sprite = _softShadowSprite;
                shadowImg.raycastTarget = false;
                shadowImg.color = new Color(0.02f, 0.16f, 0.22f, 0.08f);

                // Illustrated falling & floating food sprite
                var sprGo = new GameObject("Sprite", typeof(RectTransform), typeof(Image));
                sprGo.layer = pieceGo.layer;
                sprGo.transform.SetParent(pieceGo.transform, false);
                var spriteRt = (RectTransform)sprGo.transform;
                float size = UnityEngine.Random.Range(38f, 46f);
                float rotZ = UnityEngine.Random.Range(0f, 360f);
                float dropHeight = UnityEngine.Random.Range(85f, 118f);
                spriteRt.anchoredPosition = new Vector2(0f, dropHeight);
                spriteRt.sizeDelta = new Vector2(size, size);
                spriteRt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
                spriteRt.localScale = Vector3.one * 1.35f;

                var spriteImg = sprGo.GetComponent<Image>();
                spriteImg.sprite = spr;
                spriteImg.preserveAspect = true;
                spriteImg.raycastTarget = false;
                spriteImg.color = Color.white;

                var piece = new FloatingFoodPiece
                {
                    pieceId = _nextFoodPieceId++,
                    rootGo = pieceGo,
                    rootRt = rootRt,
                    spriteRt = spriteRt,
                    spriteImg = spriteImg,
                    shadowRt = shadowRt,
                    shadowImg = shadowImg,
                    pondLocalPos = pondPos,
                    fxBaseLocalPos = fxPos,
                    expValue = expForPiece,
                    accentColor = foodDef.accentColor,
                    bobPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                    baseRotZ = rotZ,
                    isLanded = false,
                    isEaten = false
                };
                _activeFoodPieces.Add(piece);

                float delay = i * 0.035f;
                float dropDur = UnityEngine.Random.Range(0.26f, 0.36f);
                DOTween.Sequence().SetDelay(delay).SetUpdate(true)
                    .Append(spriteRt.DOAnchorPosY(0f, dropDur).SetEase(Ease.InQuad))
                    .Join(spriteRt.DOScale(1f, dropDur).SetEase(Ease.OutQuad))
                    .Join(shadowImg.DOFade(0.36f, dropDur))
                    .OnComplete(() =>
                    {
                        if (piece.isEaten || piece.rootGo == null) return;
                        piece.isLanded = true;
                        SpawnWaterRippleAtFxPos(piece.fxBaseLocalPos, 34f, 2.3f, 0.46f);
                    });
            }
        }

        private void UpdateFloatingFoodBob(float dt)
        {
            float now = Time.unscaledTime;
            for (int i = _activeFoodPieces.Count - 1; i >= 0; i--)
            {
                var p = _activeFoodPieces[i];
                if (p == null || p.isEaten || p.rootGo == null)
                {
                    _activeFoodPieces.RemoveAt(i);
                    continue;
                }
                if (!p.isLanded || p.spriteRt == null) continue;

                float wave = Mathf.Sin(now * 2.6f + p.bobPhase);
                float driftX = Mathf.Cos(now * 1.4f + p.bobPhase) * 2.2f;
                p.spriteRt.anchoredPosition = new Vector2(driftX, wave * 3.5f);
                p.spriteRt.localRotation = Quaternion.Euler(0f, 0f, p.baseRotZ + wave * 4.5f);
                if (p.shadowRt != null)
                {
                    float s = 1f - wave * 0.08f;
                    p.shadowRt.localScale = new Vector3(s, s, 1f);
                }
            }
        }

        private Vector2 ClampToPondSwimBounds(Vector2 pondLocalPos)
        {
            if (zenPondContainer == null) return pondLocalPos;
            Rect r = zenPondContainer.rect;
            float padX = Mathf.Min(55f, r.width * 0.2f);
            float padY = Mathf.Min(45f, r.height * 0.2f);
            return new Vector2(
                Mathf.Clamp(pondLocalPos.x, r.xMin + padX, r.xMax - padX),
                Mathf.Clamp(pondLocalPos.y, r.yMin + padY, r.yMax - padY));
        }

        private RectTransform EnsureFoodUnderWaterLayer()
        {
            Transform parent = zenPondContainer != null
                ? zenPondContainer.parent
                : (sprinkleFxLayer != null ? sprinkleFxLayer.parent : transform);
            if (parent == null) return foodUnderWaterLayer;

            if (foodUnderWaterLayer == null)
            {
                var existing = parent.Find("SprinkleFoodLayer") as RectTransform;
                if (existing != null)
                {
                    foodUnderWaterLayer = existing;
                }
                else
                {
                    var go = new GameObject("SprinkleFoodLayer", typeof(RectTransform));
                    go.layer = parent.gameObject.layer;
                    var rt = (RectTransform)go.transform;
                    rt.SetParent(parent, false);
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    rt.localScale = Vector3.one;
                    foodUnderWaterLayer = rt;
                }
            }

            Transform actualParent = foodUnderWaterLayer.parent;
            if (actualParent != null)
            {
                Transform waterTr = FindWaterSibling(actualParent);
                if (waterTr != null)
                {
                    int waterIdx = waterTr.GetSiblingIndex();
                    int foodIdx = foodUnderWaterLayer.GetSiblingIndex();
                    if (foodIdx > waterIdx)
                        foodUnderWaterLayer.SetSiblingIndex(waterIdx);
                    else if (foodIdx < waterIdx - 1)
                        foodUnderWaterLayer.SetSiblingIndex(waterIdx - 1);
                }
                else
                {
                    var bgTr = actualParent.Find("Bg");
                    if (bgTr != null)
                    {
                        int targetIdx = bgTr.GetSiblingIndex() + 1;
                        if (foodUnderWaterLayer.GetSiblingIndex() != targetIdx)
                            foodUnderWaterLayer.SetSiblingIndex(targetIdx);
                    }
                }
            }

            return foodUnderWaterLayer;
        }

        private static Transform FindWaterSibling(Transform parent)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (string.Equals(child.name, "water", StringComparison.OrdinalIgnoreCase))
                    return child;
            }
            return null;
        }

        private Vector2 PondLocalToLayerLocal(RectTransform targetLayer, Vector2 pondLocalPos)
        {
            if (zenPondContainer == null || targetLayer == null) return pondLocalPos;
            Vector3 worldPt = zenPondContainer.TransformPoint(pondLocalPos);
            return targetLayer.InverseTransformPoint(worldPt);
        }

        private Vector2 PondLocalToFxLocal(Vector2 pondLocalPos) =>
            PondLocalToLayerLocal(sprinkleFxLayer, pondLocalPos);

        private void PlayKoiChomp(RectTransform fishRt, float targetBaseScale = 1f, bool grewThisBite = false)
        {
            if (fishRt == null) return;
            int id = fishRt.GetInstanceID();
            if (_chompTweens.TryGetValue(id, out var existing) && existing != null && existing.IsActive())
                existing.Kill();

            Vector3 restScale = Vector3.one * Mathf.Max(0.5f, targetBaseScale);
            float popBoost = grewThisBite ? 1.05f : 1.0f;
            _chompTweens[id] = DOTween.Sequence().SetUpdate(true)
                .Append(fishRt.DOScale(new Vector3(restScale.x * 1.15f * popBoost, restScale.y * 0.89f, 1f), 0.07f).SetEase(Ease.OutQuad))
                .Append(fishRt.DOScale(restScale, grewThisBite ? 0.22f : 0.14f).SetEase(Ease.OutBack))
                .OnComplete(() => { if (fishRt != null) fishRt.localScale = restScale; });
        }

        private void SpawnWaterRippleAtFxPos(Vector2 fxLocalPos, float startSize, float endScale, float duration)
        {
            if (sprinkleFxLayer == null) return;
            EnsureProceduralSprites();

            var ringGo = new GameObject("FeedRipple", typeof(RectTransform), typeof(Image));
            ringGo.layer = sprinkleFxLayer.gameObject.layer;
            ringGo.transform.SetParent(sprinkleFxLayer, false);
            ringGo.transform.SetAsFirstSibling();

            var rRt = (RectTransform)ringGo.transform;
            rRt.anchoredPosition = fxLocalPos;
            rRt.sizeDelta = new Vector2(startSize, startSize);

            var rImg = ringGo.GetComponent<Image>();
            rImg.sprite = _softRingSprite;
            rImg.raycastTarget = false;
            rImg.color = new Color(1f, 0.98f, 0.92f, 0.78f);

            rRt.DOScale(endScale, duration).SetEase(Ease.OutQuad).SetUpdate(true);
            rImg.DOFade(0f, duration).SetUpdate(true).OnComplete(() =>
            {
                if (ringGo != null) Destroy(ringGo);
            });
        }

        private void EnsureProceduralSprites()
        {
            if (_softRingSprite == null)
            {
                const int size = 64;
                _softRingTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                float half = (size - 1) * 0.5f;
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - half) / half;
                        float dy = (y - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float diff = Mathf.Abs(r - 0.78f);
                        float a = Mathf.Clamp01(1f - diff / 0.12f);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
                    }
                }
                _softRingTex.SetPixels(pixels);
                _softRingTex.Apply();
                _softRingSprite = Sprite.Create(_softRingTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
                _softRingSprite.hideFlags = HideFlags.HideAndDontSave;
            }

            if (_softShadowSprite == null)
            {
                const int size = 64;
                _softShadowTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                float half = (size - 1) * 0.5f;
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - half) / half;
                        float dy = (y - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
                    }
                }
                _softShadowTex.SetPixels(pixels);
                _softShadowTex.Apply();
                _softShadowSprite = Sprite.Create(_softShadowTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
                _softShadowSprite.hideFlags = HideFlags.HideAndDontSave;
            }
        }

        private void SpawnFloatingText(Vector2 screenPos, string label, Color textColor)
        {
            if (sprinkleFxLayer == null) return;
            if (_rootCanvas == null) _rootCanvas = GetComponentInParent<Canvas>(true);
            Camera uiCam = _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _rootCanvas.worldCamera
                : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(sprinkleFxLayer, screenPos, uiCam, out Vector2 localPos))
                return;

            SpawnFloatingTextAtFxLocal(localPos, label, textColor);
        }

        private void SpawnFloatingTextAtFxLocal(Vector2 localPos, string label, Color textColor)
        {
            if (sprinkleFxLayer == null) return;
            Rect fxRect = sprinkleFxLayer.rect;
            if (fxRect.width > 240f)
            {
                localPos.x = Mathf.Clamp(localPos.x, fxRect.xMin + 120f, fxRect.xMax - 120f);
            }

            var textGo = new GameObject("ExpFloatText", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(CanvasGroup));
            textGo.layer = sprinkleFxLayer.gameObject.layer;
            textGo.transform.SetParent(sprinkleFxLayer, false);
            var rt = (RectTransform)textGo.transform;
            rt.anchoredPosition = localPos;
            rt.sizeDelta = new Vector2(320f, 56f);

            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            if (_sharedFont == null)
                _sharedFont = GameServices.Config?.font;
            if (_sharedFont != null)
            {
                tmp.font = _sharedFont;
                if (_floatTextOutlineMat == null && _sharedFont.material != null)
                {
                    _floatTextOutlineMat = new Material(_sharedFont.material)
                    {
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    _floatTextOutlineMat.EnableKeyword("OUTLINE_ON");
                    if (_floatTextOutlineMat.HasProperty(ShaderUtilities.ID_OutlineWidth))
                        _floatTextOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.24f);
                    if (_floatTextOutlineMat.HasProperty(ShaderUtilities.ID_OutlineColor))
                        _floatTextOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(16, 40, 66, 255));
                }
                if (_floatTextOutlineMat != null)
                    tmp.fontSharedMaterial = _floatTextOutlineMat;
            }
            tmp.text = label;
            tmp.fontSize = 34f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = textColor;
            tmp.raycastTarget = false;

            var cg = textGo.GetComponent<CanvasGroup>();
            rt.localScale = Vector3.one * 0.75f;
            DOTween.Sequence().SetUpdate(true)
                .Append(rt.DOScale(1.08f, 0.16f).SetEase(Ease.OutBack))
                .Join(rt.DOAnchorPosY(localPos.y + 84f, 0.85f).SetEase(Ease.OutCubic))
                .Insert(0.45f, cg.DOFade(0f, 0.4f))
                .OnComplete(() => { if (textGo != null) Destroy(textGo); });
        }
    }
}
