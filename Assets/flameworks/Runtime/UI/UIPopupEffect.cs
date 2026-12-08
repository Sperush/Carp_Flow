using DG.Tweening;
using UnityEngine;
using System;

namespace Flameworks.Runtime.UI
{
    public class UIPopupEffect : UIEffect
    {
        [Header("Popup Settings")]
        [SerializeField] private RectTransform panel;
        [SerializeField] private float delay = 0f;
        [SerializeField] private float duration = 0.25f; // Faster default for snappy popup
        [SerializeField] private bool canInteractWhileFading = true;
        
        [Header("Animation Settings")]
        [SerializeField] private float startScale = 0.5f; // Smaller start scale for better pop
        [SerializeField] private float bounceOvershoot = 2.0f; // More bounce by default
        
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
            
            panel.transform.localScale = Vector3.one * startScale;
            panel.transform.DOScale(1, duration).SetUpdate(deltaTimeIndependent).SetDelay(delay).SetEase(Ease.OutBack, bounceOvershoot);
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
            
            panel.transform.DOScale(startScale, duration).SetUpdate(deltaTimeIndependent).SetDelay(pDelay).SetEase(Ease.InBack, bounceOvershoot);
        }
    }
}
