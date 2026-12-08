using UnityEngine;
using UnityEngine.UI;

namespace Sperush.Advertisement
{
    class PanelAdMaxDebugger : MonoBehaviour
    {
        [SerializeField] private AdUnitVisualizer adUnitVisualizerPrefab;

        [SerializeField] private Transform interstitialContainer;
        [SerializeField] private Transform rewardedContainer;

        [SerializeField] private Button btnClose, btnShowInterstitial, btnShowRewarded;

        IDebuggerInterstitialProvider InterstitialProvider => IDebuggerInterstitialProvider.Instance;
        IDebuggerRewardProvider RewardProvider => IDebuggerRewardProvider.Instance;

        private void Start()
        {
            btnClose.onClick.AddListener(OnClickClose);
            btnShowInterstitial.onClick.AddListener(OnClickShowInterstitial);
            btnShowRewarded.onClick.AddListener(OnClickShowRewarded);

            InitAdIds();
        }

        void InitAdIds()
        {
            foreach (var id in InterstitialProvider.Ids)
            {
                var adUnitV = Instantiate(adUnitVisualizerPrefab, interstitialContainer);
                adUnitV.SetAdUnit(id);
                adUnitV.transform.SetAsLastSibling();
            }

            foreach (var id in RewardProvider.Ids)
            {
                var adUnitV = Instantiate(adUnitVisualizerPrefab, rewardedContainer);
                adUnitV.SetAdUnit(id);
                adUnitV.transform.SetAsLastSibling();
            }
        }

        private void OnClickShowRewarded()
        {
            IAdService.Instance.ShowRewardedVideo("visualier", OnRewarded);

            void OnRewarded()
            {
                Debug.Log("Rewarded");
            }
        }

        private void OnClickShowInterstitial()
        {
            IAdService.Instance.ShowInterstitial("visualier", OnInterstitialClosed);

            void OnInterstitialClosed()
            {
                Debug.Log("Interstitial closed");
            }
        }

        private void OnClickClose()
        {
            Destroy(gameObject);
        }


        internal static void Show()
        {
            var prefab = Resources.Load("PanelAdMaxDebugger");
            Instantiate(prefab);
        }
    }
}