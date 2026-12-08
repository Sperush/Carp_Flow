 using System.Collections.Generic;
using UnityEngine;

namespace Flameworks.Runtime.Utils
{
    /// <summary>
    /// Manages graphics quality settings for mobile devices (Android & iOS) and respects manual user overrides via PlayerPrefs.
    /// Performs initial automatic quality assessment based on hardware heuristics if no user setting is saved.
    /// Allows manual setting via public methods, saving the choice persistently.
    /// Optionally includes a runtime FPS check to downgrade quality *only when running in automatic mode*.
    /// Attach this script to a persistent GameObject. Configure Quality Levels ("Low", "Medium", "High" by default) in Project Settings -> Quality.
    /// </summary>
    /// <remarks>
    /// - If a user manually selects a quality level, automatic detection and runtime FPS checks are disabled until reset.
    /// - User preference is saved using PlayerPrefs (<see cref="USER_QUALITY_PREF_KEY"/>).
    /// - Keyword lists for automatic detection still require maintenance for new hardware. Predictive keywords are speculative.
    /// - Enhanced Android fallback logic (using RAM/CPU when GPU is unknown) carries a risk of overestimating performance; test thoroughly.
    /// </remarks>
    public class QualityManager : MonoBehaviour
    {
        public static QualityManager instance;
        
        // --- Constants ---
        /// <summary>
        /// PlayerPrefs key used to store the user's manually selected quality level index.
        /// A value of <see cref="AUTOMATIC_QUALITY_INDEX"/> (-1) indicates no manual setting (use automatic detection).
        /// </summary>
        private const string USER_QUALITY_PREF_KEY = "UserQualityLevelIndex";

        /// <summary>
        /// Special value stored in PlayerPrefs (<see cref="USER_QUALITY_PREF_KEY"/>) when automatic quality detection should be used.
        /// </summary>
        private const int AUTOMATIC_QUALITY_INDEX = -1;


        /// <summary>
        /// Estimated performance tier of the device, used during automatic detection.
        /// </summary>
        public enum PerformanceTier
        {
            /// <summary>Device tier could not be determined based on available information.</summary>
            Unknown,
            /// <summary>Device estimated to be low performance, suitable for lowest quality settings.</summary>
            Low,
            /// <summary>Device estimated to be medium performance, suitable for balanced quality settings.</summary>
            Medium,
            /// <summary>Device estimated to be high performance, suitable for highest quality settings.</summary>
            High
        }

        [Header("Quality Level Names (Case Insensitive)")]
        /// <summary>
        /// Name of the lowest quality level defined in Project Settings -> Quality. Must match exactly (case-insensitive).
        /// </summary>
        [Tooltip("Name of the lowest quality level defined in Project Settings -> Quality")]
        public string lowQualityName = "Low";

        /// <summary>
        /// Name of the medium quality level defined in Project Settings -> Quality. Must match exactly (case-insensitive).
        /// </summary>
        [Tooltip("Name of the medium quality level defined in Project Settings -> Quality")]
        public string mediumQualityName = "Medium";

        /// <summary>
        /// Name of the high quality level defined in Project Settings -> Quality. Must match exactly (case-insensitive).
        /// </summary>
        [Tooltip("Name of the highest quality level defined in Project Settings -> Quality")]
        public string highQualityName = "High";
        
        /// <summary>
        ///  Name of the ultra quality level defined in Project Settings -> Quality. Must match exactly (case-insensitive).
        /// </summary>
        [Tooltip("Name of the ultra quality level defined in Project Settings -> Quality")]
        public string ultraQualityName = "Ultra";
        
        // --- Platform Specific Thresholds & Keywords (For Automatic Mode) ---
        [Header("Android Startup Thresholds (Automatic Mode)")]
        /// <summary>System RAM (MB) threshold for considering Low quality on Android.</summary>
        [Tooltip("System RAM (MB) below which 'Low' quality is strongly considered on Android at startup.")]
        public int androidLowRamThresholdMB = 2048;
        /// <summary>System RAM (MB) threshold for considering Medium quality on Android.</summary>
        [Tooltip("System RAM (MB) below which 'Medium' quality is likely on Android at startup, even with a decent GPU.")]
        public int androidMediumRamThresholdMB = 4096;
        /// <summary>System RAM (MB) threshold for considering High quality on Android.</summary>
        [Tooltip("System RAM (MB) above which 'High' quality is initially considered on Android (also requires good GPU/CPU).")]
        public int androidHighRamThresholdMB = 6144;
        /// <summary>CPU core count threshold for considering Low quality on Android.</summary>
        [Tooltip("CPU Cores at or below this count strongly lean towards 'Low' quality on Android at startup.")]
        public int androidLowCpuCoreThreshold = 4;
        /// <summary>CPU core count threshold for considering High quality on Android.</summary>
        [Tooltip("CPU Cores above this count lean towards 'High' quality on Android at startup (requires good GPU/RAM too).")]
        public int androidHighCpuCoreThreshold = 6;

        [Header("Android GPU Tier Keywords (Automatic Mode) - Requires Tuning & Verification!")]
        /// <summary>Keywords indicating a HIGH-tier Android GPU. Uses prefix matching. Includes speculative predictions. Requires updates!</summary>
        [Tooltip("Keywords for HIGH-tier Android GPUs. Includes speculative future predictions. Verify and Update!")]
        public List<string> androidHighGpuKeywords = new List<string> {
            "adreno 750", "adreno 7", "immortalis-g720", "immortalis-g715", "mali-g710", "mali-g78", "xclipse 940", "xclipse 9", "snapdragon 8 elite", "immortalis-g9", "adreno 660", "adreno 650", "adreno 8", "adreno 9", "immortalis-g10", "immortalis-g11", "mali-g8", "mali-g9", "xclipse 10", "xclipse 11", "xclipse 3", "xclipse 4"
        };
        /// <summary>Keywords indicating a MEDIUM-tier Android GPU. Checked after High Tier. Uses prefix matching.</summary>
        [Tooltip("Keywords indicating a MEDIUM-tier Android GPU. Checked after High Tier. Uses prefix matching.")]
        public List<string> androidMediumGpuKeywords = new List<string> {
            "adreno 735", "adreno 64", "adreno 630", "adreno 620", "adreno 619", "adreno 618", "mali-g77", "mali-g76", "mali-g68", "mali-g57"
        };
        /// <summary>Keywords indicating a LOW-tier Android GPU. Checked after Medium Tier. Uses prefix matching.</summary>
        [Tooltip("Keywords indicating a LOW-tier Android GPU. Checked after Medium Tier. Uses prefix matching.")]
        public List<string> androidLowGpuKeywords = new List<string> {
             "adreno 61", "adreno 5", "adreno 4", "adreno 3", "mali-g52", "mali-g51", "mali-t", "mali-4", "powervr", "power vr", "pvr"
        };

        [Header("iOS Startup Thresholds (Automatic Mode)")]
        /// <summary>System RAM (MB) threshold for considering Low quality on iOS.</summary>
        [Tooltip("System RAM (MB) below which 'Low' quality is strongly considered on iOS at startup.")]
        public int iosLowRamThresholdMB = 2048;
        /// <summary>System RAM (MB) threshold for considering Medium quality on iOS (chipset tier is primary).</summary>
        [Tooltip("System RAM (MB) below which 'Medium' quality is likely on iOS at startup (chipset tier is primary).")]
        public int iosMediumRamThresholdMB = 3072;
        /// <summary>System RAM (MB) threshold used for High quality fallback on iOS if chipset tier is unknown.</summary>
        [Tooltip("System RAM (MB) above which 'High' quality might be considered on iOS if chipset tier is unknown.")]
        public int iosHighRamThresholdMB = 4096;

        [Header("iOS Device/GPU Tier Keywords (Automatic Mode) - Requires Verification!")]
        /// <summary>Keywords/Generations indicating HIGH tier performance on iOS (A-series / M-series). Includes speculative predictions. Requires updates!</summary>
        [Tooltip("Keywords for HIGH tier iOS chips. Includes speculative predictions. Verify and Update!")]
        public List<string> iosHighTierKeywords = new List<string> {
            "a18", "a17", "a16", "a15", "m4", "m3", "m2", "m1", "a19", "a20", "a21", "m5", "m6", "m7"
        };
        /// <summary>Keywords/Generations indicating MEDIUM tier performance on iOS.</summary>
        [Tooltip("Keywords/Generations indicating MEDIUM tier performance on iOS.")]
        public List<string> iosMediumTierKeywords = new List<string> {
            "a14", "a13", "a12"
        };
        /// <summary>Keywords/Generations indicating LOW tier performance on iOS.</summary>
        [Tooltip("Keywords/Generations indicating LOW tier performance on iOS.")]
        public List<string> iosLowTierKeywords = new List<string> {
            "a11", "a10", "a9", "a8"
        };
        // --- End of Auto Mode Thresholds/Keywords ---


        [Header("Runtime FPS Downgrade Settings (Automatic Mode Only)")]
        /// <summary>
        /// Enable automatic quality downgrade if FPS is low *and* quality is currently set automatically (not manually by user).
        /// </summary>
        [Tooltip("Enable FPS check downgrade ONLY when quality is set automatically (not manually by user).")]
        public bool enableRuntimeFpsCheck = true;
        /// <summary>
        /// Target FPS. If average FPS stays below this value, quality may be lowered (only in automatic mode).
        /// </summary>
        [Tooltip("Target FPS for automatic downgrade check.")]
        public float fpsThreshold = 50.0f;
        /// <summary>
        /// Duration (seconds) FPS must be below threshold before downgrading (only in automatic mode).
        /// </summary>
        [Tooltip("Duration (seconds) FPS must be below threshold before downgrading (in automatic mode).")]
        public float fpsCheckDuration = 10.0f;
        /// <summary>
        /// Cooldown (seconds) after an automatic downgrade before checking FPS again. Prevents rapid changes.
        /// </summary>
        [Tooltip("Cooldown (seconds) after a downgrade before checking FPS again (in automatic mode).")]
        public float fpsCheckCooldown = 30.0f;
        /// <summary>
        /// Initial delay (seconds) after startup before automatic FPS checks begin.
        /// </summary>
        [Tooltip("Initial delay (seconds) after startup before FPS checks begin (in automatic mode).")]
        public float initialDelayBeforeFpsCheck = 15.0f;

        [Header("Debugging & Fallback")]
        /// <summary>
        /// Log detailed system information and quality level decisions to the Unity console. Affects internal Log methods.
        /// </summary>
        [Tooltip("Log detailed system information and quality level decisions to the Unity console.")]
        public bool enableDebugLogging = true;
        /// <summary>
        /// Quality level name to use on non-mobile platforms (Editor, PC, etc.) OR if automatic detection fails completely.
        /// </summary>
        [Tooltip("Quality level name for non-mobile platforms (e.g., Editor, PC). Default: High.")]
        public string fallbackQualityName = "High";

        // --- Runtime State ---
        /// <summary>Accumulated time (seconds) the FPS has been below the threshold during runtime checks.</summary>
        private float _timeBelowFpsThreshold = 0f;
        /// <summary>Time elapsed (seconds) since the last automatic quality downgrade.</summary>
        private float _timeSinceLastDowngrade = 0f;
        /// <summary>Time elapsed (seconds) since the script started (Awake).</summary>
        private float _timeSinceStartup = 0f;
        /// <summary>Flag indicating if the initial setup in Awake has completed.</summary>
        private bool _initialSetupComplete = false;
        /// <summary>Cached index of the lowest quality level defined in Quality Settings.</summary>
        private int _lowestQualityIndex = -1;
        /// <summary>Indicates if the current quality setting was loaded from user prefs or set manually via public methods.</summary>
        private bool _isManualSettingActive = false;


        /// <summary>
        /// Unity's Awake method. Called when the script instance is being loaded.
        /// Checks for saved user quality preferences in PlayerPrefs. If found and valid, applies it and disables automatic modes.
        /// If no valid user preference exists, proceeds with platform checks and automatic quality detection for mobile devices,
        /// or applies the fallback quality for non-mobile platforms.
        /// Explicitly private according to convention.
        /// </summary>
        private void Awake()
        {
            instance = this;
            
            DontDestroyOnLoad(this.gameObject); // Uncomment if this manager needs to persist across scene loads

            CacheLowestQualityIndex(); // Cache lowest index early for reference

            // --- Check for Saved User Preference ---
            int savedQualityIndex = PlayerPrefs.GetInt(USER_QUALITY_PREF_KEY, AUTOMATIC_QUALITY_INDEX);

            if (savedQualityIndex != AUTOMATIC_QUALITY_INDEX)
            {
                // Manual setting found in PlayerPrefs!
                _isManualSettingActive = true; // Assume manual mode initially
                Log($"Manual user quality preference found (Index: {savedQualityIndex}). Applying saved setting.");
                if (!ApplyQualityLevelByIndex(savedQualityIndex, "User Preference Startup"))
                {
                    // Applying the saved index failed (e.g., index out of bounds if Quality Settings changed).
                    LogWarning($"Failed to apply saved quality index {savedQualityIndex}. Quality levels might have changed. Resetting to automatic detection.");
                    ResetToAutomaticQualityInternal(runAutoDetectNow: false); // Reset prefs but don't re-run full auto logic yet
                    _isManualSettingActive = false; // Revert state to automatic
                    // Allow execution to continue below to perform automatic detection now.
                }
                else
                {
                    // Successfully applied the manual setting from PlayerPrefs.
                    _initialSetupComplete = true;
                    LogSystemInfoIfNeeded("User Preference Startup");
                    // Automatic detection and runtime FPS checks will be skipped.
                    return; // Stop Awake execution here, manual setting is active.
                }
            }

            // --- No Manual Setting Found or Saved Setting Failed - Proceed with Automatic ---
            _isManualSettingActive = false; // Ensure state is automatic
            Log("No valid manual user quality preference found. Using automatic detection.");

            // Determine platform and run appropriate automatic logic
            RuntimePlatform currentPlatform = Application.platform;
            bool isMobile = (currentPlatform == RuntimePlatform.Android || currentPlatform == RuntimePlatform.IPhonePlayer);

            if (!isMobile)
            {
                // Apply fallback quality for Editor, PC, Mac, Linux, etc.
                Log($"Not an Android or iOS device ({currentPlatform}). Applying fallback quality '{fallbackQualityName}'.");
                SetQualityLevelByName(fallbackQualityName, $"Fallback ({currentPlatform})", false); // Use name setter for fallback
                _initialSetupComplete = true;
                enabled = false; // Disable Update() checks on non-mobile platforms
                LogSystemInfoIfNeeded($"Fallback ({currentPlatform})");
                return;
            }

            // --- Is Mobile Platform: Run Automatic Startup Detection ---
            AdjustQualityLevelMobileStartup(currentPlatform); // Determines and sets quality via SetQualityLevelByName
            _initialSetupComplete = true;
            _timeSinceLastDowngrade = fpsCheckCooldown; // Initialize cooldown timer to allow checks after initial delay
            _timeSinceStartup = 0f; // Reset startup timer for initial delay calculation
            // System info logging happens inside AdjustQualityLevelMobileStartup->SetQualityLevelByName->LogSystemInfoIfNeeded
        }

        /// <summary>
        /// Unity's Update method. Called every frame if the MonoBehaviour is enabled.
        /// Handles runtime FPS checking *only* if automatic quality mode is active (<see cref="_isManualSettingActive"/> is false)
        /// and if runtime checks are enabled via <see cref="enableRuntimeFpsCheck"/>.
        /// Explicitly private according to convention.
        /// </summary>
        private void Update()
        {
            // Exit immediately if setup isn't complete OR if a manual setting is active OR if runtime check is disabled in inspector
            if (!_initialSetupComplete || _isManualSettingActive || !enableRuntimeFpsCheck)
            {
                return;
            }

            // Safety check for platform (should be redundant if Awake logic is correct)
            RuntimePlatform currentPlatform = Application.platform;
            if (currentPlatform != RuntimePlatform.Android && currentPlatform != RuntimePlatform.IPhonePlayer)
            {
                enabled = false; // Disable self if somehow running on wrong platform after Awake
                return;
            }

            // --- Runtime FPS Check Logic (Only runs if in Automatic mode) ---
            float dt = Time.unscaledDeltaTime; // Use unscaled time for consistency regardless of Time.timeScale
            _timeSinceStartup += dt;
            _timeSinceLastDowngrade += dt;

            // Wait for initial delay after startup and cooldown period after downgrade
            if (_timeSinceStartup < initialDelayBeforeFpsCheck || _timeSinceLastDowngrade < fpsCheckCooldown)
            {
                return;
            }

            // Avoid potential issues with zero or extremely small delta time
            if (dt <= Mathf.Epsilon) return;

            float currentFps = 1.0f / dt;

            // Accumulate time spent below threshold
            if (currentFps < fpsThreshold)
            {
                _timeBelowFpsThreshold += dt;
            }
            else
            {
                _timeBelowFpsThreshold = 0f; // Reset timer if FPS recovers
            }

            // Trigger Downgrade attempt if time exceeds duration
            if (_timeBelowFpsThreshold >= fpsCheckDuration)
            {
                Log($"Automatic Mode: FPS consistently below {fpsThreshold} FPS for {_timeBelowFpsThreshold:F1}s. Attempting quality downgrade.");
                TryDowngradeQuality(); // Attempts to lower quality by one level
                _timeBelowFpsThreshold = 0f; // Reset counter after the attempt
                // Note: Cooldown timer (_timeSinceLastDowngrade) is reset inside SetQualityLevelByName if successful downgrade occurs.
            }
        }

        // --- Public Methods for Settings UI ---

        /// <summary>
        /// Sets the quality level based on user input (e.g., from a settings menu dropdown).
        /// Saves the selected quality level index to PlayerPrefs for persistence.
        /// Disables automatic quality detection and runtime FPS checks while a manual setting is active.
        /// </summary>
        /// <param name="qualityIndex">The zero-based index of the quality level chosen by the user, corresponding to the order in Project Settings -> Quality.</param>
        public void SetUserQualityLevel(int qualityIndex)
        {
            Log($"User requested manual quality setting change to index: {qualityIndex}");

            // Attempt to apply the quality level using the validated internal method
            if (ApplyQualityLevelByIndex(qualityIndex, "User Manual Setting"))
            {
                // On successful application:
                _isManualSettingActive = true; // Mark that manual mode is now active
                PlayerPrefs.SetInt(USER_QUALITY_PREF_KEY, qualityIndex); // Save the user's choice
                PlayerPrefs.Save(); // Ensure the preference is written to disk immediately
                Log($"User quality preference saved (Index: {qualityIndex}). Automatic adjustments disabled.");
                // Runtime FPS check will now be skipped in Update() because _isManualSettingActive is true.
            }
            else
            {
                // Applying failed (likely due to an invalid index passed from UI)
                LogWarning($"Failed to apply user-selected quality index {qualityIndex}. It might be out of bounds for the defined quality levels. Setting was not changed or saved.");
                // Do NOT save the invalid preference or change the _isManualSettingActive flag. The current setting remains.
            }
        }

        /// <summary>
        /// Resets the quality setting back to automatic detection mode.
        /// Deletes the saved user preference from PlayerPrefs.
        /// Immediately runs the automatic detection logic for the current platform to apply a new setting.
        /// Re-enables runtime FPS checks (if <see cref="enableRuntimeFpsCheck"/> is true).
        /// </summary>
        public void ResetToAutomaticQuality()
        {
            Log("User requested reset to automatic quality settings.");
            // Use the internal helper to clear prefs and optionally re-run detection
            ResetToAutomaticQualityInternal(runAutoDetectNow: true);
        }

        // --- Internal Logic Methods ---

        /// <summary>
        /// Handles the internal logic for resetting to automatic quality. Clears the relevant PlayerPrefs key.
        /// Optionally re-runs the automatic detection logic immediately based on the current platform.
        /// </summary>
        /// <param name="runAutoDetectNow">If true, immediately runs the automatic detection logic after clearing the preference.</param>
        private void ResetToAutomaticQualityInternal(bool runAutoDetectNow)
        {
             PlayerPrefs.DeleteKey(USER_QUALITY_PREF_KEY); // Clear the saved preference
             PlayerPrefs.Save(); // Ensure deletion is saved
             _isManualSettingActive = false; // Switch internal state back to automatic mode
             Log("User quality preference cleared. Automatic quality detection reactivated.");

             // If requested, immediately re-run automatic detection to apply a suitable setting now
             if(runAutoDetectNow)
             {
                 Log("Running automatic quality detection immediately after reset...");
                 RuntimePlatform currentPlatform = Application.platform;
                 bool isMobile = (currentPlatform == RuntimePlatform.Android || currentPlatform == RuntimePlatform.IPhonePlayer);

                 if (isMobile)
                 {
                    // Re-run the mobile startup detection logic
                    AdjustQualityLevelMobileStartup(currentPlatform);
                 }
                 else
                 {
                    // Apply the standard fallback for non-mobile platforms
                    SetQualityLevelByName(fallbackQualityName, $"Fallback Reset ({currentPlatform})", false);
                 }
                 // Reset FPS check timers to allow immediate checks (after initial delay) if needed in auto mode
                 _timeSinceLastDowngrade = fpsCheckCooldown;
                 _timeSinceStartup = 0f; // Consider resetting startup timer too for initial delay consistency
             }
        }


        /// <summary>
        /// Caches the index of the lowest quality level (specified by <see cref="lowQualityName"/>) found in Quality Settings.
        /// Defaults to index 0 if the named level isn't found or if settings are invalid.
        /// Disables runtime checks if no quality levels are defined at all.
        /// </summary>
        private void CacheLowestQualityIndex()
        {
             _lowestQualityIndex = FindQualityLevelIndexByName(lowQualityName);

             if (_lowestQualityIndex == -1)
             {
                 if (QualitySettings.names != null && QualitySettings.names.Length > 0)
                 {
                     _lowestQualityIndex = 0; // Default to the very first level (index 0)
                     LogWarning($"Low quality name '{lowQualityName}' not found in Quality Settings. Assuming index 0 ('{QualitySettings.names[0]}') is the absolute lowest setting for runtime downgrades.");
                 }
                 else
                 {
                     LogError($"Low quality name '{lowQualityName}' not found AND no Quality Levels defined in Project Settings! Runtime FPS downgrade check disabled.");
                     enableRuntimeFpsCheck = false; // Disable runtime checks if we can't determine a floor
                 }
             }
             else
             {
                 // Verify the cached index is still valid within the current names array bounds
                 if (QualitySettings.names != null && _lowestQualityIndex < QualitySettings.names.Length)
                 {
                      Log($"Cached lowest quality level index: {_lowestQualityIndex} ('{QualitySettings.names[_lowestQualityIndex]}')");
                 }
                 else
                 {
                     // This case might happen if quality settings change unexpectedly after Awake
                     LogWarning($"Cached lowest quality index ({_lowestQualityIndex}) is out of bounds for current QualitySettings names (Count: {QualitySettings.names?.Length ?? 0}). Resetting lowest index to 0.");
                     _lowestQualityIndex = 0; // Fallback safely to index 0
                     if (QualitySettings.names == null || QualitySettings.names.Length == 0)
                     {
                        LogError("No Quality Levels defined. Runtime FPS downgrade check disabled.");
                        enableRuntimeFpsCheck = false;
                     }
                 }
             }
        }

        /// <summary>
        /// Attempts to lower the graphics quality setting by one level during automatic runtime FPS checks.
        /// Does nothing if the current level is already the lowest configured level (<see cref="_lowestQualityIndex"/>).
        /// Validates indices before attempting to set the new level.
        /// </summary>
        private void TryDowngradeQuality()
        {
             int currentQualityIndex = QualitySettings.GetQualityLevel();

             // Prevent downgrading if already at or below the identified lowest level
             if (currentQualityIndex <= _lowestQualityIndex)
             {
                 // Safely get the current level name for logging, handle potential invalid index or names array
                  string currentLevelName = (QualitySettings.names != null && currentQualityIndex >= 0 && currentQualityIndex < QualitySettings.names.Length)
                                         ? QualitySettings.names[currentQualityIndex] : "Unknown/Invalid";
                 Log($"Runtime FPS Check: Already at or below lowest configured quality level ('{currentLevelName}', index {currentQualityIndex}, min_idx {_lowestQualityIndex}). Cannot downgrade further.");
                 return;
             }

             // Calculate the target lower index
             int newQualityIndex = currentQualityIndex - 1;

             // Sanity check: Ensure the new index is valid within the available quality levels array
             if (newQualityIndex < 0 || QualitySettings.names == null || newQualityIndex >= QualitySettings.names.Length)
             {
                 LogWarning($"Runtime FPS Check: Calculated new quality index ({newQualityIndex}) is invalid or QualitySettings names unavailable. Current index: {currentQualityIndex}. Aborting downgrade.");
                 return;
             }

             // Safely get names for logging before potentially changing the level
             string currentQualityName = QualitySettings.names[currentQualityIndex];
             string newQualityName = QualitySettings.names[newQualityIndex];
             Log($"Runtime FPS Check: Attempting downgrade from '{currentQualityName}' ({currentQualityIndex}) to '{newQualityName}' ({newQualityIndex}).");

             // Apply the change using the name-based setter, requesting cooldown reset
             SetQualityLevelByName(newQualityName, "Runtime FPS Drop", resetCooldownTimer: true);
        }

        /// <summary>
        /// Selects and calls the appropriate platform-specific automatic detection logic at startup.
        /// Called only when no valid user preference is found.
        /// </summary>
        /// <param name="platform">The current mobile platform (Android or iOS).</param>
        private void AdjustQualityLevelMobileStartup(RuntimePlatform platform)
        {
            string targetQualityName;
            string platformName = platform.ToString();

            if (platform == RuntimePlatform.Android)
            {
                targetQualityName = DetermineTargetQualityNameAndroidStartup();
            }
            else if (platform == RuntimePlatform.IPhonePlayer) // Should be iOS
            {
                targetQualityName = DetermineTargetQualityNameIOSStartup();
            }
            else
            {
                // This case should technically be unreachable due to Awake logic, but acts as a safeguard.
                LogWarning($"AdjustQualityLevelMobileStartup called unexpectedly on non-mobile platform '{platform}'? Using fallback '{fallbackQualityName}'.");
                targetQualityName = fallbackQualityName;
            }

            // Set the automatically determined quality level. Do not reset cooldown timer on initial setup.
            SetQualityLevelByName(targetQualityName, $"{platformName} Startup Detection", resetCooldownTimer: false);
        }

        // --- Platform Specific Automatic Determination Logic ---

        /// <summary>
        /// Analyzes Android system info (RAM, CPU Cores, GPU Name) to determine an appropriate initial quality level name.
        /// Includes enhanced fallback logic for unknown GPUs if RAM and CPU counts are high. Called only during automatic detection.
        /// </summary>
        /// <returns>The recommended quality level name (<see cref="lowQualityName"/>, <see cref="mediumQualityName"/>, or <see cref="highQualityName"/>).</returns>
        private string DetermineTargetQualityNameAndroidStartup()
        {
            // Internal logic remains unchanged
            int sysMem = SystemInfo.systemMemorySize; string gpu = SystemInfo.graphicsDeviceName??"Unknown GPU"; int cpu = SystemInfo.processorCount; PerformanceTier tier = GetGpuTierAndroid(gpu);
            Log($"--- Android Hardware (Startup Analysis) ---"); Log($"RAM: {sysMem}MB, CPU: {cpu}, GPU: {gpu}, Tier: {tier}"); Log($"-----------------------------------------"); string reason="";
            if(tier!=PerformanceTier.Unknown){ if(sysMem<=androidLowRamThresholdMB){reason=$"Low RAM ({sysMem}MB)";} else if(tier==PerformanceTier.Low&&cpu<=androidLowCpuCoreThreshold){reason=$"Low Tier GPU ({tier}) AND Low Core ({cpu})";} else if(tier==PerformanceTier.Low&&sysMem<androidMediumRamThresholdMB){reason=$"Low Tier GPU ({tier}) AND Mid/Low RAM ({sysMem}MB)";} if(!string.IsNullOrEmpty(reason)){Log($"Startup (Android): {reason}. Setting LOW.");return lowQualityName;} if(tier==PerformanceTier.High&&sysMem>=androidHighRamThresholdMB&&cpu>androidHighCpuCoreThreshold){reason=$"High Tier GPU ({tier}) AND High RAM/CPU";Log($"Startup (Android): {reason}. Setting HIGH.");return highQualityName;} if(tier==PerformanceTier.High){reason=$"High Tier GPU ({tier}) but RAM/CPU below High thresholds";Log($"Startup (Android): {reason}. Setting MEDIUM.");return mediumQualityName;} if(tier==PerformanceTier.Medium){if(sysMem>=androidMediumRamThresholdMB){reason=$"Medium Tier GPU ({tier}) and adequate RAM";Log($"Startup (Android): {reason}. Setting MEDIUM.");return mediumQualityName;}else{reason=$"Medium Tier GPU ({tier}) but lower RAM";Log($"Startup (Android): {reason}. Setting LOW.");return lowQualityName;}} if(tier==PerformanceTier.Low){reason=$"Low Tier GPU ({tier}) fallback case";Log($"Startup (Android): {reason}. Setting LOW.");return lowQualityName;} }
            Log($"Startup (Android): GPU Tier Unknown. Enhanced Fallback check..."); if(sysMem>=androidHighRamThresholdMB&&cpu>androidHighCpuCoreThreshold){reason=$"Unknown GPU, High RAM ({sysMem}MB) & CPU ({cpu})";Log($"Startup (Android Fallback): {reason}. Setting HIGH.");return highQualityName;} else if(sysMem>=androidMediumRamThresholdMB&&cpu>androidLowCpuCoreThreshold){reason=$"Unknown GPU, Medium RAM ({sysMem}MB) & CPU ({cpu})";Log($"Startup (Android Fallback): {reason}. Setting MEDIUM.");return mediumQualityName;} else{reason=$"Unknown GPU, Low RAM ({sysMem}MB) or CPU ({cpu})";Log($"Startup (Android Fallback): {reason}. Setting LOW.");return lowQualityName;}
        }

        /// <summary>
        /// Analyzes iOS system info (Chipset/GPU Name, Device Model, RAM) to determine an appropriate initial quality level name.
        /// Relies heavily on identifying the chip generation. Falls back to RAM if tier is unknown. Called only during automatic detection.
        /// </summary>
        /// <returns>The recommended quality level name (<see cref="lowQualityName"/>, <see cref="mediumQualityName"/>, or <see cref="highQualityName"/>).</returns>
        private string DetermineTargetQualityNameIOSStartup()
        {
            // Internal logic remains unchanged
            int sysMem=SystemInfo.systemMemorySize; string gpu=SystemInfo.graphicsDeviceName??"Unknown GPU"; string model=SystemInfo.deviceModel??"Unknown Model"; PerformanceTier tier=GetPerformanceTierIOS(gpu,model);
            Log($"--- iOS Hardware (Startup Analysis) ---"); Log($"Model: {model}, RAM: {sysMem}MB, GPU: {gpu}, Tier: {tier}"); Log($"-------------------------------------"); string reason="";
            if(tier!=PerformanceTier.Unknown){if(tier==PerformanceTier.Low){reason=$"Low Tier detected ({tier})";Log($"Startup (iOS): {reason}. Setting LOW.");return lowQualityName;} if(tier==PerformanceTier.High){reason=$"High Tier detected ({tier})";Log($"Startup (iOS): {reason}. Setting HIGH.");return highQualityName;} if(tier==PerformanceTier.Medium){reason=$"Medium Tier detected ({tier})";Log($"Startup (iOS): {reason}. Setting MEDIUM.");return mediumQualityName;}}
            Log($"Startup (iOS): Tier Unknown. Fallback check..."); if(sysMem>=iosHighRamThresholdMB){reason=$"Unknown Tier, High RAM ({sysMem}MB)";Log($"Startup (iOS Fallback): {reason}. Setting HIGH.");return highQualityName;} else if(sysMem>=iosMediumRamThresholdMB){reason=$"Unknown Tier, Medium RAM ({sysMem}MB)";Log($"Startup (iOS Fallback): {reason}. Setting MEDIUM.");return mediumQualityName;} else{reason=$"Unknown Tier, Low RAM ({sysMem}MB)";Log($"Startup (iOS Fallback): {reason}. Setting LOW.");return lowQualityName;}
        }

        /// <summary>
        /// Estimates Android GPU performance tier based on keywords found in the GPU name using configured lists.
        /// </summary>
        /// <param name="gpuName">The GPU name string from <see cref="SystemInfo.graphicsDeviceName"/>.</param>
        /// <returns>The estimated <see cref="PerformanceTier"/>.</returns>
        private PerformanceTier GetGpuTierAndroid(string gpuName)
        {
             // Internal logic remains unchanged
             if(string.IsNullOrEmpty(gpuName))return PerformanceTier.Unknown; string lower=gpuName.ToLowerInvariant(); foreach(var k in androidHighGpuKeywords)if(lower.Contains(k.ToLowerInvariant()))return PerformanceTier.High; foreach(var k in androidMediumGpuKeywords)if(lower.Contains(k.ToLowerInvariant()))return PerformanceTier.Medium; foreach(var k in androidLowGpuKeywords)if(lower.Contains(k.ToLowerInvariant()))return PerformanceTier.Low; Log($"Android GPU Tier unknown: '{gpuName}'"); return PerformanceTier.Unknown;
        }

        /// <summary>
        /// Estimates iOS device performance tier based on keywords in GPU name or device model using configured lists.
        /// </summary>
        /// <param name="gpuName">The GPU name string from <see cref="SystemInfo.graphicsDeviceName"/>.</param>
        /// <param name="deviceModel">The device model string from <see cref="SystemInfo.deviceModel"/>.</param>
        /// <returns>The estimated <see cref="PerformanceTier"/>.</returns>
        private PerformanceTier GetPerformanceTierIOS(string gpuName, string deviceModel)
        {
            // Internal logic remains unchanged
             if(string.IsNullOrEmpty(gpuName)&&string.IsNullOrEmpty(deviceModel))return PerformanceTier.Unknown; string id=(!string.IsNullOrEmpty(gpuName)?gpuName:deviceModel).ToLowerInvariant(); foreach(var k in iosHighTierKeywords)if(id.Contains(k.ToLowerInvariant()))return PerformanceTier.High; foreach(var k in iosMediumTierKeywords)if(id.Contains(k.ToLowerInvariant()))return PerformanceTier.Medium; foreach(var k in iosLowTierKeywords)if(id.Contains(k.ToLowerInvariant()))return PerformanceTier.Low; Log($"iOS Perf Tier unknown: '{id}'"); return PerformanceTier.Unknown;
        }


        // --- Core Quality Setting Logic & Utilities ---

        /// <summary>
        /// Finds the index of a quality level defined in Project Settings -> Quality by its name.
        /// Handles null or empty QualitySettings.names array. Case-insensitive search.
        /// </summary>
        /// <param name="name">The quality level name to search for.</param>
        /// <returns>The zero-based index if found; otherwise, -1.</returns>
        private int FindQualityLevelIndexByName(string name)
        {
             // Internal logic remains unchanged
             if (string.IsNullOrEmpty(name) || QualitySettings.names == null) return -1;
             string[] qualityNames = QualitySettings.names;
             for (int i = 0; i < qualityNames.Length; i++) { if (qualityNames[i].Equals(name, System.StringComparison.OrdinalIgnoreCase)) { return i; } } return -1;
        }

        /// <summary>
        /// Internal helper to apply a quality level by its index. Validates the index against the current QualitySettings.
        /// Logs success or failure. Logs system info if debugging is enabled and the reason is relevant.
        /// </summary>
        /// <param name="index">The quality level index to apply.</param>
        /// <param name="reason">Context string for logging (e.g., "User Manual Setting", "Startup Detection").</param>
        /// <returns>True if the level was successfully applied, false otherwise (e.g., invalid index).</returns>
        private bool ApplyQualityLevelByIndex(int index, string reason)
        {
            // Validate index against current QualitySettings names array
            if (QualitySettings.names == null || index < 0 || index >= QualitySettings.names.Length)
            {
                LogWarning($"Attempted to apply invalid quality index: {index} (Reason: {reason}). Quality levels might be missing or index is out of bounds [0..{(QualitySettings.names?.Length ?? 0) - 1}].");
                return false; // Indicate failure
            }

            int currentQualityIndex = QualitySettings.GetQualityLevel();
            string currentQualityName = (currentQualityIndex >= 0 && currentQualityIndex < QualitySettings.names.Length) ? QualitySettings.names[currentQualityIndex] : "Invalid";
            string targetQualityName = QualitySettings.names[index]; // Safe to access now due to validation above

            // Only apply if the level is actually changing
            if (currentQualityIndex != index)
            {
                QualitySettings.SetQualityLevel(index, true); // Apply expensive changes immediately
                Log($"Quality Manager ({reason}): Set quality from '{currentQualityName}' ({currentQualityIndex}) to '{targetQualityName}' ({index}).");
                LogSystemInfoIfNeeded(reason); // Log system info for significant changes if debugging is on
            }
            else
            {
                // Log that no change was needed, but the request was processed
                Log($"Quality Manager ({reason}): Quality already set to '{targetQualityName}' ({index}). No change needed.");
            }
            return true; // Indicate success
        }


        /// <summary>
        /// Sets the Unity quality level by finding the index for the given name, handling fallbacks, and then applying it.
        /// Primarily used internally by automatic detection logic where the index isn't known beforehand.
        /// Handles logging and optional cooldown timer reset.
        /// </summary>
        /// <param name="targetQualityName">The desired quality level name (e.g., "Low", "Medium", "High").</param>
        /// <param name="reason">Context string for logging.</param>
        /// <param name="resetCooldownTimer">If true (usually for runtime FPS drop), resets the FPS check cooldown timer after successful application.</param>
        private void SetQualityLevelByName(string targetQualityName, string reason, bool resetCooldownTimer)
        {
            int targetQualityIndex = FindQualityLevelIndexByName(targetQualityName);
            string originalTargetName = targetQualityName; // Store for logging

            // Fallback Logic if the target name isn't found
            if (targetQualityIndex == -1)
            {
                 LogWarning($"Target quality name '{targetQualityName}' (Reason: {reason}) not found in Project Settings. Attempting fallbacks...");
                targetQualityIndex = FindQualityLevelIndexByName(mediumQualityName); // Try Medium
                if (targetQualityIndex == -1) {
                    LogWarning($"Fallback quality name '{mediumQualityName}' not found.");
                    targetQualityIndex = FindQualityLevelIndexByName(lowQualityName); // Try Low
                    if (targetQualityIndex == -1) {
                        LogWarning($"Fallback quality name '{lowQualityName}' not found.");
                        // Try absolute lowest index 0 as last resort
                        if (QualitySettings.names != null && QualitySettings.names.Length > 0) {
                             targetQualityIndex = 0;
                             Log($"Defaulting to absolute lowest Quality Level 0 ('{QualitySettings.names[0]}').");
                        } else {
                             LogError("No Quality Levels defined in Project Settings! Cannot set any quality level.");
                             return; // Cannot proceed
                        }
                    }
                }
                 // Log the fallback being applied if one was found
                 if(targetQualityIndex != -1 && QualitySettings.names != null && targetQualityIndex < QualitySettings.names.Length)
                 {
                    Log($"Applying fallback quality: '{QualitySettings.names[targetQualityIndex]}' ({targetQualityIndex})");
                 }
                 else if (targetQualityIndex != -1)
                 {
                    Log($"Applying fallback quality index: {targetQualityIndex} (Name array invalid)");
                 }
            }

            // Apply the found index (original or fallback) using the validated helper method
            bool applied = ApplyQualityLevelByIndex(targetQualityIndex, reason);

            // Reset cooldown only if the level was successfully applied AND requested
            if(applied && resetCooldownTimer)
            {
                 // Re-get index to be absolutely sure it matches target after ApplyQualityLevelByIndex succeeded
                 int currentQualityIndex = QualitySettings.GetQualityLevel();
                 if (currentQualityIndex == targetQualityIndex)
                 {
                     _timeSinceLastDowngrade = 0f;
                     _timeBelowFpsThreshold = 0f; // Reset accumulator too
                     Log($"Runtime FPS Check: Cooldown period started ({fpsCheckCooldown}s).");
                 } else {
                     // This shouldn't happen if ApplyQualityLevelByIndex returned true, but log if it does
                     LogWarning($"Cooldown reset requested, but current quality index ({currentQualityIndex}) does not match target ({targetQualityIndex}) after setting quality.");
                 }
            }
        }

        /// <summary>
        /// Logs system info via <see cref="LogSystemInfo"/> if debugging is enabled and the reason indicates startup or preference change.
        /// </summary>
        /// <param name="reason">The context string passed during quality setting.</param>
        private void LogSystemInfoIfNeeded(string reason)
        {
             if (enableDebugLogging && (reason.Contains("Startup") || reason.Contains("Preference") || reason.Contains("Fallback") || reason.Contains("Reset")))
             {
                 LogSystemInfo();
             }
        }


        /// <summary>
        /// Logs relevant system information (Platform, CPU, RAM, GPU etc.) for debugging purposes,
        /// only if <see cref="enableDebugLogging"/> is true.
        /// </summary>
        private void LogSystemInfo()
        {
            // Check flag inside to potentially save formatting costs if disabled
            if (!enableDebugLogging) return;

            // Use System.Text.StringBuilder for slightly better performance if logging many lines frequently.
            // For one-off logging like this, direct Debug.Log is fine.
            Log("--- System Info ---");
            Log($"Platform: {Application.platform}");
            Log($"Device Model: {SystemInfo.deviceModel}");
            Log($"Device Name: {SystemInfo.deviceName}");
            Log($"Operating System: {SystemInfo.operatingSystem}");
            Log($"Processor: {SystemInfo.processorType} ({SystemInfo.processorCount} cores) @ {SystemInfo.processorFrequency} MHz (Freq often 0 on mobile)");
            Log($"System Memory (RAM): {SystemInfo.systemMemorySize} MB");
            Log($"GPU: {SystemInfo.graphicsDeviceName} (Vendor: {SystemInfo.graphicsDeviceVendor}, Ver: {SystemInfo.graphicsDeviceVersion})");
            Log($"Graphics Memory (VRAM): {SystemInfo.graphicsMemorySize} MB (Often unreliable/shared on mobile, may report 0)");
            Log($"Graphics Shader Level: {SystemInfo.graphicsShaderLevel}");
            Log($"Graphics Multi-Threaded: {SystemInfo.graphicsMultiThreaded}");
            Log($"Supports Instancing: {SystemInfo.supportsInstancing}");
            Log($"Supports Compute Shaders: {SystemInfo.supportsComputeShaders}");
            // Add any other SystemInfo properties relevant for performance debugging below
            // ...
            Log("--- End System Info ---");
        }

        /// <summary>
        /// Helper function for logging standard informational messages.
        /// Prefixes messages with the class name and only logs if <see cref="enableDebugLogging"/> is true.
        /// </summary>
        /// <param name="message">The message string to log.</param>
        private void Log(string message)
        {
            if (enableDebugLogging)
            {
                Debug.Log($"[{nameof(QualityManager)}] {message}");
            }
        }

        /// <summary>
        /// Helper function for logging warning messages.
        /// Prefixes messages with the class name and only logs if <see cref="enableDebugLogging"/> is true.
        /// Uses Debug.LogWarning.
        /// </summary>
        /// <param name="message">The warning message string to log.</param>
        private void LogWarning(string message)
        {
             if (enableDebugLogging) // Warnings might be important even if full debug logging is off sometimes? User choice.
             {
                 Debug.LogWarning($"[{nameof(QualityManager)}] {message}");
             }
        }

        /// <summary>
        /// Helper function for logging error messages.
        /// Prefixes messages with the class name. Uses Debug.LogError.
        /// Errors are typically always logged, regardless of <see cref="enableDebugLogging"/>.
        /// </summary>
        /// <param name="message">The error message string to log.</param>
        private void LogError(string message)
        {
             // Consider always logging errors
             Debug.LogError($"[{nameof(QualityManager)}] {message}");
        }

    }
}