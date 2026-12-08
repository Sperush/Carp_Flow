using CarpFlow.Data;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Represents a single slot in the Fish Collection carousel.
    /// Manages the visual rendering, lock overlay, positioning, scale, and click interactions.
    /// </summary>
    public class FishSlotView : MonoBehaviour
    {
        [Header("Components")]
        [SerializeField] private RectTransform rectTransform;
        [SerializeField] private FishVisualUI visual;
        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Lock Overlay")]
        [SerializeField] private GameObject lockOverlay;
        [SerializeField] private Image lockIcon;
        [SerializeField] private TMP_Text levelUnlockText;

        public RectTransform RectTransform => rectTransform != null ? rectTransform : (rectTransform = transform as RectTransform);
        public Button Button => button;
        public FishVisualUI Visual => visual != null ? visual : (visual = GetComponentInChildren<FishVisualUI>(true));
        public CanvasGroup CanvasGroup
        {
            get
            {
                if (canvasGroup == null)
                {
                    canvasGroup = GetComponent<CanvasGroup>();
                    if (canvasGroup == null)
                    {
                        canvasGroup = gameObject.AddComponent<CanvasGroup>();
                    }
                }
                return canvasGroup;
            }
        }

        public void SetOnClick(UnityEngine.Events.UnityAction action)
        {
            if (button == null) button = GetComponent<Button>();
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                if (action != null) button.onClick.AddListener(action);
            }
        }

        private void Awake()
        {
            if (rectTransform == null) rectTransform = transform as RectTransform;
            if (visual == null) visual = GetComponentInChildren<FishVisualUI>(true);
            if (button == null) button = GetComponent<Button>();
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        }

        public void Setup(FishDefinition def, KoiPalette palette, bool isLocked, Sprite fallbackSprite, float alpha = 1f, Sprite[] swimFrames = null)
        {
            if (def == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            // Yêu cầu: Cá đã unlock alpha phải luôn là 1. Cá bị lock thì áp dụng alpha làm mờ
            float effectiveAlpha = isLocked ? alpha : 1f;

            if (visual != null)
            {
                visual.Setup(def, palette, isLocked, fallbackSprite, swimFrames);
                visual.SetAlpha(effectiveAlpha);
            }

            if (lockOverlay != null)
            {
                lockOverlay.SetActive(isLocked);
            }

            _cachedDef = def;

            if (lockIcon != null)
            {
                lockIcon.gameObject.SetActive(isLocked);
            }

            if (levelUnlockText != null)
            {
                levelUnlockText.gameObject.SetActive(isLocked);
                if (isLocked)
                {
                    RefreshLockText();
                }
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = effectiveAlpha;
            }
        }

        private FishDefinition _cachedDef;

        public void RefreshLocalization()
        {
            if (levelUnlockText != null && levelUnlockText.gameObject.activeSelf)
            {
                RefreshLockText();
            }
        }

        private void RefreshLockText()
        {
            if (levelUnlockText == null || _cachedDef == null) return;
            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            levelUnlockText.text = _cachedDef.IsRainbow
                ? (loc != null ? loc.GetWithFallback("ui.spin.title", "Lucky Spin") : "Lucky Spin")
                : (loc != null ? loc.GetWithFallback("ui.fish_collection.level_lock", $"Lv. {_cachedDef.unlockLevel}", _cachedDef.unlockLevel) : $"Lv. {_cachedDef.unlockLevel}");
            loc?.ApplyFontAndMaterial(levelUnlockText);
        }

        public void SetTransform(Vector3 pos, Vector3 scale, float alpha = 1f, float duration = 0f)
        {
            var rt = RectTransform;
            if (rt == null) return;

            rt.DOKill();

            float targetAlpha = (visual != null && !visual.IsLocked) ? 1f : alpha;

            if (duration <= 0f)
            {
                rt.anchoredPosition = pos;
                rt.localScale = scale;
                if (canvasGroup != null) canvasGroup.alpha = targetAlpha;
            }
            else
            {
                rt.DOAnchorPos(pos, duration).SetEase(Ease.OutQuad).SetUpdate(true);
                rt.DOScale(scale, duration).SetEase(Ease.OutQuad).SetUpdate(true);
                if (canvasGroup != null) canvasGroup.DOFade(targetAlpha, duration).SetUpdate(true);
            }
        }

        public void Punch(float punchAmount = 0.22f, float duration = 0.35f)
        {
            var rt = RectTransform;
            if (rt == null) return;

            rt.DOKill();
            rt.DOPunchScale(Vector3.one * punchAmount, duration, 5, 0.5f).SetUpdate(true);
        }

        public void SetActive(bool active)
        {
            gameObject.SetActive(active);
        }

        public void SetAnimated(bool animated)
        {
            if (visual != null) visual.IsAnimated = animated;
        }

        public void SetBlessingEffect(float intensity, float flash = 0f)
        {
            if (visual != null) visual.SetBlessingEffect(intensity, flash);
        }
    }
}
