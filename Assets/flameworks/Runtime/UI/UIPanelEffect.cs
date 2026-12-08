using DG.Tweening;
using UnityEngine;
using System;

namespace Flameworks.Runtime.UI
{
    public class UIPanelEffect : UIEffect
    {
        [SerializeField] private RectTransform panel;
        [SerializeField] private float delay = 0f;
        [SerializeField] private float duration = 0.4f;
        [SerializeField] private bool canInteractWhileFading = true;
        private CanvasGroup _canvasGroup;

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
        }

        public override void ShowEffect()
        {
            base.ShowEffect();
            
            if (_canvasGroup == null)
            {
                _canvasGroup = GetComponent<CanvasGroup>();
            }

            _canvasGroup.DOKill();
            
            panel.transform.DOKill();
            
            _canvasGroup.interactable = canInteractWhileFading;

            _canvasGroup.alpha = 0;

            _canvasGroup.DOFade(1, duration).SetUpdate(deltaTimeIndependent).OnComplete(FinishShowEffect).SetDelay(delay);
            panel.transform.localScale = Vector3.one * 0.8f;
            panel.transform.DOScale(1, duration).SetUpdate(deltaTimeIndependent).SetDelay(delay).SetEase(Ease.OutBack);
        }
        
        public override void FinishShowEffect()
        {
            base.FinishShowEffect();
            _canvasGroup.interactable = true;
        }

        public override void HideEffect(Action endCallback, float pDelay)
        {
            base.HideEffect(endCallback, pDelay);

            _canvasGroup.DOFade(0, duration).OnComplete(()=>
            {
                endCallback?.Invoke();
            }).SetDelay(pDelay).SetUpdate(deltaTimeIndependent);
            
            panel.transform.DOScale(0.8f, duration).SetUpdate(deltaTimeIndependent).SetDelay(pDelay).SetEase(Ease.InBack);
        }
    }
}