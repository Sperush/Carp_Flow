using DG.Tweening;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Sagging rope from an anchor to the task slot currently showing the linked task. Hidden while the task is
    /// still queued. Color / width / material / sorting / point count are edited on the LineRenderer itself.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class BambooRope : MonoBehaviour
    {
        [Tooltip("Rope start. Falls back to this transform.")]
        [SerializeField] private Transform anchor;
        [Tooltip("Offset added to the target slot position (world units).")]
        [SerializeField] private Vector3 targetOffset;
        [SerializeField] private float sag = 0.35f;
        [SerializeField] private float swayAmplitude = 0.05f;
        [SerializeField] private float swaySpeed = 1.6f;
        [SerializeField] private float fadeDuration = 0.3f;

        private LineRenderer _line;
        private TaskBoard _board;
        private int _taskIndex = -1;
        private float _phase;
        private bool _released;
        private Vector3 _snapStartA;
        private Vector3 _snapStartB;
        private Vector3 _snapMid;

        private void Awake()
        {
            _line = GetComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.enabled = false;
            _phase = Random.value * 10f;
        }

        public void Bind(TaskBoard board, int taskIndex)
        {
            _board = board;
            _taskIndex = taskIndex;
        }

        /// <summary>Snaps the rope in half from the middle, recoiling both ends outward toward their anchors before fading out.</summary>
        public void Release()
        {
            if (_released) return;
            _released = true;

            var slot = _board != null ? FindSlot() : null;
            _snapStartA = (anchor != null ? anchor : transform).position;
            _snapStartB = slot != null ? (slot.transform.position + targetOffset) : (_snapStartA + new Vector3(0f, 2.2f, 0f));
            _snapMid = (_snapStartA + _snapStartB) * 0.5f + new Vector3(0f, -sag, 0f);
            _line.enabled = true;

            Color s = _line.startColor, e = _line.endColor;
            float a0 = s.a, a1 = e.a;
            int n = Mathf.Max(4, _line.positionCount);
            if (_line.positionCount != n) _line.positionCount = n;

            DOTween.To(() => 0f, t =>
                {
                    // Recoil from center (_snapMid) back toward endpoints (_snapStartA and _snapStartB) with elastic snap
                    float recoil = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.35f));
                    float whip = Mathf.Sin(t * Mathf.PI) * 0.28f;
                    Vector3 curMidA = Vector3.Lerp(_snapMid, _snapStartA, recoil) + new Vector3(-whip, whip * 0.5f, 0f);
                    Vector3 curMidB = Vector3.Lerp(_snapMid, _snapStartB, recoil) + new Vector3(whip, -whip * 0.5f, 0f);

                    int half = n / 2;
                    for (int i = 0; i < n; i++)
                    {
                        if (i < half)
                        {
                            float u = half > 1 ? i / (float)(half - 1) : 0f;
                            _line.SetPosition(i, Vector3.Lerp(_snapStartA, curMidA, u));
                        }
                        else
                        {
                            float u = (n - half) > 1 ? (i - half) / (float)(n - half - 1) : 1f;
                            _line.SetPosition(i, Vector3.Lerp(curMidB, _snapStartB, u));
                        }
                    }

                    float alphaMul = 1f - Mathf.Clamp01((t - 0.25f) / 0.75f);
                    s.a = a0 * alphaMul;
                    e.a = a1 * alphaMul;
                    _line.startColor = s;
                    _line.endColor = e;
                }, 1f, Mathf.Max(0.32f, fadeDuration))
                .SetTarget(this)
                .OnComplete(() => Destroy(gameObject));
        }

        private void LateUpdate()
        {
            if (_released || _board == null) return;
            var slot = FindSlot();
            _line.enabled = slot != null;
            if (slot == null) return;

            Vector3 a = (anchor != null ? anchor : transform).position;
            Vector3 b = slot.transform.position + targetOffset;
            float sway = Mathf.Sin((Time.time + _phase) * swaySpeed) * swayAmplitude;
            Vector3 mid = (a + b) * 0.5f + new Vector3(sway, -sag, 0f);
            int n = _line.positionCount;
            for (int i = 0; i < n; i++)
            {
                float t = n > 1 ? i / (n - 1f) : 0f;
                float u = 1f - t;
                _line.SetPosition(i, u * u * a + 2f * u * t * mid + t * t * b);
            }
        }

        private TaskSlot FindSlot()
        {
            var slots = _board.Slots;
            for (int i = 0; i < _board.SlotCount && i < slots.Count; i++)
            {
                if (slots[i] != null && slots[i].TaskIndex == _taskIndex) return slots[i];
            }
            return null;
        }

        private void OnDestroy() => DOTween.Kill(this);
    }
}
