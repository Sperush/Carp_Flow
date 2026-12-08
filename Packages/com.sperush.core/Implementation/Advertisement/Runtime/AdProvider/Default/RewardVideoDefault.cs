using System;
using System.Collections;
using UnityEngine;

namespace Sperush.Advertisement
{
    internal class RewardVideoDefault : AdProviderBase, IRewardedVideoProvider
    {
        private AdUnitRewarded _unit;
        int _retryCount;
        Coroutine _retryLoadCoroutine;
        internal double Ecpm => _unit.Ecpm;
        public AdUnit[] AllIds => new AdUnit[] { _unit };

        internal RewardVideoDefault(string id)
        {
            _unit = new AdUnitRewarded();
            _unit.SetAdId(id);
            _unit.Init();

            StartOpportunity();

            Load();
            SperushGo.Instance.StartCoroutine(AutoLoadCoroutine());
        }

        IEnumerator AutoLoadCoroutine()
        {
            // wait 60s
            var wait = new WaitForSeconds(60);
            while (true)
            {
                yield return wait;
                Load();
            }
        }

        void Load()
        {
            if (IsReady) return;
            if (_unit.IsLoading) return;
            _unit.Load(OnLoaded, OnLoadFailed);
        }

        private void OnLoaded(MaxSdkBase.AdInfo info)
        {
            _retryCount = 0;

            OpportunitySuccess();
        }

        private void OnLoadFailed(MaxSdkBase.ErrorInfo errorInfo)
        {
            _retryCount++;
            var retryDelay = Math.Max(4f, (float)Math.Pow(2, Math.Min(6, _retryCount)));
            if (_retryLoadCoroutine != null)
                SperushGo.Instance.StopCoroutine(_retryLoadCoroutine);
            _retryLoadCoroutine = SperushGo.Instance.StartCoroutine(LoadDelay(retryDelay));

            IEnumerator LoadDelay(float delay)
            {
                yield return new WaitForSeconds(delay);
                _retryLoadCoroutine = null;
                Load();
            }
        }

        public bool IsReady
        {
            get
            {
                if (_unit == null) return false;
                return _unit.IsReady;
            }
        }

        public bool Show(Action onReceive)
        {
            if (!IsReady)
            {
                return false;
            }

            _unit.SetOnClose(OnClosed);
            _unit.SetOnReceived(onReceive);
            _unit.SetOnShowSuccess(OpportunityShowSuccess);
            _unit.SetOnShowFail(OpportunityShowFail);
            AdDebugger.Log("Show Rewarded Video");
            return _unit.Show();
        }

        internal void SetOnClose(Action onClose) => _onClose = onClose;

        void OnClosed()
        {
            _onClose?.Invoke();
            _onClose = null;
            Load();
        }

        private Action _onReceived, _onClose;
        protected override EAdFormat Format => EAdFormat.RewardedVideo;
        protected override bool IsOpportunitySuccess() => IsReady;
    }
}