using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Flameworks.Runtime.UI
{
    public class UIZoom : UIEffect
    {
        [SerializeField] private Vector3 startScale = Vector3.zero;
        [SerializeField] private Vector3 endScale = Vector3.one;
        [SerializeField] private bool useCustomCurve = false;
        [SerializeField] private bool useFade = false;
        [SerializeField] private Ease curve = Ease.OutBack;
        [SerializeField] private float duration = 0.5f;
        [SerializeField] private float delay = 0f;
        [SerializeField] private float closeDuration = 0.5f;

        public override void ShowEffect()
        {
            base.ShowEffect();
            
            transform.DOKill();
            
            if (useCustomCurve)
            {
                transform.localScale = startScale;
                transform.DOScale(endScale, duration).SetEase(curve).SetUpdate(deltaTimeIndependent).SetDelay(delay).OnComplete(FinishShowEffect);
            }
            else
            {
                transform.localScale = startScale;
                transform.DOScale(endScale, duration).SetUpdate(deltaTimeIndependent).SetDelay(delay).OnComplete(FinishShowEffect);
            }

            if (!useFade) return;
            var canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            canvasGroup.DOKill();
            canvasGroup.alpha = 0;
            canvasGroup.DOFade(1, duration).SetUpdate(deltaTimeIndependent);
        }

        public override void HideEffect(System.Action endCallback, float pDelay)
        {
            base.HideEffect(endCallback, pDelay);
            
            transform.DOKill();
            
            if (useCustomCurve)
            {
                transform.DOScale(startScale, closeDuration).SetEase(curve).OnComplete(() =>
                {
                    endCallback?.Invoke();
                }).SetUpdate(deltaTimeIndependent);
            }
            else
            {
                transform.DOScale(startScale, closeDuration).OnComplete(() =>
                {
                    endCallback?.Invoke();
                }).SetUpdate(deltaTimeIndependent);
            }

            if (!useFade) return;
            var canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            canvasGroup.DOKill();
            canvasGroup.DOFade(0, closeDuration).SetUpdate(deltaTimeIndependent);
        }
    }
}