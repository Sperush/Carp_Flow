using DG.Tweening;
using UnityEngine;

namespace CarpFlow.UI
{
    /// <summary>Attention badge that pulses while visible.</summary>
    public class RedDot : MonoBehaviour
    {
        private void Awake() => UIView.EnsureSubCanvas(gameObject, interactive: false);

        private void OnEnable()
        {
            transform.DOKill();
            transform.localScale = Vector3.one;
            transform.DOScale(1.2f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }

        private void OnDisable() => transform.DOKill();
    }
}
