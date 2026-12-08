using UnityEngine;
using UnityEngine.UI;
using Zego;
using Zego.Advertisement;

public class MyTestScript : MonoBehaviour
{
    [SerializeField] private Text txtInterStatus;
    [SerializeField] private Text txtRewardStatus;
    [SerializeField] private Button btnShowInter;
    [SerializeField] private Button btnShowReward;
    [SerializeField] private Button btnShowBanner;
    [SerializeField] private Button btnHideBanner;
    [SerializeField] private Button btnShowVisualizer;

    IAdService _adService;

    private void Start()
    {
        _adService = IAdService.Global;

        btnShowInter.onClick.AddListener(OnClickShowInter);
        btnShowReward.onClick.AddListener(OnClickShowReward);
        btnShowBanner.onClick.AddListener(OnClickShowBanner);
        btnHideBanner.onClick.AddListener(OnClickHideBanner);
        btnShowVisualizer.onClick.AddListener(OnClickShowVisualizer);
        
        _adService.Init();
    }

    private void OnClickShowVisualizer()
    {
        PanelAdUnitVisualizer.ShowVisualizer();
    }

    private void Update()
    {
        var isInterReady = _adService.IsInterstitialReady;
        var isRewardReady = _adService.IsRewardedVideoReady;

        txtInterStatus.text = isInterReady ? "Interstitial Ready" : "Interstitial Not Ready";
        txtRewardStatus.text = isRewardReady ? "Rewarded Video Ready" : "Rewarded Video Not Ready";
    }

    private void OnClickShowReward()
    {
        _adService.ShowRewardedVideo("Test", () => { Debug.Log("Rewarded Video Claimed"); });
    }

    private void OnClickShowInter()
    {
        _adService.ShowInterstitial("Test", () => { Debug.Log("Interstitial closed"); }, () => { Debug.Log("Interstitial sucess"); }, () => { Debug.Log("Interstitial failed"); });
    }

    private void OnClickShowBanner()
    {
        _adService.ShowBanner();
    }

    private void OnClickHideBanner()
    {
        _adService.HideBanner();
    }
}