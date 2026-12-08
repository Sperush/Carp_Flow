using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Flameworks.Runtime.UI
{
    public class UIAppearFromSide : UIEffect
    {
        [SerializeField] private float deltaX = 1000;
        [SerializeField] private float duration = 0.5f;
        [SerializeField] private float delay = 0;

        private Vector2 _originalPosition;
        private bool _originalPositionSet = false;
        private CanvasGroup _canvasGroup;

        public void SetDelay(float pDelay)
        {
            delay = pDelay;
        }

        public override void ShowEffect()
        {
            base.ShowEffect();
            if(_canvasGroup == null)
            {
                _canvasGroup = GetComponent<CanvasGroup>();
            }

            if(_canvasGroup == null)
            {
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            if(_canvasGroup != null)
            {
                _canvasGroup.alpha = 0;
                _canvasGroup.DOFade(1, duration).SetUpdate(deltaTimeIndependent).SetDelay(delay);
            }
            
            RectTransform rectTransform = GetComponent<RectTransform>();
            if(!_originalPositionSet)
            {
                _originalPosition = rectTransform.anchoredPosition;
                _originalPositionSet = true;
            }
            rectTransform.anchoredPosition = new Vector2(rectTransform.anchoredPosition.x + deltaX, rectTransform.anchoredPosition.y);
            rectTransform.DOAnchorPosX(_originalPosition.x, duration).SetUpdate(deltaTimeIndependent).OnComplete(() => FinishShowEffect()).SetDelay(delay);
        }

        public override void HideEffect(Action endCallback, float pDelay)
        {
            base.HideEffect(endCallback, pDelay);

            if(_canvasGroup == null)
            {
                _canvasGroup = GetComponent<CanvasGroup>();
            }

            if (_canvasGroup == null)
            {
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.DOFade(0, duration).SetUpdate(deltaTimeIndependent).SetDelay(pDelay);
            }

            RectTransform rectTransform = GetComponent<RectTransform>();
            rectTransform.DOAnchorPosX(_originalPosition.x - deltaX, duration).SetUpdate(deltaTimeIndependent).OnComplete(() => { endCallback?.Invoke(); rectTransform.anchoredPosition = _originalPosition; }).SetDelay(pDelay);
        }
    }
}
