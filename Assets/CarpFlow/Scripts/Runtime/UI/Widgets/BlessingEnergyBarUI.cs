using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Component điều khiển Thanh Năng Lượng Linh Khí Chúc Phúc 3 bậc.
    /// Toàn bộ cấu trúc UI và Sprite nằm trực tiếp trên Scene để dễ dàng chỉnh sửa trong Inspector.
    /// </summary>
    public class BlessingEnergyBarUI : MonoBehaviour
    {
        private const int MaxSteps = 3;

        [Header("Header Elements")]
        [SerializeField] private Image headerIconGlow;
        [SerializeField] private Image headerIconDiamond;
        [SerializeField] private TMP_Text stepCountLabel;
        [SerializeField] private GameObject bonusPillGo;
        [SerializeField] private Image bonusPillBorder;
        [SerializeField] private Image bonusPillBg;
        [SerializeField] private TMP_Text bonusLabel;

        [Header("Bar Frame & Track")]
        [SerializeField] private RectTransform barFrameRt;
        [SerializeField] private Image outerBorderImg;
        [SerializeField] private Image frameBodyImg;
        [SerializeField] private RectTransform trackRt;
        [SerializeField] private Image[] chamberGlows = new Image[MaxSteps];
        [SerializeField] private RectTransform ambientEmberRt;
        [SerializeField] private Image ambientEmberImg;

        [Header("Fill & Speed Effects")]
        [SerializeField] private RectTransform fillClipRt;
        [SerializeField] private RectTransform fillBarRt;
        [SerializeField] private Image fillBarImg;
        [SerializeField] private RectTransform streamRt1;
        [SerializeField] private RectTransform streamRt2;
        [SerializeField] private Image streamImg1;
        [SerializeField] private Image streamImg2;
        [SerializeField] private RectTransform surgeBeamRt;
        [SerializeField] private Image surgeBeamImg;
        [SerializeField] private RectTransform cometHeadRt;
        [SerializeField] private Image cometHeadImg;
        [SerializeField] private RectTransform cometFlareRt;
        [SerializeField] private Image cometFlareImg;

        [Header("Segment Gates & Shockwaves")]
        [SerializeField] private Image[] gateLineImgs = new Image[MaxSteps - 1];
        [SerializeField] private RectTransform[] gateDiamondRts = new RectTransform[MaxSteps - 1];
        [SerializeField] private Image[] gateDiamondImgs = new Image[MaxSteps - 1];
        [SerializeField] private RectTransform[] shockwaveRts = new RectTransform[MaxSteps];
        [SerializeField] private Image[] shockwaveImgs = new Image[MaxSteps];

        [Header("Speed Sparks")]
        [SerializeField] private RectTransform[] sparkRts;
        [SerializeField] private Image[] sparkImgs;

        [Header("Theme Colors")]
        [SerializeField] private Color outerRimNormal = new Color(0.46f, 0.94f, 1.00f, 0.98f);
        [SerializeField] private Color outerRimMax = new Color(1.00f, 0.90f, 0.36f, 1.00f);
        [SerializeField] private Color frameBodyNormal = new Color(0.05f, 0.34f, 0.42f, 1.00f);
        [SerializeField] private Color frameBodyMax = new Color(0.50f, 0.35f, 0.06f, 1.00f);
        [SerializeField] private Color gateOffCol = new Color(0.14f, 0.46f, 0.54f, 0.90f);
        [SerializeField] private Color gateOnCol = new Color(1.00f, 0.94f, 0.52f, 1.00f);
        [SerializeField] private Color textWhite = new Color(0.98f, 1.00f, 1.00f, 1.00f);
        [SerializeField] private Color textGold = new Color(1.00f, 0.92f, 0.42f, 1.00f);
        [SerializeField] private Color textMint = new Color(0.66f, 1.00f, 0.84f, 1.00f);

        private int _lastFishId = -1;
        private int _lastStep = -1;
        private float _currentFill;
        private float _streamOffset;
        private Tween _fillTween;
        private bool _isSurging;

        public void SetState(
            int fishId,
            int step,
            int maxSteps,
            int bonusPct,
            bool hasRainbowToken,
            bool isGrafted,
            int rainbowCapBonus = 0,
            string rainbowTimeLeft = null)
        {
            int clampedMax = Mathf.Max(1, maxSteps);
            int clampedStep = isGrafted ? clampedMax : Mathf.Clamp(step, 0, clampedMax);
            float newFill = Mathf.Clamp01((float)clampedStep / clampedMax);

            bool sameFish = fishId == _lastFishId;
            bool increased = sameFish && _lastStep >= 0 && clampedStep > _lastStep;
            int prevStep = _lastStep;

            _lastFishId = fishId;
            _lastStep = clampedStep;

            if (barFrameRt != null) barFrameRt.gameObject.SetActive(true);
            ApplyHeaderLayout(isRainbowMode: false);

            bool isFull = clampedStep >= clampedMax;
            var loc = CarpFlow.Localization.LocalizationManager.Instance;

            if (stepCountLabel != null)
            {
                stepCountLabel.text = isFull
                    ? (loc != null ? loc.GetWithFallback("ui.fish_collection.energy_full_fmt", $"VIÊN MÃN  {clampedStep}/{clampedMax}", clampedStep, clampedMax) : $"VIÊN MÃN  {clampedStep}/{clampedMax}")
                    : (loc != null ? loc.GetWithFallback("ui.fish_collection.energy_step_fmt", $"LINH KHÍ  {clampedStep}/{clampedMax}", clampedStep, clampedMax) : $"LINH KHÍ  {clampedStep}/{clampedMax}");
                stepCountLabel.color = isFull ? textGold : textWhite;
                loc?.ApplyFontAndMaterial(stepCountLabel);
            }
            if (headerIconGlow != null)
            {
                headerIconGlow.color = isFull
                    ? new Color(1f, 0.86f, 0.28f, 0.90f)
                    : new Color(0.22f, 0.94f, 1f, 0.80f);
            }
            if (headerIconDiamond != null)
            {
                headerIconDiamond.color = isFull
                    ? new Color(1f, 0.94f, 0.48f, 1f)
                    : new Color(0.68f, 0.99f, 1f, 1f);
            }
            if (outerBorderImg != null) outerBorderImg.color = isFull ? outerRimMax : outerRimNormal;
            if (frameBodyImg != null) frameBodyImg.color = isFull ? frameBodyMax : frameBodyNormal;

            string gemPillText = loc != null
                ? loc.GetWithFallback("ui.fish_collection.gem_bonus_fmt", $"+{bonusPct}% Gems", bonusPct)
                : $"+{bonusPct}% Gems";
            ApplyBonusPill(bonusPct > 0, gemPillText, textMint);

            if (increased)
            {
                AnimateIncrease(prevStep, clampedStep, newFill);
            }
            else
            {
                _fillTween?.Kill();
                _isSurging = false;
                ApplyFillVisual(newFill);
                RefreshGatesImmediate(clampedStep);
            }
        }

        public void SetRainbowState(int capBonus, string timeLeft)
        {
            _fillTween?.Kill();
            _isSurging = false;
            _lastFishId = -1;
            _lastStep = -1;

            if (barFrameRt != null) barFrameRt.gameObject.SetActive(false);
            ApplyHeaderLayout(isRainbowMode: true);

            if (headerIconGlow != null) headerIconGlow.color = new Color(1f, 0.86f, 0.28f, 0.90f);
            if (headerIconDiamond != null) headerIconDiamond.color = new Color(1f, 0.94f, 0.48f, 1f);

            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            if (stepCountLabel != null)
            {
                string safeTime = string.IsNullOrEmpty(timeLeft) ? "--" : timeLeft;
                stepCountLabel.text = loc != null
                    ? loc.GetWithFallback("ui.fish_collection.rainbow_hsd_fmt", $"HSD: {safeTime}", safeTime)
                    : $"HSD: {safeTime}";
                stepCountLabel.color = textGold;
                loc?.ApplyFontAndMaterial(stepCountLabel);
            }

            string pillText = loc != null
                ? loc.GetWithFallback("ui.fish_collection.rainbow_reward_pill_fmt", $"+{capBonus} Sức chứa hồ", capBonus)
                : $"+{capBonus} Sức chứa hồ";
            ApplyBonusPill(capBonus > 0, pillText, textMint);
        }

        private void ApplyHeaderLayout(bool isRainbowMode)
        {
            var headerRt = stepCountLabel != null ? stepCountLabel.transform.parent as RectTransform : null;
            if (headerRt != null)
            {
                headerRt.anchorMin = isRainbowMode ? new Vector2(0.01f, 0.22f) : new Vector2(0.01f, 0.52f);
                headerRt.anchorMax = isRainbowMode ? new Vector2(0.99f, 0.78f) : new Vector2(0.99f, 0.98f);
            }
            if (stepCountLabel != null)
            {
                var stepRt = stepCountLabel.rectTransform;
                stepRt.anchorMin = Vector2.zero;
                stepRt.anchorMax = isRainbowMode ? new Vector2(0.55f, 1f) : new Vector2(0.60f, 1f);
            }
            if (bonusPillGo != null && bonusPillGo.transform is RectTransform pillRt)
            {
                pillRt.anchorMin = isRainbowMode ? new Vector2(0.56f, 0.06f) : new Vector2(0.64f, 0.06f);
                pillRt.anchorMax = new Vector2(1f, 0.94f);
            }
        }

        private void ApplyBonusPill(bool show, string text, Color textColor)
        {
            if (bonusPillGo == null) return;
            bonusPillGo.SetActive(show);
            if (!show) return;

            if (bonusPillBorder != null) bonusPillBorder.color = new Color(0.38f, 0.95f, 0.82f, 0.90f);
            if (bonusPillBg != null) bonusPillBg.color = new Color(0.04f, 0.25f, 0.30f, 0.96f);
            if (bonusLabel != null)
            {
                bonusLabel.text = text;
                bonusLabel.color = textColor;
                CarpFlow.Localization.LocalizationManager.Instance?.ApplyFontAndMaterial(bonusLabel);
            }
        }

        private void AnimateIncrease(int fromStep, int toStep, float targetFill)
        {
            _fillTween?.Kill();
            _isSurging = true;

            float startFill = _currentFill;
            float duration = 0.42f;

            if (barFrameRt != null)
            {
                barFrameRt.DOKill();
                barFrameRt.localScale = Vector3.one;
                barFrameRt.DOPunchScale(new Vector3(0.035f, 0.14f, 0f), 0.38f, 8, 0.6f).SetUpdate(true);
            }

            if (stepCountLabel != null)
            {
                stepCountLabel.rectTransform.DOKill();
                stepCountLabel.rectTransform.localScale = Vector3.one;
                stepCountLabel.rectTransform.DOPunchScale(Vector3.one * 0.22f, 0.36f, 6, 0.6f).SetUpdate(true);
            }

            if (outerBorderImg != null)
            {
                Color targetRim = toStep >= MaxSteps ? outerRimMax : outerRimNormal;
                outerBorderImg.DOKill();
                outerBorderImg.color = Color.white;
                outerBorderImg.DOColor(targetRim, 0.45f).SetEase(Ease.OutQuad).SetUpdate(true);
            }

            if (surgeBeamRt != null && surgeBeamImg != null)
            {
                surgeBeamRt.DOKill();
                surgeBeamImg.DOKill();
                float trackW = GetTrackWidth();
                surgeBeamRt.anchorMin = new Vector2(0f, 0f);
                surgeBeamRt.anchorMax = new Vector2(0f, 1f);
                surgeBeamRt.pivot = new Vector2(0.5f, 0.5f);
                surgeBeamRt.sizeDelta = new Vector2(180f, 0f);
                surgeBeamRt.anchoredPosition = new Vector2(-60f, 0f);
                surgeBeamImg.color = new Color(1f, 0.99f, 0.82f, 0.95f);

                surgeBeamRt.DOAnchorPosX(trackW * targetFill + 80f, duration).SetEase(Ease.OutQuart).SetUpdate(true);
                surgeBeamImg.DOFade(0f, duration).SetEase(Ease.InQuad).SetUpdate(true);
            }

            int triggeredStep = fromStep;
            _fillTween = DOVirtual.Float(startFill, targetFill, duration, v =>
            {
                ApplyFillVisual(v);

                for (int i = 0; i < MaxSteps; i++)
                {
                    float threshold = (i + 1f) / MaxSteps - 0.03f;
                    if (i + 1 > triggeredStep && i + 1 <= toStep && v >= threshold)
                    {
                        triggeredStep = i + 1;
                        PlayStepIgnition(i);
                    }
                }
            }).SetEase(Ease.OutExpo).SetUpdate(true).OnComplete(() =>
            {
                _isSurging = false;
                ApplyFillVisual(targetFill);
                RefreshGatesImmediate(toStep);
            });

            PlaySpeedSparks(targetFill);
        }

        private float GetTrackWidth()
        {
            if (trackRt != null && trackRt.rect.width > 10f) return trackRt.rect.width;
            return 600f;
        }

        public void ApplyFillVisual(float fill)
        {
            _currentFill = Mathf.Clamp01(fill);
            float fullW = GetTrackWidth();

            if (fillClipRt != null)
            {
                fillClipRt.anchorMax = new Vector2(_currentFill, 1f);
            }

            if (fillBarRt != null)
            {
                fillBarRt.anchorMin = new Vector2(0f, 0f);
                fillBarRt.anchorMax = new Vector2(0f, 1f);
                fillBarRt.pivot = new Vector2(0f, 0.5f);
                fillBarRt.anchoredPosition = Vector2.zero;
                fillBarRt.sizeDelta = new Vector2(fullW, 0f);
            }

            UpdateStreamPositions(fullW);

            if (ambientEmberImg != null)
            {
                float emberAlpha = _currentFill <= 0.02f ? 0.65f : 0.20f;
                ambientEmberImg.color = new Color(0.22f, 0.94f, 1f, emberAlpha);
            }

            if (cometHeadRt != null && cometHeadImg != null && cometFlareImg != null)
            {
                cometHeadRt.anchorMin = new Vector2(_currentFill, 0.5f);
                cometHeadRt.anchorMax = new Vector2(_currentFill, 0.5f);
                cometHeadRt.anchoredPosition = Vector2.zero;

                if (_currentFill <= 0.01f || _currentFill >= 0.99f)
                {
                    float endGlow = _currentFill >= 0.99f && _isSurging ? 0.85f : 0f;
                    cometHeadImg.color = new Color(1f, 0.92f, 0.42f, endGlow);
                    cometFlareImg.color = new Color(1f, 1f, 0.92f, endGlow);
                }
                else
                {
                    float glowAlpha = _isSurging ? 1f : 0.85f;
                    float scale = _isSurging ? 1.40f : 1.0f;
                    cometHeadRt.localScale = new Vector3(scale, scale, 1f);
                    cometHeadImg.color = new Color(0.45f, 1f, 0.95f, glowAlpha);
                    cometFlareImg.color = new Color(1f, 1f, 0.94f, glowAlpha);
                }
            }
        }

        private void UpdateStreamPositions(float fullW)
        {
            bool showStreams = _currentFill > 0.01f;
            if (streamImg1 != null) streamImg1.enabled = showStreams;
            if (streamImg2 != null) streamImg2.enabled = showStreams;
            if (!showStreams) return;

            if (streamRt1 != null)
            {
                streamRt1.pivot = new Vector2(0f, 0.5f);
                streamRt1.sizeDelta = new Vector2(fullW, 0f);
                streamRt1.anchoredPosition = new Vector2(_streamOffset - fullW, 0f);
            }
            if (streamRt2 != null)
            {
                streamRt2.pivot = new Vector2(0f, 0.5f);
                streamRt2.sizeDelta = new Vector2(fullW, 0f);
                streamRt2.anchoredPosition = new Vector2(_streamOffset, 0f);
            }
        }

        public void RefreshGatesImmediate(int step)
        {
            for (int i = 0; i < MaxSteps; i++)
            {
                bool lit = i < step;
                if (chamberGlows != null && i < chamberGlows.Length && chamberGlows[i] != null)
                {
                    chamberGlows[i].color = lit
                        ? new Color(0.40f, 0.98f, 0.92f, 0.28f)
                        : new Color(0.10f, 0.45f, 0.55f, 0.14f);
                }
                if (shockwaveImgs != null && i < shockwaveImgs.Length && shockwaveImgs[i] != null)
                {
                    shockwaveImgs[i].color = new Color(1f, 0.94f, 0.55f, 0f);
                }
            }

            for (int d = 0; d < MaxSteps - 1; d++)
            {
                bool passed = step >= (d + 1);
                if (gateDiamondRts != null && d < gateDiamondRts.Length && gateDiamondRts[d] != null)
                {
                    gateDiamondRts[d].DOKill();
                    gateDiamondRts[d].localScale = passed ? Vector3.one * 1.12f : Vector3.one * 0.88f;
                }
                if (gateDiamondImgs != null && d < gateDiamondImgs.Length && gateDiamondImgs[d] != null)
                {
                    gateDiamondImgs[d].color = passed ? gateOnCol : gateOffCol;
                }
                if (gateLineImgs != null && d < gateLineImgs.Length && gateLineImgs[d] != null)
                {
                    gateLineImgs[d].color = passed
                        ? new Color(1f, 0.95f, 0.65f, 0.55f)
                        : new Color(0.03f, 0.16f, 0.22f, 0.92f);
                }
            }
        }

        private void PlayStepIgnition(int idx)
        {
            if (idx < 0 || idx >= MaxSteps) return;

            if (chamberGlows != null && idx < chamberGlows.Length && chamberGlows[idx] != null)
            {
                chamberGlows[idx].DOKill();
                chamberGlows[idx].color = new Color(1f, 0.98f, 0.75f, 0.85f);
                chamberGlows[idx].DOColor(new Color(0.40f, 0.98f, 0.92f, 0.28f), 0.45f).SetEase(Ease.OutQuad).SetUpdate(true);
            }

            if (idx < MaxSteps - 1)
            {
                if (gateDiamondRts != null && idx < gateDiamondRts.Length && gateDiamondRts[idx] != null)
                {
                    var dRt = gateDiamondRts[idx];
                    dRt.DOKill();
                    dRt.localScale = Vector3.one * 1.12f;
                    dRt.DOPunchScale(Vector3.one * 0.60f, 0.42f, 7, 0.6f).SetUpdate(true);
                }
                if (gateDiamondImgs != null && idx < gateDiamondImgs.Length && gateDiamondImgs[idx] != null)
                    gateDiamondImgs[idx].color = gateOnCol;
                if (gateLineImgs != null && idx < gateLineImgs.Length && gateLineImgs[idx] != null)
                    gateLineImgs[idx].color = new Color(1f, 0.95f, 0.65f, 0.75f);
            }

            if (shockwaveRts != null && shockwaveImgs != null && idx < shockwaveRts.Length && idx < shockwaveImgs.Length)
            {
                var swRt = shockwaveRts[idx];
                var swImg = shockwaveImgs[idx];
                if (swRt != null && swImg != null)
                {
                    swRt.DOKill();
                    swImg.DOKill();
                    swRt.localScale = Vector3.one * 0.75f;
                    swImg.color = new Color(1f, 0.95f, 0.58f, 1f);
                    swRt.DOScale(Vector3.one * 2.5f, 0.45f).SetEase(Ease.OutCubic).SetUpdate(true);
                    swImg.DOFade(0f, 0.45f).SetEase(Ease.OutQuad).SetUpdate(true);
                }
            }
        }

        private void PlaySpeedSparks(float anchorX)
        {
            if (sparkRts == null || sparkImgs == null) return;
            float clampedX = Mathf.Clamp(anchorX, 0.08f, 0.98f);
            int count = Mathf.Min(sparkRts.Length, sparkImgs.Length);
            for (int i = 0; i < count; i++)
            {
                var rt = sparkRts[i];
                var img = sparkImgs[i];
                if (rt == null || img == null) continue;

                rt.DOKill();
                img.DOKill();

                rt.anchorMin = new Vector2(clampedX, 0.5f);
                rt.anchorMax = new Vector2(clampedX, 0.5f);
                rt.anchoredPosition = new Vector2(Random.Range(-18f, 6f), Random.Range(-8f, 8f));

                float angleDeg = Random.Range(-35f, 35f);
                float rad = angleDeg * Mathf.Deg2Rad;
                rt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
                float scale = Random.Range(0.75f, 1.30f);
                rt.localScale = new Vector3(scale * 1.4f, scale * 0.8f, 1f);

                float speedDist = Random.Range(40f, 90f);
                Vector2 targetOffset = new Vector2(Mathf.Cos(rad) * speedDist + 16f, Mathf.Sin(rad) * speedDist * 0.6f);
                float dur = Random.Range(0.28f, 0.45f);

                img.color = (i % 2 == 0)
                    ? new Color(1f, 0.94f, 0.48f, 1f)
                    : new Color(0.45f, 1f, 1f, 1f);

                rt.DOAnchorPos(targetOffset, dur).SetEase(Ease.OutCubic).SetUpdate(true);
                rt.DOScale(Vector3.zero, dur).SetEase(Ease.InQuad).SetUpdate(true);
                img.DOFade(0f, dur).SetEase(Ease.InQuad).SetUpdate(true);
            }
        }

        private void Update()
        {
            if (trackRt == null) return;

            if (ambientEmberRt != null)
            {
                float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5.5f) * 0.15f;
                ambientEmberRt.localScale = new Vector3(pulse, pulse, 1f);
            }

            if (_currentFill <= 0.01f) return;

            float fullW = GetTrackWidth();
            float speed = _isSurging ? 680f : 220f;
            _streamOffset = (_streamOffset + Time.unscaledDeltaTime * speed) % fullW;
            UpdateStreamPositions(fullW);
        }

        private void OnDisable()
        {
            _fillTween?.Kill();
            _isSurging = false;
        }
    }
}
