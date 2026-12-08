// namespace Sperush
// {
//     internal static class AdLoadPermission
//     {
//         internal static bool CanLoadInterstitial =>
//             !IAdInterstitialLoadPermission.Exist || IAdInterstitialLoadPermission.Global.CanLoad;
//
//         internal static bool CanLoadRewarded =>
//             !IAdRewardedLoadPermission.Exist || IAdRewardedLoadPermission.Global.CanLoad;
//     }
//
//     public interface IAdInterstitialLoadPermission : IGlobalService<IAdInterstitialLoadPermission>
//     {
//         bool CanLoad { get; }
//     }
//
//     class AdInterstitialLoadPermissionValidator : IValidatorService<IAdInterstitialLoadPermission>
//     {
//         public EValidatorLevel Level => EValidatorLevel.Warning;
//     }
//
//     public interface IAdRewardedLoadPermission : IGlobalService<IAdRewardedLoadPermission>
//     {
//         bool CanLoad { get; }
//     }
//
//     class AdRewardedLoadPermissionValidator : IValidatorService<IAdRewardedLoadPermission>
//     {
//         public EValidatorLevel Level => EValidatorLevel.Warning;
//     }
// }