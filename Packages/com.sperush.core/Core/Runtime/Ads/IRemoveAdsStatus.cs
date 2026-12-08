// namespace Sperush
// {
//     public interface IRemoveAdsStatus : IGlobalService<IRemoveAdsStatus>
//     {
//         bool IsRemoveAds { get; }
//     }
//
//     internal static class RemoveAdsStatus
//     {
//         internal static bool IsRemoveAds => IRemoveAdsStatus.Exist && IRemoveAdsStatus.Global.IsRemoveAds;
//     }
//
//     class RemoveAdsStatusValidator : IValidatorService<IRemoveAdsStatus>
//     {
//         public EValidatorLevel Level => EValidatorLevel.Warning;
//     }
// }