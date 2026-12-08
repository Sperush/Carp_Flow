using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace GitLabRemoteBuild.Core
{
	/// <summary>
	/// Centralized Git authentication and command execution service
	/// Handles SSH, HTTPS, token management, and error recovery
	///
	/// ⚠️ IMPORTANT DESIGN PRINCIPLE:
	/// This service NEVER automatically changes the user's Git remote URL configuration.
	/// - SSH users will continue using SSH (if properly configured)
	/// - HTTPS users will continue using HTTPS (with Personal Access Token)
	/// - URL changes require explicit user confirmation via UI
	/// - Temporary URL modifications (for token auth) are ALWAYS restored
	///
	/// Version: 2.0 (URL Protection Update)
	/// Last Modified: 2025-01-XX
	/// </summary>
	public class GitAuthenticationService
	{
		private readonly GitCommandExecutor commandExecutor;
		private readonly GitConfigManager configManager;

		public GitAuthenticationService()
		{
			commandExecutor = new GitCommandExecutor();
			configManager = new GitConfigManager();
		}

		/// <summary>
		/// Execute Git command with automatic authentication handling
		/// </summary>
		public async Task<GitResult> ExecuteWithAuthAsync(string command, bool requiresAuth = false)
		{
			try
			{
				var repoInfo = await GetRepositoryInfoAsync();
				if (!repoInfo.IsSuccess)
				{
					return GitResult.Error($"Failed to get repository info: {repoInfo.ErrorMessage}");
				}

				var authStrategy = DetermineAuthStrategy(repoInfo.Data, requiresAuth);
				return await ExecuteWithStrategyAsync(command, authStrategy);
			}
			catch (Exception ex)
			{
				return GitResult.Error($"Authentication execution failed: {ex.Message}");
			}
		}

		/// <summary>
		/// Check repository authentication status and provide diagnostics with auto-setup
		/// </summary>
		public async Task<GitResult<AuthenticationStatus>> CheckAuthenticationAsync()
		{
			try
			{
				// Auto-setup Git configuration if needed
				await AutoSetupGitConfigurationAsync();

				var repoInfo = await GetRepositoryInfoAsync();
				if (!repoInfo.IsSuccess)
				{
					return GitResult<AuthenticationStatus>.Error($"Cannot get repository info: {repoInfo.ErrorMessage}");
				}

				var status = new AuthenticationStatus
				{
					RepositoryUrl = repoInfo.Data.Url,
					Protocol = repoInfo.Data.Protocol,
					HasPersonalAccessToken = configManager.HasPersonalAccessToken(),
					PersonalAccessTokenConfigured = !string.IsNullOrEmpty(configManager.GetPersonalAccessToken())
				};

				// Test connectivity with improved error handling
				var testResult = await TestRepositoryAccessWithDetailedErrorsAsync();
				status.CanAccessRepository = testResult.IsSuccess;
				status.LastError = testResult.IsSuccess ? null : testResult.ErrorMessage;

				if (status.CanAccessRepository)
				{
					status.Recommendations = new List<string> { "✅ Repository access is working properly" };
				}
				else
				{
					status.Recommendations = GenerateRecommendations(status);
				}

				return GitResult<AuthenticationStatus>.Success(status);
			}
			catch (Exception ex)
			{
				return GitResult<AuthenticationStatus>.Error($"Authentication check failed: {ex.Message}");
			}
		}

		///// <summary>
		///// Convert repository from SSH to HTTPS with token authentication
		///// ⚠️ WARNING: This PERMANENTLY changes the user's Git remote URL
		///// Should only be called after explicit user confirmation
		///// </summary>
		//public async Task<GitResult> ConvertToHttpsAsync()
		//{
		//	try
		//	{
		//		Debug.Log("[GitAuthService] ⚠️ PERMANENT URL CHANGE: Converting repository from SSH to HTTPS");

		//		var token = configManager.GetPersonalAccessToken();
		//		if (string.IsNullOrEmpty(token))
		//		{
		//			return GitResult.Error("Personal Access Token is required for HTTPS conversion");
		//		}

		//		var repoInfo = await GetRepositoryInfoAsync();
		//		if (!repoInfo.IsSuccess)
		//		{
		//			return GitResult.Error($"Failed to get repository info: {repoInfo.ErrorMessage}");
		//		}

		//		var originalUrl = repoInfo.Data.Url;
		//		Debug.Log($"[GitAuthService] Original URL: {originalUrl}");

		//		if (repoInfo.Data.Protocol == GitProtocol.HTTPS)
		//		{
		//			Debug.Log("[GitAuthService] Repository is already using HTTPS, no conversion needed");
		//			return GitResult.Success("Repository is already using HTTPS");
		//		}

		//		var httpsUrl = ConvertSshToHttps(repoInfo.Data.Url);
		//		Debug.Log($"[GitAuthService] New HTTPS URL: {httpsUrl}");

		//		var result = await commandExecutor.ExecuteAsync($"remote set-url origin \"{httpsUrl}\"");

		//		if (result.IsSuccess)
		//		{
		//			// Verify the change
		//			var verifyResult = await commandExecutor.ExecuteAsync("remote get-url origin");
		//			if (verifyResult.IsSuccess && verifyResult.Output.Trim() == httpsUrl)
		//			{
		//				Debug.Log($"[GitAuthService] ✅ Successfully converted and verified repository to HTTPS: {httpsUrl}");
		//				Debug.Log($"[GitAuthService] 💡 To revert to SSH, run: git remote set-url origin \"{originalUrl}\"");
		//				return GitResult.Success("Repository converted to HTTPS successfully");
		//			}
		//			else
		//			{
		//				Debug.LogWarning("[GitAuthService] URL conversion command succeeded but verification failed");
		//				return GitResult.Error("URL conversion verification failed");
		//			}
		//		}
		//		else
		//		{
		//			Debug.LogError($"[GitAuthService] Failed to convert to HTTPS: {result.ErrorMessage}");
		//			return GitResult.Error($"Failed to convert to HTTPS: {result.ErrorMessage}");
		//		}
		//	}
		//	catch (Exception ex)
		//	{
		//		Debug.LogError($"[GitAuthService] Exception during HTTPS conversion: {ex.Message}");
		//		return GitResult.Error($"HTTPS conversion failed: {ex.Message}");
		//	}
		//}

		#region Private Methods

		private async Task<GitResult<RepositoryInfo>> GetRepositoryInfoAsync()
		{
			var urlResult = await commandExecutor.ExecuteAsync("remote get-url origin");
			if (!urlResult.IsSuccess)
			{
				return GitResult<RepositoryInfo>.Error($"Cannot get repository URL: {urlResult.ErrorMessage}");
			}

			var url = urlResult.Output.Trim();
			var protocol = DetermineProtocol(url);

			return GitResult<RepositoryInfo>.Success(new RepositoryInfo
			{
				Url = url,
				Protocol = protocol
			});
		}

		private GitProtocol DetermineProtocol(string url)
		{
			if (url.StartsWith("git@") || url.StartsWith("ssh://"))
				return GitProtocol.SSH;
			else if (url.StartsWith("https://"))
				return GitProtocol.HTTPS;
			else
				return GitProtocol.Unknown;
		}

		private AuthenticationStrategy DetermineAuthStrategy(RepositoryInfo repoInfo, bool requiresAuth)
		{
			if (!requiresAuth)
				return AuthenticationStrategy.None;

			switch (repoInfo.Protocol)
			{
				case GitProtocol.SSH:
					return AuthenticationStrategy.SSH;
				case GitProtocol.HTTPS:
					return configManager.HasPersonalAccessToken()
						? AuthenticationStrategy.HttpsToken
						: AuthenticationStrategy.HttpsBasic;
				default:
					return AuthenticationStrategy.None;
			}
		}

		private async Task<GitResult> ExecuteWithStrategyAsync(string command, AuthenticationStrategy strategy)
		{
			switch (strategy)
			{
				case AuthenticationStrategy.SSH:
					return await ExecuteWithSshAsync(command);
				case AuthenticationStrategy.HttpsToken:
					return await ExecuteWithHttpsTokenAsync(command);
				case AuthenticationStrategy.HttpsBasic:
				case AuthenticationStrategy.None:
				default:
					return await commandExecutor.ExecuteAsync(command);
			}
		}

		private async Task<GitResult> ExecuteWithSshAsync(string command)
		{
			var sshEnvironment = new Dictionary<string, string>
			{
				["GIT_SSH_COMMAND"] = "ssh -o BatchMode=yes -o StrictHostKeyChecking=no -o UserKnownHostsFile=/dev/null -o LogLevel=ERROR",
				["GIT_TERMINAL_PROMPT"] = "0",
				["GIT_ASKPASS"] = "",
				["SSH_ASKPASS"] = "",
				["SSH_ASKPASS_REQUIRE"] = "never"
			};

			var result = await commandExecutor.ExecuteAsync(command, sshEnvironment);

			if (!result.IsSuccess && IsAuthenticationError(result.ErrorMessage))
			{
				Debug.LogWarning($"[GitAuthService] SSH authentication failed: {result.ErrorMessage}");

				// 🔄 AUTOMATIC FALLBACK: Try HTTPS with Personal Access Token if available
				// This does NOT permanently change the user's Git remote URL
				// It temporarily uses HTTPS for this operation only, then restores the original SSH URL
				if (configManager.HasPersonalAccessToken())
				{
					Debug.Log("[GitAuthService] 🔄 Attempting automatic fallback to HTTPS with Personal Access Token...");
					Debug.Log("[GitAuthService] ⚠️ Note: Your SSH URL will be temporarily modified and then restored.");

					var token = configManager.GetPersonalAccessToken();
					var fallbackResult = await ExecuteWithHttpsTokenFallbackAsync(command, token);

					if (fallbackResult.IsSuccess)
					{
						Debug.Log("[GitAuthService] ✅ Fallback to HTTPS succeeded! Operation completed successfully.");
						Debug.Log("[GitAuthService] 💡 Tip: To avoid SSH issues in the future, consider using HTTPS permanently via:");
						Debug.Log("[GitAuthService]      Tools → GitLab CICD → Git Status → 🔄 Convert to HTTPS");
						return fallbackResult;
					}
					else
					{
						Debug.LogError($"[GitAuthService] ❌ Fallback to HTTPS also failed: {fallbackResult.ErrorMessage}");

						var errorMessage = GetFriendlyAuthError(result.ErrorMessage);
						errorMessage += "\n\n🔄 Automatic fallback to HTTPS with Personal Access Token was attempted but also failed.";
						errorMessage += $"\n   Fallback error: {fallbackResult.ErrorMessage}";
						errorMessage += "\n\n💡 To fix this issue:\n" +
									   "1. Verify your Personal Access Token is valid and has 'write_repository' scope\n" +
									   "2. Or fix SSH authentication:\n" +
									   "   - Ensure your SSH key is added to GitLab (Settings → SSH Keys)\n" +
									   "   - Add your SSH key to SSH agent: ssh-add ~/.ssh/id_rsa\n" +
									   "   - Test SSH connection: ssh -T git@gitlab.sperushglobal.com";

						return GitResult.Error(errorMessage);
					}
				}
				else
				{
					// No Personal Access Token available for fallback
					var errorMessage = GetFriendlyAuthError(result.ErrorMessage);
					errorMessage += "\n\n💡 To fix SSH authentication:\n" +
								   "1. Ensure your SSH key is added to GitLab (Settings → SSH Keys)\n" +
								   "2. Add your SSH key to SSH agent: ssh-add ~/.ssh/id_rsa\n" +
								   "3. Test SSH connection: ssh -T git@gitlab.sperushglobal.com\n\n" +
								   "💡 Alternative: Configure a Personal Access Token to enable automatic HTTPS fallback:\n" +
								   "   Tools → GitLab CICD → Settings → Personal Access Token";

					Debug.LogError($"[GitAuthService] SSH authentication failed and no Personal Access Token available for fallback.");
					return GitResult.Error(errorMessage);
				}
			}

			return result;
		}

		/// <summary>
		/// Execute command with HTTPS token as fallback for SSH failure
		/// This temporarily modifies the Git remote URL and ALWAYS restores it
		/// </summary>
		private async Task<GitResult> ExecuteWithHttpsTokenFallbackAsync(string command, string token)
		{
			// Get and preserve the original SSH URL
			var originalUrlResult = await commandExecutor.ExecuteAsync("remote get-url origin");
			if (!originalUrlResult.IsSuccess)
			{
				return GitResult.Error($"Failed to get original repository URL: {originalUrlResult.ErrorMessage}");
			}
			var originalUrl = originalUrlResult.Output.Trim();

			Debug.Log($"[GitAuthService] Original SSH URL (will be restored): {originalUrl}");

			// Convert SSH URL to HTTPS with token
			var httpsUrl = ConvertSshToHttps(originalUrl);
			var httpsUrlWithToken = AddTokenToUrl(httpsUrl, token);

			Debug.Log($"[GitAuthService] Temporarily using HTTPS URL for authentication");

			// Temporarily set URL with token
			var setUrlResult = await commandExecutor.ExecuteAsync($"remote set-url origin \"{httpsUrlWithToken}\"");
			if (!setUrlResult.IsSuccess)
			{
				return GitResult.Error($"Failed to set temporary HTTPS URL: {setUrlResult.ErrorMessage}");
			}

			GitResult result;
			try
			{
				// Execute command with temporary authenticated URL
				result = await commandExecutor.ExecuteAsync(command);
			}
			finally
			{
				// ⚠️ CRITICAL: Always restore original SSH URL with retry mechanism
				bool restored = await RestoreOriginalUrlWithRetryAsync(originalUrl);

				if (!restored)
				{
					// CRITICAL ERROR: URL was not restored
					var criticalError = $"🚨 CRITICAL ERROR: Failed to restore original Git remote URL!\n\n" +
									   $"Your Git remote URL has been temporarily changed from SSH to HTTPS and could not be restored automatically.\n\n" +
									   $"⚠️ IMMEDIATE ACTION REQUIRED:\n" +
									   $"Please run this command manually in your terminal:\n\n" +
									   $"git remote set-url origin \"{originalUrl}\"\n\n" +
									   $"Or use: Tools → GitLab CICD → Utilities → Backup and Restore Git URL";

					Debug.LogError($"[GitAuthService] {criticalError}");

					// Show error dialog to user
					UnityEditor.EditorUtility.DisplayDialog(
						"🚨 Critical: Git URL Not Restored",
						criticalError,
						"I Understand"
					);
				}
			}

			return result;
		}

		private async Task<GitResult> ExecuteWithHttpsTokenAsync(string command)
		{
			var token = configManager.GetPersonalAccessToken();
			if (string.IsNullOrEmpty(token))
			{
				return GitResult.Error("Personal Access Token is required for HTTPS authentication");
			}

			// Get and preserve the original URL before any modifications
			var originalUrlResult = await commandExecutor.ExecuteAsync("remote get-url origin");
			if (!originalUrlResult.IsSuccess)
			{
				return GitResult.Error($"Failed to get original repository URL: {originalUrlResult.ErrorMessage}");
			}
			var originalUrl = originalUrlResult.Output.Trim();

			var repoInfo = await GetRepositoryInfoAsync();
			if (!repoInfo.IsSuccess)
			{
				return GitResult.Error($"Failed to get repository info: {repoInfo.ErrorMessage}");
			}

			// Create HTTPS URL with token for authentication
			string httpsUrlWithToken;
			if (repoInfo.Data.Protocol == GitProtocol.SSH)
			{
				// Convert SSH to HTTPS and add token (TEMPORARY ONLY)
				var httpsUrl = ConvertSshToHttps(repoInfo.Data.Url);
				httpsUrlWithToken = AddTokenToUrl(httpsUrl, token);
			}
			else
			{
				// Already HTTPS, just add token
				httpsUrlWithToken = AddTokenToUrl(repoInfo.Data.Url, token);
			}

			Debug.Log($"[GitAuthService] Using temporary HTTPS URL for authentication");
			Debug.Log($"[GitAuthService] Original URL (will be restored): {originalUrl}");

			// Temporarily set URL with token
			var setUrlResult = await commandExecutor.ExecuteAsync($"remote set-url origin \"{httpsUrlWithToken}\"");
			if (!setUrlResult.IsSuccess)
			{
				return GitResult.Error($"Failed to set temporary URL: {setUrlResult.ErrorMessage}");
			}

			GitResult result;
			try
			{
				// Execute command with temporary authenticated URL
				result = await commandExecutor.ExecuteAsync(command);
			}
			finally
			{
				// ⚠️ CRITICAL: Always restore original URL with retry mechanism
				bool restored = await RestoreOriginalUrlWithRetryAsync(originalUrl);

				if (!restored)
				{
					// CRITICAL ERROR: URL was not restored
					var criticalError = $"🚨 CRITICAL ERROR: Failed to restore original Git remote URL!\n\n" +
									   $"Your Git remote URL has been temporarily changed and could not be restored automatically.\n\n" +
									   $"⚠️ IMMEDIATE ACTION REQUIRED:\n" +
									   $"Please run this command manually in your terminal:\n\n" +
									   $"git remote set-url origin \"{originalUrl}\"\n\n" +
									   $"Or use: Tools → GitLab CICD → Utilities → Backup and Restore Git URL";

					Debug.LogError($"[GitAuthService] {criticalError}");

					// Show error dialog to user
					UnityEditor.EditorUtility.DisplayDialog(
						"🚨 Critical: Git URL Not Restored",
						criticalError,
						"I Understand"
					);
				}
			}

			return result;
		}

		/// <summary>
		/// Restore original Git remote URL with retry mechanism
		/// </summary>
		private async Task<bool> RestoreOriginalUrlWithRetryAsync(string originalUrl, int maxRetries = 3)
		{
			for (int attempt = 1; attempt <= maxRetries; attempt++)
			{
				Debug.Log($"[GitAuthService] Restoring original URL (attempt {attempt}/{maxRetries}): {originalUrl}");

				var restoreResult = await commandExecutor.ExecuteAsync($"remote set-url origin \"{originalUrl}\"");

				if (restoreResult.IsSuccess)
				{
					// Verify the URL was actually restored
					var verifyResult = await commandExecutor.ExecuteAsync("remote get-url origin");
					if (verifyResult.IsSuccess && verifyResult.Output.Trim() == originalUrl)
					{
						Debug.Log($"[GitAuthService] ✅ Successfully restored and verified original URL: {originalUrl}");
						return true;
					}
					else
					{
						Debug.LogWarning($"[GitAuthService] URL restore command succeeded but verification failed. Retrying...");
					}
				}
				else
				{
					Debug.LogWarning($"[GitAuthService] Restore attempt {attempt} failed: {restoreResult.ErrorMessage}");
				}

				// Wait before retry (except on last attempt)
				if (attempt < maxRetries)
				{
					await Task.Delay(500); // Wait 500ms before retry
				}
			}

			Debug.LogError($"[GitAuthService] ❌ Failed to restore original URL after {maxRetries} attempts!");
			return false;
		}

		private string ConvertSshToHttps(string sshUrl)
		{
			if (sshUrl.StartsWith("git@"))
			{
				// git@gitlab.com:user/repo.git -> https://gitlab.com/user/repo.git
				// Extract hostname and path from SSH URL
				var parts = sshUrl.Substring(4).Split(':', 2); // Remove "git@" and split on first ":"
				if (parts.Length == 2)
				{
					var hostname = parts[0];
					var path = parts[1];
					return $"https://{hostname}/{path}";
				}
			}
			else if (sshUrl.StartsWith("ssh://git@"))
			{
				// ssh://git@gitlab.com/user/repo.git -> https://gitlab.com/user/repo.git
				return sshUrl.Replace("ssh://git@", "https://");
			}

			return sshUrl; // Return unchanged if not SSH format
		}

		private string AddTokenToUrl(string url, string token)
		{
			if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(token))
			{
				return url;
			}

			if (url.StartsWith("https://"))
			{
				// Check if URL already has authentication info
				if (url.Contains("@"))
				{
					// URL already has auth info, replace it
					var atIndex = url.IndexOf("@");
					var protocolEnd = url.IndexOf("://") + 3;
					var hostPart = url.Substring(atIndex + 1);
					return $"https://oauth2:{token}@{hostPart}";
				}
				else
				{
					// Add token to clean HTTPS URL
					return url.Replace("https://", $"https://oauth2:{token}@");
				}
			}

			return url; // Return unchanged if not HTTPS
		}

		private bool IsAuthenticationError(string errorMessage)
		{
			return errorMessage.Contains("Permission denied (publickey") ||
				   errorMessage.Contains("Could not read from remote repository") ||
				   errorMessage.Contains("Authentication failed");
		}

		private string GetFriendlyAuthError(string errorMessage)
		{
			if (errorMessage.Contains("Permission denied (publickey"))
			{
				return "SSH authentication failed. Please ensure your SSH key is properly configured in GitLab and added to your SSH agent.";
			}
			else if (errorMessage.Contains("Could not read from remote repository"))
			{
				return "Cannot access remote repository via SSH. Please check your SSH key configuration or consider using HTTPS with Personal Access Token.";
			}
			else
			{
				return $"Authentication failed: {errorMessage}";
			}
		}

		private List<string> GenerateRecommendations(AuthenticationStatus status)
		{
			var recommendations = new List<string>();

			if (status.Protocol == GitProtocol.SSH)
			{
				recommendations.Add("1. Configure SSH key in GitLab (Settings → SSH Keys)");
				recommendations.Add("2. Add SSH key to SSH agent: ssh-add ~/.ssh/id_rsa");
				if (status.HasPersonalAccessToken)
				{
					recommendations.Add("3. Convert to HTTPS (Personal Access Token is available)");
				}
				else
				{
					recommendations.Add("3. Set Personal Access Token and convert to HTTPS");
				}
			}
			else if (status.Protocol == GitProtocol.HTTPS)
			{
				if (!status.HasPersonalAccessToken)
				{
					recommendations.Add("1. Set Personal Access Token (GitLab → Settings → Access Tokens)");
				}
				else
				{
					recommendations.Add("1. Verify Personal Access Token has 'write_repository' scope");
				}
			}

			return recommendations;
		}

		/// <summary>
		/// Auto-setup Git configuration with smart defaults
		/// </summary>
		private async Task AutoSetupGitConfigurationAsync()
		{
			try
			{
				// Check if remote origin exists
				var remoteResult = await commandExecutor.ExecuteAsync("remote get-url origin");
				if (!remoteResult.IsSuccess)
				{
					Debug.LogWarning("[GitAuthenticationService] No remote origin configured. Skipping auto-setup.");
					return;
				}

				// Setup remote HEAD reference if missing
				var remoteHeadResult = await commandExecutor.ExecuteAsync("symbolic-ref refs/remotes/origin/HEAD");
				if (!remoteHeadResult.IsSuccess)
				{
					Debug.Log("[GitAuthenticationService] Setting up remote HEAD reference...");
					await commandExecutor.ExecuteAsync("remote set-head origin --auto");
				}

				// Setup upstream tracking for current branch if missing
				var currentBranchResult = await commandExecutor.ExecuteAsync("branch --show-current");
				if (currentBranchResult.IsSuccess)
				{
					var currentBranch = currentBranchResult.Output.Trim();
					if (!string.IsNullOrEmpty(currentBranch))
					{
						var upstreamResult = await commandExecutor.ExecuteAsync($"rev-parse --abbrev-ref {currentBranch}@{{upstream}}");
						if (!upstreamResult.IsSuccess)
						{
							Debug.Log($"[GitAuthenticationService] Setting up upstream tracking for branch '{currentBranch}'...");

							// Try to set upstream to origin/<branch-name>
							var setUpstreamResult = await commandExecutor.ExecuteAsync($"branch --set-upstream-to=origin/{currentBranch} {currentBranch}");
							if (!setUpstreamResult.IsSuccess)
							{
								// Fallback: try common default branches
								var defaultBranches = new[] { "main", "master", "develop" };
								foreach (var defaultBranch in defaultBranches)
								{
									var checkBranchResult = await commandExecutor.ExecuteAsync($"rev-parse --verify origin/{defaultBranch}");
									if (checkBranchResult.IsSuccess)
									{
										Debug.Log($"[GitAuthenticationService] Setting upstream to origin/{defaultBranch}...");
										await commandExecutor.ExecuteAsync($"branch --set-upstream-to=origin/{defaultBranch} {currentBranch}");
										break;
									}
								}
							}
						}
					}
				}

				// Ensure Git user is configured
				await EnsureGitUserConfigurationAsync();

				Debug.Log("[GitAuthenticationService] Auto-setup completed successfully");
			}
			catch (Exception ex)
			{
				Debug.LogWarning($"[GitAuthenticationService] Auto-setup failed: {ex.Message}");
			}
		}

		/// <summary>
		/// Test repository access with detailed error analysis
		/// </summary>
		private async Task<GitResult> TestRepositoryAccessWithDetailedErrorsAsync()
		{
			try
			{
				var result = await commandExecutor.ExecuteAsync("ls-remote origin HEAD");

				if (result.IsSuccess)
				{
					return GitResult.Success(result.Output, "Repository access successful");
				}
				else
				{
					// Analyze the error and provide specific guidance
					var errorMessage = result.ErrorMessage.ToLower();

					if (errorMessage.Contains("permission denied") && errorMessage.Contains("publickey"))
					{
						return GitResult.Error("SSH authentication failed. Please ensure your SSH key is properly configured in GitLab and added to your SSH agent.");
					}
					else if (errorMessage.Contains("could not read from remote repository"))
					{
						return GitResult.Error("Cannot access remote repository. Please check your repository URL and authentication credentials.");
					}
					else if (errorMessage.Contains("authentication failed") || errorMessage.Contains("401"))
					{
						return GitResult.Error("HTTPS authentication failed. Please check your Personal Access Token configuration.");
					}
					else if (errorMessage.Contains("repository not found") || errorMessage.Contains("404"))
					{
						return GitResult.Error("Repository not found. Please verify the repository URL and your access permissions.");
					}
					else if (errorMessage.Contains("network") || errorMessage.Contains("timeout"))
					{
						return GitResult.Error("Network connectivity issue. Please check your internet connection and try again.");
					}
					else if (errorMessage.Contains("unknown revision") || errorMessage.Contains("ambiguous argument"))
					{
						return GitResult.Error("Git repository configuration issue. The remote branch references may need to be updated.");
					}
					else
					{
						return GitResult.Error($"Repository access failed: {result.ErrorMessage}");
					}
				}
			}
			catch (Exception ex)
			{
				return GitResult.Error($"Repository access test failed: {ex.Message}");
			}
		}

		/// <summary>
		/// Ensure Git user configuration is set up
		/// </summary>
		private async Task EnsureGitUserConfigurationAsync()
		{
			try
			{
				var nameResult = await commandExecutor.ExecuteAsync("config user.name");
				var emailResult = await commandExecutor.ExecuteAsync("config user.email");

				if (!nameResult.IsSuccess || string.IsNullOrEmpty(nameResult.Output.Trim()))
				{
					// Try to get user name from system
					var systemName = System.Environment.UserName;
					if (!string.IsNullOrEmpty(systemName))
					{
						Debug.Log($"[GitAuthenticationService] Setting Git user.name to '{systemName}'");
						await commandExecutor.ExecuteAsync($"config user.name \"{systemName}\"");
					}
				}

				if (!emailResult.IsSuccess || string.IsNullOrEmpty(emailResult.Output.Trim()))
				{
					// Set a placeholder email if none exists
					var placeholderEmail = $"{System.Environment.UserName}@local.dev";
					Debug.Log($"[GitAuthenticationService] Setting Git user.email to '{placeholderEmail}'");
					await commandExecutor.ExecuteAsync($"config user.email \"{placeholderEmail}\"");
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning($"[GitAuthenticationService] Failed to ensure Git user configuration: {ex.Message}");
			}
		}

		#endregion
	}
}
