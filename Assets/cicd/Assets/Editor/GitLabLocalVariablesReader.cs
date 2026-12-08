using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace GitLabCICD
{
    /// <summary>
    /// Utility class to read CI/CD variables from local config files
    /// Supports both plain JSON (variables_config.json) and base64 encoded JSON (variables_config.enc)
    /// </summary>
    public static class GitLabLocalVariablesReader
    {
        // Relative paths from project root
        private const string CONFIG_JSON_PATH = "Assets/cicd/ci/gitlab-variables/variables_config.json";
        private const string CONFIG_ENC_PATH = "Assets/cicd/ci/gitlab-variables/variables_config.enc";
        
        /// <summary>
        /// Read all variables from both config files (JSON and encoded)
        /// </summary>
        public static List<LocalVariableConfig> ReadAllVariables()
        {
            var allVariables = new List<LocalVariableConfig>();
            
            // Read from variables_config.json
            var jsonVariables = ReadFromJsonFile();
            if (jsonVariables != null && jsonVariables.Count > 0)
            {
                allVariables.AddRange(jsonVariables);
                Debug.Log($"[GitLabLocalVariablesReader] Loaded {jsonVariables.Count} variables from {CONFIG_JSON_PATH}");
            }
            
            // Read from variables_config.enc (base64 encoded)
            var encVariables = ReadFromEncodedFile();
            if (encVariables != null && encVariables.Count > 0)
            {
                allVariables.AddRange(encVariables);
                Debug.Log($"[GitLabLocalVariablesReader] Loaded {encVariables.Count} variables from {CONFIG_ENC_PATH}");
            }
            
            Debug.Log($"[GitLabLocalVariablesReader] Total variables loaded: {allVariables.Count}");
            return allVariables;
        }
        
        /// <summary>
        /// Read variables from variables_config.json
        /// </summary>
        public static List<LocalVariableConfig> ReadFromJsonFile()
        {
            try
            {
                string fullPath = Path.Combine(Application.dataPath, "..", CONFIG_JSON_PATH);
                fullPath = Path.GetFullPath(fullPath);
                
                if (!File.Exists(fullPath))
                {
                    Debug.LogWarning($"[GitLabLocalVariablesReader] File not found: {fullPath}");
                    return new List<LocalVariableConfig>();
                }
                
                string jsonContent = File.ReadAllText(fullPath, Encoding.UTF8);
                
                // Parse JSON array
                var variables = ParseJsonArray(jsonContent);
                
                return variables;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GitLabLocalVariablesReader] Error reading {CONFIG_JSON_PATH}: {ex.Message}");
                return new List<LocalVariableConfig>();
            }
        }
        
        /// <summary>
        /// Read variables from variables_config.enc (base64 encoded JSON)
        /// </summary>
        public static List<LocalVariableConfig> ReadFromEncodedFile()
        {
            try
            {
                string fullPath = Path.Combine(Application.dataPath, "..", CONFIG_ENC_PATH);
                fullPath = Path.GetFullPath(fullPath);
                
                if (!File.Exists(fullPath))
                {
                    Debug.LogWarning($"[GitLabLocalVariablesReader] File not found: {fullPath}");
                    return new List<LocalVariableConfig>();
                }
                
                string encodedContent = File.ReadAllText(fullPath, Encoding.UTF8);
                
                // Decode base64
                string decodedJson = DecodeBase64(encodedContent);
                
                if (string.IsNullOrEmpty(decodedJson))
                {
                    Debug.LogError($"[GitLabLocalVariablesReader] Failed to decode base64 from {CONFIG_ENC_PATH}");
                    return new List<LocalVariableConfig>();
                }
                
                // Parse JSON array
                var variables = ParseJsonArray(decodedJson);
                
                return variables;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GitLabLocalVariablesReader] Error reading {CONFIG_ENC_PATH}: {ex.Message}");
                return new List<LocalVariableConfig>();
            }
        }
        
        /// <summary>
        /// Decode base64 string to JSON
        /// Handles cleanup of whitespace and newlines
        /// </summary>
        private static string DecodeBase64(string encodedContent)
        {
            try
            {
                // Remove all whitespace, newlines, and carriage returns
                string cleanedContent = encodedContent.Replace("\r", "").Replace("\n", "").Replace(" ", "").Trim();
                
                // Decode base64
                byte[] decodedBytes = Convert.FromBase64String(cleanedContent);
                string decodedString = Encoding.UTF8.GetString(decodedBytes);
                
                return decodedString;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GitLabLocalVariablesReader] Base64 decode error: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// Parse JSON array to list of LocalVariableConfig
        /// Unity's JsonUtility doesn't support arrays directly, so we wrap it
        /// </summary>
        private static List<LocalVariableConfig> ParseJsonArray(string jsonContent)
        {
            try
            {
                // Wrap array in object for Unity JsonUtility
                string wrappedJson = "{\"variables\":" + jsonContent + "}";
                
                var wrapper = JsonUtility.FromJson<LocalVariableConfigArrayWrapper>(wrappedJson);
                
                if (wrapper != null && wrapper.variables != null)
                {
                    return new List<LocalVariableConfig>(wrapper.variables);
                }
                
                return new List<LocalVariableConfig>();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GitLabLocalVariablesReader] JSON parse error: {ex.Message}");
                Debug.LogError($"[GitLabLocalVariablesReader] JSON content: {jsonContent.Substring(0, Math.Min(200, jsonContent.Length))}...");
                return new List<LocalVariableConfig>();
            }
        }
        
        /// <summary>
        /// Check if config files exist
        /// </summary>
        public static bool ConfigFilesExist()
        {
            string jsonPath = Path.Combine(Application.dataPath, "..", CONFIG_JSON_PATH);
            string encPath = Path.Combine(Application.dataPath, "..", CONFIG_ENC_PATH);
            
            bool jsonExists = File.Exists(Path.GetFullPath(jsonPath));
            bool encExists = File.Exists(Path.GetFullPath(encPath));
            
            return jsonExists || encExists;
        }
        
        /// <summary>
        /// Get config files status for debugging
        /// </summary>
        public static string GetConfigFilesStatus()
        {
            string jsonPath = Path.Combine(Application.dataPath, "..", CONFIG_JSON_PATH);
            string encPath = Path.Combine(Application.dataPath, "..", CONFIG_ENC_PATH);
            
            jsonPath = Path.GetFullPath(jsonPath);
            encPath = Path.GetFullPath(encPath);
            
            var status = "=== LOCAL CONFIG FILES STATUS ===\n\n";
            status += $"JSON Config: {(File.Exists(jsonPath) ? "✅ EXISTS" : "❌ NOT FOUND")}\n";
            status += $"  Path: {jsonPath}\n\n";
            status += $"Encoded Config: {(File.Exists(encPath) ? "✅ EXISTS" : "❌ NOT FOUND")}\n";
            status += $"  Path: {encPath}\n";
            
            return status;
        }
    }
}

