namespace Sperush
{
    /// <summary>
    /// Provides functionality for tracking events and ad revenue using Adjust SDK.
    /// </summary>
    public interface IAdjustService : IGlobalService<IAdjustService>
    {
        /// <summary>
        /// Tracks a custom event with Adjust.
        /// </summary>
        /// <param name="adjustToken">The Adjust event token configured in the Adjust dashboard.</param>
        void TrackEvent(string adjustToken);
#if SPERUSH_IAP_PURCHASING_5
        /// <summary>
        /// Tracks an IAP purchase event with Adjust, including revenue and currency if available.
        /// </summary>
        /// <param name="order">The Unity IAP order containing product and receipt info.</param>
        void TrackEventIap(UnityEngine.Purchasing.Order order);
#elif SPERUSH_IAP_PURCHASING_4
        /// <summary>
        /// Tracks an IAP purchase event with Adjust, including revenue and currency if available.
        /// </summary>
        /// <param name="purchaseEventArgs">The Unity IAP purchase event args containing product and receipt info.</param>
        void TrackEventIap(UnityEngine.Purchasing.PurchaseEventArgs purchaseEventArgs);
#endif
        /// <summary>
        /// Gets the current campaign name associated with this install/session.
        /// </summary>
        /// <returns>The campaign name or an empty string if unavailable.</returns>
        string GetCampaign();
        /// <summary>
        /// Gets the Adjust unique device/user identifier.
        /// </summary>
        /// <returns>The Adjust ID string or an empty string if not initialized.</returns>
        string GetAdjustId();
        
        /// <summary>
        /// Gets the campaign type detected by the SDK or integration.
        /// </summary>
        /// <returns>A value of <see cref="ECampaignType"/> representing the campaign type.</returns>
        ECampaignType GetCampaignType();
        ECampaignType GetCampaignTypeV2();
    }
}