using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]

namespace CarpFlow.Security
{
    /// <summary>
    /// Build-time configuration controlling data encryption, AI decoy poisoning,
    /// GPU-native sprite vaulting, and release hardening. Stored outside Resources
    /// so build switches are never shipped inside player builds.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Security/Security Vault Config", fileName = "SecurityVaultConfig")]
    public sealed class SecurityVaultConfig : ScriptableObject
    {
        public const string DefaultAssetPath = "Assets/CarpFlow/Data/SecurityVaultConfig.asset";

        [Header("Encrypted Data Vault")]
        [Tooltip("Packs levels, economy, catalog, fish table, and localization into an encrypted binary vault on Release builds.")]
        public bool enableDataVaultInBuild = true;

        [Tooltip("Replaces ScriptableObject data assets with believable AI-honeypot decoy values inside non-development player builds.")]
        public bool enableDecoyAssetPoisoning = true;

        [Header("GPU Sprite Vault & PNG Scrambling")]
        [Tooltip("Packs game sprites into an encrypted LZ4 ASTC/ETC2 AssetBundle vault and block-scrambles source PNGs during Release builds (keep OFF for fast dev iteration).")]
        public bool enableSpriteVaultInBuild = false;

        [Header("Release Hardening")]
        [Tooltip("Requires SRDebugger to be disabled (DISABLE_SRDEBUGGER) for non-development Release builds.")]
        public bool disableSrDebuggerInRelease = true;

        [Tooltip("Strips Debug.unityLogger output in non-development player builds.")]
        public bool stripUnityLogsInRelease = true;

        [Header("Build Entropy")]
        [Tooltip("Per-project/per-release 32-bit salt mixed into the disguised OTTO vault header.")]
        public uint buildSalt = 0x4F29A7C3u;
    }
}
