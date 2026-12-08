using DG.Tweening;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Visual of the Feng-shui Bamboo (prefab, referenced by <see cref="GameConfig.bambooPrefab"/>).
    /// The prefab root is placed on the lane head slot; offset/scale the children freely.
    /// </summary>
    public class BambooView : MonoBehaviour
    {
        [Tooltip("Main visual (moved/faded on unlock, used as VFX position).")]
        [SerializeField] private Transform body;
        [SerializeField] private BambooRope rope;

        [Header("Unlock")]
        [SerializeField] private float flyHeight = 1.2f;
        [SerializeField] private float unlockDuration = 0.45f;
        [SerializeField] private Ease unlockEase = Ease.InBack;

        public Vector3 EffectPosition => Body.position;
        private Transform Body => body != null ? body : transform;

        public void Bind(TaskBoard board, int taskIndex)
        {
            if (rope != null) rope.Bind(board, taskIndex);
        }

        public void PlayUnlock()
        {
            if (rope != null) rope.Release();
            Body.DOMoveY(Body.position.y + flyHeight, unlockDuration).SetEase(unlockEase);
            foreach (var sr in Body.GetComponentsInChildren<SpriteRenderer>()) sr.DOFade(0f, unlockDuration);
        }

        private void OnDestroy() => Body.DOKill();
    }
}
