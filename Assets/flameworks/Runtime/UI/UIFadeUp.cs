using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Flameworks.Runtime.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public class UIFadeUp : UIEffect
    {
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
            
            _canvasGroup.interactable = canInteractWhileFading;

            _canvasGroup.alpha = 0;

            _canvasGroup.DOFade(1, duration).SetUpdate(deltaTimeIndependent).OnComplete(FinishShowEffect).SetDelay(delay);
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
        }
    }
}