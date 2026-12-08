using CarpFlow.Core;
using CarpFlow.Localization;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace CarpFlow.UI
{
    /// <summary>Short message pill (e.g. "Level 50 unlock!"). Listens to <see cref="ToastEvent"/>.</summary>
    public class Toast : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text label;

        private void Awake()
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
            EventBus<ToastEvent>.Subscribe(OnToast);
        }

        private void OnDestroy() => EventBus<ToastEvent>.Unsubscribe(OnToast);

        public static void Show(string message) => EventBus<ToastEvent>.Raise(new ToastEvent { message = message });

        public static void Show(string key, params object[] args)
        {
            var manager = LocalizationManager.Instance;
            string msg = manager != null ? manager.Get(key, args) : (args != null && args.Length > 0 ? string.Format(key, args) : key);
            EventBus<ToastEvent>.Raise(new ToastEvent { message = msg });
        }

        private void OnToast(ToastEvent e)
        {
            var manager = LocalizationManager.Instance;
            if (manager != null)
            {
                label.text = manager.Get(e.message);
                manager.ApplyFontAndMaterial(label);
            }
            else
            {
                label.text = e.message;
            }

            var rt = (RectTransform)group.transform;
            DOTween.Kill(this);
            group.alpha = 0f;
            rt.localScale = Vector3.one * 0.8f;
            DOTween.Sequence().SetUpdate(true).SetTarget(this)
                .Append(group.DOFade(1f, 0.15f))
                .Join(rt.DOScale(1f, 0.25f).SetEase(Ease.OutBack))
                .AppendInterval(1.4f)
                .Append(group.DOFade(0f, 0.3f));
        }
    }
}
