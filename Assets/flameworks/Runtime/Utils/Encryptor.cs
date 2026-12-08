using System;
using System.IO;
using System.Linq; // Needed for SequenceEqual
using System.Security.Cryptography;
using System.Text;
using UnityEngine; // For Debug.LogError

namespace Flameworks.Runtime.Utils
{
    public static class Encryptor
    {
        // --- Configuration ---
        // Key sizes and iteration count remain configurable here if needed.
        private const int KeysizeAes = 256; // AES key size in bits
        private const int KeysizeHmac = 256; // HMAC key size in bits (using SHA256)
        private const int Iterations = 1000; // PBKDF2 iteration count

        // --- Constants based on configuration ---
        private const int AesKeyBytes = KeysizeAes / 8; // 32 bytes
        private const int HmacKeyBytes = KeysizeHmac / 8; // 32 bytes
        private const int IvBytes = 16; // AES block size is 128 bits = 16 bytes
        private const int HmacSizeBytes = 32; // SHA256 output size = 32 bytes

        /// <summary>
        /// Encrypts the input string using AES-256 with a random IV and adds an HMAC-SHA256 integrity check.
        /// The key derivation uses PBKDF2.
        /// </summary>
        /// <param name="input">The plaintext string to encrypt.</param>
        /// <param name="password">The password used to derive the encryption and HMAC keys.</param>
        /// <param name="base64Salt">The Base64 encoded salt used for key derivation (PBKDF2).</param>
        /// <returns>Base64 encoded string containing: IV + Ciphertext + HMAC. Returns string.Empty on error.</returns>
        public static string Encrypt(string input, string password, string base64Salt)
        {
            if (string.IsNullOrEmpty(input))
                return string.Empty;
            if (string.IsNullOrEmpty(password))
            {
                Debug.LogError("Encryption password cannot be empty.");
                return string.Empty;
            }
            if (string.IsNullOrEmpty(base64Salt))
            {
                 Debug.LogError("Encryption salt cannot be empty.");
                 return string.Empty;
            }

            byte[] plainBytes = Encoding.UTF8.GetBytes(input);
            byte[] ivCiphertextAndHmacBytes = null;
            byte[] saltBytes;

            try
            {
                // Decode the salt
                saltBytes = Convert.FromBase64String(base64Salt);
                if (saltBytes == null || saltBytes.Length < 8) // PBKDF2 requires salt of at least 8 bytes
                {
                    Debug.LogError("Encryption salt is invalid or too short after Base64 decoding (min 8 bytes required).");
                    return string.Empty;
                }

                // Derive keys (AES key + HMAC key)
                using (var keyDerivation = new Rfc2898DeriveBytes(password, saltBytes, Iterations))
                {
                    byte[] aesKey = keyDerivation.GetBytes(AesKeyBytes);
                    byte[] hmacKey = keyDerivation.GetBytes(HmacKeyBytes); // Derive separate key for HMAC

                    using (Aes aes = Aes.Create())
                    {
                        aes.KeySize = KeysizeAes;
                        aes.BlockSize = 128;
                        aes.Mode = CipherMode.CBC;
                        aes.Padding = PaddingMode.PKCS7;
                        aes.Key = aesKey;
                        aes.GenerateIV(); // Generate a random IV for each encryption
                        byte[] iv = aes.IV;

                        byte[] ciphertextBytes;
                        using (MemoryStream msEncrypt = new MemoryStream())
                        {
                            using (ICryptoTransform encryptor = aes.CreateEncryptor(aes.Key, iv))
                            using (CryptoStream csEncrypt = new CryptoStream(msEncrypt, encryptor, CryptoStreamMode.Write))
                            {
                                csEncrypt.Write(plainBytes, 0, plainBytes.Length);
                            }
                            ciphertextBytes = msEncrypt.ToArray();
                        }

                        // Combine IV and Ciphertext
                        byte[] ivAndCiphertextBytes = new byte[iv.Length + ciphertextBytes.Length];
                        Buffer.BlockCopy(iv, 0, ivAndCiphertextBytes, 0, iv.Length);
                        Buffer.BlockCopy(ciphertextBytes, 0, ivAndCiphertextBytes, iv.Length, ciphertextBytes.Length);

                        // Calculate HMAC
                        byte[] hmacBytes;
                        using (HMACSHA256 hmac = new HMACSHA256(hmacKey))
                        {
                            hmacBytes = hmac.ComputeHash(ivAndCiphertextBytes); // HMAC over IV+Ciphertext
                        }

                        // Combine IV + Ciphertext + HMAC
                        ivCiphertextAndHmacBytes = new byte[ivAndCiphertextBytes.Length + hmacBytes.Length];
                        Buffer.BlockCopy(ivAndCiphertextBytes, 0, ivCiphertextAndHmacBytes, 0, ivAndCiphertextBytes.Length);
                        Buffer.BlockCopy(hmacBytes, 0, ivCiphertextAndHmacBytes, ivAndCiphertextBytes.Length, hmacBytes.Length);
                    }
                }

                // Return Base64 encoded result
                return Convert.ToBase64String(ivCiphertextAndHmacBytes);
            }
             catch (FormatException fex) // Catch Base64 decoding errors for the salt
            {
                Debug.LogError($"Encryption error: Provided salt is not valid Base64. {fex.Message}");
                return string.Empty;
            }
            catch (Exception ex)
            {
                Debug.LogError($"Encryption error: {ex.Message}\n{ex.StackTrace}");
                return string.Empty;
            }
        }

        /// <summary>
        /// Decrypts a string previously encrypted with the Encrypt method.
        /// Verifies HMAC integrity before decryption.
        /// </summary>
        /// <param name="input">Base64 encoded string containing: IV + Ciphertext + HMAC.</param>
        /// <param name="password">The password used to derive the keys.</param>
        /// <param name="base64Salt">The Base64 encoded salt used for key derivation (must match encryption salt).</param>
        /// <returns>The decrypted plaintext string. Returns string.Empty if decryption or HMAC verification fails.</returns>
        public static string Decrypt(string input, string password, string base64Salt)
        {
            if (string.IsNullOrEmpty(input))
                return string.Empty;
            if (string.IsNullOrEmpty(password))
            {
                Debug.LogError("Decryption password cannot be empty.");
                return string.Empty;
            }
             if (string.IsNullOrEmpty(base64Salt))
            {
                 Debug.LogError("Decryption salt cannot be empty.");
                 return string.Empty;
            }

            byte[] saltBytes;

            try
            {
                // Decode the salt first
                 saltBytes = Convert.FromBase64String(base64Salt);
                 if (saltBytes == null || saltBytes.Length < 8)
                 {
                     Debug.LogError("Decryption salt is invalid or too short after Base64 decoding (min 8 bytes required).");
                     return string.Empty;
                 }

                // Decode the main input data
                byte[] ivCiphertextAndHmacBytes = Convert.FromBase64String(input);

                // Basic length check
                if (ivCiphertextAndHmacBytes.Length < IvBytes + HmacSizeBytes)
                {
                    Debug.LogError("Decryption error: Input data is too short to contain IV and HMAC.");
                    return string.Empty;
                }

                // Derive keys (must be identical to encryption)
                using (var keyDerivation = new Rfc2898DeriveBytes(password, saltBytes, Iterations))
                {
                    byte[] aesKey = keyDerivation.GetBytes(AesKeyBytes);
                    byte[] hmacKey = keyDerivation.GetBytes(HmacKeyBytes);

                    // Extract components
                    byte[] iv = new byte[IvBytes];
                    byte[] storedHmac = new byte[HmacSizeBytes];
                    int ciphertextLength = ivCiphertextAndHmacBytes.Length - IvBytes - HmacSizeBytes;

                    if (ciphertextLength < 0)
                    {
                         Debug.LogError("Decryption error: Input data length calculation resulted in negative ciphertext size.");
                         return string.Empty;
                    }

                    Buffer.BlockCopy(ivCiphertextAndHmacBytes, 0, iv, 0, IvBytes);
                    byte[] ciphertextBytes = new byte[ciphertextLength];
                    Buffer.BlockCopy(ivCiphertextAndHmacBytes, IvBytes, ciphertextBytes, 0, ciphertextLength);
                    Buffer.BlockCopy(ivCiphertextAndHmacBytes, IvBytes + ciphertextLength, storedHmac, 0, HmacSizeBytes);

                    // Verify HMAC
                    byte[] calculatedHmac;
                    using (HMACSHA256 hmac = new HMACSHA256(hmacKey))
                    {
                        byte[] ivAndCiphertextBytes = new byte[IvBytes + ciphertextLength];
                        Buffer.BlockCopy(iv, 0, ivAndCiphertextBytes, 0, IvBytes);
                        Buffer.BlockCopy(ciphertextBytes, 0, ivAndCiphertextBytes, IvBytes, ciphertextLength);
                        calculatedHmac = hmac.ComputeHash(ivAndCiphertextBytes);
                    }

                    if (!calculatedHmac.SequenceEqual(storedHmac))
                    {
                        Debug.LogError("Decryption error: HMAC validation failed. Data may be tampered or corrupted, or password/salt is incorrect.");
                        return string.Empty;
                    }

                    // --- HMAC VERIFIED - Proceed with Decryption ---
                    using (Aes aes = Aes.Create())
                    {
                        aes.KeySize = KeysizeAes;
                        aes.BlockSize = 128;
                        aes.Mode = CipherMode.CBC;
                        aes.Padding = PaddingMode.PKCS7;
                        aes.Key = aesKey;
                        aes.IV = iv;

                        byte[] plainBytes;
                        using (MemoryStream msDecrypt = new MemoryStream())
                        {
                            using (ICryptoTransform decryptor = aes.CreateDecryptor(aes.Key, aes.IV))
                            using (CryptoStream csDecrypt = new CryptoStream(msDecrypt, decryptor, CryptoStreamMode.Write))
                            {
                                csDecrypt.Write(ciphertextBytes, 0, ciphertextBytes.Length);
                            }
                            plainBytes = msDecrypt.ToArray();
                        }
                        return Encoding.UTF8.GetString(plainBytes);
                    }
                }
            }
            catch (FormatException fex) // Catches Base64 errors for input data OR the salt
            {
                Debug.LogError($"Decryption error: Input data or salt is not valid Base64. {fex.Message}");
                return string.Empty;
            }
            catch (CryptographicException cex)
            {
                 Debug.LogError($"Decryption error: Cryptographic operation failed (check password/salt/iterations or data integrity). {cex.Message}");
                 return string.Empty;
            }
            catch (Exception ex)
            {
                Debug.LogError($"Decryption error: {ex.Message}\n{ex.StackTrace}");
                return string.Empty;
            }
        }
    }
}