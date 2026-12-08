using System;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Flameworks.Runtime.UI
{
    public class UIHidableToEdge : UIEffect
    {
        [SerializeField] private Vector2 hiddenPosition;
        [SerializeField] private Vector2 shownPosition;
        [SerializeField] private float delay;
        [SerializeField] private float duration;
        [SerializeField] private bool useFade;
        [SerializeField] private bool useCustomEase;
        [SerializeField, ShowIf("@useCustomEase")] private Ease ease;
        
        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;
        
        public override void ShowEffect()
        {
            base.ShowEffect();
            
            if(!_rectTransform)
                _rectTransform = GetComponent<RectTransform>();
            _rectTransform.anchoredPosition = hiddenPosition;
            _rectTransform.DOAnchorPos(shownPosition, duration).SetUpdate(deltaTimeIndependent).SetEase(useCustomEase ? ease : Ease.OutQuad).SetDelay(delay);
            if (useFade)
            {
                _canvasGroup = GetComponent<CanvasGroup>();
                if(!_canvasGroup)
                {
                    _canvasGroup = gameObject.AddComponent<CanvasGroup>();
                }
                _canvasGroup.alpha = 0;
                _canvasGroup.DOFade(1, duration/2f).SetUpdate(deltaTimeIndependent).SetDelay(delay);
            }
        }

        public override void HideEffect(Action endCallback, float pDelay)
        {
            base.HideEffect(endCallback, pDelay);
            
            if(!_rectTransform)
                _rectTransform = GetComponent<RectTransform>();
            _rectTransform.DOAnchorPos(hiddenPosition, duration)
                .SetUpdate(deltaTimeIndependent)
                .SetEase(useCustomEase ? ease : Ease.OutQuad)
                .SetDelay(pDelay)
                .OnComplete(() =>
            {
                endCallback?.Invoke();
            });
            
            if (useFade)
            {
                _canvasGroup = GetComponent<CanvasGroup>();
                if(!_canvasGroup)
                {
                    _canvasGroup = gameObject.AddComponent<CanvasGroup>();
                }

                _canvasGroup.DOFade(0, duration/2f).SetUpdate(deltaTimeIndependent).SetDelay(pDelay + duration/2f);
            }
        }
    }
}
