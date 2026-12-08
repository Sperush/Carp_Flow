using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEditor;
using GitLabRemoteBuildManager;

namespace GitLabRemoteBuild
{
	/// <summary>
	/// Manager for GitLab Remote Build configuration
	/// Uses EditorPrefs with project-specific prefix for per-project settings
	/// Settings are stored locally on developer's machine (no files created)
	/// </summary>
	public static class GitLabRemoteBuildConfigManager
	{
		// EditorPrefs key suffixes (will be prefixed with project-specific prefix)
		private const string SUFFIX_GITLAB_URL = "_GitLab_URL";
		private const string SUFFIX_PROJECT_ID = "_GitLab_ProjectID";
		private const string SUFFIX_ACCESS_TOKEN = "_GitLab_AccessToken";
		private const string SUFFIX_TRIGGER_TOKEN = "_GitLab_TriggerToken";
		private const string SUFFIX_PROJECT_NAME = "_GitLab_ProjectName";
		private const string SUFFIX_DEFAULT_BRANCH = "_GitLab_DefaultBranch";
		private const string SUFFIX_SLACK_USER_ID = "_GitLab_SlackUserID";
		private const string SUFFIX_APK_VERSION = "_GitLab_APKVersion";
		private const string SUFFIX_AAB_VERSION = "_GitLab_AABVersion";

		// Legacy EditorPrefs key for migration
		private const string LEGACY_PREFS_KEY = "GitLabRemoteBuildWindow_Config";

		// Cached project prefix
		private static string _cachedPrefix = null;

		/// <summary>
		/// Get project root path (parent of Assets folder)
		/// </summary>
		public static string GetProjectRootPath()
		{
			return Directory.GetParent(Application.dataPath).FullName;
		}

		/// <summary>
		/// Generate stable hash from project path for EditorPrefs prefix
		/// Uses MD5 hash to ensure consistent prefix across Unity Editor sessions
		/// </summary>
		private static string GetStableProjectHash()
		{
			string projectPath = Application.dataPath;

			using (MD5 md5 = MD5.Create())
			{
				byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(projectPath));
				// Use first 8 characters of hex string for shorter prefix
				return BitConverter.ToString(hash).Replace("-", "").Substring(0, 8);
			}
		}

		/// <summary>
		/// Get project-specific prefix for EditorPrefs keys
		/// Uses stable hash of project path to ensure per-project isolation
		/// </summary>
		public static string GetProjectPrefix()
		{
			// Return cached prefix if available
			if (_cachedPrefix != null)
			{
				return _cachedPrefix;
			}

			// Generate stable prefix from project path
			string hash = GetStableProjectHash();
			_cachedPrefix = $"GitLab_{hash}";

			Debug.Log($"[GitLabRemoteBuildConfigManager] Using project-specific prefix: {_cachedPrefix}");
			Debug.Log($"[GitLabRemoteBuildConfigManager] Project path: {Application.dataPath}");

			return _cachedPrefix;
		}

		/// <summary>
		/// Get EditorPrefs key name with project-specific prefix
		/// </summary>
		private static string GetEditorPrefsKey(string suffix)
		{
			string prefix = GetProjectPrefix();
			return $"{prefix}{suffix}";
		}

		/// <summary>
		/// Get value from EditorPrefs with project-specific prefix
		/// </summary>
		private static string GetEditorPrefsString(string suffix, string defaultValue = "")
		{
			string key = GetEditorPrefsKey(suffix);
			return EditorPrefs.GetString(key, defaultValue);
		}

		/// <summary>
		/// Get int value from EditorPrefs with project-specific prefix
		/// </summary>
		private static int GetEditorPrefsInt(string suffix, int defaultValue = 0)
		{
			string key = GetEditorPrefsKey(suffix);
			return EditorPrefs.GetInt(key, defaultValue);
		}

		/// <summary>
		/// Set value in EditorPrefs with project-specific prefix
		/// </summary>
		private static void SetEditorPrefsString(string suffix, string value)
		{
			string key = GetEditorPrefsKey(suffix);
			EditorPrefs.SetString(key, value);
		}

		/// <summary>
		/// Set int value in EditorPrefs with project-specific prefix
		/// </summary>
		private static void SetEditorPrefsInt(string suffix, int value)
		{
			string key = GetEditorPrefsKey(suffix);
			EditorPrefs.SetInt(key, value);
		}

		/// <summary>
		/// Check if EditorPrefs key exists
		/// </summary>
		private static bool HasEditorPrefsKey(string suffix)
		{
			string key = GetEditorPrefsKey(suffix);
			return EditorPrefs.HasKey(key);
		}

		/// <summary>
		/// Load configuration from EditorPrefs
		/// Priority: (1) Project-specific EditorPrefs → (2) Legacy EditorPrefs migration → (3) Empty config
		/// </summary>
		public static GitLabRemoteBuildConfig LoadConfig()
		{
			try
			{
				string prefix = GetProjectPrefix();

				// Try to load from project-specific EditorPrefs
				var config = new GitLabRemoteBuildConfig
				{
					gitlabUrl = GetEditorPrefsString(SUFFIX_GITLAB_URL, "https://gitlab.sperushglobal.com"),
					projectId = GetEditorPrefsString(SUFFIX_PROJECT_ID, ""),
					accessToken = GetEditorPrefsString(SUFFIX_ACCESS_TOKEN, ""),
					triggerToken = GetEditorPrefsString(SUFFIX_TRIGGER_TOKEN, ""),
					projectName = GetEditorPrefsString(SUFFIX_PROJECT_NAME, "ColoringASMR"),
					currentBranch = GetEditorPrefsString(SUFFIX_DEFAULT_BRANCH, "main"),
					slackUserId = GetEditorPrefsString(SUFFIX_SLACK_USER_ID, ""),
					apkVersion = GetEditorPrefsString(SUFFIX_APK_VERSION, "0.0.1"),
					aabVersion = GetEditorPrefsInt(SUFFIX_AAB_VERSION, 1),
					downloadPath = "Downloads/GitLabBuilds",
					autoDownloadArtifacts = true,
					openDownloadFolderAfterDownload = true
				};

				// Check if we have any config in project-specific EditorPrefs
				bool hasProjectConfig = HasEditorPrefsKey(SUFFIX_PROJECT_ID) || HasEditorPrefsKey(SUFFIX_ACCESS_TOKEN);

				if (hasProjectConfig)
				{
					Debug.Log($"[GitLabRemoteBuildConfigManager] Config loaded from EditorPrefs (prefix: {prefix})");
					return config;
				}

				// Try to migrate from legacy EditorPrefs if no project-specific config exists
				var migratedConfig = TryMigrateFromEditorPrefs();
				if (migratedConfig != null)
				{
					Debug.Log("[GitLabRemoteBuildConfigManager] Migrated config from legacy EditorPrefs");
					// Auto-save migrated config to new project-specific EditorPrefs
					SaveConfig(migratedConfig);
					return migratedConfig;
				}

				// Return empty config for first-time setup
				Debug.Log($"[GitLabRemoteBuildConfigManager] No existing config found, returning empty config (prefix: {prefix})");
				return config;
			}
			catch (Exception ex)
			{
				Debug.LogError($"[GitLabRemoteBuildConfigManager] Error loading config: {ex.Message}");
				return null;
			}
		}

		/// <summary>
		/// Save configuration to EditorPrefs
		/// Settings are stored with project-specific prefix for per-project isolation
		/// </summary>
		public static bool SaveConfig(GitLabRemoteBuildConfig config)
		{
			if (config == null)
			{
				Debug.LogError("[GitLabRemoteBuildConfigManager] Cannot save null config");
				return false;
			}

			try
			{
				string prefix = GetProjectPrefix();

				// Save all settings to EditorPrefs
				SetEditorPrefsString(SUFFIX_GITLAB_URL, config.gitlabUrl ?? "https://gitlab.sperushglobal.com");
				SetEditorPrefsString(SUFFIX_PROJECT_ID, config.projectId ?? "");
				SetEditorPrefsString(SUFFIX_ACCESS_TOKEN, config.accessToken ?? "");
				SetEditorPrefsString(SUFFIX_TRIGGER_TOKEN, config.triggerToken ?? "");
				SetEditorPrefsString(SUFFIX_PROJECT_NAME, config.projectName ?? "ColoringASMR");
				SetEditorPrefsString(SUFFIX_DEFAULT_BRANCH, config.currentBranch ?? "main");
				SetEditorPrefsString(SUFFIX_SLACK_USER_ID, config.slackUserId ?? "");
				SetEditorPrefsString(SUFFIX_APK_VERSION, config.apkVersion ?? "0.0.1");
				SetEditorPrefsInt(SUFFIX_AAB_VERSION, config.aabVersion);

				Debug.Log($"[GitLabRemoteBuildConfigManager] ✅ Config saved to EditorPrefs (prefix: {prefix})");
				Debug.Log($"[GitLabRemoteBuildConfigManager] Settings are stored locally on this machine");

				return true;
			}
			catch (Exception ex)
			{
				Debug.LogError($"[GitLabRemoteBuildConfigManager] Error saving config: {ex.Message}");
				return false;
			}
		}

		/// <summary>
		/// Get all EditorPrefs keys for current project
		/// </summary>
		public static string[] GetAllEditorPrefsKeys()
		{
			string prefix = GetProjectPrefix();
			return new string[]
			{
				GetEditorPrefsKey(SUFFIX_GITLAB_URL),
				GetEditorPrefsKey(SUFFIX_PROJECT_ID),
				GetEditorPrefsKey(SUFFIX_ACCESS_TOKEN),
				GetEditorPrefsKey(SUFFIX_TRIGGER_TOKEN),
				GetEditorPrefsKey(SUFFIX_PROJECT_NAME),
				GetEditorPrefsKey(SUFFIX_DEFAULT_BRANCH),
				GetEditorPrefsKey(SUFFIX_SLACK_USER_ID),
				GetEditorPrefsKey(SUFFIX_APK_VERSION),
				GetEditorPrefsKey(SUFFIX_AAB_VERSION)
			};
		}

		/// <summary>
		/// Get current EditorPrefs config status
		/// </summary>
		public static string GetConfigStatus()
		{
			string prefix = GetProjectPrefix();
			var status = $"=== GITLAB CONFIG STATUS (Prefix: {prefix}) ===\n\n";
			status += $"Storage: EditorPrefs (local machine)\n";
			status += $"Project: {Application.dataPath}\n\n";

			var keys = GetAllEditorPrefsKeys();
			foreach (var key in keys)
			{
				bool isSet = EditorPrefs.HasKey(key);
				string value = isSet ? EditorPrefs.GetString(key, "") : "";
				string displayValue = isSet ? (key.Contains("Token") ? "***" : value) : "<NOT SET>";
				status += $"{(isSet ? "✅" : "❌")} {key} = {displayValue}\n";
			}

			return status;
		}

		/// <summary>
		/// Try to migrate config from legacy EditorPrefs
		/// </summary>
		private static GitLabRemoteBuildConfig TryMigrateFromEditorPrefs()
		{
			try
			{
				var json = EditorPrefs.GetString(LEGACY_PREFS_KEY, "");
				if (string.IsNullOrEmpty(json))
				{
					return null;
				}

				var config = JsonUtility.FromJson<GitLabRemoteBuildConfig>(json);
				if (config != null)
				{
					Debug.Log("[GitLabRemoteBuildConfigManager] Found legacy config in EditorPrefs, migrating...");
				}

				return config;
			}
			catch (Exception ex)
			{
				Debug.LogWarning($"[GitLabRemoteBuildConfigManager] Failed to migrate from EditorPrefs: {ex.Message}");
				return null;
			}
		}

		/// <summary>
		/// Delete legacy EditorPrefs config after successful migration
		/// </summary>
		public static void DeleteLegacyEditorPrefs()
		{
			if (EditorPrefs.HasKey(LEGACY_PREFS_KEY))
			{
				EditorPrefs.DeleteKey(LEGACY_PREFS_KEY);
				Debug.Log("[GitLabRemoteBuildConfigManager] Deleted legacy EditorPrefs config");
			}
		}

		/// <summary>
		/// Clear all project-specific EditorPrefs settings
		/// </summary>
		public static void ClearAllSettings()
		{
			var keys = GetAllEditorPrefsKeys();
			foreach (var key in keys)
			{
				if (EditorPrefs.HasKey(key))
				{
					EditorPrefs.DeleteKey(key);
				}
			}

			Debug.Log($"[GitLabRemoteBuildConfigManager] Cleared all settings for prefix: {GetProjectPrefix()}");
		}

		/// <summary>
		/// Validate configuration
		/// </summary>
		public static ValidationResult ValidateConfig()
		{
			var config = LoadConfig();
			if (config == null)
			{
				return ValidationResult.Invalid("Failed to load config from EditorPrefs.");
			}

			// Check required fields
			if (string.IsNullOrEmpty(config.gitlabUrl))
			{
				return ValidationResult.Invalid(
					"GitLab URL is not set.\n\n" +
					"Please open GitLab Remote Build Manager and configure settings."
				);
			}

			if (string.IsNullOrEmpty(config.projectId))
			{
				return ValidationResult.Invalid(
					"Project ID is not set.\n\n" +
					"Please open GitLab Remote Build Manager and configure settings."
				);
			}

			if (string.IsNullOrEmpty(config.accessToken))
			{
				return ValidationResult.Invalid(
					"Access Token is not set.\n\n" +
					"Please open GitLab Remote Build Manager and configure settings."
				);
			}

			return config.Validate();
		}

		/// <summary>
		/// Get config or create default if not exists
		/// </summary>
		public static GitLabRemoteBuildConfig GetOrCreateConfig()
		{
			var config = LoadConfig();

			if (config == null)
			{
				Debug.LogWarning("[GitLabRemoteBuildConfigManager] Creating default config");
				config = new GitLabRemoteBuildConfig();
				SaveConfig(config);
			}

			return config;
		}
	}
}

