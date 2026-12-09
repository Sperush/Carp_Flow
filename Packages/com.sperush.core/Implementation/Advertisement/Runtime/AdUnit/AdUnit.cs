using System;
using UnityEngine;

namespace Sperush.Advertisement
{
    internal abstract class AdUnit
    {
        internal string AdId { get; private set; }
        internal string Identifier { get; private set; }
        internal EAdUnitState State { get; private set; } = EAdUnitState.None;

        internal bool IsReady
        {
            get
            {
                if (!_firstLoad) return false;
                return IsReadyInternal;
            }
        }

        internal double Ecpm { get; private set; } = 0;
        internal MaxSdk.AdInfo AdInfo { get; private set; }
        internal bool IsLoading { get; private set; }
        internal double BidPrice { get; private set; }
        protected abstract EAdFormat Format { get; }
        protected abstract bool IsReadyInternal { get; }
        protected abstract void InternalLoad();
        protected abstract void InternalShow();
        protected abstract float ShowDelay { get; }

        private bool _firstLoad;
        private int _loadAttempts = 0;
        private float _editorLoadFailChange = 0f;

        Action<MaxSdkBase.AdInfo> _onLoadSuccess;
        Action<MaxSdkBase.ErrorInfo> _onLoadFail;
        Action<MaxSdk.AdInfo> _onShowSuccess;
        Action<MaxSdk.ErrorInfo> _onShowFail;
        Action _onClose;


        internal void Init()
        {
            RegisterCallback();
        }

        internal void SetAdId(string adId) => AdId = adId;
        internal void SetIdentifier(string identifier) => Identifier = identifier;
        internal void SetEditorLoadFailChange(float change) => _editorLoadFailChange = change;
        internal void SetBidPrice(double bidPrice) => BidPrice = bidPrice;

        internal void Load(Action<MaxSdkBase.AdInfo> onSuccess = null, Action<MaxSdkBase.ErrorInfo> onFail = null)
        {
            if (IsReady)
            {
                onFail?.Invoke(null);
                return;
            }

            if (IsLoading)
                return;

            AdDebugger.LogSilly("Load: " + Identifier + "_" + AdId);
            IsLoading = true;
            _loadAttempts++;
            _onLoadSuccess = onSuccess;
            _onLoadFail = onFail;
            State = EAdUnitState.Loading;


            AdTrackMax.TrackAdRequestEvent(Format, AdId);

            if (Application.isEditor)
            {
                var random = UnityEngine.Random.Range(0f, 1f);
                if (random < _editorLoadFailChange)
                {
                    SperushGo.Instance.InvokeDelay(EditorLoadFail, 2f);
                    return;
                }

                void EditorLoadFail()
                {
                    OnLoadFailed(Format, null);
                }
            }

            _firstLoad = true;
            InternalLoad();
        }

        internal bool Show()
        {
            if (!IsReady)
            {
                return false;
            }

            AdDebugger.Log("Show: " + Identifier + "_" + AdId);
            State = EAdUnitState.Showing;
            AdTrackMax.TrackAdShowEvent(Format, AdInfo);

            SperushGo.Instance.InvokeDelay(InternalShow, ShowDelay);
            return true;
        }

        protected virtual void RegisterCallback()
        {
            AdCallback.RegisterOnAdLoadedEvent(AdId, OnLoaded);
            AdCallback.RegisterOnAdLoadFailedEvent(AdId, OnLoadFailed);
            AdCallback.RegisterOnAdDisplayedEvent(AdId, OnShowSuccess);
            AdCallback.RegisterOnAdDisplayFailedEvent(AdId, OnDisplayFailed);
            AdCallback.RegisterOnAdHiddenEvent(AdId, OnHidden);
            AdCallback.RegisterOnAdClickedEvent(AdId, OnClicked);
        }

        void OnLoaded(EAdFormat format, MaxSdkBase.AdInfo adInfo)
        {
            IsLoading = false;
            AdInfo = adInfo;
            if (Application.isEditor)
            {
                if (BidPrice <= 0.001d) Ecpm = UnityEngine.Random.Range(0f, 3f);
                else Ecpm = BidPrice * UnityEngine.Random.Range(0.95f, 1.05f);
            }
            else
            {
                Ecpm = adInfo.Revenue * 1000;
            }

            _onLoadSuccess?.Invoke(AdInfo);
            _onLoadSuccess = null;
            State = EAdUnitState.Loaded;

            AdTrackMax.TrackAdLoadSuccessEvent(Format, AdInfo, BidPrice);
        }

        void OnLoadFailed(EAdFormat format, MaxSdkBase.ErrorInfo error)
        {
            AdTrackMax.TrackAdLoadFailEvent(Format, AdId, error);
            IsLoading = false;
            _onLoadFail?.Invoke(error);
            _onLoadFail = null;
            State = EAdUnitState.LoadFailed;
        }

        void OnShowSuccess(EAdFormat adFormat, MaxSdkBase.AdInfo adInfo)
        {
            _onShowSuccess?.Invoke(AdInfo);
            _onShowSuccess = null;
            State = EAdUnitState.Displayed;

            Ecpm = 0;
            AdInfo = null;
        }

        protected virtual void OnAdHidden() { }
        protected virtual void OnAdDisplayFailed() { }

        void OnDisplayFailed(EAdFormat format, MaxSdkBase.ErrorInfo error, MaxSdkBase.AdInfo info)
        {
            OnAdDisplayFailed();
            InvokeOnClose();

            // invoke show fail
            _onShowFail?.Invoke(error);
            _onShowFail = null;
            State = EAdUnitState.DisplayFailed;
        }

        void OnHidden(EAdFormat format, MaxSdkBase.AdInfo info)
        {
            State = EAdUnitState.Hidden;
            AdTrackMax.TrackAdShowEndEvent(format, info);
            InvokeOnClose();
            OnAdHidden();
        }

        void OnClicked(EAdFormat format, MaxSdkBase.AdInfo info)
        {
            AdTrackMax.TrackAdClickEvent(format, info);
        }

        void InvokeOnClose()
        {
            _onClose?.Invoke();
            _onClose = null;
        }

        internal void SetOnClose(Action onClose) => _onClose = onClose;
        internal void SetOnShowSuccess(Action<MaxSdk.AdInfo> onSuccess) => _onShowSuccess = onSuccess;
        internal void SetOnShowFail(Action<MaxSdk.ErrorInfo> onFail) => _onShowFail = onFail;
    }

    public enum EAdUnitState
    {
        None,
        Loading,
        Loaded,
        LoadFailed,
        Showing,
        Displayed,
        DisplayFailed,
        Hidden,
    }
}