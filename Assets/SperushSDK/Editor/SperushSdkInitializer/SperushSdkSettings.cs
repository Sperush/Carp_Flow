using UnityEngine;

[CreateAssetMenu(fileName = "SperushSdkSettings", menuName = "Sperush SDK/Initializer Settings")]
public class SperushSdkSettings : ScriptableObject
{
    [Header("Debug Settings")]
    [SerializeField]
    private bool enableDetailedLogging = true;

    [SerializeField]
    private bool autoInitializeOnStartup = false;

    [Header("Registry Settings")]
    [SerializeField]
    private bool addSperushSdkRegistry = true;

    [SerializeField]
    private bool addOpenUPMRegistry = true;

    [SerializeField]
    private bool addAppLovinRegistry = true;

    [Header("Package Settings")]
    [SerializeField]
    private bool installCorePackage = true;

    public bool EnableDetailedLogging => enableDetailedLogging;
    public bool AutoInitializeOnStartup => autoInitializeOnStartup;
    public bool AddSperushSdkRegistry => addSperushSdkRegistry;
    public bool AddOpenUPMRegistry => addOpenUPMRegistry;
    public bool AddAppLovinRegistry => addAppLovinRegistry;
    public bool InstallCorePackage => installCorePackage;
}
