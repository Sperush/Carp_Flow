using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound Lane Column container holding serialized references to its header, mechanic pills,
    /// scrollable fish list container, cave divider, and footer action buttons.
    /// </summary>
    public sealed class LaneColumnView : MonoBehaviour
    {
        [SerializeField] private RectTransform root;
        [SerializeField] private Image columnBg;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private Button caveBtn;
        [SerializeField] private TMP_Text caveBtnText;
        [SerializeField] private Button bambooBtn;
        [SerializeField] private TMP_Text bambooBtnText;
        [SerializeField] private GameObject lockBanner;
        [SerializeField] private TMP_Text lockBannerText;
        [SerializeField] private RectTransform scrollContent;
        [SerializeField] private RectTransform caveDivider;
        [SerializeField] private TMP_Text caveDividerText;
        [SerializeField] private Button caveUpBtn;
        [SerializeField] private Button caveDownBtn;
        [SerializeField] private RectTransform caveEndDivider;
        [SerializeField] private TMP_Text caveEndDividerText;
        [SerializeField] private Button addFishBtn;
        [SerializeField] private Button playtestTapBtn;
        [SerializeField] private TMP_Text playtestTapBtnText;

        public RectTransform Root => root != null ? root : (RectTransform)transform;
        public Image ColumnBg => columnBg;
        public TMP_Text TitleText => titleText;
        public TMP_Text CountText => countText;
        public Button CaveBtn => caveBtn;
        public TMP_Text CaveBtnText => caveBtnText;
        public Button BambooBtn => bambooBtn;
        public TMP_Text BambooBtnText => bambooBtnText;
        public GameObject LockBanner => lockBanner;
        public TMP_Text LockBannerText => lockBannerText;
        public RectTransform ScrollContent => scrollContent;
        public RectTransform CaveDivider => caveDivider;
        public TMP_Text CaveDividerText => caveDividerText;
        public Button CaveUpBtn => caveUpBtn;
        public Button CaveDownBtn => caveDownBtn;
        public RectTransform CaveEndDivider => caveEndDivider;
        public TMP_Text CaveEndDividerText => caveEndDividerText;
        public Button AddFishBtn => addFishBtn;
        public Button PlaytestTapBtn => playtestTapBtn;
        public TMP_Text PlaytestTapBtnText => playtestTapBtnText;

        public void Wire(
            RectTransform rt,
            Image colBg,
            TMP_Text titleTxt,
            TMP_Text countTxt,
            Button caveButton,
            TMP_Text caveTxt,
            Button bambooButton,
            TMP_Text bambooTxt,
            GameObject lockGo,
            TMP_Text lockTxt,
            RectTransform content,
            RectTransform caveDiv,
            TMP_Text caveDivTxt,
            Button caveUp,
            Button caveDown,
            RectTransform caveEndDiv,
            TMP_Text caveEndDivTxt,
            Button addBtn,
            Button ptTapBtn,
            TMP_Text ptTapTxt)
        {
            root = rt;
            columnBg = colBg;
            titleText = titleTxt;
            countText = countTxt;
            caveBtn = caveButton;
            caveBtnText = caveTxt;
            bambooBtn = bambooButton;
            bambooBtnText = bambooTxt;
            lockBanner = lockGo;
            lockBannerText = lockTxt;
            scrollContent = content;
            caveDivider = caveDiv;
            caveDividerText = caveDivTxt;
            caveUpBtn = caveUp;
            caveDownBtn = caveDown;
            caveEndDivider = caveEndDiv;
            caveEndDividerText = caveEndDivTxt;
            addFishBtn = addBtn;
            playtestTapBtn = ptTapBtn;
            playtestTapBtnText = ptTapTxt;
        }
    }
}
