using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>Base for every screen / popup. Visibility is driven through a CanvasGroup with unscaled tweens.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class UIView : MonoBehaviour
    {
        protected CanvasGroup Group;
        public bool IsVisible { get; private set; }

        /// <summary>Name used by analytics (screen_view / ui_track placement). Override to customize.</summary>
        public virtual string ScreenName => GetType().Name;

        protected virtual void Awake()
        {
            Group = GetComponent<CanvasGroup>();
        }

        public void Show()
        {
            if (Group == null) Group = GetComponent<CanvasGroup>();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            bool wasVisible = IsVisible;
            IsVisible = true;
            if (!wasVisible) Core.EventBus<ScreenShownEvent>.Raise(new ScreenShownEvent { screen = ScreenName });
            Group.DOKill();
            Group.interactable = true;
            Group.blocksRaycasts = true;
            OnShow();
            AnimateIn();
            RebuildLayout();
        }

        public void Hide()
        {
            if (!IsVisible && !gameObject.activeSelf) return;
            IsVisible = false;
            Group.DOKill();
            Group.interactable = false;
            Group.blocksRaycasts = false;
            OnHide();
            AnimateOut(() => gameObject.SetActive(false));
        }

        public void HideImmediate()
        {
            if (Group == null) Group = GetComponent<CanvasGroup>();
            IsVisible = false;
            Group.alpha = 0f;
            gameObject.SetActive(false);
        }

        protected virtual void AnimateIn()
        {
            Group.alpha = 0f;
            Group.DOFade(1f, 0.2f).SetUpdate(true);
        }

        protected virtual void AnimateOut(System.Action done)
        {
            Group.DOFade(0f, 0.15f).SetUpdate(true).OnComplete(() => done());
        }

        protected virtual void OnShow() { }
        protected virtual void OnHide() { }

        public void RebuildLayout()
        {
            if (gameObject.activeInHierarchy)
            {
                StartCoroutine(CoRebuildLayout());
            }
        }

        private System.Collections.IEnumerator CoRebuildLayout()
        {
            yield return null;
            ForceRebuildLayoutImmediate(transform as RectTransform);
        }

        public static void ForceRebuildLayoutImmediate(RectTransform root)
        {
            if (root == null) return;
            Canvas.ForceUpdateCanvases();

            var fitters = root.GetComponentsInChildren<ContentSizeFitter>(true);
            for (int i = fitters.Length - 1; i >= 0; i--)
            {
                if (fitters[i] != null && fitters[i].transform is RectTransform rt)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
                }
            }

            var layoutGroups = root.GetComponentsInChildren<LayoutGroup>(true);
            for (int i = layoutGroups.Length - 1; i >= 0; i--)
            {
                if (layoutGroups[i] != null && layoutGroups[i].transform is RectTransform rt)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
                }
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(root);
        }

        public static Canvas EnsureSubCanvas(GameObject target, bool interactive)
        {
            if (target == null) return null;
            var rootCanvas = target.GetComponentInParent<Canvas>(true)?.rootCanvas;
            var sub = target.GetComponent<Canvas>();
            if (sub == null) sub = target.AddComponent<Canvas>();
            sub.overrideSorting = false;
            sub.additionalShaderChannels = rootCanvas != null
                ? rootCanvas.additionalShaderChannels
                : (AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent);

            if (interactive && target.GetComponent<GraphicRaycaster>() == null)
            {
                target.AddComponent<GraphicRaycaster>();
            }
            return sub;
        }

        protected UIRouter Router => Core.Services.Get<UIRouter>();
    }

    /// <summary>Modal popup: dims the background and pops the panel. Optionally pauses gameplay while open.</summary>
    public abstract class UIPopup : UIView
    {
        [SerializeField] protected RectTransform panel;
        [SerializeField] protected bool pauseGame = true;

        public System.Action Closed;

        protected override void Awake()
        {
            base.Awake();
            EnsureSubCanvas(gameObject, interactive: true);
        }

        protected override void AnimateIn()
        {
            base.AnimateIn();
            Core.Services.Get<Core.IFeedbackService>()?.Play(FeedbackId.UI_POPUP_OPEN);
            if (panel == null) return;
            panel.DOKill();
            panel.localScale = Vector3.one * 0.6f;
            panel.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetUpdate(true);
        }

        protected override void AnimateOut(System.Action done)
        {
            Core.Services.Get<Core.IFeedbackService>()?.Play(FeedbackId.UI_POPUP_CLOSE);
            if (panel != null)
            {
                panel.DOKill();
                panel.DOScale(0.8f, 0.15f).SetEase(Ease.InBack).SetUpdate(true);
            }
            base.AnimateOut(done);
        }

        protected override void OnShow()
        {
            if (pauseGame) Core.Services.Get<Gameplay.GameController>()?.SetPaused(true);
        }

        protected override void OnHide()
        {
            if (pauseGame && Router != null && !Router.AnyPausingPopupOpen(this))
                Core.Services.Get<Gameplay.GameController>()?.SetPaused(false);
            var cb = Closed;
            Closed = null;
            cb?.Invoke();
        }

        public bool PausesGame => pauseGame;
        public virtual bool CanDismissWithBackButton => true;

        public virtual void Close() => Hide();
    }
}
