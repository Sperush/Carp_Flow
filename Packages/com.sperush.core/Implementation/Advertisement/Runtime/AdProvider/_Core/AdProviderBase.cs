namespace Sperush.Advertisement
{
    abstract class AdProviderBase
    {
        protected abstract EAdFormat Format { get; }

        protected void StartOpportunity()
        {
            AdTrack.StartOpportunity(Format);
            CheckOpportunitySuccess();
        }

        protected void OpportunitySuccess(MaxSdk.AdInfo info = null)
        {
            AdTrack.OpportunitySuccess(Format);
        }

        protected void OpportunityShowSuccess(MaxSdk.AdInfo info)
        {
            //AdTrackMax.TrackShowSuccessEvent(Format,info);
            StartOpportunity();
        }

        protected void OpportunityShowFail(MaxSdk.ErrorInfo errorInfo)
        {
            if (errorInfo == null) return;
            AdTrackMax.TrackAdShowFailEvent(
                Format,
                errorInfo);

            StartOpportunity();
        }

        void CheckOpportunitySuccess()
        {
            if (IsOpportunitySuccess()) OpportunitySuccess();
        }

        protected abstract bool IsOpportunitySuccess();
    }
}