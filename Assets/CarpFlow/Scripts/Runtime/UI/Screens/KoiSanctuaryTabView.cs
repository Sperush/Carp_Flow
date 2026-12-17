using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Localization;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Dragon Sanctuary (Koi Codex) tab integrated directly with <see cref="FishCollectionService"/>.
    /// Supports Single / Bi-Color filtering, Summoned (4/7) tray, Spirit Blessing (1/3..3/3), Claim, and Summon/Recall.
    /// </summary>
    public class KoiSanctuaryTabView : MonoBehaviour
    {
        [Header("Header & Category Tabs")]
        [SerializeField] private TMP_Text unlockedCounterText;
        [SerializeField] private Button gemPlusButton;
        [SerializeField] private Button singleTabBtn;
        [SerializeField] private Button biColorTabBtn;
        [SerializeField] private Image singleTabBg;
        [SerializeField] private Image biColorTabBg;
        [SerializeField] private TMP_Text singleTabLabel;
        [SerializeField] private TMP_Text biColorTabLabel;

        [Header("Summoned Tray (7 Slots)")]
        [SerializeField] private TMP_Text summonedCountText;
        [SerializeField] private TMP_Text totalBonusText;
        [SerializeField] private FishVisualUI[] summonedSlotVisuals;
        [SerializeField] private GameObject[] summonedSlotEmptyIcons;
        [SerializeField] private Button[] summonedSlotButtons;

        [Header("Grid")]
        [SerializeField] private RectTransform gridContainer;
        [SerializeField] private GameObject cardTemplate;
        [SerializeField] private Sprite cardLockedBg;
        [SerializeField] private Sprite cardShardBg;
        [SerializeField] private Sprite cardUnlockedBg;
        [SerializeField] private Sprite rainbowKoiSprite;
        [SerializeField] private Material rainbowKoiMaterial;

        [Header("Selected Koi Info Panel")]
        [SerializeField] private TMP_Text selectedNameText;
        [SerializeField] private TMP_Text selectedLoreText;
        [SerializeField] private FishVisualUI selectedFishVisual;
        [SerializeField] private SlicedFilledImage selectedShardFill;
        [SerializeField] private TMP_Text selectedShardText;
        [SerializeField] private TMP_Text selectedRewardGemText;
        [SerializeField] private TMP_Text selectedRewardStatusText;
        [SerializeField] private TMP_Text selectedPassiveBonusText;
        [SerializeField] private Button blessButton;
        [SerializeField] private TMP_Text blessCostText;
        [SerializeField] private TMP_Text blessButtonLabel;
        [SerializeField] private Button summonRecallButton;
        [SerializeField] private TMP_Text summonRecallLabel;
        [SerializeField] private Image summonRecallBg;
        [SerializeField] private GameObject summonLockIcon;
        [SerializeField] private Sprite btnGreenSprite;
        [SerializeField] private Sprite btnBlueSprite;
        [SerializeField] private Sprite btnPurpleSprite;

        [Header("V4 Visuals")]
        [SerializeField] private Sprite activeCategoryTabSprite;
        [SerializeField] private Image[] summonedSlotBgs;
        [SerializeField] private GameObject[] summonedSlotAuras;
        [SerializeField] private Image[] summonedSlotAuraGlows;
        [SerializeField] private GameObject[] summonedSlotRecallDots;
        [SerializeField] private Sprite slotFilledSprite;
        [SerializeField] private Sprite slotEmptySprite;
        [SerializeField] private Sprite cardSummonedBg;
        [SerializeField] private Sprite cardSelectedBg;
        [SerializeField] private Sprite cardMythicBg;
        [SerializeField] private Sprite cardBtnRecallSprite;
        [SerializeField] private Sprite cardBtnSummonSprite;
        [SerializeField] private Sprite cardBtnLockedSprite;
        [SerializeField] private Sprite cardBtnMythicSprite;
        [SerializeField] private Sprite progressFillOrangeSprite;
        [SerializeField] private Sprite progressFillCyanSprite;
        [SerializeField] private TMP_Text selectedBlessDescText;
        [SerializeField] private GameObject selectedQuestionIcon;
        [SerializeField] private TMP_Text selectedRewardsHeaderText;
        [SerializeField] private GameObject selectedPuzzleRoot;
        [SerializeField] private Image selectedShardKoiImage;
        [SerializeField] private GameObject selectedLockedRoot;
        [SerializeField] private GameObject selectedAuraRoot;
        [SerializeField] private Image selectedAuraGlow;
        [SerializeField] private Sprite btnDisabledSprite;
        [SerializeField] private Sprite btnSummonLargeSprite;
        [SerializeField] private Sprite btnRecallLargeSprite;
        [SerializeField] private Sprite btnBlessLargeSprite;

        [Header("V4 Post-Blessing EXP & Upgrade")]
        [SerializeField] private TMP_Text selectedProgressHeaderText;
        [SerializeField] private GameObject selectedLevelBadgeRoot;
        [SerializeField] private Image selectedLevelBadgeBg;
        [SerializeField] private TMP_Text selectedLevelBadgeText;
        [SerializeField] private GameObject selectedExpLabelPillRoot;
        [SerializeField] private TMP_Text selectedUpgradeSectionHeaderText;
        [SerializeField] private GameObject selectedRewardsBoxRoot;
        [SerializeField] private GameObject selectedUpgradeBonusGroup;
        [SerializeField] private TMP_Text selectedUpgradeAuraLabel;
        [SerializeField] private TMP_Text selectedUpgradeBonusDeltaText;
        [SerializeField] private Image blessButtonBg;
        [SerializeField] private Sprite lvPillNormalSprite;
        [SerializeField] private Sprite lvPillGoldSprite;
        [SerializeField] private Sprite expFillTealSprite;
        [SerializeField] private Sprite expFillGoldSprite;

        private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int RainbowId = Shader.PropertyToID("_Rainbow");
        private static readonly int GrayscaleId = Shader.PropertyToID("_Grayscale");
        private static readonly int BlessingIntensityId = Shader.PropertyToID("_BlessingIntensity");
        private static readonly int BlessingFlashId = Shader.PropertyToID("_BlessingFlash");
        private static readonly int SpineAId = Shader.PropertyToID("_SpineA");
        private static readonly int SpineBId = Shader.PropertyToID("_SpineB");
        private static readonly int LumBoostId = Shader.PropertyToID("_LumBoost");
        private static readonly int SpecularStrengthId = Shader.PropertyToID("_SpecularStrength");

        private readonly List<GameObject> _spawnedCards = new();
        private readonly List<FishDefinition> _filteredList = new();
        private readonly List<FishDefinition> _summonedDefs = new();
        private readonly Dictionary<Image, Material> _shardMaterials = new();
        private readonly Dictionary<int, RectTransform> _cardByFishId = new();
        private readonly List<GameObject> _activeFxObjects = new();
        private bool _showBiColor;
        private int _selectedFishId = -1;
        private TMP_Text _rainbowSubLabel;
        private float _rainbowTickTimer;
        private bool _suppressNextCollectionRefresh;
        private bool _isPlayingUpgradeCelebration;
        private Sequence _upgradeFxSeq;
        private Tween _blessingDecayTween;
        private Tween _pedestalShakeTween;
        private const float SelectedFishUprightAngle = 90f;

        private RectTransform _selectedAuraRingRt;
        private Image _selectedAuraRingImg;
        private RectTransform _tierBackdropRaysRt;
        private Image _tierBackdropRaysImg;
        private RectTransform _tierInnerHaloRt;
        private Image _tierInnerHaloImg;
        private readonly List<RectTransform> _tierOrbitMoteRts = new();
        private readonly List<Image> _tierOrbitMoteImgs = new();
        private float _tierOrbitPhase;
        private KoiLevelTierVisuals.KoiTierStyle _selectedTierStyle;
        private bool _selectedHasLivingAura;
        private Vector2 _pedestalBasePos;
        private bool _pedestalBaseCaptured;

        private bool _summonBtnLayoutCaptured;
        private Vector2 _summonBtnDefaultAnchorMin;
        private Vector2 _summonBtnDefaultAnchorMax;
        private Vector2 _summonBtnDefaultOffsetMin;
        private Vector2 _summonBtnDefaultOffsetMax;
        private float _blessBtnLeftOffset = 26f;

        private GameObject _claimGemPillRoot;
        private Image _claimGemPillBg;
        private Image _claimGemPillIcon;
        private TMP_Text _claimGemPillText;

        private bool _claimWiggleActive;
        private float _claimWiggleTime;
        private readonly List<RectTransform> _claimableCardPills = new();

        private void Awake()
        {
            UIView.EnsureSubCanvas(gameObject, interactive: true);
            if (cardTemplate != null) cardTemplate.SetActive(false);

            if (singleTabBtn != null) singleTabBtn.onClick.AddListener(() => SetCategory(false));
            if (biColorTabBtn != null) biColorTabBtn.onClick.AddListener(() => SetCategory(true));
            if (blessButton != null) blessButton.onClick.AddListener(OnBlessClicked);
            if (summonRecallButton != null) summonRecallButton.onClick.AddListener(OnSummonRecallClicked);
            if (gemPlusButton == null) gemPlusButton = transform.Find("HeaderBar/GemChip/PlusBtn")?.GetComponent<Button>();
            if (gemPlusButton != null)
            {
                gemPlusButton.onClick.RemoveAllListeners();
                gemPlusButton.onClick.AddListener(OnGemPlusClicked);
            }

            if (summonedSlotButtons != null)
            {
                for (int i = 0; i < summonedSlotButtons.Length; i++)
                {
                    int slotIdx = i;
                    if (summonedSlotButtons[i] != null)
                        summonedSlotButtons[i].onClick.AddListener(() => OnSummonedSlotClicked(slotIdx));
                }
            }

            if (summonedSlotRecallDots != null)
            {
                for (int i = 0; i < summonedSlotRecallDots.Length; i++)
                {
                    int slotIdx = i;
                    var dotGo = summonedSlotRecallDots[i];
                    if (dotGo == null) continue;
                    var dotImg = dotGo.GetComponent<Image>();
                    if (dotImg != null)
                    {
                        dotImg.raycastTarget = true;
                        dotImg.raycastPadding = new Vector4(-10f, -10f, -10f, -10f);
                    }
                    var dotBtn = dotGo.GetComponent<Button>() ?? dotGo.AddComponent<Button>();
                    if (dotImg != null) dotBtn.targetGraphic = dotImg;
                    if (dotGo.GetComponent<UIButtonFx>() == null) dotGo.AddComponent<UIButtonFx>();
                    dotBtn.onClick.RemoveAllListeners();
                    dotBtn.onClick.AddListener(() => OnSummonedSlotRecallClicked(slotIdx));
                }
            }
        }

        private void OnEnable()
        {
            _rainbowTickTimer = 0f;
            EventBus<FishCollectionChangedEvent>.Subscribe(OnCollectionChanged);
            EventBus<GemsChangedEvent>.Subscribe(OnGemsChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            CarpFlow.Localization.LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            Refresh();
        }

        private void OnDisable()
        {
            CancelActiveUpgradeFx();
            SetClaimWiggleActive(false);
            EventBus<FishCollectionChangedEvent>.Unsubscribe(OnCollectionChanged);
            EventBus<GemsChangedEvent>.Unsubscribe(OnGemsChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            CarpFlow.Localization.LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnThemeChanged(ThemeChangedEvent _) => Refresh();

        private ThemeDefinition GetActiveV4Theme()
        {
            if (!ThemeService.IsV4Scene(gameObject.scene)) return null;
            return Services.Get<ThemeService>()?.CurrentV4Theme;
        }

        public void ApplyV4ThemeColors(ThemeDefinition theme)
        {
            if (theme == null) return;
            Color mutedCol = theme.isV4Theme && !theme.isDefaultTheme
                ? theme.v4MutedTextColor
                : new Color(0.682f, 0.843f, 0.969f, 1f);
            if (singleTabLabel != null) singleTabLabel.color = !_showBiColor ? Color.white : mutedCol;
            if (biColorTabLabel != null) biColorTabLabel.color = _showBiColor ? Color.white : mutedCol;
            if (selectedBlessDescText != null) selectedBlessDescText.color = theme.v4SecondaryTextColor;
            if (selectedRewardStatusText != null) selectedRewardStatusText.color = theme.v4SecondaryTextColor;

            if (summonRecallLabel != null && summonRecallButton != null && !summonRecallButton.interactable)
            {
                summonRecallLabel.color = theme.isDefaultTheme
                    ? new Color(0.604f, 0.722f, 0.851f, 1f)
                    : theme.v4DisabledTextColor;
            }

            if (Application.isPlaying && gameObject.activeInHierarchy)
            {
                Refresh();
            }
        }

        private void OnDestroy()
        {
            CancelActiveUpgradeFx();
            foreach (var mat in _shardMaterials.Values)
            {
                if (mat == null) continue;
                if (Application.isPlaying) Destroy(mat);
                else DestroyImmediate(mat);
            }
            _shardMaterials.Clear();
        }

        private void OnRectTransformDimensionsChange() => UpdateGridLayoutForWidth();

        private void Update()
        {
            if (_selectedHasLivingAura && selectedAuraRoot != null && selectedAuraRoot.activeInHierarchy && !_isPlayingUpgradeCelebration)
            {
                float dt = Time.unscaledDeltaTime;
                if (_selectedAuraRingRt != null && Mathf.Abs(_selectedTierStyle.ringSpinSpeed) > 0.01f)
                    _selectedAuraRingRt.Rotate(0f, 0f, -_selectedTierStyle.ringSpinSpeed * dt);

                if (_tierInnerHaloRt != null && _tierInnerHaloRt.gameObject.activeSelf && Mathf.Abs(_selectedTierStyle.ringSpinSpeed) > 0.01f)
                    _tierInnerHaloRt.Rotate(0f, 0f, _selectedTierStyle.ringSpinSpeed * 0.7f * dt);

                if (_tierBackdropRaysRt != null && _tierBackdropRaysRt.gameObject.activeSelf)
                    _tierBackdropRaysRt.Rotate(0f, 0f, 16f * dt);

                if (_selectedTierStyle.orbitMoteCount > 0 && _tierOrbitMoteRts.Count > 0)
                {
                    _tierOrbitPhase = (_tierOrbitPhase + _selectedTierStyle.orbitSpeed * dt) % 360f;
                    const float orbitRadius = 88f;
                    int count = Mathf.Min(_selectedTierStyle.orbitMoteCount, _tierOrbitMoteRts.Count);
                    for (int i = 0; i < count; i++)
                    {
                        var moteRt = _tierOrbitMoteRts[i];
                        var moteImg = _tierOrbitMoteImgs[i];
                        if (moteRt == null || !moteRt.gameObject.activeSelf) continue;

                        float deg = _tierOrbitPhase + i * (360f / count);
                        float rad = deg * Mathf.Deg2Rad;
                        moteRt.anchoredPosition = new Vector2(Mathf.Cos(rad) * orbitRadius, Mathf.Sin(rad) * orbitRadius);
                        moteRt.localRotation = Quaternion.Euler(0f, 0f, deg * 0.5f);
                        float tw = 0.78f + 0.28f * Mathf.Sin(Time.unscaledTime * 3.8f + i * 1.4f);
                        moteRt.localScale = new Vector3(tw, tw, 1f);
                        if (moteImg != null)
                        {
                            Color mc = (i % 2 == 0) ? _selectedTierStyle.tierColor : _selectedTierStyle.secondaryColor;
                            mc.a = 0.65f + 0.30f * Mathf.Sin(Time.unscaledTime * 4.2f + i * 1.7f);
                            moteImg.color = mc;
                        }
                    }
                }

                if (selectedAuraGlow != null)
                {
                    float s = 1f + Mathf.Sin(Time.unscaledTime * _selectedTierStyle.pulseFreq * Mathf.PI) * _selectedTierStyle.pulseAmp;
                    selectedAuraGlow.rectTransform.localScale = new Vector3(s, s, 1f);
                    if (_selectedTierStyle.prismatic)
                    {
                        float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.8f);
                        Color col = Color.Lerp(_selectedTierStyle.tierColor, _selectedTierStyle.secondaryColor, p * 0.45f);
                        col.a = _selectedTierStyle.auraAlpha;
                        selectedAuraGlow.color = col;
                    }
                }
            }

            UpdateClaimWiggle(Time.unscaledDeltaTime);

            bool rainbowSelected = _selectedFishId == FishDefinition.RareRainbowFishId;
            bool hasCardLabel = _rainbowSubLabel != null && _rainbowSubLabel.gameObject.activeInHierarchy;
            if (!hasCardLabel && !rainbowSelected) return;

            _rainbowTickTimer += Time.unscaledDeltaTime;
            if (_rainbowTickTimer < 1f) return;
            _rainbowTickTimer = 0f;

            var svc = Services.Get<FishCollectionService>();
            if (svc == null) return;
            if (!svc.HasRareRainbowFish)
            {
                bool rainbowInTray = _summonedDefs.Exists(d => d != null && d.IsRainbow);
                if (hasCardLabel || rainbowSelected || rainbowInTray) Refresh();
                return;
            }

            string rem = svc.FormatRareFishRemainingTime();
            if (hasCardLabel)
                _rainbowSubLabel.text = !string.IsNullOrEmpty(rem) ? $"({rem})" : "";

            if (rainbowSelected && selectedPassiveBonusText != null)
            {
                var mgr = CarpFlow.Localization.LocalizationManager.Instance;
                selectedPassiveBonusText.text = mgr != null
                    ? mgr.GetWithFallback("ui.sanctuary.pond_plus1_time", $"Pond +1 ({rem})", rem)
                    : $"Pond +1 ({rem})";
                mgr?.ApplyFontAndMaterial(selectedPassiveBonusText);
            }
        }

        private void OnLanguageChanged(string _) => Refresh();

        private void OnCollectionChanged(FishCollectionChangedEvent _)
        {
            if (_suppressNextCollectionRefresh) return;
            Refresh();
        }
        private void OnGemsChanged(GemsChangedEvent _) => RefreshInfoPanel();

        private void SetCategory(bool biColor)
        {
            if (_showBiColor == biColor) return;
            CancelActiveUpgradeFx();
            _showBiColor = biColor;
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_SWITCH);
            _selectedFishId = -1;
            Refresh();
        }

        public void Refresh()
        {
            var svc = Services.Get<FishCollectionService>();
            var cfg = GameServices.Config;
            if (svc == null || cfg == null || cfg.fishCollection == null) return;

            int total = svc.TotalCount;
            int singleCount = 0;
            int biCount = 0;
            _filteredList.Clear();
            _summonedDefs.Clear();

            FishDefinition rainbowDef = null;
            for (int i = 0; i < total; i++)
            {
                var def = svc.GetFishByIndex(i);
                if (def == null) continue;

                if (svc.IsSummoned(def.id)) _summonedDefs.Add(def);

                if (def.IsRainbow)
                {
                    rainbowDef = def;
                    continue;
                }
                if (def.IsMono)
                {
                    singleCount++;
                    if (!_showBiColor) _filteredList.Add(def);
                }
                else
                {
                    biCount++;
                    if (_showBiColor) _filteredList.Add(def);
                }
            }

            if (!_showBiColor && rainbowDef != null)
            {
                _filteredList.Add(rainbowDef);
            }

            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            if (unlockedCounterText != null) unlockedCounterText.text = $"{svc.UnlockedCount} / {total}";
            if (singleTabLabel != null)
            {
                singleTabLabel.text = loc != null
                    ? loc.GetWithFallback("ui.sanctuary.tab_single", $"Single ({singleCount})", singleCount)
                    : $"Single ({singleCount})";
                loc?.ApplyFontAndMaterial(singleTabLabel);
            }
            if (biColorTabLabel != null)
            {
                biColorTabLabel.text = loc != null
                    ? loc.GetWithFallback("ui.sanctuary.tab_bicolor", $"Bi-Color ({biCount})", biCount)
                    : $"Bi-Color ({biCount})";
                loc?.ApplyFontAndMaterial(biColorTabLabel);
            }

            if (activeCategoryTabSprite != null)
            {
                if (singleTabBg != null)
                {
                    singleTabBg.sprite = activeCategoryTabSprite;
                    singleTabBg.color = !_showBiColor ? Color.white : new Color(1f, 1f, 1f, 0f);
                }
                if (biColorTabBg != null)
                {
                    biColorTabBg.sprite = activeCategoryTabSprite;
                    biColorTabBg.color = _showBiColor ? Color.white : new Color(1f, 1f, 1f, 0f);
                }
            }
            else
            {
                Color activeTabCol = new Color(0.08f, 0.56f, 0.96f, 1f);
                Color inactiveTabCol = new Color(0.05f, 0.14f, 0.30f, 0.95f);
                if (singleTabBg != null) singleTabBg.color = !_showBiColor ? activeTabCol : inactiveTabCol;
                if (biColorTabBg != null) biColorTabBg.color = _showBiColor ? activeTabCol : inactiveTabCol;
            }
            var activeTheme = GetActiveV4Theme();
            Color inactiveLblCol = (activeTheme != null && activeTheme.isV4Theme && !activeTheme.isDefaultTheme)
                ? activeTheme.v4MutedTextColor
                : new Color(0.682f, 0.843f, 0.969f, 1f);
            if (singleTabLabel != null) singleTabLabel.color = !_showBiColor ? Color.white : inactiveLblCol;
            if (biColorTabLabel != null) biColorTabLabel.color = _showBiColor ? Color.white : inactiveLblCol;

            RefreshSummonedTray(svc, cfg);
            EnsureSelectedValid(svc);
            UpdateGridLayoutForWidth();
            RebuildGrid(svc, cfg);
            RefreshInfoPanel();
        }

        public void UpdateGridLayoutForWidth()
        {
            if (gridContainer == null) return;
            var glg = gridContainer.GetComponent<GridLayoutGroup>();
            if (glg == null) return;
            var vp = gridContainer.parent as RectTransform;
            float rootAvailW = (transform is RectTransform rootRt && rootRt.rect.width > 1f) ? (rootRt.rect.width - 62f) : 0f;
            float vpW = vp != null ? vp.rect.width : 0f;
            float availW = rootAvailW > 1f ? rootAvailW : (vpW > 1f ? vpW : gridContainer.rect.width);
            if (availW <= 1f) return;

            float usableW = Mathf.Max(786f, availW - 8f);
            const float minCardW = 180f;
            const float cardH = 298f;
            int cols = Mathf.Max(4, Mathf.FloorToInt((usableW + 14f) / (minCardW + 14f)));
            float spacingX = (cols == 4 && usableW <= 800f) ? 14f : 16f;
            float cellW = (usableW - (cols - 1) * spacingX) / cols;

            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = cols;
            glg.spacing = new Vector2(spacingX, 18f);
            glg.cellSize = new Vector2(cellW, cardH);
            glg.padding = new RectOffset(4, 4, 4, 16);
            glg.childAlignment = TextAnchor.UpperLeft;
        }

        private void RefreshSummonedTray(FishCollectionService svc, GameConfig cfg)
        {
            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            if (summonedCountText != null)
            {
                summonedCountText.text = loc != null
                    ? loc.GetWithFallback("ui.sanctuary.summoned_fmt", $"SUMMONED ({_summonedDefs.Count}/{FishCollectionService.MaxSummonedFish})", _summonedDefs.Count, FishCollectionService.MaxSummonedFish)
                    : $"SUMMONED ({_summonedDefs.Count}/{FishCollectionService.MaxSummonedFish})";
                loc?.ApplyFontAndMaterial(summonedCountText);
            }

            if (totalBonusText != null)
            {
                int totalPct = svc.GetGemBonusPercent();
                totalBonusText.text = loc != null
                    ? loc.GetWithFallback("ui.sanctuary.total_bonus_fmt", $"Total +{totalPct}% Gems", totalPct)
                    : $"Total +{totalPct}% Gems";
                loc?.ApplyFontAndMaterial(totalBonusText);
            }

            var feedSvc = Services.Get<KoiFeedService>();
            var foodCfg = feedSvc?.Config;
            if (summonedSlotVisuals == null) return;
            for (int i = 0; i < summonedSlotVisuals.Length; i++)
            {
                bool hasFish = i < _summonedDefs.Count;
                bool isRb = hasFish && _summonedDefs[i].IsRainbow;
                int slotLv = (hasFish && !isRb && feedSvc != null) ? feedSvc.GetFishLevel(_summonedDefs[i].id) : 1;
                bool slotMax = hasFish && !isRb && feedSvc != null && feedSvc.IsFishMaxLevel(_summonedDefs[i].id);
                var slotStyle = KoiLevelTierVisuals.GetStyle(slotLv, foodCfg, slotMax);

                Color slotTint = !hasFish
                    ? new Color(1f, 0.85f, 0.4f, 1f)
                    : (isRb
                        ? new Color(0.84f, 0.40f, 1f, 1f)
                        : (slotLv >= 2
                            ? slotStyle.tierColor
                            : (cfg?.palette != null ? cfg.palette.Get(_summonedDefs[i].koiColor.a) : new Color(1f, 0.85f, 0.4f, 1f))));
                if (summonedSlotBgs != null && i < summonedSlotBgs.Length && summonedSlotBgs[i] != null)
                {
                    var spr = hasFish ? slotFilledSprite : slotEmptySprite;
                    if (spr != null) summonedSlotBgs[i].sprite = spr;
                }
                if (summonedSlotAuras != null && i < summonedSlotAuras.Length && summonedSlotAuras[i] != null)
                {
                    summonedSlotAuras[i].SetActive(hasFish);
                    var slotRingImg = summonedSlotAuras[i].transform.Find("Ring")?.GetComponent<Image>();
                    if (slotRingImg != null && hasFish)
                    {
                        Color rc = isRb ? new Color(0.84f, 0.40f, 1f, 1f) : (slotLv >= 2 ? slotStyle.tierColor : Color.white);
                        rc.a = slotStyle.ringAlpha;
                        slotRingImg.color = rc;
                    }
                }
                if (summonedSlotAuraGlows != null && i < summonedSlotAuraGlows.Length && summonedSlotAuraGlows[i] != null)
                {
                    summonedSlotAuraGlows[i].color = new Color(slotTint.r, slotTint.g, slotTint.b, slotStyle.auraAlpha);
                }
                if (summonedSlotRecallDots != null && i < summonedSlotRecallDots.Length && summonedSlotRecallDots[i] != null)
                {
                    summonedSlotRecallDots[i].SetActive(hasFish);
                }
                if (summonedSlotVisuals[i] != null)
                {
                    if (hasFish)
                    {
                        summonedSlotVisuals[i].IsAnimated = false;
                        summonedSlotVisuals[i].RotationAngle = 72f;
                        summonedSlotVisuals[i].Setup(
                            _summonedDefs[i],
                            cfg.palette,
                            false,
                            cfg.fishCollection.defaultFishSprite,
                            cfg.fishCollection.swimFrames);
                        if (isRb) summonedSlotVisuals[i].ResetLevelTier();
                        else summonedSlotVisuals[i].ApplyLevelTier(slotLv, foodCfg, slotMax);
                    }
                    else
                    {
                        summonedSlotVisuals[i].ResetLevelTier();
                        summonedSlotVisuals[i].gameObject.SetActive(false);
                    }
                }
                if (summonedSlotEmptyIcons != null && i < summonedSlotEmptyIcons.Length && summonedSlotEmptyIcons[i] != null)
                {
                    summonedSlotEmptyIcons[i].SetActive(!hasFish);
                }
            }
        }

        private void EnsureSelectedValid(FishCollectionService svc)
        {
            for (int i = 0; i < _filteredList.Count; i++)
            {
                if (_filteredList[i].id == _selectedFishId) return;
            }
            for (int i = 0; i < _filteredList.Count; i++)
            {
                var d = _filteredList[i];
                if (!d.IsRainbow && svc.IsUnlocked(d.id))
                {
                    _selectedFishId = d.id;
                    return;
                }
            }
            _selectedFishId = _filteredList.Count > 0 ? _filteredList[0].id : -1;
        }

        private void RebuildGrid(FishCollectionService svc, GameConfig cfg)
        {
            _rainbowSubLabel = null;
            _cardByFishId.Clear();
            _claimableCardPills.Clear();
            if (gridContainer == null || cardTemplate == null) return;

            while (_spawnedCards.Count < _filteredList.Count)
            {
                var go = Instantiate(cardTemplate, gridContainer);
                go.name = $"KoiCard_{_spawnedCards.Count}";
                _spawnedCards.Add(go);
            }

            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                var card = _spawnedCards[i];
                if (i >= _filteredList.Count)
                {
                    card.SetActive(false);
                    continue;
                }

                card.SetActive(true);
                var def = _filteredList[i];
                BindCard(card.transform, def, svc, cfg);
            }
        }

        private void BindCard(Transform t, FishDefinition def, FishCollectionService svc, GameConfig cfg)
        {
            _cardByFishId[def.id] = t as RectTransform;
            bool isRainbow = def.IsRainbow;
            bool unlocked = svc.IsUnlocked(def.id);
            bool grafted = svc.IsGrafted(def.id);
            bool claimed = svc.IsClaimed(def.id);
            bool summoned = svc.IsSummoned(def.id);
            int step = svc.GetBlessingStep(def.id);
            bool isSelected = def.id == _selectedFishId;
            Color primaryTint = cfg?.palette != null ? cfg.palette.Get(def.koiColor.a) : new Color(0.11f, 0.83f, 1f, 1f);
            var feedSvcCard = Services.Get<KoiFeedService>();
            int earlyCardLv = (!isRainbow && unlocked && grafted && feedSvcCard != null) ? feedSvcCard.GetFishLevel(def.id) : 1;
            bool earlyCardMax = !isRainbow && unlocked && grafted && feedSvcCard != null && feedSvcCard.IsFishMaxLevel(def.id);
            var earlyCardStyle = KoiLevelTierVisuals.GetStyle(earlyCardLv, feedSvcCard?.Config, earlyCardMax);

            var bg = t.GetComponent<Image>();
            if (bg != null)
            {
                if (isSelected && cardSelectedBg != null)
                    bg.sprite = cardSelectedBg;
                else if (isRainbow && unlocked && cardMythicBg != null)
                    bg.sprite = cardMythicBg;
                else if (isRainbow && !unlocked)
                    bg.sprite = cardLockedBg;
                else if (unlocked && grafted && summoned && cardSummonedBg != null)
                    bg.sprite = cardSummonedBg;
                else if (unlocked && grafted)
                    bg.sprite = cardUnlockedBg;
                else if (unlocked)
                    bg.sprite = cardShardBg;
                else
                    bg.sprite = cardLockedBg;
            }

            var selectedRing = t.Find("SelectedRing")?.gameObject;
            if (selectedRing != null) selectedRing.SetActive(isSelected && cardSelectedBg == null);

            var mythicBadge = t.Find("MythicBadge")?.gameObject;
            if (mythicBadge != null) mythicBadge.SetActive(isRainbow);

            var auraRoot = t.Find("BlessingAura")?.gameObject;
            var auraGlow = t.Find("BlessingAura/Glow")?.GetComponent<Image>();
            var auraRing = t.Find("BlessingAura/Ring")?.GetComponent<Image>();
            if (auraRoot != null) auraRoot.SetActive(unlocked && (isRainbow || grafted));
            if (auraGlow != null)
            {
                Color gc = isRainbow
                    ? new Color(0.84f, 0.40f, 1f, 0.55f)
                    : (earlyCardLv >= 2
                        ? new Color(earlyCardStyle.tierColor.r, earlyCardStyle.tierColor.g, earlyCardStyle.tierColor.b, earlyCardStyle.auraAlpha)
                        : new Color(primaryTint.r, primaryTint.g, primaryTint.b, 0.45f));
                auraGlow.color = gc;
            }
            if (auraRing != null)
            {
                Color rc = isRainbow
                    ? new Color(0.84f, 0.40f, 1f, 0.72f)
                    : (earlyCardLv >= 2 ? earlyCardStyle.tierColor : Color.white);
                rc.a = earlyCardStyle.ringAlpha;
                auraRing.color = rc;
            }

            var fishVis = t.Find("FishVisual")?.GetComponent<FishVisualUI>();
            var rainbowImg = t.Find("RainbowArt")?.GetComponent<Image>();
            var puzzleRoot = t.Find("PuzzleRoot")?.gameObject;
            var shardKoiImg = t.Find("PuzzleRoot/ShardKoi")?.GetComponent<Image>();
            var lockedSilRoot = t.Find("LockedSilhouette")?.gameObject;
            var lockOverlay = t.Find("LockOverlay")?.gameObject;
            var lockLabel = t.Find("LockLabel")?.GetComponent<TMP_Text>();

            if (isRainbow && unlocked)
            {
                if (fishVis != null) fishVis.gameObject.SetActive(false);
                if (puzzleRoot != null) puzzleRoot.SetActive(false);
                if (lockedSilRoot != null) lockedSilRoot.SetActive(false);
                if (rainbowImg != null)
                {
                    rainbowImg.gameObject.SetActive(true);
                    var rbSprite = cfg?.luckySpin?.rareFishIcon != null ? cfg.luckySpin.rareFishIcon : rainbowKoiSprite;
                    if (rbSprite != null) rainbowImg.sprite = rbSprite;
                    var rbMat = cfg?.luckySpin?.rareFishMaterial != null ? cfg.luckySpin.rareFishMaterial : rainbowKoiMaterial;
                    if (rbMat != null) rainbowImg.material = rbMat;
                    rainbowImg.preserveAspect = true;
                }
                if (lockOverlay != null) lockOverlay.SetActive(false);
                if (lockLabel != null) lockLabel.gameObject.SetActive(false);
            }
            else if (!unlocked)
            {
                if (rainbowImg != null) rainbowImg.gameObject.SetActive(false);
                if (puzzleRoot != null) puzzleRoot.SetActive(false);
                if (lockedSilRoot != null)
                {
                    lockedSilRoot.SetActive(true);
                    if (fishVis != null) fishVis.gameObject.SetActive(false);
                    if (lockOverlay != null) lockOverlay.SetActive(false);
                }
                else
                {
                    if (fishVis != null)
                    {
                        fishVis.IsAnimated = false;
                        fishVis.RotationAngle = 76f;
                        fishVis.Setup(def, cfg.palette, true, cfg.fishCollection.defaultFishSprite, cfg.fishCollection.swimFrames);
                    }
                    if (lockOverlay != null) lockOverlay.SetActive(true);
                }
                if (lockLabel != null) lockLabel.gameObject.SetActive(false);
            }
            else if (!grafted && puzzleRoot != null)
            {
                if (rainbowImg != null) rainbowImg.gameObject.SetActive(false);
                if (lockedSilRoot != null) lockedSilRoot.SetActive(false);
                if (fishVis != null) fishVis.gameObject.SetActive(false);
                if (lockOverlay != null) lockOverlay.SetActive(false);
                if (lockLabel != null) lockLabel.gameObject.SetActive(false);
                puzzleRoot.SetActive(true);
                ApplyShardKoiVisual(shardKoiImg, def, cfg);
            }
            else
            {
                if (rainbowImg != null) rainbowImg.gameObject.SetActive(false);
                if (puzzleRoot != null) puzzleRoot.SetActive(false);
                if (lockedSilRoot != null) lockedSilRoot.SetActive(false);
                if (fishVis != null)
                {
                    fishVis.IsAnimated = false;
                    fishVis.RotationAngle = 76f;
                    fishVis.Setup(def, cfg.palette, false, cfg.fishCollection.defaultFishSprite, cfg.fishCollection.swimFrames);
                    if (!isRainbow && feedSvcCard != null)
                        fishVis.ApplyLevelTier(earlyCardLv, feedSvcCard.Config, earlyCardMax);
                    else
                        fishVis.ResetLevelTier();
                }
                if (lockOverlay != null) lockOverlay.SetActive(false);
                if (lockLabel != null) lockLabel.gameObject.SetActive(false);
            }

            var cardLoc = CarpFlow.Localization.LocalizationManager.Instance;
            var cardTheme = GetActiveV4Theme();
            bool seasonalCardTheme = cardTheme != null && cardTheme.isV4Theme && !cardTheme.isDefaultTheme;

            var mythicLbl = t.Find("MythicBadge/Label")?.GetComponent<TMP_Text>();
            if (mythicLbl != null && cardLoc != null)
            {
                mythicLbl.text = cardLoc.GetWithFallback("ui.sanctuary.mythic", "MYTHIC");
                cardLoc.ApplyFontAndMaterial(mythicLbl);
            }
            if (lockLabel != null && !unlocked && cardLoc != null)
            {
                lockLabel.text = isRainbow
                    ? cardLoc.GetWithFallback("ui.home.spin", "Spin")
                    : cardLoc.GetWithFallback("ui.common.lv_short", $"Lv.{def.unlockLevel}", def.unlockLevel);
                cardLoc.ApplyFontAndMaterial(lockLabel);
            }

            var titleTxt = t.Find("Title")?.GetComponent<TMP_Text>();
            if (titleTxt != null)
            {
                string shortKey = isRainbow ? "ui.sanctuary.rainbow_short" : $"fish.short.{def.id}";
                string shortFallback = isRainbow ? "Rainbow" : ShortName(def.displayName);
                titleTxt.text = cardLoc != null ? cardLoc.GetWithFallback(shortKey, shortFallback) : shortFallback;
                cardLoc?.ApplyFontAndMaterial(titleTxt);
                titleTxt.color = !unlocked
                    ? (seasonalCardTheme ? cardTheme.v4DisabledTextColor : new Color(0.431f, 0.557f, 0.678f, 1f))
                    : (isRainbow ? new Color(1f, 0.89f, 0.55f, 1f)
                    : (!grafted ? (seasonalCardTheme ? cardTheme.v4SecondaryTextColor : new Color(0.612f, 0.914f, 1f, 1f)) : Color.white));
            }

            var subTxt = t.Find("SubLabel")?.GetComponent<TMP_Text>();
            if (subTxt != null)
            {
                if (isRainbow && unlocked)
                {
                    _rainbowSubLabel = subTxt;
                    string rem = svc.FormatRareFishRemainingTime();
                    subTxt.text = !string.IsNullOrEmpty(rem) ? $"({rem})" : "";
                    subTxt.color = new Color(1f, 0.761f, 1f, 1f);
                }
                else if (!isRainbow && unlocked && grafted)
                {
                    int pct = svc.GetSingleFishGemBonusPercent(def.id);
                    subTxt.text = cardLoc != null
                        ? cardLoc.GetWithFallback("ui.sanctuary.card_gems_fmt", $"+{pct}% Gems", pct)
                        : $"+{pct}% Gems";
                    subTxt.color = new Color(0.451f, 0.969f, 0.710f, 1f);
                }
                else
                {
                    subTxt.text = "";
                }
                cardLoc?.ApplyFontAndMaterial(subTxt);
            }

            var barRoot = t.Find("ProgressTrack")?.gameObject;
            var barFill = t.Find("ProgressTrack/ProgressFill")?.GetComponent<SlicedFilledImage>();
            var barTxt = t.Find("ProgressTrack/ProgressText")?.GetComponent<TMP_Text>();
            bool showBar = !isRainbow && unlocked && !grafted;
            if (barRoot != null) barRoot.SetActive(showBar);
            if (showBar)
            {
                if (barFill != null)
                {
                    barFill.fillAmount = (float)step / FishCollectionService.MaxBlessingSteps;
                    if (progressFillOrangeSprite != null && progressFillCyanSprite != null)
                        barFill.sprite = step >= 2 ? progressFillOrangeSprite : progressFillCyanSprite;
                }
                if (barTxt != null) barTxt.text = $"{step}/{FishCollectionService.MaxBlessingSteps}";
            }

            var feedSvc = Services.Get<KoiFeedService>();
            var lvBadgeObj = t.Find("LevelBadge")?.gameObject;
            var lvBadgeBg = t.Find("LevelBadge")?.GetComponent<Image>();
            var lvBadgeTxt = t.Find("LevelBadge/Label")?.GetComponent<TMP_Text>();
            var upgArrowObj = t.Find("UpgradeArrowBadge")?.gameObject;
            var expMiniRoot = t.Find("ExpBarMini")?.gameObject;
            var expMiniFill = t.Find("ExpBarMini/Fill")?.GetComponent<SlicedFilledImage>();
            bool showLevel = !isRainbow && unlocked && grafted && claimed;
            bool isReadyUpg = showLevel && feedSvc != null && feedSvc.IsFishReadyToUpgrade(def.id);
            int cardLv = feedSvc != null ? feedSvc.GetFishLevel(def.id) : 1;

            if (subTxt != null && showLevel && feedSvc != null)
            {
                subTxt.text = "";
            }
            if (lvBadgeObj != null) lvBadgeObj.SetActive(showLevel);
            if (showLevel)
            {
                bool goldBadge = isReadyUpg || cardLv >= 2;
                if (lvBadgeBg != null && (lvPillNormalSprite != null || lvPillGoldSprite != null))
                {
                    V4ThemePaletteHelper.ApplyThemedSprite(
                        lvBadgeBg,
                        cardTheme,
                        goldBadge ? "v4_meta_koi_lv_pill_gold" : "v4_meta_koi_lv_pill",
                        goldBadge ? lvPillGoldSprite : lvPillNormalSprite);
                }
                if (lvBadgeTxt != null)
                {
                    lvBadgeTxt.text = $"Lv.{cardLv}";
                    lvBadgeTxt.color = earlyCardStyle.badgeTextColor;
                }
            }
            if (upgArrowObj != null)
            {
                upgArrowObj.SetActive(isReadyUpg);
            }
            if (expMiniRoot != null)
            {
                expMiniRoot.SetActive(showLevel && feedSvc != null);
                if (showLevel && expMiniFill != null && feedSvc != null)
                {
                    int curExp = feedSvc.GetFishExp(def.id);
                    int reqExp = feedSvc.GetFishExpRequired(def.id);
                    bool maxLv = feedSvc.IsFishMaxLevel(def.id);
                    expMiniFill.fillAmount = maxLv ? 1f : (reqExp > 0 ? Mathf.Clamp01((float)curExp / reqExp) : 1f);
                    Sprite fillSpr = (isReadyUpg || maxLv)
                        ? (expFillGoldSprite != null ? expFillGoldSprite : progressFillOrangeSprite)
                        : (expFillTealSprite != null ? expFillTealSprite : progressFillCyanSprite);
                    if (fillSpr != null) expMiniFill.sprite = fillSpr;
                }
            }

            var actionPill = t.Find("ActionPill")?.GetComponent<Image>();
            var actionLabel = t.Find("ActionPill/ActionLabel")?.GetComponent<TMP_Text>();
            if (actionPill != null && actionLabel != null)
            {
                actionLabel.raycastTarget = false;
                bool showPill = isRainbow || !unlocked || grafted;
                actionPill.gameObject.SetActive(showPill);
                string locLocked = cardLoc != null ? cardLoc.GetWithFallback("ui.common.locked", "LOCKED") : "LOCKED";
                string locClaim = cardLoc != null ? cardLoc.GetWithFallback("ui.common.claim_upper", "CLAIM") : "CLAIM";
                string locRecall = cardLoc != null ? cardLoc.GetWithFallback("ui.sanctuary.recall_upper", "RECALL") : "RECALL";
                string locSummon = cardLoc != null ? cardLoc.GetWithFallback("ui.sanctuary.summon_upper", "SUMMON") : "SUMMON";
                if (cardBtnMythicSprite != null && cardBtnLockedSprite != null && cardBtnRecallSprite != null && cardBtnSummonSprite != null)
                {
                    actionPill.color = Color.white;
                    if (!unlocked)
                    {
                        SetSlicedSpriteFit(actionPill, cardBtnLockedSprite);
                        actionLabel.text = locLocked;
                        actionLabel.color = seasonalCardTheme
                            ? cardTheme.v4DisabledTextColor
                            : new Color(0.455f, 0.584f, 0.722f, 1f);
                    }
                    else if (!claimed)
                    {
                        SetSlicedSpriteFit(actionPill, cardBtnSummonSprite);
                        actionLabel.text = locClaim;
                        actionLabel.color = Color.white;
                    }
                    else if (summoned)
                    {
                        SetSlicedSpriteFit(actionPill, cardBtnRecallSprite);
                        actionLabel.text = locRecall;
                        actionLabel.color = Color.white;
                    }
                    else
                    {
                        SetSlicedSpriteFit(actionPill, cardBtnSummonSprite);
                        actionLabel.text = locSummon;
                        actionLabel.color = Color.white;
                    }
                }
                else
                {
                    actionLabel.color = Color.white;
                    if (!unlocked)
                    {
                        actionPill.color = new Color(0.14f, 0.22f, 0.38f, 1f);
                        actionLabel.text = locLocked;
                    }
                    else if (!claimed)
                    {
                        actionPill.color = new Color(0.16f, 0.78f, 0.26f, 1f);
                        actionLabel.text = locClaim;
                    }
                    else if (summoned)
                    {
                        actionPill.color = new Color(0.16f, 0.56f, 0.88f, 1f);
                        actionLabel.text = locRecall;
                    }
                    else
                    {
                        actionPill.color = new Color(0.16f, 0.78f, 0.26f, 1f);
                        actionLabel.text = locSummon;
                    }
                }
                cardLoc?.ApplyFontAndMaterial(actionLabel);

                var pillBtn = actionPill.GetComponent<Button>() ?? actionPill.gameObject.AddComponent<Button>();
                pillBtn.targetGraphic = actionPill;
                if (actionPill.GetComponent<UIButtonFx>() == null) actionPill.gameObject.AddComponent<UIButtonFx>();
                bool pillActionable = showPill && unlocked && (isRainbow || grafted);
                actionPill.raycastTarget = pillActionable;
                pillBtn.interactable = pillActionable;
                actionPill.rectTransform.localRotation = Quaternion.identity;
                if (pillActionable && !claimed)
                {
                    _claimableCardPills.Add(actionPill.rectTransform);
                }
                pillBtn.onClick.RemoveAllListeners();
                if (pillActionable)
                {
                    int capturedId = def.id;
                    pillBtn.onClick.AddListener(() => OnCardActionPillClicked(capturedId));
                }
            }

            var cardBtn = t.GetComponent<Button>();
            if (cardBtn != null)
            {
                cardBtn.onClick.RemoveAllListeners();
                cardBtn.onClick.AddListener(() => OnCardClicked(def.id));
            }
        }

        private void OnCardClicked(int fishId)
        {
            if (_selectedFishId != fishId) CancelActiveUpgradeFx();
            _selectedFishId = fishId;
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            Refresh();
        }

        private void OnSummonedSlotClicked(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= _summonedDefs.Count) return;
            var def = _summonedDefs[slotIdx];
            if (_selectedFishId != def.id) CancelActiveUpgradeFx();
            _showBiColor = !def.IsMono && !def.IsRainbow;
            _selectedFishId = def.id;
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            Refresh();
        }

        private void RefreshInfoPanel()
        {
            var svc = Services.Get<FishCollectionService>();
            var cfg = GameServices.Config;
            if (svc == null || cfg == null || _selectedFishId < 0) return;

            var def = svc.GetFish(_selectedFishId);
            if (def == null) return;

            bool isRainbow = def.IsRainbow;
            bool unlocked = svc.IsUnlocked(def.id);
            bool grafted = svc.IsGrafted(def.id);
            bool claimed = svc.IsClaimed(def.id);
            bool summoned = svc.IsSummoned(def.id);
            int step = svc.GetBlessingStep(def.id);
            Color primaryTint = cfg.palette != null ? cfg.palette.Get(def.koiColor.a) : new Color(0.11f, 0.83f, 1f, 1f);
            var loc = CarpFlow.Localization.LocalizationManager.Instance;

            var feedSvc = Services.Get<KoiFeedService>();
            int fishLevel = feedSvc != null ? feedSvc.GetFishLevel(def.id) : 1;
            int fishExp = feedSvc != null ? feedSvc.GetFishExp(def.id) : 0;
            int fishExpReq = feedSvc != null ? feedSvc.GetFishExpRequired(def.id) : 100;
            bool isMaxLv = feedSvc != null && feedSvc.IsFishMaxLevel(def.id);
            bool canClaim = unlocked && grafted && !claimed;
            bool expUpgradeReady = !isRainbow && unlocked && grafted && claimed && feedSvc != null && feedSvc.IsFishReadyToUpgrade(def.id);
            bool inExpMode = !isRainbow && unlocked && grafted && claimed && feedSvc != null;

            if (selectedNameText != null)
            {
                if (unlocked)
                {
                    string fName = loc != null ? loc.GetWithFallback($"fish.name.{def.id}", def.displayName) : def.displayName;
                    selectedNameText.text = fName.ToUpper();
                }
                else
                {
                    selectedNameText.text = "???";
                }
                loc?.ApplyFontAndMaterial(selectedNameText, useOutline: true);
            }

            if (selectedLevelBadgeRoot == null && selectedFishVisual != null && selectedFishVisual.transform.parent != null)
            {
                var lvTr = selectedFishVisual.transform.parent.Find("SelectedLevelBadge");
                if (lvTr != null)
                {
                    selectedLevelBadgeRoot = lvTr.gameObject;
                    selectedLevelBadgeBg = lvTr.GetComponent<Image>();
                    selectedLevelBadgeText = lvTr.Find("Label")?.GetComponent<TMP_Text>();
                }
            }
            if (selectedLevelBadgeRoot != null)
            {
                selectedLevelBadgeRoot.SetActive(inExpMode);
                if (inExpMode)
                {
                    bool goldBadge = expUpgradeReady || isMaxLv || fishLevel >= 2;
                    var badgeTheme = GetActiveV4Theme();
                    if (selectedLevelBadgeBg != null && (lvPillNormalSprite != null || lvPillGoldSprite != null))
                    {
                        V4ThemePaletteHelper.ApplyThemedSprite(
                            selectedLevelBadgeBg,
                            badgeTheme,
                            goldBadge ? "v4_meta_koi_lv_pill_gold" : "v4_meta_koi_lv_pill",
                            goldBadge ? lvPillGoldSprite : lvPillNormalSprite);
                    }
                    if (selectedLevelBadgeText != null)
                    {
                        if (isMaxLv)
                            LocalizationManager.SetText(selectedLevelBadgeText, "ui.sanctuary.lv_max_fmt", $"LV.{fishLevel} MAX", fishLevel);
                        else
                            LocalizationManager.SetText(selectedLevelBadgeText, "ui.common.lv_short", $"LV.{fishLevel}", fishLevel);
                        var lvBadgeStyle = KoiLevelTierVisuals.GetStyle(fishLevel, feedSvc?.Config, isMaxLv);
                        selectedLevelBadgeText.color = lvBadgeStyle.badgeTextColor;
                        loc?.ApplyFontAndMaterial(selectedLevelBadgeText, useOutline: false);
                    }
                }
            }

            bool revealLoreAndDesc = unlocked && (grafted || isRainbow);
            if (selectedLoreText != null)
            {
                if (inExpMode)
                {
                    selectedLoreText.gameObject.SetActive(true);
                    LocalizationManager.SetText(selectedLoreText, "ui.sanctuary.awakened_spirit", "Blessed 3/3 - Awakened Spirit");
                    loc?.ApplyFontAndMaterial(selectedLoreText, useOutline: false);
                }
                else if (revealLoreAndDesc)
                {
                    selectedLoreText.gameObject.SetActive(true);
                    string titleKey = $"fish.title.{def.id}";
                    selectedLoreText.text = loc != null ? loc.GetWithFallback(titleKey, def.title) : def.title;
                    loc?.ApplyFontAndMaterial(selectedLoreText, useOutline: false);
                }
                else if (!unlocked)
                {
                    selectedLoreText.gameObject.SetActive(true);
                    selectedLoreText.text = isRainbow
                        ? (loc != null ? loc.GetWithFallback("ui.spin.title", "Lucky Spin") : "Lucky Spin")
                        : (loc != null ? loc.GetWithFallback("ui.fish_collection.level_lock", $"Lv. {def.unlockLevel}", def.unlockLevel) : $"Lv. {def.unlockLevel}");
                    loc?.ApplyFontAndMaterial(selectedLoreText, useOutline: false);
                }
                else
                {
                    selectedLoreText.gameObject.SetActive(false);
                }
            }
            if (selectedQuestionIcon == null && selectedBlessDescText != null && selectedBlessDescText.transform.parent != null)
            {
                var qTr = selectedBlessDescText.transform.parent.Find("SelectedQuestionIcon");
                if (qTr != null) selectedQuestionIcon = qTr.gameObject;
            }
            bool showQuestionIcon = unlocked && !revealLoreAndDesc;
            if (selectedQuestionIcon != null)
            {
                selectedQuestionIcon.SetActive(showQuestionIcon);
            }
            if (selectedBlessDescText != null)
            {
                if (inExpMode)
                {
                    selectedBlessDescText.gameObject.SetActive(true);
                    if (isMaxLv)
                        LocalizationManager.SetText(selectedBlessDescText, "ui.sanctuary.exp_maxed_fmt", $"Mastery Maxed (Lv.{fishLevel})! Enjoy maximum passive Win Gems bonus.", fishLevel);
                    else if (expUpgradeReady)
                        LocalizationManager.SetText(selectedBlessDescText, "ui.sanctuary.exp_ready_fmt", $"EXP bar is full! Upgrade now to boost Lv.{fishLevel + 1} aura & win Gem bonus.", fishLevel + 1);
                    else
                        LocalizationManager.SetText(selectedBlessDescText, "ui.sanctuary.exp_feed_fmt", $"Feed in Home pond to fill EXP ({fishExp}/{fishExpReq}) and unlock Lv.{fishLevel + 1}.", fishExp, fishExpReq, fishLevel + 1);
                    loc?.ApplyFontAndMaterial(selectedBlessDescText, useOutline: false);
                }
                else if (revealLoreAndDesc)
                {
                    selectedBlessDescText.gameObject.SetActive(true);
                    string descKey = $"fish.desc.{def.id}";
                    selectedBlessDescText.text = loc != null ? loc.GetWithFallback(descKey, def.description) : def.description;
                    loc?.ApplyFontAndMaterial(selectedBlessDescText, useOutline: false);
                }
                else if (showQuestionIcon && selectedQuestionIcon == null)
                {
                    selectedBlessDescText.gameObject.SetActive(true);
                    selectedBlessDescText.text = "...";
                    loc?.ApplyFontAndMaterial(selectedBlessDescText, useOutline: false);
                }
                else
                {
                    selectedBlessDescText.gameObject.SetActive(false);
                }
            }
            if (selectedProgressHeaderText != null)
            {
                selectedProgressHeaderText.text = inExpMode ? "EXP" : "";
            }
            if (selectedExpLabelPillRoot != null)
            {
                selectedExpLabelPillRoot.SetActive(inExpMode);
            }
            if (selectedUpgradeSectionHeaderText != null)
            {
                selectedUpgradeSectionHeaderText.gameObject.SetActive(inExpMode);
                if (inExpMode)
                {
                    if (isMaxLv)
                        LocalizationManager.SetText(selectedUpgradeSectionHeaderText, "ui.sanctuary.max_lv_header_fmt", $"MAX LEVEL (LV.{fishLevel})", fishLevel);
                    else
                        LocalizationManager.SetText(selectedUpgradeSectionHeaderText, "ui.sanctuary.upgrade_header_fmt", $"UPGRADE BONUS (LV.{fishLevel} → LV.{fishLevel + 1})", fishLevel, fishLevel + 1);
                    selectedUpgradeSectionHeaderText.color = new Color32(255, 225, 77, 255);
                }
            }
            if (selectedUpgradeBonusGroup != null)
            {
                selectedUpgradeBonusGroup.SetActive(inExpMode);
                if (inExpMode && feedSvc != null)
                {
                    var auraSub = selectedUpgradeBonusGroup.transform.Find("AuraSub")?.GetComponent<TMP_Text>();
                    LocalizationManager.SetText(auraSub, "ui.sanctuary.visual_glow", "Visual Glow");
                    if (selectedUpgradeAuraLabel != null)
                    {
                        var auraPreviewStyle = KoiLevelTierVisuals.GetStyle(isMaxLv ? fishLevel : fishLevel + 1, feedSvc.Config, isMaxLv);
                        if (isMaxLv)
                            LocalizationManager.SetText(selectedUpgradeAuraLabel, "ui.sanctuary.aura_max_fmt", $"Lv.{fishLevel} MAX", fishLevel);
                        else
                            LocalizationManager.SetText(selectedUpgradeAuraLabel, "ui.sanctuary.aura_lv_fmt", $"Lv.{fishLevel + 1} Aura", fishLevel + 1);
                        selectedUpgradeAuraLabel.color = auraPreviewStyle.tierColor;
                    }
                    if (selectedUpgradeBonusDeltaText != null)
                    {
                        int curPct = feedSvc.GetFishGemBonusPercent(def.id);
                        int nextPct = feedSvc.GetNextLevelGemBonusPercent(def.id);
                        if (isMaxLv)
                            LocalizationManager.SetText(selectedUpgradeBonusDeltaText, "ui.fish_collection.gem_bonus_fmt", $"+{curPct}% Gems", curPct);
                        else
                            LocalizationManager.SetText(selectedUpgradeBonusDeltaText, "ui.sanctuary.bonus_delta_fmt", $"+{curPct}% → +{nextPct}% Gems", curPct, nextPct);
                    }
                }
            }
            var rewardsBox = selectedRewardsBoxRoot != null
                ? selectedRewardsBoxRoot
                : (selectedRewardsHeaderText != null ? selectedRewardsHeaderText.transform.parent?.gameObject : null);
            if (rewardsBox != null && rewardsBox != selectedUpgradeBonusGroup)
            {
                rewardsBox.SetActive(!inExpMode);
            }
            if (selectedRewardsHeaderText != null)
            {
                selectedRewardsHeaderText.gameObject.SetActive(!inExpMode);
                if (!inExpMode)
                {
                    selectedRewardsHeaderText.text = loc != null ? loc.GetWithFallback("ui.sanctuary.rewards", "REWARDS") : "REWARDS";
                    loc?.ApplyFontAndMaterial(selectedRewardsHeaderText);
                }
            }

            _selectedTierStyle = KoiLevelTierVisuals.GetStyle(inExpMode ? fishLevel : 1, feedSvc?.Config, inExpMode && isMaxLv);
            if (_selectedAuraRingImg == null && selectedAuraRoot != null)
            {
                var ringTr = selectedAuraRoot.transform.Find("Ring");
                if (ringTr != null)
                {
                    _selectedAuraRingRt = ringTr as RectTransform;
                    _selectedAuraRingImg = ringTr.GetComponent<Image>();
                }
            }

            if (selectedPuzzleRoot != null && selectedLockedRoot != null)
            {
                bool showLocked = !unlocked;
                bool showPuzzle = !isRainbow && unlocked && !grafted;
                bool showAwakened = !showPuzzle && !showLocked;

                selectedPuzzleRoot.SetActive(showPuzzle);
                selectedLockedRoot.SetActive(showLocked);
                if (selectedAuraRoot != null) selectedAuraRoot.SetActive(showAwakened);
                if (selectedAuraGlow != null)
                {
                    Color glowCol = isRainbow
                        ? new Color(0.84f, 0.40f, 1f, 0.55f)
                        : ((inExpMode && fishLevel >= 2) ? _selectedTierStyle.tierColor : primaryTint);
                    glowCol.a = isRainbow ? 0.55f : _selectedTierStyle.auraAlpha;
                    selectedAuraGlow.color = glowCol;
                }
                if (_selectedAuraRingImg != null)
                {
                    Color ringCol = isRainbow
                        ? new Color(0.84f, 0.40f, 1f, 0.72f)
                        : ((inExpMode && fishLevel >= 2) ? _selectedTierStyle.tierColor : Color.white);
                    ringCol.a = _selectedTierStyle.ringAlpha;
                    _selectedAuraRingImg.color = ringCol;
                }
                _selectedHasLivingAura = showAwakened && (inExpMode || isRainbow);
                UpdateSelectedPedestalFraming(showAwakened && inExpMode && !isRainbow, _selectedTierStyle);
                ApplyShardKoiVisual(selectedShardKoiImage, def, cfg);
                if (selectedFishVisual != null)
                {
                    if (showAwakened)
                    {
                        selectedFishVisual.IsAnimated = unlocked;
                        selectedFishVisual.RotationAngle = SelectedFishUprightAngle;
                        selectedFishVisual.Setup(def, cfg.palette, false, cfg.fishCollection.defaultFishSprite, cfg.fishCollection.swimFrames);
                        if (inExpMode)
                            selectedFishVisual.ApplyLevelTier(fishLevel, feedSvc.Config, isMaxLv);
                        else
                            selectedFishVisual.ResetLevelTier();

                        if (!_isPlayingUpgradeCelebration)
                        {
                            float targetScale = inExpMode ? _selectedTierStyle.pedestalScale : 1f;
                            selectedFishVisual.transform.localScale = Vector3.one * targetScale;
                            selectedFishVisual.transform.localRotation = Quaternion.Euler(0f, 0f, SelectedFishUprightAngle);
                        }
                    }
                    else
                    {
                        selectedFishVisual.ResetLevelTier();
                        selectedFishVisual.gameObject.SetActive(false);
                    }
                }
            }
            else if (selectedFishVisual != null)
            {
                UpdateSelectedPedestalFraming(inExpMode && !isRainbow, _selectedTierStyle);
                selectedFishVisual.IsAnimated = unlocked;
                selectedFishVisual.RotationAngle = SelectedFishUprightAngle;
                selectedFishVisual.Setup(def, cfg.palette, !unlocked, cfg.fishCollection.defaultFishSprite, cfg.fishCollection.swimFrames);
                if (inExpMode) selectedFishVisual.ApplyLevelTier(fishLevel, feedSvc.Config, isMaxLv);
                else selectedFishVisual.ResetLevelTier();
                selectedFishVisual.transform.localRotation = Quaternion.Euler(0f, 0f, SelectedFishUprightAngle);
                _selectedHasLivingAura = inExpMode || isRainbow;
            }

            Transform pedestalParent = selectedFishVisual != null ? selectedFishVisual.transform.parent : null;
            var selectedMagicDust = pedestalParent != null ? pedestalParent.Find("MagicDust")?.gameObject : null;
            if (selectedMagicDust != null)
            {
                bool showDust = (isRainbow && unlocked) || (inExpMode && (isMaxLv || fishLevel >= 4));
                selectedMagicDust.SetActive(showDust);
            }

            if (selectedShardFill != null)
            {
                if (inExpMode)
                {
                    selectedShardFill.fillAmount = isMaxLv ? 1f : (fishExpReq > 0 ? Mathf.Clamp01((float)fishExp / fishExpReq) : 1f);
                    if (progressFillOrangeSprite != null && progressFillCyanSprite != null)
                        selectedShardFill.sprite = (expUpgradeReady || isMaxLv) ? progressFillOrangeSprite : progressFillCyanSprite;
                }
                else
                {
                    selectedShardFill.fillAmount = isRainbow ? (unlocked ? 1f : 0f) : (float)step / FishCollectionService.MaxBlessingSteps;
                    if (progressFillOrangeSprite != null && progressFillCyanSprite != null)
                        selectedShardFill.sprite = (isRainbow && unlocked) || step >= 2 ? progressFillOrangeSprite : progressFillCyanSprite;
                }
            }
            if (selectedShardText != null)
            {
                if (inExpMode)
                {
                    selectedShardText.text = isMaxLv ? "MAX" : $"{fishExp}/{fishExpReq}";
                }
                else
                {
                    selectedShardText.text = isRainbow
                        ? (unlocked
                            ? (loc != null ? loc.GetWithFallback("ui.common.active", "ACTIVE") : "ACTIVE")
                            : (loc != null ? loc.GetWithFallback("ui.common.locked", "LOCKED") : "LOCKED"))
                        : $"{step}/{FishCollectionService.MaxBlessingSteps}";
                }
                loc?.ApplyFontAndMaterial(selectedShardText);
            }

            if (selectedRewardGemText != null)
            {
                selectedRewardGemText.text = loc != null
                    ? loc.GetWithFallback("ui.sanctuary.reward_gems_fmt", $"+{def.rewardGems} Gems", def.rewardGems)
                    : $"+{def.rewardGems} Gems";
                loc?.ApplyFontAndMaterial(selectedRewardGemText);
            }
            if (selectedRewardStatusText != null)
            {
                selectedRewardStatusText.text = claimed
                    ? (loc != null ? loc.GetWithFallback("ui.sanctuary.status_claimed", "Claimed") : "Claimed")
                    : (unlocked
                        ? (loc != null ? loc.GetWithFallback("ui.sanctuary.status_unlock", "Unlock") : "Unlock")
                        : (isRainbow
                            ? (loc != null ? loc.GetWithFallback("ui.spin.title", "Lucky Spin") : "Lucky Spin")
                            : (loc != null ? loc.GetWithFallback("ui.common.lv_short", $"Lv.{def.unlockLevel}", def.unlockLevel) : $"Lv.{def.unlockLevel}")));
                loc?.ApplyFontAndMaterial(selectedRewardStatusText);
            }

            if (selectedPassiveBonusText != null)
            {
                if (isRainbow)
                {
                    string rem = svc.FormatRareFishRemainingTime();
                    selectedPassiveBonusText.text = unlocked
                        ? (loc != null ? loc.GetWithFallback("ui.sanctuary.pond_plus1_time", $"Pond +1 ({rem})", rem) : $"Pond +1 ({rem})")
                        : (loc != null ? loc.GetWithFallback("ui.sanctuary.pond_plus1_spin", "Pond +1 Slot (Lucky Spin)") : "Pond +1 Slot (Lucky Spin)");
                }
                else
                {
                    int pct = svc.GetSingleFishGemBonusPercent(def.id);
                    selectedPassiveBonusText.text = loc != null
                        ? loc.GetWithFallback("ui.sanctuary.gems_on_win_fmt", $"+{pct}% Gems on Win", pct)
                        : $"+{pct}% Gems on Win";
                }
                loc?.ApplyFontAndMaterial(selectedPassiveBonusText);
            }

            if (blessButton != null)
            {
                bool showBlessOrFeed = !canClaim;
                blessButton.gameObject.SetActive(showBlessOrFeed);
                if (showBlessOrFeed)
                {
                    var blessImg = blessButtonBg != null ? blessButtonBg : blessButton.GetComponent<Image>();
                    var costPillObj = blessButton.transform.Find("CostPill")?.gameObject;
                    var costGemIcon = blessButton.transform.Find("CostPill/GemIcon")?.gameObject;
                    if (costPillObj != null) costPillObj.SetActive(!inExpMode || !expUpgradeReady);
                    if (costGemIcon != null) costGemIcon.SetActive(!inExpMode);
                    if (blessButtonLabel != null)
                    {
                        var lRt = blessButtonLabel.rectTransform;
                        lRt.anchoredPosition = (inExpMode && expUpgradeReady) ? Vector2.zero : new Vector2(0f, 10f);
                    }
                    if (blessCostText != null)
                    {
                        blessCostText.rectTransform.anchoredPosition = new Vector2(inExpMode ? 0f : 22f, 0f);
                        blessCostText.rectTransform.sizeDelta = new Vector2(inExpMode ? 128f : 68f, 38f);
                        blessCostText.enableAutoSizing = true;
                        blessCostText.fontSizeMin = 16f;
                        blessCostText.fontSizeMax = 28f;
                    }

                    if (inExpMode)
                    {
                        if (expUpgradeReady)
                        {
                            blessButton.interactable = true;
                            if (blessImg != null) SetSlicedSpriteFit(blessImg, btnSummonLargeSprite != null ? btnSummonLargeSprite : btnGreenSprite);
                            if (blessCostText != null) blessCostText.text = $"Lv.{fishLevel} → Lv.{fishLevel + 1}";
                            LocalizationManager.SetText(blessButtonLabel, "ui.sanctuary.upgrade_upper", "UPGRADE");
                        }
                        else if (isMaxLv)
                        {
                            blessButton.interactable = false;
                            if (blessImg != null) SetSlicedSpriteFit(blessImg, btnDisabledSprite != null ? btnDisabledSprite : btnBlueSprite);
                            LocalizationManager.SetText(blessCostText, "ui.sanctuary.max_level_upper", "MAX LEVEL");
                            LocalizationManager.SetText(blessButtonLabel, "ui.sanctuary.maxed_upper", "MAXED");
                        }
                        else
                        {
                            blessButton.interactable = true;
                            if (blessImg != null) SetSlicedSpriteFit(blessImg, btnBlessLargeSprite);
                            if (blessCostText != null) blessCostText.text = $"{fishExp}/{fishExpReq} EXP";
                            LocalizationManager.SetText(blessButtonLabel, "ui.sanctuary.feed_upper", "FEED");
                        }
                        loc?.ApplyFontAndMaterial(blessCostText);
                        loc?.ApplyFontAndMaterial(blessButtonLabel);
                    }
                    else
                    {
                        bool canBless = svc.CanGraft(def.id);
                        blessButton.interactable = canBless;
                        if (blessImg != null && btnBlessLargeSprite != null) SetSlicedSpriteFit(blessImg, btnBlessLargeSprite);
                        if (blessCostText != null)
                        {
                            blessCostText.text = canBless
                                ? $"{svc.GetStepCostGems(def.id)}"
                                : (grafted ? (loc != null ? loc.GetWithFallback("ui.common.max", "MAX") : "MAX") : "---");
                            loc?.ApplyFontAndMaterial(blessCostText);
                        }
                        if (blessButtonLabel != null)
                        {
                            blessButtonLabel.text = grafted
                                ? (loc != null ? loc.GetWithFallback("ui.sanctuary.blessed", "BLESSED") : "BLESSED")
                                : (loc != null ? loc.GetWithFallback("ui.sanctuary.bless", "BLESS") : "BLESS");
                            loc?.ApplyFontAndMaterial(blessButtonLabel);
                        }
                    }
                }
            }

            if (summonRecallButton != null)
            {
                CaptureSummonBtnDefaultLayout();
                if (summonRecallButton.transform is RectTransform sumRt && _summonBtnLayoutCaptured)
                {
                    if (canClaim)
                    {
                        sumRt.anchorMin = new Vector2(0f, _summonBtnDefaultAnchorMin.y);
                        sumRt.anchorMax = new Vector2(1f, _summonBtnDefaultAnchorMax.y);
                        sumRt.offsetMin = new Vector2(_blessBtnLeftOffset, _summonBtnDefaultOffsetMin.y);
                        sumRt.offsetMax = _summonBtnDefaultOffsetMax;
                    }
                    else
                    {
                        sumRt.anchorMin = _summonBtnDefaultAnchorMin;
                        sumRt.anchorMax = _summonBtnDefaultAnchorMax;
                        sumRt.offsetMin = _summonBtnDefaultOffsetMin;
                        sumRt.offsetMax = _summonBtnDefaultOffsetMax;
                    }
                }

                Sprite disSpr = btnDisabledSprite != null ? btnDisabledSprite : btnBlueSprite;
                Sprite sumSpr = btnSummonLargeSprite != null ? btnSummonLargeSprite : btnGreenSprite;
                Sprite recSpr = btnRecallLargeSprite != null ? btnRecallLargeSprite : btnBlueSprite;
                var infoTheme = GetActiveV4Theme();
                Color disTxtCol = btnDisabledSprite != null
                    ? ((infoTheme != null && infoTheme.isV4Theme && !infoTheme.isDefaultTheme)
                        ? infoTheme.v4DisabledTextColor
                        : new Color(0.604f, 0.722f, 0.851f, 1f))
                    : Color.white;

                var hlg = summonRecallButton.GetComponent<HorizontalLayoutGroup>();
                bool useLayoutGroup = hlg != null && hlg.enabled;
                bool isPurpleGlossy = false;
                Vector2 fallbackLabelPos = Vector2.zero;

                if (isRainbow && !unlocked)
                {
                    summonRecallButton.interactable = true;
                    if (summonLockIcon != null) summonLockIcon.SetActive(false);
                    isPurpleGlossy = true;
                    fallbackLabelPos = new Vector2(0f, 6f);
                    SetSlicedSpriteFit(summonRecallBg, btnPurpleSprite);
                    if (summonRecallLabel != null)
                    {
                        summonRecallLabel.text = loc != null ? loc.GetWithFallback("ui.spin.title", "LUCKY SPIN") : "LUCKY SPIN";
                        summonRecallLabel.color = Color.white;
                        loc?.ApplyFontAndMaterial(summonRecallLabel);
                    }
                }
                else if (!unlocked || !grafted)
                {
                    summonRecallButton.interactable = false;
                    fallbackLabelPos = new Vector2(26f, 0f);
                    if (summonLockIcon != null) summonLockIcon.SetActive(true);
                    SetSlicedSpriteFit(summonRecallBg, disSpr);
                    if (summonRecallLabel != null)
                    {
                        summonRecallLabel.text = loc != null ? loc.GetWithFallback("ui.sanctuary.summon_upper", "SUMMON") : "SUMMON";
                        summonRecallLabel.color = disTxtCol;
                        loc?.ApplyFontAndMaterial(summonRecallLabel);
                    }
                }
                else if (!claimed)
                {
                    summonRecallButton.interactable = true;
                    if (summonLockIcon != null) summonLockIcon.SetActive(false);
                    SetSlicedSpriteFit(summonRecallBg, sumSpr);
                    if (summonRecallLabel != null)
                    {
                        summonRecallLabel.text = loc != null ? loc.GetWithFallback("ui.common.claim_upper", "CLAIM") : "CLAIM";
                        summonRecallLabel.color = Color.white;
                        loc?.ApplyFontAndMaterial(summonRecallLabel);
                    }
                }
                else if (summoned)
                {
                    summonRecallButton.interactable = true;
                    if (summonLockIcon != null) summonLockIcon.SetActive(false);
                    SetSlicedSpriteFit(summonRecallBg, recSpr);
                    if (summonRecallLabel != null)
                    {
                        summonRecallLabel.text = loc != null ? loc.GetWithFallback("ui.sanctuary.recall_upper", "RECALL") : "RECALL";
                        summonRecallLabel.color = Color.white;
                        loc?.ApplyFontAndMaterial(summonRecallLabel);
                    }
                }
                else
                {
                    summonRecallButton.interactable = true;
                    if (summonLockIcon != null) summonLockIcon.SetActive(false);
                    SetSlicedSpriteFit(summonRecallBg, sumSpr);
                    if (summonRecallLabel != null)
                    {
                        summonRecallLabel.text = loc != null ? loc.GetWithFallback("ui.sanctuary.summon_upper", "SUMMON") : "SUMMON";
                        summonRecallLabel.color = Color.white;
                        loc?.ApplyFontAndMaterial(summonRecallLabel);
                    }
                }

                bool showClaimGems = canClaim && def.rewardGems > 0;
                if (showClaimGems)
                {
                    EnsureClaimGemPill();
                    if (_claimGemPillRoot != null)
                    {
                        if (_claimGemPillBg != null && blessButton != null)
                        {
                            var srcPill = blessButton.transform.Find("CostPill")?.GetComponent<Image>();
                            if (srcPill != null)
                            {
                                _claimGemPillBg.color = srcPill.color;
                                if (srcPill.sprite != null)
                                {
                                    _claimGemPillBg.sprite = srcPill.sprite;
                                    _claimGemPillBg.type = srcPill.type;
                                    _claimGemPillBg.pixelsPerUnitMultiplier = srcPill.pixelsPerUnitMultiplier;
                                }
                            }
                        }
                        if (_claimGemPillIcon != null && _claimGemPillIcon.sprite == null && blessButton != null)
                        {
                            var srcGem = blessButton.transform.Find("CostPill/GemIcon")?.GetComponent<Image>();
                            if (srcGem != null) _claimGemPillIcon.sprite = srcGem.sprite;
                        }
                        _claimGemPillRoot.SetActive(true);
                        if (_claimGemPillText != null)
                        {
                            _claimGemPillText.text = $"+{def.rewardGems}";
                            loc?.ApplyFontAndMaterial(_claimGemPillText);
                            _claimGemPillText.ForceMeshUpdate(true, true);
                        }
                        if (_claimGemPillRoot.transform is RectTransform pillRt)
                            LayoutRebuilder.ForceRebuildLayoutImmediate(pillRt);
                    }
                }
                else if (_claimGemPillRoot != null)
                {
                    _claimGemPillRoot.SetActive(false);
                }

                if (useLayoutGroup)
                {
                    hlg.padding.bottom = showClaimGems ? 40 : (isPurpleGlossy ? 12 : 0);
                    if (summonRecallButton.transform is RectTransform summonBtnRt)
                        LayoutRebuilder.ForceRebuildLayoutImmediate(summonBtnRt);
                }
                else if (summonRecallLabel != null)
                {
                    summonRecallLabel.rectTransform.anchoredPosition = showClaimGems ? new Vector2(0f, 20f) : fallbackLabelPos;
                }

                SetClaimWiggleActive(canClaim);
            }
            else
            {
                SetClaimWiggleActive(false);
            }
        }

        private void CaptureSummonBtnDefaultLayout()
        {
            if (_summonBtnLayoutCaptured || summonRecallButton == null) return;
            if (summonRecallButton.transform is RectTransform rt)
            {
                _summonBtnDefaultAnchorMin = rt.anchorMin;
                _summonBtnDefaultAnchorMax = rt.anchorMax;
                _summonBtnDefaultOffsetMin = rt.offsetMin;
                _summonBtnDefaultOffsetMax = rt.offsetMax;
                if (blessButton != null && blessButton.transform is RectTransform blessRt)
                    _blessBtnLeftOffset = blessRt.offsetMin.x;
                _summonBtnLayoutCaptured = true;
            }
        }

        private void EnsureClaimGemPill()
        {
            if (_claimGemPillRoot != null || summonRecallButton == null) return;

            var existing = summonRecallButton.transform.Find("ClaimGemPill");
            if (existing != null)
            {
                _claimGemPillRoot = existing.gameObject;
                _claimGemPillBg = existing.GetComponent<Image>();
                _claimGemPillIcon = existing.Find("GemIcon")?.GetComponent<Image>();
                _claimGemPillText = existing.Find("Amount")?.GetComponent<TMP_Text>();
                return;
            }

            var go = new GameObject("ClaimGemPill", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.layer = summonRecallButton.gameObject.layer;
            go.transform.SetParent(summonRecallButton.transform, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -20f);
            rt.sizeDelta = new Vector2(160f, 38f);

            var le = go.GetComponent<LayoutElement>();
            le.ignoreLayout = true;

            var pillImg = go.GetComponent<Image>();
            pillImg.raycastTarget = false;
            var srcPill = blessButton != null ? blessButton.transform.Find("CostPill")?.GetComponent<Image>() : null;
            if (srcPill != null && srcPill.sprite != null)
            {
                pillImg.sprite = srcPill.sprite;
                pillImg.type = srcPill.type;
                pillImg.pixelsPerUnitMultiplier = srcPill.pixelsPerUnitMultiplier;
                pillImg.color = srcPill.color;
            }
            else
            {
                pillImg.color = new Color(0.04f, 0.16f, 0.28f, 0.65f);
            }

            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 0, 0);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var iconGo = new GameObject("GemIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconGo.layer = go.layer;
            iconGo.transform.SetParent(rt, false);
            var iconRt = (RectTransform)iconGo.transform;
            iconRt.sizeDelta = new Vector2(26f, 30f);
            var iconLe = iconGo.GetComponent<LayoutElement>();
            iconLe.minWidth = 26f;
            iconLe.preferredWidth = 26f;
            iconLe.minHeight = 30f;
            iconLe.preferredHeight = 30f;
            var iconImg = iconGo.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.color = Color.white;
            Sprite gemSpr = blessButton != null ? blessButton.transform.Find("CostPill/GemIcon")?.GetComponent<Image>()?.sprite : null;
            if (gemSpr == null && selectedRewardGemText != null && selectedRewardGemText.transform.parent != null)
                gemSpr = selectedRewardGemText.transform.parent.Find("Gem")?.GetComponent<Image>()?.sprite;
            iconImg.sprite = gemSpr;

            var amtGo = new GameObject("Amount", typeof(RectTransform), typeof(TextMeshProUGUI));
            amtGo.layer = go.layer;
            amtGo.transform.SetParent(rt, false);
            var amtRt = (RectTransform)amtGo.transform;
            amtRt.sizeDelta = new Vector2(80f, 34f);
            var amtTxt = amtGo.GetComponent<TextMeshProUGUI>();
            CopyFontAndMaterial(amtTxt, blessCostText != null ? blessCostText : summonRecallLabel);
            amtTxt.fontSize = 26f;
            amtTxt.fontStyle = FontStyles.Bold;
            amtTxt.color = new Color32(255, 232, 120, 255);
            amtTxt.alignment = TextAlignmentOptions.Center;
            amtTxt.textWrappingMode = TextWrappingModes.NoWrap;
            amtTxt.raycastTarget = false;

            _claimGemPillRoot = go;
            _claimGemPillBg = pillImg;
            _claimGemPillIcon = iconImg;
            _claimGemPillText = amtTxt;
            go.SetActive(false);
        }

        private void SetClaimWiggleActive(bool active)
        {
            if (_claimWiggleActive == active)
            {
                if (!active) ResetClaimButtonTransform();
                return;
            }

            _claimWiggleActive = active;
            if (active)
            {
                _claimWiggleTime = 0f;
            }
            else
            {
                ResetClaimButtonTransform();
            }
        }

        private void ResetClaimButtonTransform()
        {
            if (summonRecallButton != null && summonRecallButton.transform is RectTransform rt)
            {
                rt.localRotation = Quaternion.identity;
                if (!DOTween.IsTweening(rt))
                    rt.localScale = Vector3.one;
            }
            for (int i = 0; i < _claimableCardPills.Count; i++)
            {
                var pillRt = _claimableCardPills[i];
                if (pillRt != null) pillRt.localRotation = Quaternion.identity;
            }
        }

        private void UpdateClaimWiggle(float dt)
        {
            bool hasBtn = _claimWiggleActive && summonRecallButton != null && summonRecallButton.gameObject.activeInHierarchy && !_isPlayingUpgradeCelebration;
            bool hasCardPills = _claimableCardPills.Count > 0 && !_isPlayingUpgradeCelebration;
            if (!hasBtn && !hasCardPills) return;

            _claimWiggleTime += dt;
            const float cycleDuration = 1.45f;
            const float wiggleDuration = 0.70f;
            float t = _claimWiggleTime % cycleDuration;

            if (t < wiggleDuration)
            {
                float u = t / wiggleDuration;
                float env = Mathf.Sin(u * Mathf.PI);
                float wave = Mathf.Sin(u * Mathf.PI * 4f) * env;

                if (hasBtn && summonRecallButton.transform is RectTransform rt)
                {
                    rt.localRotation = Quaternion.Euler(0f, 0f, wave * 2.2f);
                    if (!DOTween.IsTweening(rt))
                    {
                        float scale = 1f + 0.035f * env;
                        rt.localScale = new Vector3(scale, scale, 1f);
                    }
                }

                if (hasCardPills)
                {
                    Quaternion cardRot = Quaternion.Euler(0f, 0f, wave * 3.0f);
                    for (int i = 0; i < _claimableCardPills.Count; i++)
                    {
                        var pillRt = _claimableCardPills[i];
                        if (pillRt != null && pillRt.gameObject.activeInHierarchy)
                            pillRt.localRotation = cardRot;
                    }
                }
            }
            else
            {
                if (hasBtn && summonRecallButton.transform is RectTransform rt)
                {
                    rt.localRotation = Quaternion.identity;
                    if (!DOTween.IsTweening(rt))
                        rt.localScale = Vector3.one;
                }

                if (hasCardPills)
                {
                    for (int i = 0; i < _claimableCardPills.Count; i++)
                    {
                        var pillRt = _claimableCardPills[i];
                        if (pillRt != null && pillRt.gameObject.activeInHierarchy)
                            pillRt.localRotation = Quaternion.identity;
                    }
                }
            }
        }

        private static void SetSlicedSpriteFit(Image img, Sprite sprite)
        {
            if (img == null || sprite == null) return;
            img.sprite = sprite;
            if (sprite.border == Vector4.zero)
            {
                img.type = Image.Type.Simple;
                img.pixelsPerUnitMultiplier = 1f;
                return;
            }

            img.type = Image.Type.Sliced;
            var rt = img.rectTransform;
            float w = rt.rect.width > 1f ? rt.rect.width : rt.sizeDelta.x;
            float h = rt.rect.height > 1f ? rt.rect.height : rt.sizeDelta.y;
            if (h > 1f)
            {
                float mult = sprite.rect.height / h;
                float hBorder = sprite.border.x + sprite.border.z;
                if (w > 1f && hBorder > 0f)
                    mult = Mathf.Max(mult, hBorder / (w * 0.92f));
                img.pixelsPerUnitMultiplier = Mathf.Clamp(mult, 0.5f, 5f);
            }
        }

        private void OnGemPlusClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            GetComponentInParent<HomeScreen>(true)?.SwitchTab("Shop");
        }

        private void OnBlessClicked()
        {
            var svc = Services.Get<FishCollectionService>();
            if (svc == null || _selectedFishId < 0) return;

            var feedSvc = Services.Get<KoiFeedService>();
            if (svc.IsGrafted(_selectedFishId) && feedSvc != null && feedSvc.IsFishEligibleForExp(_selectedFishId))
            {
                if (feedSvc.IsFishReadyToUpgrade(_selectedFishId))
                {
                    int targetFishId = _selectedFishId;
                    bool upgraded = false;
                    _suppressNextCollectionRefresh = true;
                    try
                    {
                        upgraded = feedSvc.TryUpgradeFish(targetFishId);
                    }
                    finally
                    {
                        _suppressNextCollectionRefresh = false;
                    }

                    if (upgraded)
                    {
                        int newLv = feedSvc.GetFishLevel(targetFishId);
                        bool isMax = feedSvc.IsFishMaxLevel(targetFishId);
                        int newBonusPct = feedSvc.GetFishGemBonusPercent(targetFishId);
                        PlayFishUpgradeCelebration(targetFishId, newLv, isMax, newBonusPct, feedSvc.Config);
                    }
                    return;
                }
                if (!feedSvc.IsFishMaxLevel(_selectedFishId))
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                    GetComponentInParent<HomeScreen>(true)?.OpenHomeFeedMode();
                    return;
                }
            }

            if (!svc.CanGraft(_selectedFishId))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                return;
            }

            int cost = svc.GetStepCostGems(_selectedFishId);
            var eco = Services.Get<EconomyService>();
            if (eco != null && eco.Gems < cost)
            {
                Toast.Show("ui.hud.not_enough_gems");
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                return;
            }

            if (svc.TryGraft(_selectedFishId, out bool completed))
            {
                Services.Get<IFeedbackService>()?.Play(completed ? FeedbackId.SFX_META_REWARD_POPUP : FeedbackId.UI_BTN_TAP);
                Refresh();
                PlayBlessStepFeedback(svc.GetBlessingStep(_selectedFishId), completed);
            }
        }

        private void CancelActiveUpgradeFx()
        {
            _upgradeFxSeq?.Kill();
            _upgradeFxSeq = null;
            _blessingDecayTween?.Kill();
            _blessingDecayTween = null;
            _pedestalShakeTween?.Kill();
            _pedestalShakeTween = null;
            _isPlayingUpgradeCelebration = false;

            if (selectedFishVisual != null)
            {
                selectedFishVisual.transform.DOKill();
                selectedFishVisual.SetBlessingEffect(0f, 0f);
                selectedFishVisual.SetBlessingColor(new Color(1f, 0.88f, 0.32f, 1f));
                selectedFishVisual.RotationAngle = SelectedFishUprightAngle;
                selectedFishVisual.transform.localRotation = Quaternion.Euler(0f, 0f, SelectedFishUprightAngle);
            }
            if (selectedAuraRoot != null)
            {
                selectedAuraRoot.transform.DOKill();
                selectedAuraRoot.transform.localScale = Vector3.one;
            }
            var pedestalRt = selectedFishVisual != null ? selectedFishVisual.transform.parent as RectTransform : null;
            if (pedestalRt != null)
            {
                pedestalRt.DOKill();
                if (_pedestalBaseCaptured) pedestalRt.anchoredPosition = _pedestalBasePos;
            }

            for (int i = _activeFxObjects.Count - 1; i >= 0; i--)
            {
                if (_activeFxObjects[i] != null) Destroy(_activeFxObjects[i]);
            }
            _activeFxObjects.Clear();
        }

        private GameObject TrackTempFx(GameObject go)
        {
            if (go != null) _activeFxObjects.Add(go);
            return go;
        }

        private void ReleaseTempFx(GameObject go)
        {
            _activeFxObjects.Remove(go);
            if (go != null) Destroy(go);
        }

        private void PlayFishUpgradeCelebration(int fishId, int newLevel, bool isMaxLevel, int newBonusPct, KoiFoodConfig foodConfig)
        {
            CancelActiveUpgradeFx();
            _isPlayingUpgradeCelebration = true;

            var style = KoiLevelTierVisuals.GetStyle(newLevel, foodConfig, isMaxLevel);
            var feedback = Services.Get<IFeedbackService>();
            feedback?.Play(
                FeedbackId.SFX_COMBO_PEARL_CHARGE,
                FeedbackContext.WithStep(Mathf.Max(0, newLevel - 1), 0.94f + newLevel * 0.06f));

            RectTransform fxParent = selectedFishVisual != null ? selectedFishVisual.transform.parent as RectTransform : null;
            if (fxParent == null)
            {
                _isPlayingUpgradeCelebration = false;
                Refresh();
                return;
            }

            if (!_pedestalBaseCaptured)
            {
                _pedestalBasePos = fxParent.anchoredPosition;
                _pedestalBaseCaptured = true;
            }

            Vector2 centerPos = selectedFishVisual != null
                ? ((RectTransform)selectedFishVisual.transform).anchoredPosition
                : new Vector2(0f, 52f);

            // Phase 1 (0.00s..0.16s): Anticipation gather
            float preScale = selectedFishVisual != null ? selectedFishVisual.transform.localScale.x : 1f;
            if (selectedFishVisual != null)
            {
                selectedFishVisual.transform.DOKill();
                selectedFishVisual.SetBlessingColor(style.tierColor);
                selectedFishVisual.SetBlessingEffect(0.28f, 0f);
                selectedFishVisual.transform.DOScale(preScale * 0.84f, 0.15f).SetEase(Ease.InBack).SetUpdate(true);
            }
            if (selectedAuraRoot != null)
            {
                selectedAuraRoot.transform.DOKill();
                selectedAuraRoot.transform.DOScale(0.78f, 0.15f).SetEase(Ease.InQuad).SetUpdate(true);
            }

            int gatherCount = 6 + newLevel * 2;
            SpawnConvergingSparks(fxParent, centerPos, gatherCount, style.tierColor, style.secondaryColor, 0.16f);

            _upgradeFxSeq = DOTween.Sequence().SetUpdate(true);
            _upgradeFxSeq.AppendInterval(0.16f);
            _upgradeFxSeq.AppendCallback(() =>
            {
                // Phase 2 (0.16s): Transformation Climax Impact
                Refresh();

                if (selectedFishVisual != null)
                {
                    Transform visTr = selectedFishVisual.transform;
                    visTr.DOKill();
                    visTr.localRotation = Quaternion.Euler(0f, 0f, SelectedFishUprightAngle);
                    visTr.localScale = Vector3.one * (style.pedestalScale * 0.90f);
                    visTr.DOScale(style.pedestalScale * style.burstScalePeak, 0.20f)
                        .SetEase(Ease.OutBack)
                        .OnComplete(() =>
                        {
                            if (visTr != null)
                                visTr.DOScale(style.pedestalScale, 0.34f).SetEase(Ease.OutElastic).SetUpdate(true);
                        })
                        .SetUpdate(true);
                    visTr.DOPunchRotation(new Vector3(0f, 0f, 12f + newLevel * 2.5f), 0.44f, 6, 0.7f)
                        .SetUpdate(true)
                        .OnComplete(() => { if (visTr != null) visTr.localRotation = Quaternion.Euler(0f, 0f, SelectedFishUprightAngle); });

                    selectedFishVisual.SetBlessingColor(style.tierColor);
                    float peakInt = Mathf.Clamp01(0.55f + newLevel * 0.05f);
                    float peakFlash = Mathf.Clamp01(0.38f + newLevel * 0.08f);
                    selectedFishVisual.SetBlessingEffect(peakInt, peakFlash);

                    _blessingDecayTween?.Kill();
                    _blessingDecayTween = DOVirtual.Float(0f, 1f, 0.60f, t =>
                    {
                        if (selectedFishVisual == null) return;
                        float fl = t < 0.45f ? Mathf.Lerp(peakFlash, 0f, t / 0.45f) : 0f;
                        float inten = Mathf.Lerp(peakInt, 0f, t * t);
                        selectedFishVisual.SetBlessingEffect(inten, fl);
                    }).SetEase(Ease.OutQuad).SetUpdate(true);
                }

                if (selectedAuraRoot != null)
                {
                    selectedAuraRoot.transform.DOKill();
                    selectedAuraRoot.transform.localScale = Vector3.one * 0.86f;
                    selectedAuraRoot.transform.DOScale(1.24f + newLevel * 0.05f, 0.22f)
                        .SetEase(Ease.OutBack)
                        .OnComplete(() =>
                        {
                            if (selectedAuraRoot != null)
                                selectedAuraRoot.transform.DOScale(1f, 0.38f).SetEase(Ease.OutQuad).SetUpdate(true);
                        })
                        .SetUpdate(true);
                }

                if (style.shakeAmp > 0.1f && fxParent != null)
                {
                    fxParent.DOKill();
                    fxParent.anchoredPosition = _pedestalBasePos;
                    _pedestalShakeTween = fxParent.DOPunchAnchorPos(new Vector2(style.shakeAmp * 0.55f, style.shakeAmp), 0.28f, 10, 0.6f)
                        .SetUpdate(true)
                        .OnComplete(() => { if (fxParent != null) fxParent.anchoredPosition = _pedestalBasePos; });
                }

                int fishIdx = selectedFishVisual != null ? selectedFishVisual.transform.GetSiblingIndex() : fxParent.childCount - 1;
                if (style.showStarburstRays)
                    SpawnStarburstRays(fxParent, centerPos, fishIdx, style);

                for (int r = 0; r < style.burstRings; r++)
                {
                    Color ringCol = r == 0 ? style.tierColor : (r == 1 ? style.secondaryColor : Color.white);
                    float maxR = (210f + newLevel * 22f) * (1f + r * 0.22f);
                    SpawnShockwaveRing(fxParent, centerPos, fishIdx, ringCol, maxR, 0.48f + r * 0.10f, r * 0.09f);
                }

                SpawnRadialSparks(fxParent, centerPos, style.burstSparks, style, newLevel);
                SpawnTierUpgradeCallout(fxParent, centerPos + new Vector2(0f, 84f), style, newBonusPct);

                PunchTarget(selectedLevelBadgeRoot != null ? selectedLevelBadgeRoot.transform : null, 0.30f);
                PunchTarget(selectedUpgradeBonusDeltaText != null ? selectedUpgradeBonusDeltaText.transform : null, 0.26f);
                PunchTarget(totalBonusText != null ? totalBonusText.transform : null, 0.24f);
                if (_cardByFishId.TryGetValue(fishId, out var cardRt) && cardRt != null)
                    PunchTarget(cardRt, 0.16f);

                int slotIdx = _summonedDefs.FindIndex(d => d != null && d.id == fishId);
                if (slotIdx >= 0 && summonedSlotVisuals != null && slotIdx < summonedSlotVisuals.Length && summonedSlotVisuals[slotIdx] != null)
                    PunchTarget(summonedSlotVisuals[slotIdx].transform.parent, 0.24f);

                PlayTierUpgradeAudio(feedback, newLevel, isMaxLevel);
            });

            _upgradeFxSeq.AppendInterval(0.75f);
            _upgradeFxSeq.OnComplete(() =>
            {
                _isPlayingUpgradeCelebration = false;
                _upgradeFxSeq = null;
            });
        }

        private void PlayBlessStepFeedback(int step, bool completed)
        {
            if (selectedFishVisual == null) return;
            var fxParent = selectedFishVisual.transform.parent as RectTransform;
            if (fxParent == null) return;

            Transform targetTr = (selectedPuzzleRoot != null && selectedPuzzleRoot.activeSelf)
                ? selectedPuzzleRoot.transform
                : selectedFishVisual.transform;
            PunchTarget(targetTr, completed ? 0.26f : 0.18f);

            Vector2 centerPos = ((RectTransform)selectedFishVisual.transform).anchoredPosition;
            int fishIdx = selectedFishVisual.transform.GetSiblingIndex();
            Color goldCol = new Color(1f, 0.86f, 0.32f, 1f);
            SpawnShockwaveRing(fxParent, centerPos, fishIdx, goldCol, completed ? 245f : 175f, 0.45f, 0f);
            SpawnRadialSparks(fxParent, centerPos, completed ? 18 : 8, KoiLevelTierVisuals.GetStyle(completed ? 3 : 1), completed ? 3 : 1);

            if (completed && selectedFishVisual.gameObject.activeInHierarchy)
            {
                selectedFishVisual.SetBlessingColor(goldCol);
                selectedFishVisual.SetBlessingEffect(0.85f, 0.72f);
                _blessingDecayTween?.Kill();
                _blessingDecayTween = DOVirtual.Float(0f, 1f, 0.65f, t =>
                {
                    if (selectedFishVisual == null) return;
                    selectedFishVisual.SetBlessingEffect(Mathf.Lerp(0.85f, 0f, t), t < 0.5f ? Mathf.Lerp(0.72f, 0f, t / 0.5f) : 0f);
                }).SetUpdate(true);
            }
        }

        private static void PunchTarget(Transform target, float punch)
        {
            if (target == null) return;
            target.DOKill(true);
            target.DOPunchScale(Vector3.one * punch, 0.38f, 6, 0.6f).SetUpdate(true);
        }

        private static void PlayTierUpgradeAudio(IFeedbackService feedback, int level, bool isMax)
        {
            if (feedback == null) return;
            if (level >= 5 || isMax)
            {
                feedback.Play(FeedbackId.SFX_CORE_DRAGON_ASCEND, FeedbackContext.WithPitch(1.14f));
                feedback.Play(FeedbackId.SFX_BOOST_RAINBOW_BLESS, FeedbackContext.Default);
                EventBus<FeedbackRequestEvent>.Raise(FeedbackRequestEvent.Create(FeedbackId.SFX_RESULT_CONFETTI_BURST, 0.12f));
            }
            else if (level == 4)
            {
                feedback.Play(FeedbackId.SFX_CORE_DRAGON_ASCEND, FeedbackContext.WithPitch(1.08f));
                feedback.Play(FeedbackId.SFX_RESULT_STAR_HIT, FeedbackContext.WithStep(2));
            }
            else if (level == 3)
            {
                feedback.Play(FeedbackId.SFX_CORE_DRAGON_ASCEND, FeedbackContext.WithPitch(1.02f));
                feedback.Play(FeedbackId.SFX_RESULT_STAR_HIT, FeedbackContext.WithStep(1));
            }
            else
            {
                feedback.Play(FeedbackId.SFX_META_REWARD_POPUP, FeedbackContext.WithPitch(1.05f));
                feedback.Play(FeedbackId.SFX_RESULT_STAR_HIT, FeedbackContext.WithStep(0));
            }
        }

        private void SpawnConvergingSparks(RectTransform parent, Vector2 center, int count, Color primary, Color secondary, float duration)
        {
            Sprite spr = KoiLevelTierVisuals.GetStarSparkleSprite();
            for (int i = 0; i < count; i++)
            {
                var go = TrackTempFx(new GameObject("UpgGatherSpark", typeof(RectTransform), typeof(Image)));
                go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent, false);
                go.transform.SetAsLastSibling();

                var rt = (RectTransform)go.transform;
                float angle = (i * (360f / Mathf.Max(1, count)) + Random.Range(-14f, 14f)) * Mathf.Deg2Rad;
                float radius = Random.Range(88f, 128f);
                rt.anchoredPosition = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
                float sz = Random.Range(16f, 26f);
                rt.sizeDelta = new Vector2(sz, sz);

                var img = go.GetComponent<Image>();
                img.sprite = spr;
                img.raycastTarget = false;
                Color c = Color.Lerp(primary, secondary, Random.value * 0.5f);
                c.a = 0.95f;
                img.color = c;

                var capturedGo = go;
                DOTween.Sequence().SetUpdate(true)
                    .Append(rt.DOAnchorPos(center, duration).SetEase(Ease.InCubic))
                    .Join(rt.DOScale(0.25f, duration).SetEase(Ease.InQuad))
                    .OnComplete(() => ReleaseTempFx(capturedGo));
            }
        }

        private void SpawnShockwaveRing(RectTransform parent, Vector2 center, int siblingIdx, Color color, float maxSize, float duration, float delay)
        {
            var go = TrackTempFx(new GameObject("UpgShockwaveRing", typeof(RectTransform), typeof(Image)));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.SetSiblingIndex(Mathf.Clamp(siblingIdx, 0, parent.childCount - 1));

            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = center;
            rt.sizeDelta = new Vector2(maxSize, maxSize);
            rt.localScale = Vector3.one * 0.18f;

            var img = go.GetComponent<Image>();
            img.sprite = KoiLevelTierVisuals.GetShockwaveRingSprite();
            img.raycastTarget = false;
            img.preserveAspect = true;
            img.color = new Color(color.r, color.g, color.b, delay > 0.01f ? 0f : 0.95f);

            var capturedGo = go;
            var seq = DOTween.Sequence().SetUpdate(true);
            if (delay > 0.001f)
            {
                seq.AppendInterval(delay);
                seq.AppendCallback(() =>
                {
                    if (img != null) img.color = new Color(color.r, color.g, color.b, 0.95f);
                });
            }
            seq.Append(rt.DOScale(1f, duration).SetEase(Ease.OutCubic));
            seq.Join(img.DOFade(0f, duration).SetEase(Ease.InQuad));
            seq.OnComplete(() => ReleaseTempFx(capturedGo));
        }

        private void SpawnStarburstRays(RectTransform parent, Vector2 center, int siblingIdx, KoiLevelTierVisuals.KoiTierStyle style)
        {
            var go = TrackTempFx(new GameObject("UpgStarburstRays", typeof(RectTransform), typeof(Image)));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.SetSiblingIndex(Mathf.Clamp(siblingIdx, 0, parent.childCount - 1));

            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = center;
            float sz = style.prismatic ? 290f : 245f;
            rt.sizeDelta = new Vector2(sz, sz);
            rt.localScale = Vector3.one * 0.25f;

            var img = go.GetComponent<Image>();
            img.sprite = KoiLevelTierVisuals.GetStarburstRaysSprite();
            img.raycastTarget = false;
            img.preserveAspect = true;
            img.color = new Color(style.tierColor.r, style.tierColor.g, style.tierColor.b, 0.92f);

            var capturedGo = go;
            DOTween.Sequence().SetUpdate(true)
                .Append(rt.DOScale(1.12f, 0.26f).SetEase(Ease.OutBack))
                .Join(rt.DORotate(new Vector3(0f, 0f, -95f), 0.95f, RotateMode.FastBeyond360).SetEase(Ease.Linear))
                .Insert(0.28f, img.DOFade(0f, 0.67f).SetEase(Ease.InQuad))
                .OnComplete(() => ReleaseTempFx(capturedGo));
        }

        private void SpawnRadialSparks(RectTransform parent, Vector2 center, int count, KoiLevelTierVisuals.KoiTierStyle style, int level)
        {
            Sprite spr = KoiLevelTierVisuals.GetStarSparkleSprite();
            for (int i = 0; i < count; i++)
            {
                var go = TrackTempFx(new GameObject("UpgBurstSpark", typeof(RectTransform), typeof(Image)));
                go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent, false);
                go.transform.SetAsLastSibling();

                var rt = (RectTransform)go.transform;
                rt.anchoredPosition = center + new Vector2(Random.Range(-14f, 14f), Random.Range(-14f, 14f));
                float sz = Random.Range(14f, 26f + level * 2.5f);
                rt.sizeDelta = new Vector2(sz, sz);
                rt.localScale = Vector3.one * 0.35f;

                var img = go.GetComponent<Image>();
                img.sprite = spr;
                img.raycastTarget = false;
                Color col = (i % 3 == 0) ? Color.white : (i % 2 == 0 ? style.secondaryColor : style.tierColor);
                col.a = 1f;
                img.color = col;

                float angle = (i * (360f / Mathf.Max(1, count)) + Random.Range(-16f, 16f)) * Mathf.Deg2Rad;
                float dist = Random.Range(72f, 128f + level * 14f);
                Vector2 target = center + new Vector2(Mathf.Cos(angle) * dist, Mathf.Sin(angle) * dist + 24f);
                float dur = Random.Range(0.46f, 0.78f);

                var capturedGo = go;
                DOTween.Sequence().SetUpdate(true)
                    .Append(rt.DOAnchorPos(target, dur).SetEase(Ease.OutCubic))
                    .Join(rt.DOScale(1.15f, dur * 0.25f).SetEase(Ease.OutBack))
                    .Join(rt.DORotate(new Vector3(0f, 0f, Random.Range(-160f, 160f)), dur, RotateMode.FastBeyond360))
                    .Insert(dur * 0.42f, img.DOFade(0f, dur * 0.58f).SetEase(Ease.InQuad))
                    .OnComplete(() => ReleaseTempFx(capturedGo));
            }
        }

        private void SpawnTierUpgradeCallout(RectTransform parent, Vector2 startPos, KoiLevelTierVisuals.KoiTierStyle style, int newBonusPct)
        {
            var go = TrackTempFx(new GameObject("UpgTierCallout", typeof(RectTransform), typeof(CanvasGroup)));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.SetAsLastSibling();

            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = startPos;
            rt.sizeDelta = new Vector2(310f, 84f);
            rt.localScale = Vector3.one * 0.45f;

            var cg = go.GetComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            var titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.layer = parent.gameObject.layer;
            titleGo.transform.SetParent(rt, false);
            var titleRt = (RectTransform)titleGo.transform;
            titleRt.anchorMin = new Vector2(0f, 0.44f);
            titleRt.anchorMax = Vector2.one;
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;

            var titleTxt = titleGo.GetComponent<TextMeshProUGUI>();
            CopyFontAndMaterial(titleTxt, selectedNameText);
            titleTxt.fontSize = style.isMax ? 30f : 27f;
            titleTxt.alignment = TextAlignmentOptions.Center;
            titleTxt.textWrappingMode = TextWrappingModes.NoWrap;
            titleTxt.raycastTarget = false;
            titleTxt.color = style.badgeTextColor;
            if (style.isMax)
            {
                LocalizationManager.SetText(titleTxt, "ui.sanctuary.lvup_max_fmt", $"★ LV.{style.level} MAX! ★", style.level);
            }
            else
            {
                int tierIdx = Mathf.Clamp(style.level, 1, 5);
                string tierName = LocalizationManager.Instance != null
                    ? LocalizationManager.Instance.GetWithFallback($"ui.koi_tier.{tierIdx}", style.tierTitle)
                    : style.tierTitle;
                titleTxt.text = $"LV.{style.level} - {tierName}";
                LocalizationManager.Instance?.ApplyFontAndMaterial(titleTxt);
            }

            var subGo = new GameObject("Bonus", typeof(RectTransform), typeof(TextMeshProUGUI));
            subGo.layer = parent.gameObject.layer;
            subGo.transform.SetParent(rt, false);
            var subRt = (RectTransform)subGo.transform;
            subRt.anchorMin = Vector2.zero;
            subRt.anchorMax = new Vector2(1f, 0.46f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;

            var subTxt = subGo.GetComponent<TextMeshProUGUI>();
            CopyFontAndMaterial(subTxt, selectedNameText);
            subTxt.fontSize = 21f;
            subTxt.alignment = TextAlignmentOptions.Center;
            subTxt.textWrappingMode = TextWrappingModes.NoWrap;
            subTxt.raycastTarget = false;
            subTxt.color = new Color32(130, 255, 178, 255);
            LocalizationManager.SetText(subTxt, "ui.sanctuary.lvup_bonus_fmt", $"+{newBonusPct}% GEMS ON WIN", newBonusPct);

            var capturedGo = go;
            DOTween.Sequence().SetUpdate(true)
                .Append(rt.DOScale(1.12f, 0.18f).SetEase(Ease.OutBack))
                .Append(rt.DOScale(1.0f, 0.12f).SetEase(Ease.OutQuad))
                .Join(rt.DOAnchorPosY(startPos.y + 56f, 1.15f).SetEase(Ease.OutCubic))
                .Insert(0.75f, cg.DOFade(0f, 0.55f).SetEase(Ease.InQuad))
                .OnComplete(() => ReleaseTempFx(capturedGo));
        }

        private void EnsureSelectedPedestalFraming()
        {
            if (selectedAuraRoot == null) return;
            var auraRt = selectedAuraRoot.transform as RectTransform;
            if (auraRt == null) return;

            if (_tierBackdropRaysImg == null)
            {
                var raysTr = auraRt.Find("TierBackdropRays");
                GameObject raysGo;
                if (raysTr != null)
                {
                    raysGo = raysTr.gameObject;
                }
                else
                {
                    raysGo = new GameObject("TierBackdropRays", typeof(RectTransform), typeof(Image));
                    raysGo.layer = auraRt.gameObject.layer;
                    raysGo.transform.SetParent(auraRt, false);
                }
                raysGo.transform.SetAsFirstSibling();
                _tierBackdropRaysRt = raysGo.transform as RectTransform;
                _tierBackdropRaysRt.anchorMin = new Vector2(0.5f, 0.5f);
                _tierBackdropRaysRt.anchorMax = new Vector2(0.5f, 0.5f);
                _tierBackdropRaysRt.pivot = new Vector2(0.5f, 0.5f);
                _tierBackdropRaysRt.anchoredPosition = Vector2.zero;
                _tierBackdropRaysRt.sizeDelta = new Vector2(236f, 236f);

                _tierBackdropRaysImg = raysGo.GetComponent<Image>();
                _tierBackdropRaysImg.sprite = KoiLevelTierVisuals.GetStarburstRaysSprite();
                _tierBackdropRaysImg.raycastTarget = false;
                _tierBackdropRaysImg.preserveAspect = true;
            }

            if (_tierInnerHaloImg == null)
            {
                var haloTr = auraRt.Find("TierInnerHalo");
                GameObject haloGo;
                if (haloTr != null)
                {
                    haloGo = haloTr.gameObject;
                }
                else
                {
                    haloGo = new GameObject("TierInnerHalo", typeof(RectTransform), typeof(Image));
                    haloGo.layer = auraRt.gameObject.layer;
                    haloGo.transform.SetParent(auraRt, false);
                }
                _tierInnerHaloRt = haloGo.transform as RectTransform;
                _tierInnerHaloRt.anchorMin = new Vector2(0.5f, 0.5f);
                _tierInnerHaloRt.anchorMax = new Vector2(0.5f, 0.5f);
                _tierInnerHaloRt.pivot = new Vector2(0.5f, 0.5f);
                _tierInnerHaloRt.anchoredPosition = Vector2.zero;
                _tierInnerHaloRt.sizeDelta = new Vector2(148f, 148f);

                _tierInnerHaloImg = haloGo.GetComponent<Image>();
                _tierInnerHaloImg.sprite = KoiLevelTierVisuals.GetShockwaveRingSprite();
                _tierInnerHaloImg.raycastTarget = false;
                _tierInnerHaloImg.preserveAspect = true;
            }

            if (_tierOrbitMoteRts.Count == 0)
            {
                var motesTr = auraRt.Find("TierOrbitMotes");
                RectTransform motesContainer;
                if (motesTr != null)
                {
                    motesContainer = motesTr as RectTransform;
                }
                else
                {
                    var motesGo = new GameObject("TierOrbitMotes", typeof(RectTransform));
                    motesGo.layer = auraRt.gameObject.layer;
                    motesGo.transform.SetParent(auraRt, false);
                    motesContainer = motesGo.transform as RectTransform;
                }
                motesContainer.anchorMin = new Vector2(0.5f, 0.5f);
                motesContainer.anchorMax = new Vector2(0.5f, 0.5f);
                motesContainer.pivot = new Vector2(0.5f, 0.5f);
                motesContainer.anchoredPosition = Vector2.zero;
                motesContainer.sizeDelta = new Vector2(200f, 200f);

                Sprite starSpr = KoiLevelTierVisuals.GetStarSparkleSprite();
                const int maxMotes = 5;
                for (int i = 0; i < maxMotes; i++)
                {
                    var mTr = motesContainer.Find($"Mote_{i}");
                    GameObject mGo;
                    if (mTr != null)
                    {
                        mGo = mTr.gameObject;
                    }
                    else
                    {
                        mGo = new GameObject($"Mote_{i}", typeof(RectTransform), typeof(Image));
                        mGo.layer = auraRt.gameObject.layer;
                        mGo.transform.SetParent(motesContainer, false);
                    }
                    var mRt = mGo.transform as RectTransform;
                    mRt.anchorMin = new Vector2(0.5f, 0.5f);
                    mRt.anchorMax = new Vector2(0.5f, 0.5f);
                    mRt.pivot = new Vector2(0.5f, 0.5f);
                    float sz = (i % 2 == 0) ? 22f : 16f;
                    mRt.sizeDelta = new Vector2(sz, sz);

                    var mImg = mGo.GetComponent<Image>();
                    mImg.sprite = starSpr;
                    mImg.raycastTarget = false;
                    mImg.preserveAspect = true;
                    mGo.SetActive(false);

                    _tierOrbitMoteRts.Add(mRt);
                    _tierOrbitMoteImgs.Add(mImg);
                }
            }
        }

        private void UpdateSelectedPedestalFraming(bool enabled, KoiLevelTierVisuals.KoiTierStyle style)
        {
            if (selectedAuraRoot == null) return;
            EnsureSelectedPedestalFraming();

            if (_tierBackdropRaysImg != null)
            {
                bool showRays = enabled && style.backdropRaysAlpha > 0.005f;
                _tierBackdropRaysImg.gameObject.SetActive(showRays);
                if (showRays)
                {
                    Color rc = style.tierColor;
                    rc.a = style.backdropRaysAlpha;
                    _tierBackdropRaysImg.color = rc;
                }
            }

            if (_tierInnerHaloImg != null)
            {
                bool showHalo = enabled && style.hasInnerHalo;
                _tierInnerHaloImg.gameObject.SetActive(showHalo);
                if (showHalo)
                {
                    Color hc = style.prismatic ? style.secondaryColor : style.tierColor;
                    hc.a = Mathf.Clamp01(style.ringAlpha * 0.55f);
                    _tierInnerHaloImg.color = hc;
                }
            }

            int moteCount = enabled ? Mathf.Clamp(style.orbitMoteCount, 0, _tierOrbitMoteRts.Count) : 0;
            const float orbitRadius = 88f;
            for (int i = 0; i < _tierOrbitMoteRts.Count; i++)
            {
                var mRt = _tierOrbitMoteRts[i];
                var mImg = _tierOrbitMoteImgs[i];
                if (mRt == null) continue;
                bool active = i < moteCount;
                mRt.gameObject.SetActive(active);
                if (active && moteCount > 0)
                {
                    float rad = (_tierOrbitPhase + i * (360f / moteCount)) * Mathf.Deg2Rad;
                    mRt.anchoredPosition = new Vector2(Mathf.Cos(rad) * orbitRadius, Mathf.Sin(rad) * orbitRadius);
                    if (mImg != null)
                    {
                        Color mc = (i % 2 == 0) ? style.tierColor : style.secondaryColor;
                        mc.a = 0.88f;
                        mImg.color = mc;
                    }
                }
            }
        }

        private static void CopyFontAndMaterial(TMP_Text dst, TMP_Text src)
        {
            if (dst == null || src == null) return;
            if (src.font != null) dst.font = src.font;
            if (src.fontSharedMaterial != null) dst.fontSharedMaterial = src.fontSharedMaterial;
        }

        private void OnSummonedSlotRecallClicked(int slotIdx)
        {
            var svc = Services.Get<FishCollectionService>();
            if (svc == null || slotIdx < 0 || slotIdx >= _summonedDefs.Count) return;
            var def = _summonedDefs[slotIdx];
            if (def == null) return;
            if (svc.Recall(def.id))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                Refresh();
            }
        }

        private void OnCardActionPillClicked(int fishId)
        {
            _selectedFishId = fishId;
            ExecuteFishAction(fishId);
        }

        private void OnSummonRecallClicked()
        {
            ExecuteFishAction(_selectedFishId);
        }

        private void ExecuteFishAction(int fishId)
        {
            var svc = Services.Get<FishCollectionService>();
            if (svc == null || fishId < 0) return;
            var def = svc.GetFish(fishId);
            if (def == null) return;

            if (svc.CanClaim(def.id))
            {
                svc.Claim(def.id);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
                Refresh();
                return;
            }

            if (def.IsRainbow && !svc.IsUnlocked(def.id))
            {
                Services.Get<UIRouter>()?.Show<LuckySpinPopup>();
                Refresh();
                return;
            }

            if (svc.IsSummoned(def.id))
            {
                svc.Recall(def.id);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                Refresh();
                return;
            }

            if (svc.TrySummon(def.id))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
                Refresh();
            }
            else
            {
                var loc = CarpFlow.Localization.LocalizationManager.Instance;
                int maxSummoned = FishCollectionService.MaxSummonedFish;
                string fullMsg = loc != null
                    ? loc.GetWithFallback("ui.fish_collection.pond_full_fmt", $"Pond is full ({svc.SummonedCount}/{maxSummoned})!", svc.SummonedCount, maxSummoned)
                    : $"Pond is full ({svc.SummonedCount}/{maxSummoned})!";
                Toast.Show(fullMsg);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Refresh();
            }
        }

        private void ApplyShardKoiVisual(Image shardKoiImg, FishDefinition def, GameConfig cfg)
        {
            if (shardKoiImg == null || def == null) return;
            Color colA = cfg?.palette != null ? cfg.palette.Get(def.koiColor.a) : new Color(0.11f, 0.83f, 1f, 1f);
            Color colB = cfg?.palette != null ? cfg.palette.Get(def.koiColor.b) : colA;

            if (def.IsMono || def.koiColor.a == def.koiColor.b)
            {
                shardKoiImg.material = null;
                shardKoiImg.color = colA;
                return;
            }

            if (!_shardMaterials.TryGetValue(shardKoiImg, out var mat) || mat == null)
            {
                var baseMat = selectedFishVisual != null ? selectedFishVisual.BaseKoiUIMaterial : null;
                if (baseMat != null)
                {
                    mat = new Material(baseMat);
                }
                else
                {
                    var shader = Shader.Find("CarpFlow/UI/KoiTintUI");
                    if (shader != null) mat = new Material(shader);
                }
                if (mat != null) _shardMaterials[shardKoiImg] = mat;
            }

            if (mat != null)
            {
                mat.SetColor(ColorAId, colA);
                mat.SetColor(ColorBId, colB);
                mat.SetFloat(SeedId, def.koiColor.PatternSeed);
                mat.SetFloat(RainbowId, 0f);
                mat.SetFloat(GrayscaleId, 0f);
                mat.SetFloat(BlessingIntensityId, 0f);
                mat.SetFloat(BlessingFlashId, 0f);
                mat.SetVector(SpineAId, Vector4.zero);
                mat.SetVector(SpineBId, Vector4.zero);
                mat.SetFloat(LumBoostId, 1f);
                mat.SetFloat(SpecularStrengthId, 0f);
                shardKoiImg.material = mat;
                shardKoiImg.color = Color.white;
            }
            else
            {
                shardKoiImg.color = colA;
            }
        }

        private static string ShortName(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return "Koi";
            int sp = displayName.IndexOf(' ');
            return sp > 0 ? displayName.Substring(sp + 1) : displayName;
        }
    }
}
