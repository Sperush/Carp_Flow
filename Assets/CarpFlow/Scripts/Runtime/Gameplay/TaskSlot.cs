using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarpFlow.Gameplay
{
    /// <summary>One white task box under the gate: shows the required koi and the remaining count.</summary>
    public class TaskSlot : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer background;
        [SerializeField] private SpriteRenderer icon;
        [SerializeField] private TextMeshPro countText;
        [SerializeField] private SpriteRenderer highlight;
        [SerializeField] private Collider2D hitArea;
        [SerializeField] private SortingGroup sortingGroup;

        private KoiPalette _palette;
        private Vector3 _baseScale = Vector3.one * 0.7f;
        private bool _isSelectable;

        public int TaskIndex { get; private set; } = -1;
        public KoiColor Color { get; private set; }
        public int Remaining { get; private set; }
        public int Incoming { get; private set; }
        public int PreClaimed { get; private set; }
        public bool IsActive => TaskIndex >= 0 && Remaining > 0;
        public int Available => IsActive ? Remaining - Incoming : 0;
        public int UnclaimedAvailable => IsActive ? Mathf.Max(0, Remaining - Incoming - PreClaimed) : 0;

        private void Awake()
        {
            if (transform.localScale != Vector3.zero)
            {
                _baseScale = transform.localScale;
            }
        }

        public void Init(KoiPalette palette)
        {
            _palette = palette;
            SetEmpty();
            SetSelectable(false);
        }

        public void Assign(int taskIndex, TaskSpec task, bool animate)
        {
            TaskIndex = taskIndex;
            Color = task.color;
            Remaining = task.count;
            Incoming = 0;
            PreClaimed = 0;
            icon.gameObject.SetActive(true);
            KoiTint.Apply(icon, Color, _palette);
            countText.gameObject.SetActive(true);
            UpdateText();
            background.color = UnityEngine.Color.white;
            if (!animate) return;
            transform.DOKill(true);
            transform.localScale = _baseScale * 0.57f;
            transform.DOScale(_baseScale, 0.35f).SetEase(Ease.OutBack);
        }

        public void SetEmpty()
        {
            SetSelectable(false);
            TaskIndex = -1;
            Remaining = 0;
            Incoming = 0;
            PreClaimed = 0;
            if (icon != null) icon.gameObject.SetActive(false);
            if (countText != null) countText.gameObject.SetActive(false);
            if (background != null) background.color = new Color(1f, 1f, 1f, 0.45f);
        }

        public void Reserve()
        {
            PreClaimed = Mathf.Max(0, PreClaimed - 1);
            Incoming++;
        }

        public void Unreserve() => Incoming = Mathf.Max(0, Incoming - 1);

        /// <summary>
        /// Pre-Claim feedback at T=0ms when a matching fish is tapped from a lane:
        /// pulses the slot and spawns a subtle spirit glint so the player knows this slot need is claimed.
        /// </summary>
        public void PlayPreClaimPulse()
        {
            PreClaimed++;
            if (!_isSelectable)
            {
                transform.DOKill(true);
                transform.localScale = _baseScale;
                transform.DOPunchScale(_baseScale * 0.08f, 0.15f, 6, 0.5f);
            }
            if (background != null)
            {
                background.DOKill();
                background.color = new UnityEngine.Color(1f, 0.96f, 0.72f, 1f);
                background.DOColor(UnityEngine.Color.white, 0.22f);
            }
            CarpFlow.Core.Vfx.Spawn(VfxId.StarAppear, transform.position + new Vector3(0f, 0.15f, 0f), 0.35f);
        }

        /// <summary>Delivers one fish. Returns true when this delivery completed the task.</summary>
        public bool Deliver()
        {
            bool manageOrder = sortingGroup != null && !_isSelectable && sortingGroup.sortingOrder < SortOrder.Highlight;
            if (manageOrder) sortingGroup.sortingOrder = 10;
            Incoming = Mathf.Max(0, Incoming - 1);
            Remaining = Mathf.Max(0, Remaining - 1);
            UpdateText();
            transform.DOKill(true);
            if (manageOrder) sortingGroup.sortingOrder = 11;
            transform.DOPunchScale(Vector3.one * 0.18f, 0.25f, 6).OnComplete(() =>
            {
                if (sortingGroup != null && sortingGroup.sortingOrder == 11)
                    sortingGroup.sortingOrder = 10;
            });
            return Remaining == 0;
        }

        private void UpdateText()
        {
            if (countText != null) countText.text = Remaining.ToString();
        }

        public void SetSelectable(bool on)
        {
            if (_isSelectable == on) return;
            _isSelectable = on;

            transform.DOKill();
            DOTween.Kill(this);
            if (on)
            {
                transform.DOScale(_baseScale * 1.15f, 0.4f)
                         .SetEase(Ease.InOutSine)
                         .SetLoops(-1, LoopType.Yoyo);
            }
            else
            {
                transform.localScale = _baseScale;
            }

            if (sortingGroup != null)
            {
                sortingGroup.sortingOrder = on ? 60 : 10;
            }

            if (highlight != null)
            {
                highlight.DOKill();
                DOTween.Kill(highlight);
                if (highlight.transform != null)
                {
                    highlight.transform.DOKill();
                    DOTween.Kill(highlight.transform);
                }
                highlight.gameObject.SetActive(on);

                if (on)
                {
                    // Highlight must be BEHIND background so it never covers the icon or text!
                    int bgOrder = background != null ? background.sortingOrder : 10;
                    highlight.sortingOrder = bgOrder - 1; // 9: behind Background (10), Icon (11), Text (12)

                    // Scale highlight up & down (breathing glow around slot)
                    highlight.transform.localScale = Vector3.one * 1.12f;
                    highlight.transform.DOScale(Vector3.one * 1.28f, 0.4f)
                             .SetEase(Ease.InOutSine)
                             .SetLoops(-1, LoopType.Yoyo);

                    // Blink / pulse alpha
                    highlight.color = new Color(1f, 0.85f, 0.2f, 0.9f);
                    highlight.DOFade(0.25f, 0.4f)
                             .SetEase(Ease.InOutSine)
                             .SetLoops(-1, LoopType.Yoyo);
                }
                else
                {
                    highlight.transform.localScale = Vector3.one * 1.08f;
                }
            }
        }

        public bool HitTest(Vector2 world)
        {
            Vector2 d = (Vector2)transform.position - world;
            return d.sqrMagnitude < 1.21f;
        }

        private void OnDisable()
        {
            _isSelectable = false;
            transform.DOKill();
            transform.localScale = _baseScale;
            if (highlight != null)
            {
                highlight.DOKill();
                highlight.transform.DOKill();
                highlight.gameObject.SetActive(false);
            }
        }
    }
}
