using UnityEditor;
using UnityEngine;

namespace GitLabRemoteBuild.Core
{
    /// <summary>
    /// Manages Git configuration and authentication tokens
    /// </summary>
    public class GitConfigManager
    {
        private const string PERSONAL_ACCESS_TOKEN_KEY = "GitLabRemoteBuild_PersonalAccessToken";

        /// <summary>
        /// Get Personal Access Token from EditorPrefs
        /// </summary>
        public string GetPersonalAccessToken()
        {
            return EditorPrefs.GetString(PERSONAL_ACCESS_TOKEN_KEY, "");
        }

        /// <summary>
        /// Set Personal Access Token in EditorPrefs
        /// </summary>
        public void SetPersonalAccessToken(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                EditorPrefs.DeleteKey(PERSONAL_ACCESS_TOKEN_KEY);
                Debug.Log("[GitConfigManager] Personal Access Token removed");
            }
            else
            {
                EditorPrefs.SetString(PERSONAL_ACCESS_TOKEN_KEY, token);
                Debug.Log("[GitConfigManager] Personal Access Token updated");
            }
        }

        /// <summary>
        /// Check if Personal Access Token is configured
        /// </summary>
        public bool HasPersonalAccessToken()
        {
            return !string.IsNullOrEmpty(GetPersonalAccessToken());
        }

        /// <summary>
        /// Clear all stored configuration
        /// </summary>
        public void ClearConfiguration()
        {
            EditorPrefs.DeleteKey(PERSONAL_ACCESS_TOKEN_KEY);
            Debug.Log("[GitConfigManager] All configuration cleared");
        }
    }
}
