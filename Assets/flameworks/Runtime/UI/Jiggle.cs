using UnityEngine;
using DG.Tweening;

namespace Flameworks.Runtime.UI
{
    public class Jiggle : MonoBehaviour
    {
        [Header("Jiggle Configuration")]
        [SerializeField] private float strength = 0.2f;
        [SerializeField] private float frequency = 2.0f;
        [SerializeField] private bool playOnEnable = true;
        [SerializeField] private bool loopJiggle = true;
        
        private RectTransform _rectTransform;
        private Vector3 _originalScale;
        private Sequence _jiggleSequence;
        
        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            _originalScale = _rectTransform.localScale;
        }
        
        private void OnEnable()
        {
            if (playOnEnable)
            {
                StartJiggle();
            }
        }
        
        private void OnDisable()
        {
            StopJiggle();
        }
        
        public void StartJiggle()
        {
            StopJiggle();
            
            float duration = 1f / frequency;
            
            _jiggleSequence = DOTween.Sequence();
            
            // Scale up
            _jiggleSequence.Append(_rectTransform.DOScale(_originalScale * (1f + strength), duration * 0.5f).SetEase(Ease.OutQuad));
            
            // Scale down
            _jiggleSequence.Append(_rectTransform.DOScale(_originalScale, duration * 0.5f).SetEase(Ease.InOutQuad));
            
            if (loopJiggle)
            {
                _jiggleSequence.SetLoops(-1);
            }
        }
        
        public void StopJiggle()
        {
            if (_jiggleSequence != null && _jiggleSequence.IsActive())
            {
                _jiggleSequence.Kill();
                _jiggleSequence = null;
            }
            
            if (_rectTransform != null)
            {
                _rectTransform.localScale = _originalScale;
            }
        }

        public void SetJiggleParameters(float newStrength, float newFrequency)
        {
            strength = newStrength;
            frequency = newFrequency;
            
            if (_jiggleSequence != null && _jiggleSequence.IsActive())
            {
                StartJiggle(); // Restart with new parameters
            }
        }
    }
}