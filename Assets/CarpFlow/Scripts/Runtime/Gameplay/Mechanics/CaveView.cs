using DG.Tweening;
using TMPro;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Visual of the Underwater Cave (prefab, referenced by <see cref="GameConfig.cavePrefab"/>).
    /// Pure view: <see cref="CaveMechanic"/> owns the logic and only calls the methods below.
    /// </summary>
    public class CaveView : MonoBehaviour
    {
        [SerializeField] private TextMeshPro countLabel;
        [SerializeField] private string countFormat = "x{0}";
        [Tooltip("Where emitted fish appear. Falls back to the root position.")]
        [SerializeField] private Transform spawnPoint;

        [Header("Emit")]
        [SerializeField] private float punchScale = 0.15f;
        [SerializeField] private float punchDuration = 0.25f;
        [SerializeField] private int punchVibrato = 6;

        [Header("Close")]
        [SerializeField] private float closeDelay = 0.15f;
        [SerializeField] private float closeDuration = 0.35f;

        private Vector3 _baseScale;

        public Vector3 SpawnPosition => spawnPoint != null ? spawnPoint.position : transform.position;

        private void Awake() => _baseScale = transform.localScale;

        public void SetCount(int count)
        {
            if (countLabel != null) countLabel.text = string.Format(countFormat, count);
        }

        public void PlayEmit()
        {
            transform.DOKill(true);
            transform.localScale = _baseScale;
            transform.DOPunchScale(_baseScale * punchScale, punchDuration, punchVibrato);
        }

        /// <summary>Fades every renderer/text of the prefab, then deactivates it.</summary>
        public void Close()
        {
            transform.DOKill(true);
            var seq = DOTween.Sequence().SetTarget(this).SetDelay(closeDelay);
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>()) seq.Join(sr.DOFade(0f, closeDuration));
            foreach (var t in GetComponentsInChildren<TMP_Text>()) seq.Join(t.DOFade(0f, closeDuration));
            seq.OnComplete(() => gameObject.SetActive(false));
        }

        private void OnDestroy()
        {
            transform.DOKill();
            DOTween.Kill(this);
        }
    }
}
