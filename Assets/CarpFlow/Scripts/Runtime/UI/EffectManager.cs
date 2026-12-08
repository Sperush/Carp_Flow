using DG.Tweening;
using UnityEngine;

namespace CarpFlow
{
    public enum EffectType
    {
        Respiration,
        Bounce,
        Shake
    }

    public interface IEffectService
    {
        void Run(Transform target, Vector3 baseScale);
        void Stop(Transform target);
    }

    public class RespirationEffect : IEffectService
    {
        private Vector3 baseScale;
        public void Run(Transform target, Vector3 baseScale)
        {
            this.baseScale = baseScale;
            target.DOKill();
            target.DOScale(baseScale * 1.08f, 0.5f)
                  .SetEase(Ease.InOutSine)
                  .SetLoops(-1, LoopType.Yoyo)
                  .SetTarget(target);
        }

        public void Stop(Transform target)
        {
            target.DOKill();
            target.localScale = baseScale;
        }
    }

    public class EffectManager : MonoBehaviour
    {
        public EffectType activeEffect = EffectType.Respiration;
        private Vector3 baseScale;
        private IEffectService currentEffectService;

        void Awake()
        {
            baseScale = transform.localScale;
            SetEffectService(activeEffect);
        }

        private void OnEnable()
        {
            currentEffectService?.Run(transform, baseScale);
        }

        private void OnDisable()
        {
            currentEffectService?.Stop(transform);
        }

        public void SetEffectService(EffectType effectType)
        {
            switch (effectType)
            {
                case EffectType.Respiration:
                    currentEffectService = new RespirationEffect();
                    break;
                    // case EffectType.Bounce:
                    //     currentEffectService = new BounceEffect();
                    //     break;
            }
        }
    }
}