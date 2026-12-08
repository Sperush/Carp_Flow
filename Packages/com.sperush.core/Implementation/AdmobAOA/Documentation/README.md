# Sperush Advertisement Admob AOA Module

This package contains the Admob App Open Ads (AOA) module for the Sperush SDK.

## Setup

1.  **Google Mobile Ads App ID**:
    -   Go to menu `Assets` -> `Google Mobile Ads` -> `Settings`.
    -   Enter your `Android` and `iOS` App ID (from AdMob dashboard).
    -

2.  **Configuration**:
    -   Go to menu `Sperush` -> `Advertisement` -> `AdMob AOA Config`.
    -   This will select the `AdMobAoaConfig` asset.
    -   Enter your `Android` and `iOS` Ad Unit IDs.
    -   Toggle `Is Aoa Enabled` to control the feature.

## Usage

> [!IMPORTANT]
> **AOA is fully AUTOMATED.**
> You do **NOT** need to call any methods manually to show App Open Ads. The module automatically handles Loading and Showing process when the app resumes.

1.  **Scene Setup**:
    -   Go to `Packages/com.sperush.advertisement.admob-aoa-module/Prefabs`.
    -   Drag the `Sperush.Advertisement.AdMobAoa.prefab` into your first scene (initialization scene).
    -   The Prefab contains the `SperushAdsAoa` component which handles everything automatically.
    -   **Important**: If you are upgrading, ensure the Prefab has the `SperushAdsAoa` script attached (formerly `AdMobAoaManager`).

2.  **Runtime Behavior**:
    -   **Auto-Load**: The component initializes Google Mobile Ads and loads an AOA when `MaxInitializedEvent` is triggered or on Start if configured.
    -   **Auto-Show**: Listens for `OnApplicationPause` (Resume) to show AOA. It checks `AdStatic.IsFullScreenAdShowing()` to avoid showing overlapping ads.
    -   **Persistence**: The object marks itself as `DontDestroyOnLoad`.

3.  **Manual Control**:
    ```csharp
    // Show manually
   SperushAdsAoa.Instance.ShowAoaIfReady();
    ```
