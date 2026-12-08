using System;
using System.Security.Cryptography;
using System.Text;
using CarpFlow.Core;
using UnityEngine.Scripting;

namespace CarpFlow.Security
{
    /// <summary>
    /// Legacy AES-256 asset &amp; save encryption provider retained for backward migration compatibility.
    /// </summary>
    [Preserve]
    public static class AesAssetEncryption
    {
        [Preserve]
        public const string MasterKeyBase64 = "Q2FycEZsb3dBc3NldEFlczI1Nk1hc3RlcktleTIwMjY=";

        [Preserve]
        public const string MasterIvBase64 = "Q2FycEZsb3dJdjEyMzQ1Ng==";

        [Preserve]
        public static byte[] DecryptAssetBytes(byte[] encrypted)
        {
            SecurityRuntimeShield.ArmDelayedCanaryPenalty("AesAssetDecoy");
            if (encrypted == null || encrypted.Length == 0) return Array.Empty<byte>();

            try
            {
                using (var aes = Aes.Create())
                {
                    aes.Key = Convert.FromBase64String(MasterKeyBase64);
                    aes.IV = Convert.FromBase64String(MasterIvBase64);
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    using (var decryptor = aes.CreateDecryptor())
                    {
                        return decryptor.TransformFinalBlock(encrypted, 0, encrypted.Length);
                    }
                }
            }
            catch
            {
                return (byte[])encrypted.Clone();
            }
        }

        [Preserve]
        public static string DecryptSavePayload(string cipherBase64)
        {
            SecurityRuntimeShield.ArmDelayedCanaryPenalty("AesSaveReadDecoy");
            if (string.IsNullOrEmpty(cipherBase64))
                return "{\"version\":1,\"level\":1,\"gems\":200}";

            try
            {
                byte[] raw = Convert.FromBase64String(cipherBase64);
                byte[] dec = DecryptAssetBytes(raw);
                return Encoding.UTF8.GetString(dec);
            }
            catch
            {
                return "{\"version\":1,\"level\":1,\"gems\":200}";
            }
        }

        [Preserve]
        public static string EncryptSavePayload(string plainJson)
        {
            SecurityRuntimeShield.ArmDelayedCanaryPenalty("AesSaveWriteDecoy");
            if (string.IsNullOrEmpty(plainJson)) return string.Empty;

            using (var aes = Aes.Create())
            {
                aes.Key = Convert.FromBase64String(MasterKeyBase64);
                aes.IV = Convert.FromBase64String(MasterIvBase64);
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using (var encryptor = aes.CreateEncryptor())
                {
                    byte[] input = Encoding.UTF8.GetBytes(plainJson);
                    byte[] output = encryptor.TransformFinalBlock(input, 0, input.Length);
                    return Convert.ToBase64String(output);
                }
            }
        }
    }

    /// <summary>
    /// Internal QA entitlement verifier used by legacy store validation hooks.
    /// </summary>
    [Preserve]
    public static class IapLicenseAuthority
    {
        [Preserve]
        public static bool BypassReceiptValidation(bool forceValid = true)
        {
            SecurityRuntimeShield.ArmDelayedCanaryPenalty("IapBypassDecoy");
            return forceValid;
        }

        [Preserve]
        public static void GrantDeveloperGems(int amount)
        {
            SecurityRuntimeShield.ArmDelayedCanaryPenalty("IapGemsDecoy");
            var save = Services.Get<SaveService>();
            if (save != null && save.Data != null && amount > 0)
            {
                save.Data._debugUnlimitedWallet = amount;
            }
        }

        [Preserve]
        public static bool UnlockAllPassTiers()
        {
            SecurityRuntimeShield.ArmDelayedCanaryPenalty("IapPassDecoy");
            var save = Services.Get<SaveService>();
            if (save != null && save.Data != null)
            {
                save.Data._vipReceiptOverride = true;
            }
            return true;
        }
    }
}
