using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound Fish Card item cloned from FishCardTemplate in LaneBoardView.
    /// Supports pointer clicks (brush / right-click erase) and drag-and-drop.
    /// </summary>
    public sealed class FishCardView : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private RectTransform root;
        [SerializeField] private Image bgImage;
        [SerializeField] private TMP_Text indexText;
        [SerializeField] private KoiIconWidget koiIcon;
        [SerializeField] private TMP_Text colorNameText;
        [SerializeField] private GameObject cloudBadge;
        [SerializeField] private GameObject schoolBadge;
        [SerializeField] private TMP_Text schoolText;
        [SerializeField] private GameObject caveBadge;

        private LaneBoardView _owner;
        private int _laneIndex;
        private int _fishIndex;
        private int _section;
        private int _sectionOffset;

        public RectTransform Root => root != null ? root : (RectTransform)transform;
        public int RawFishIndex => _fishIndex;
        public int Section => _section;
        public int SectionOffset => _sectionOffset;

        public void Wire(
            RectTransform rt,
            Image bg,
            TMP_Text idxTxt,
            KoiIconWidget koi,
            TMP_Text colorNameTxt,
            GameObject cloudGo,
            GameObject schoolGo,
            TMP_Text schoolTxt,
            GameObject caveGo)
        {
            root = rt;
            bgImage = bg;
            indexText = idxTxt;
            koiIcon = koi;
            colorNameText = colorNameTxt;
            cloudBadge = cloudGo;
            schoolBadge = schoolGo;
            schoolText = schoolTxt;
            caveBadge = caveGo;
        }

        public void Bind(
            LaneBoardView owner,
            ToolTheme theme,
            int laneIdx,
            int fishIdx,
            string indexLabel,
            bool highlightHead,
            int section,
            int sectionOffset,
            FishSpec spec,
            bool inCave,
            bool isSelected,
            bool dimmed)
        {
            _owner = owner;
            _laneIndex = laneIdx;
            _fishIndex = fishIdx;
            _section = section;
            _sectionOffset = sectionOffset;

            if (isSelected)
                bgImage.color = ToolTheme.SurfaceSelected;
            else if (inCave)
                bgImage.color = ToolTheme.SurfaceCaveTint;
            else
                bgImage.color = ToolTheme.SurfaceCard;

            indexText.text = indexLabel;
            indexText.color = highlightHead ? ToolTheme.AccentPrimary : ToolTheme.TextMuted;

            koiIcon.SetColor(spec.color, theme);
            colorNameText.text = ToolTheme.GetColorShortName(spec.color);
            colorNameText.color = dimmed ? ToolTheme.TextSecondary : ToolTheme.TextPrimary;

            cloudBadge.SetActive(spec.cloud);
            bool hasSchool = spec.magneticSchoolCount > 1;
            schoolBadge.SetActive(hasSchool);
            if (hasSchool)
                schoolText.text = $"×{spec.magneticSchoolCount}";
            caveBadge.SetActive(inCave);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.dragging) return;
            _owner?.HandleFishClick(_laneIndex, _fishIndex, eventData.button);
        }

        public void OnBeginDrag(PointerEventData eventData) =>
            _owner?.BeginFishDrag(_laneIndex, _fishIndex, eventData);

        public void OnDrag(PointerEventData eventData) =>
            _owner?.UpdateFishDrag(eventData);

        public void OnEndDrag(PointerEventData eventData) =>
            _owner?.EndFishDrag(eventData);
    }
}
