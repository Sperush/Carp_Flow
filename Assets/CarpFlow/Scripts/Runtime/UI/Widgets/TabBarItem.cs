using System;
using CarpFlow.Core;
using CarpFlow.Localization;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Reusable Tab Item for bottom bar and navigation tabs.
    /// Supports custom scale & pos Y for icon and text when selected,
    /// and displays a lock toast when locked.
    /// </summary>
    public class TabBarItem : MonoBehaviour
    {
        [Header("Tab Identity")]
        [Tooltip("Identifier for this tab (e.g. Shop, Home, Challenge)")]
        [SerializeField] private string tabId = "Home";

        [Header("UI References")]
        [SerializeField] private Button button;
        [SerializeField] private RectTransform iconTransform;
        [SerializeField] private RectTransform textTransform;
        [SerializeField] private TMP_Text textLabel;
        [SerializeField] private GameObject selectedIndicator;
        [SerializeField] private GameObject content;

        [Header("Lock Status")]
        [Tooltip("If locked, clicking this tab will show the lockedMessage instead of switching.")]
        [SerializeField] private bool isLocked = false;
        [SerializeField] private string lockedMessage = "Coming Soon!";
        [SerializeField] private GameObject lockIndicator;
        [SerializeField] private TMP_Text lockLevelLabel;
        [SerializeField] private RectTransform lockIconTransform;
        [SerializeField] private Image lockShimmerImage;
        [SerializeField] private float lockedIconAlpha = 0.42f;

        public event Action<TabBarItem> OnClicked;
        public event Action<TabBarItem> OnLockedClicked;

        [Header("Badge")]
        [Tooltip("Attention badge (\"!\"). Auto-found as icon/badge. Shown while there is something to claim and the tab has not been viewed.")]
        [SerializeField] private GameObject badge;

        [Header("Icon Settings")]
        [Tooltip("Scale of icon when selected.")]
        [SerializeField] private Vector3 selectedIconScale = new Vector3(1.15f, 1.15f, 1f);
        [Tooltip("Anchored Pos Y of icon when selected.")]
        [SerializeField] private float selectedIconPosY = 22f;
        [Tooltip("Scale of icon when unselected.")]
        [SerializeField] private Vector3 unselectedIconScale = Vector3.one;
        [Tooltip("Anchored Pos Y of icon when unselected.")]
        [SerializeField] private float unselectedIconPosY = 16f;

        [Header("Text Settings")]
        [Tooltip("Scale of text when selected.")]
        [SerializeField] private Vector3 selectedTextScale = Vector3.one;
        [Tooltip("Anchored Pos Y of text when selected.")]
        [SerializeField] private float selectedTextPosY = -60f;
        [Tooltip("Scale of text when unselected.")]
        [SerializeField] private Vector3 unselectedTextScale = Vector3.one;
        [Tooltip("Anchored Pos Y of text when unselected.")]
        [SerializeField] private float unselectedTextPosY = -60f;

        [Header("Text Color Settings (Optional)")]
        [SerializeField] private bool changeTextColor = false;
        [SerializeField] private Color selectedTextColor = Color.white;
        [SerializeField] private Color unselectedTextColor = new Color(1f, 1f, 1f, 0.7f);

        [Header("Animation Settings")]
        [SerializeField] private bool animate = true;
        [SerializeField] private float animDuration = 0.22f;
        [SerializeField] private Ease animEase = Ease.OutBack;

        private TabBar _tabBar;
        private UIButtonFx _buttonFx;
        private bool _isSelected;
        private int _badgeCount;

        public string TabId => tabId;
        public bool IsSelected => _isSelected;
        public bool IsLocked => isLocked;
        public string LockedMessage { get => lockedMessage; set => lockedMessage = value; }
        public Button Button => button;
        public GameObject Content => content;

        public Vector3 SelectedIconScale { get => selectedIconScale; set => selectedIconScale = value; }
        public float SelectedIconPosY { get => selectedIconPosY; set => selectedIconPosY = value; }
        public Vector3 UnselectedIconScale { get => unselectedIconScale; set => unselectedIconScale = value; }
        public float UnselectedIconPosY { get => unselectedIconPosY; set => unselectedIconPosY = value; }

        public Vector3 SelectedTextScale { get => selectedTextScale; set => selectedTextScale = value; }
        public float SelectedTextPosY { get => selectedTextPosY; set => selectedTextPosY = value; }
        public Vector3 UnselectedTextScale { get => unselectedTextScale; set => unselectedTextScale = value; }
        public float UnselectedTextPosY { get => unselectedTextPosY; set => unselectedTextPosY = value; }

        private void Awake()
        {
            AutoAssignReferences();
            EnsureResponsiveSelectedArch();
            if (button != null)
            {
                button.onClick.AddListener(OnButtonClicked);
            }
            if (iconTransform != null)
            {
                _buttonFx = iconTransform.GetComponent<UIButtonFx>();
            }
            if (_buttonFx == null && button != null)
            {
                _buttonFx = button.GetComponent<UIButtonFx>();
            }
            RefreshBadge();
        }

        public void BindTabBar(TabBar bar)
        {
            _tabBar = bar;
        }

        public void AutoAssignReferences()
        {
            if (button == null) button = GetComponent<Button>();
            if (button == null) button = GetComponentInChildren<Button>(true);

            if (iconTransform == null)
            {
                var iconTr = transform.Find("icon") ?? transform.Find("Icon");
                if (iconTr != null) iconTransform = iconTr.GetComponent<RectTransform>();
            }

            if (textTransform == null)
            {
                var textTr = transform.Find("Text (TMP)") ?? transform.Find("Text") ?? transform.Find("Label");
                if (textTr != null) textTransform = textTr.GetComponent<RectTransform>();
            }

            if (textLabel == null && textTransform != null)
            {
                textLabel = textTransform.GetComponent<TMP_Text>();
            }
            if (textLabel == null)
            {
                textLabel = GetComponentInChildren<TMP_Text>(true);
            }

            if (selectedIndicator == null)
            {
                var selTr = transform.Find("selected") ?? transform.Find("Selected") ?? transform.Find("Highlight");
                if (selTr != null) selectedIndicator = selTr.gameObject;
            }

            if (lockIndicator == null)
            {
                var lockTr = transform.Find("LockOverlay") ?? transform.Find("lock") ?? transform.Find("Lock") ?? transform.Find("Locked");
                if (lockTr != null) lockIndicator = lockTr.gameObject;
            }
            if (lockIndicator != null)
            {
                if (lockLevelLabel == null) lockLevelLabel = lockIndicator.transform.Find("UnlockPill/Label")?.GetComponent<TMP_Text>();
                if (lockIconTransform == null) lockIconTransform = lockIndicator.transform.Find("LockIcon") as RectTransform;
                if (lockShimmerImage == null) lockShimmerImage = lockIndicator.transform.Find("ShimmerRing")?.GetComponent<Image>();
            }

            if (badge == null)
            {
                Transform b = null;
                if (iconTransform != null) b = iconTransform.Find("badge") ?? iconTransform.Find("Badge");
                if (b == null) b = transform.Find("badge") ?? transform.Find("Badge");
                if (b != null) badge = b.gameObject;
            }
        }

        private void EnsureResponsiveSelectedArch()
        {
            if (selectedIndicator == null) return;
            var rt = selectedIndicator.transform as RectTransform;
            if (rt == null) return;
            var img = selectedIndicator.GetComponent<Image>();
            if (img == null || img.type != Image.Type.Sliced || img.sprite == null) return;
            var border = img.sprite.border;
            if (border.x <= 0f || border.z <= 0f) return;
            if (!Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x)) return;

            rt.anchorMin = new Vector2(0f, rt.anchorMin.y);
            rt.anchorMax = new Vector2(1f, rt.anchorMax.y);
            rt.offsetMin = new Vector2(-16.55f, rt.offsetMin.y);
            rt.offsetMax = new Vector2(16.55f, rt.offsetMax.y);
        }

        /// <summary>
        /// Number of claimable things behind this tab. The badge shows while count &gt; 0 and the tab is not selected;
        /// it hides while the tab is open and comes back when leaving it if rewards are still unclaimed.
        /// </summary>
        public void SetBadgeCount(int count)
        {
            _badgeCount = Mathf.Max(0, count);
            RefreshBadge();
        }

        private void RefreshBadge()
        {
            if (badge == null) return;
            bool show = _badgeCount > 0 && !_isSelected && !isLocked;
            if (badge.activeSelf != show) badge.SetActive(show);
        }

        private void OnButtonClicked()
        {
            if (isLocked)
            {
                PlayLockedTapFeedback();
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                if (OnLockedClicked != null)
                {
                    OnLockedClicked.Invoke(this);
                    return;
                }
                string msg = string.IsNullOrEmpty(lockedMessage) ? "Coming Soon!" : lockedMessage;
                Toast.Show(msg);
                return;
            }

            if (_tabBar != null)
            {
                if (_tabBar.CurrentTab != this)
                {
                    if (!_tabBar.SelectTab(this))
                        return;
                }
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_SWITCH);
                OnClicked?.Invoke(this);
                return;
            }

            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_SWITCH);
            OnClicked?.Invoke(this);
        }

        public void SetLocked(bool locked, string customMessage = null)
        {
            isLocked = locked;
            if (!string.IsNullOrEmpty(customMessage))
            {
                lockedMessage = customMessage;
            }
            if (lockIndicator != null)
            {
                if (lockIndicator.TryGetComponent<CanvasGroup>(out var cg))
                {
                    cg.DOKill();
                    cg.alpha = 1f;
                }
                lockIndicator.SetActive(isLocked);
            }
            if (iconTransform != null && iconTransform.TryGetComponent<Image>(out var iconImg))
            {
                var c = iconImg.color;
                c.a = isLocked ? lockedIconAlpha : 1f;
                iconImg.color = c;
            }
            if (textLabel != null && lockLevelLabel != null)
            {
                textLabel.gameObject.SetActive(!isLocked);
            }
            RefreshBadge();
        }

        public void SetLockLevelText(string text)
        {
            if (lockLevelLabel == null) return;
            lockLevelLabel.text = text;
            LocalizationManager.Instance?.ApplyFontAndMaterial(lockLevelLabel, false);
        }

        public void PlayLockedTapFeedback()
        {
            if (!Application.isPlaying) return;
            if (lockIconTransform != null)
            {
                lockIconTransform.DOKill();
                lockIconTransform.localEulerAngles = Vector3.zero;
                lockIconTransform.localScale = Vector3.one;
                lockIconTransform.DOPunchRotation(new Vector3(0f, 0f, 14f), 0.36f, 10, 0.7f).SetUpdate(true);
                lockIconTransform.DOPunchScale(Vector3.one * 0.14f, 0.28f, 6, 0.7f).SetUpdate(true);
            }
            if (lockShimmerImage != null)
            {
                lockShimmerImage.DOKill();
                lockShimmerImage.transform.DOKill();
                lockShimmerImage.transform.localScale = Vector3.one * 0.92f;
                var col = lockShimmerImage.color;
                col.a = 0f;
                lockShimmerImage.color = col;
                lockShimmerImage.gameObject.SetActive(true);
                DOTween.Sequence().SetUpdate(true)
                    .Append(lockShimmerImage.DOFade(0.65f, 0.14f))
                    .Join(lockShimmerImage.transform.DOScale(1.14f, 0.38f).SetEase(Ease.OutQuad))
                    .Append(lockShimmerImage.DOFade(0f, 0.28f))
                    .OnComplete(() => { if (lockShimmerImage != null) lockShimmerImage.gameObject.SetActive(false); });
            }
        }

        public void PlayUnlockCelebration()
        {
            if (!Application.isPlaying || lockIndicator == null) return;
            var cg = lockIndicator.GetComponent<CanvasGroup>();
            if (cg == null) cg = lockIndicator.AddComponent<CanvasGroup>();
            cg.DOKill();
            cg.alpha = 1f;
            lockIndicator.SetActive(true);

            Vector2 baseIconPos = lockIconTransform != null ? lockIconTransform.anchoredPosition : Vector2.zero;
            if (lockIconTransform != null)
            {
                lockIconTransform.DOKill();
                lockIconTransform.localScale = Vector3.one;
                lockIconTransform.localEulerAngles = Vector3.zero;
            }

            if (iconTransform != null)
            {
                iconTransform.DOKill();
                if (iconTransform.TryGetComponent<Image>(out var iconImg))
                {
                    var c = iconImg.color;
                    c.a = 1f;
                    iconImg.color = c;
                }
                iconTransform.localScale = _isSelected ? selectedIconScale : unselectedIconScale;
                iconTransform.DOPunchScale(Vector3.one * 0.24f, 0.42f, 6, 0.7f).SetDelay(0.16f).SetUpdate(true);
            }

            if (lockShimmerImage != null)
            {
                lockShimmerImage.DOKill();
                lockShimmerImage.transform.DOKill();
                lockShimmerImage.transform.localScale = Vector3.one * 0.85f;
                var sc = lockShimmerImage.color;
                sc.a = 0f;
                lockShimmerImage.color = sc;
                lockShimmerImage.gameObject.SetActive(true);
                DOTween.Sequence().SetUpdate(true).SetDelay(0.14f)
                    .Append(lockShimmerImage.DOFade(0.88f, 0.16f))
                    .Join(lockShimmerImage.transform.DOScale(1.24f, 0.42f).SetEase(Ease.OutQuad))
                    .Append(lockShimmerImage.DOFade(0f, 0.28f))
                    .OnComplete(() => { if (lockShimmerImage != null) lockShimmerImage.gameObject.SetActive(false); });
            }

            var seq = DOTween.Sequence().SetUpdate(true);
            if (lockIconTransform != null)
            {
                seq.Append(lockIconTransform.DOPunchRotation(new Vector3(0f, 0f, 18f), 0.18f, 12, 0.8f));
                seq.Append(lockIconTransform.DOAnchorPosY(baseIconPos.y + 22f, 0.26f).SetEase(Ease.OutBack));
                seq.Join(lockIconTransform.DOScale(1.32f, 0.26f).SetEase(Ease.OutQuad));
                seq.Join(cg.DOFade(0f, 0.26f));
            }
            else
            {
                seq.AppendInterval(0.16f);
                seq.Append(cg.DOFade(0f, 0.24f));
            }
            seq.OnComplete(() =>
            {
                if (lockIconTransform != null)
                {
                    lockIconTransform.anchoredPosition = baseIconPos;
                    lockIconTransform.localScale = Vector3.one;
                    lockIconTransform.localEulerAngles = Vector3.zero;
                }
                if (lockIndicator != null)
                {
                    cg.alpha = 1f;
                    lockIndicator.SetActive(false);
                }
            });
        }

        public void SetSelected(bool selected, bool instant = false)
        {
            _isSelected = selected;
            RefreshBadge();

            if (selectedIndicator != null)
            {
                selectedIndicator.SetActive(selected);
            }

            if (content != null)
            {
                content.SetActive(selected);
            }

            Vector3 targetIconScale = selected ? selectedIconScale : unselectedIconScale;
            float targetIconPosY = selected ? selectedIconPosY : unselectedIconPosY;

            Vector3 targetTextScale = selected ? selectedTextScale : unselectedTextScale;
            float targetTextPosY = selected ? selectedTextPosY : unselectedTextPosY;

            //if (_buttonFx != null)
            //{
            //    _buttonFx.SetBaseScale(targetIconScale);
            //}

            bool canAnimate = animate && !instant && Application.isPlaying;

            // Apply Icon transform
            if (iconTransform != null)
            {
                iconTransform.DOKill();
                if (canAnimate)
                {
                    iconTransform.DOScale(targetIconScale, animDuration).SetEase(animEase).SetTarget(iconTransform);
                    iconTransform.DOAnchorPosY(targetIconPosY, animDuration).SetEase(Ease.OutQuad).SetTarget(iconTransform);
                }
                else
                {
                    iconTransform.localScale = targetIconScale;
                    var pos = iconTransform.anchoredPosition;
                    pos.y = targetIconPosY;
                    iconTransform.anchoredPosition = pos;
                }
            }

            // Apply Text transform
            if (textTransform != null)
            {
                textTransform.DOKill();
                if (canAnimate)
                {
                    textTransform.DOScale(targetTextScale, animDuration).SetEase(animEase).SetTarget(textTransform);
                    textTransform.DOAnchorPosY(targetTextPosY, animDuration).SetEase(Ease.OutQuad).SetTarget(textTransform);
                }
                else
                {
                    textTransform.localScale = targetTextScale;
                    var pos = textTransform.anchoredPosition;
                    pos.y = targetTextPosY;
                    textTransform.anchoredPosition = pos;
                }
            }

            // Apply Text color
            if (changeTextColor && textLabel != null)
            {
                textLabel.color = selected ? selectedTextColor : unselectedTextColor;
            }
        }

        public void ApplyThemeTextColors(Color selected, Color unselected)
        {
            changeTextColor = true;
            selectedTextColor = selected;
            unselectedTextColor = unselected;
            if (textLabel != null)
            {
                textLabel.color = _isSelected ? selectedTextColor : unselectedTextColor;
            }
        }

        [ContextMenu("Capture As Unselected Settings")]
        public void CaptureUnselected()
        {
            AutoAssignReferences();
            if (iconTransform != null)
            {
                unselectedIconScale = iconTransform.localScale;
                unselectedIconPosY = iconTransform.anchoredPosition.y;
            }
            if (textTransform != null)
            {
                unselectedTextScale = textTransform.localScale;
                unselectedTextPosY = textTransform.anchoredPosition.y;
            }
        }

        [ContextMenu("Capture As Selected Settings")]
        public void CaptureSelected()
        {
            AutoAssignReferences();
            if (iconTransform != null)
            {
                selectedIconScale = iconTransform.localScale;
                selectedIconPosY = iconTransform.anchoredPosition.y;
            }
            if (textTransform != null)
            {
                selectedTextScale = textTransform.localScale;
                selectedTextPosY = textTransform.anchoredPosition.y;
            }
        }

        [ContextMenu("Preview Selected State")]
        public void PreviewSelected() => SetSelected(true, instant: true);

        [ContextMenu("Preview Unselected State")]
        public void PreviewUnselected() => SetSelected(false, instant: true);
    }
}
