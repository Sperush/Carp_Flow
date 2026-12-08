using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using GitLabRemoteBuild.Core;

namespace GitLabRemoteBuild.Utilities
{
	/// <summary>
	/// Utility to fix corrupted Git remote URLs caused by the URL conversion bug
	/// </summary>
	public static class GitUrlFixUtility
	{
		[MenuItem("GitLab CI-CD/Utilities/Fix Corrupted Git URL")]
		public static async void FixCorruptedGitUrl()
		{
			Debug.Log("🔧 Starting Git URL Fix Utility...");

			try
			{
				var executor = new GitCommandExecutor();

				// Get current remote URL
				var urlResult = await executor.ExecuteAsync("remote get-url origin");
				if (!urlResult.IsSuccess)
				{
					EditorUtility.DisplayDialog("Git URL Fix",
						"Could not get current remote URL.\n\nMake sure you're in a Git repository.", "OK");
					return;
				}

				var currentUrl = urlResult.Output.Trim();
				Debug.Log($"[GitUrlFix] Current URL: {currentUrl}");

				// Check if URL is corrupted
				if (currentUrl.Contains("https///"))
				{
					// Fix the corrupted URL
					var fixedUrl = currentUrl.Replace("https///", "https://");

					var confirmMessage = $"Corrupted URL detected!\n\n" +
									   $"Current: {currentUrl}\n" +
									   $"Fixed: {fixedUrl}\n\n" +
									   $"Do you want to fix this URL?";

					if (EditorUtility.DisplayDialog("Fix Corrupted Git URL", confirmMessage, "Fix It", "Cancel"))
					{
						var fixResult = await executor.ExecuteAsync($"remote set-url origin \"{fixedUrl}\"");
						if (fixResult.IsSuccess)
						{
							Debug.Log($"[GitUrlFix] Successfully fixed URL: {fixedUrl}");
							EditorUtility.DisplayDialog("Git URL Fixed",
								$"URL has been successfully fixed!\n\nNew URL: {fixedUrl}", "OK");
						}
						else
						{
							Debug.LogError($"[GitUrlFix] Failed to fix URL: {fixResult.ErrorMessage}");
							EditorUtility.DisplayDialog("Fix Failed",
								$"Failed to fix URL: {fixResult.ErrorMessage}", "OK");
						}
					}
				}
				else if (currentUrl.StartsWith("https://") && !currentUrl.Contains("@"))
				{
					EditorUtility.DisplayDialog("Git URL Status",
						$"URL appears to be correct HTTPS format:\n\n{currentUrl}", "OK");
				}
				else if (currentUrl.StartsWith("git@") || currentUrl.StartsWith("ssh://"))
				{
					EditorUtility.DisplayDialog("Git URL Status",
						$"URL is in SSH format (this is fine):\n\n{currentUrl}", "OK");
				}
				else
				{
					EditorUtility.DisplayDialog("Git URL Status",
						$"URL format is unknown or unusual:\n\n{currentUrl}\n\n" +
						$"Please verify this is correct.", "OK");
				}
			}
			catch (Exception ex)
			{
				Debug.LogError($"[GitUrlFix] Exception: {ex.Message}");
				EditorUtility.DisplayDialog("Git URL Fix Error",
					$"An error occurred: {ex.Message}", "OK");
			}
		}

		[MenuItem("GitLab CI-CD/Utilities/Validate Git Configuration")]
		public static async void ValidateGitConfiguration()
		{
			Debug.Log("✅ Starting Git Configuration Validation...");

			var results = new System.Text.StringBuilder();
			results.AppendLine("=== Git Configuration Validation ===");
			results.AppendLine($"Validation Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
			results.AppendLine();

			try
			{
				var executor = new GitCommandExecutor();

				// Check 1: Remote URL
				results.AppendLine("🔍 Checking remote URL...");
				var urlResult = await executor.ExecuteAsync("remote get-url origin");
				if (urlResult.IsSuccess)
				{
					var url = urlResult.Output.Trim();
					results.AppendLine($"  📍 Remote URL: {url}");

					if (url.Contains("https///"))
					{
						results.AppendLine("  ❌ CRITICAL: URL contains triple slashes (corrupted)");
					}
					else if (url.StartsWith("https://"))
					{
						results.AppendLine("  ✅ HTTPS URL format is correct");
					}
					else if (url.StartsWith("git@") || url.StartsWith("ssh://"))
					{
						results.AppendLine("  ✅ SSH URL format is correct");
					}
					else
					{
						results.AppendLine("  ⚠️ Unknown URL format");
					}
				}
				else
				{
					results.AppendLine("  ❌ Could not get remote URL");
				}

				// Check 2: Git user configuration
				results.AppendLine();
				results.AppendLine("👤 Checking Git user configuration...");
				var nameResult = await executor.ExecuteAsync("config user.name");
				var emailResult = await executor.ExecuteAsync("config user.email");

				if (nameResult.IsSuccess && !string.IsNullOrEmpty(nameResult.Output.Trim()))
				{
					results.AppendLine($"  ✅ User name: {nameResult.Output.Trim()}");
				}
				else
				{
					results.AppendLine("  ⚠️ Git user.name not configured");
				}

				if (emailResult.IsSuccess && !string.IsNullOrEmpty(emailResult.Output.Trim()))
				{
					results.AppendLine($"  ✅ User email: {emailResult.Output.Trim()}");
				}
				else
				{
					results.AppendLine("  ⚠️ Git user.email not configured");
				}

				// Check 3: Repository status
				results.AppendLine();
				results.AppendLine("📊 Checking repository status...");
				var statusResult = await executor.ExecuteAsync("status --porcelain");
				if (statusResult.IsSuccess)
				{
					var hasChanges = !string.IsNullOrEmpty(statusResult.Output.Trim());
					results.AppendLine($"  📝 Uncommitted changes: {hasChanges}");
				}
				else
				{
					results.AppendLine("  ⚠️ Could not get repository status");
				}

				// Check 4: Remote connectivity
				results.AppendLine();
				results.AppendLine("🌐 Testing remote connectivity...");
				var connectResult = await executor.ExecuteAsync("ls-remote origin HEAD");
				if (connectResult.IsSuccess)
				{
					results.AppendLine("  ✅ Remote repository is accessible");
				}
				else
				{
					results.AppendLine($"  ❌ Remote repository access failed: {connectResult.ErrorMessage}");
				}

				results.AppendLine();
				results.AppendLine("✅ Git configuration validation completed!");

				Debug.Log(results.ToString());

				EditorUtility.DisplayDialog("Git Configuration Validation",
					"Validation completed!\n\nCheck Console for detailed results.", "OK");
			}
			catch (Exception ex)
			{
				results.AppendLine($"❌ Validation failed with exception: {ex.Message}");
				Debug.LogError(results.ToString());

				EditorUtility.DisplayDialog("Validation Error",
					$"Validation failed: {ex.Message}", "OK");
			}
		}

		[MenuItem("GitLab CI-CD/Utilities/Reset Git Authentication")]
		public static void ResetGitAuthentication()
		{
			Debug.Log("🔄 Resetting Git Authentication...");

			try
			{
				// Clear stored tokens and preferences
				var keys = new[]
				{
					"GitLabRemoteBuild_PersonalAccessToken",
					"GitLabRemoteBuild_LastAuthCheck",
					"GitLabRemoteBuild_AuthStatus"
				};

				foreach (var key in keys)
				{
					if (EditorPrefs.HasKey(key))
					{
						EditorPrefs.DeleteKey(key);
						Debug.Log($"[GitAuthReset] Cleared preference: {key}");
					}
				}

				// Clear backup URLs
				var backupKey = "GitUrlBackup_" + Application.dataPath.GetHashCode();
				if (EditorPrefs.HasKey(backupKey))
				{
					EditorPrefs.DeleteKey(backupKey);
					Debug.Log("[GitAuthReset] Cleared URL backup");
				}

				Debug.Log("[GitAuthReset] Git authentication reset completed");
				EditorUtility.DisplayDialog("Authentication Reset",
					"Git authentication has been reset.\n\n" +
					"You may need to reconfigure your Personal Access Token.", "OK");
			}
			catch (Exception ex)
			{
				Debug.LogError($"[GitAuthReset] Exception: {ex.Message}");
				EditorUtility.DisplayDialog("Reset Error",
					$"Reset failed: {ex.Message}", "OK");
			}
		}
	}
}
