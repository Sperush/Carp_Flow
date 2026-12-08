using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using Debug = UnityEngine.Debug;
using System.Linq;
using GitLabRemoteBuild.Core;
using GitLabRemoteBuild.Services;

namespace GitLabRemoteBuild
{
	/// <summary>
	/// GitLab Git Tag Manager - Refactored to use new service architecture
	/// Provides high-level Git tag operations for CI/CD integration
	/// </summary>
	public class GitLabGitTagManager
	{
		private readonly GitLabRemoteBuildConfig config;
		private readonly GitTagService tagService;
		private readonly GitAuthenticationService authService;
		private readonly GitConfigManager configManager;

		public GitLabGitTagManager(GitLabRemoteBuildConfig buildConfig)
		{
			config = buildConfig;
			tagService = new GitTagService();
			authService = new GitAuthenticationService();
			configManager = new GitConfigManager();
		}

		/// <summary>
		/// Lấy current Git branch
		/// </summary>
		public async Task<ApiResponse<string>> GetCurrentBranchAsync()
		{
			try
			{
				var result = await ExecuteGitCommandAsync("rev-parse --abbrev-ref HEAD");

				if (result.success)
				{
					return ApiResponse<string>.Success(result.data.Trim(), "Lấy current branch thành công");
				}
				else
				{
					return ApiResponse<string>.Error($"Lỗi lấy current branch: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<string>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Lấy current commit SHA
		/// </summary>
		public async Task<ApiResponse<string>> GetCurrentCommitShaAsync()
		{
			try
			{
				var result = await ExecuteGitCommandAsync("rev-parse HEAD");

				if (result.success)
				{
					return ApiResponse<string>.Success(result.data.Trim(), "Lấy current commit SHA thành công");
				}
				else
				{
					return ApiResponse<string>.Error($"Lỗi lấy commit SHA: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<string>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Lấy danh sách tags gần đây
		/// </summary>
		public async Task<ApiResponse<List<GitTag>>> GetRecentTagsAsync(int count = 10)
		{
			try
			{
				var result = await ExecuteGitCommandAsync($"tag --sort=-creatordate -n {count}");

				if (result.success)
				{
					var tags = ParseTagsOutput(result.data);
					return ApiResponse<List<GitTag>>.Success(tags, $"Lấy {tags.Count} tags thành công");
				}
				else
				{
					return ApiResponse<List<GitTag>>.Error($"Lỗi lấy tags: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<List<GitTag>>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Tạo Git tag local
		/// </summary>
		public async Task<ApiResponse<bool>> CreateLocalTagAsync(string tagName, string message = "", bool forceMode = false)
		{
			try
			{
				Debug.Log($"[GitTagManager] Creating local tag: {tagName}, message: '{message}', forceMode: {forceMode}");

				// Nếu không phải force mode, kiểm tra tag đã tồn tại chưa
				if (!forceMode)
				{
					var existsResult = await ExecuteGitCommandAsync($"tag -l {tagName}");
					if (existsResult.success && !string.IsNullOrEmpty(existsResult.data.Trim()))
					{
						return ApiResponse<bool>.Error($"Tag '{tagName}' đã tồn tại");
					}
				}

				// Nếu có message (annotated tag), kiểm tra Git user configuration
				bool isAnnotatedTag = !string.IsNullOrEmpty(message);
				if (isAnnotatedTag)
				{
					Debug.Log($"[GitTagManager] Creating annotated tag, checking Git user configuration...");

					var userConfigResult = await IsGitUserConfiguredAsync();
					if (!userConfigResult.success || !userConfigResult.data)
					{
						Debug.LogWarning($"[GitTagManager] Git user not configured: {userConfigResult.message}");

						// Fallback to lightweight tag
						Debug.Log($"[GitTagManager] Falling back to lightweight tag (no message)");
						message = ""; // Clear message to create lightweight tag
						isAnnotatedTag = false;
					}
					else
					{
						Debug.Log($"[GitTagManager] Git user configured: {userConfigResult.message}");
					}
				}

				// Tạo tag (với force flag nếu cần)
				var tagCommand = string.IsNullOrEmpty(message)
					? (forceMode ? $"tag -f {tagName}" : $"tag {tagName}")
					: (forceMode ? $"tag -f -a {tagName} -m \"{message}\"" : $"tag -a {tagName} -m \"{message}\"");

				Debug.Log($"[GitTagManager] Executing tag command: git {tagCommand}");
				var result = await ExecuteGitCommandAsync(tagCommand);

				if (result.success)
				{
					var tagType = isAnnotatedTag ? "annotated" : "lightweight";
					var successMessage = forceMode
						? $"Tag '{tagName}' ({tagType}) đã được tạo/overwrite thành công"
						: $"Tag '{tagName}' ({tagType}) đã được tạo thành công";

					Debug.Log($"[GitTagManager] {successMessage}");
					return ApiResponse<bool>.Success(true, successMessage);
				}
				else
				{
					Debug.LogError($"[GitTagManager] Failed to create tag: {result.errorMessage}");

					// Nếu annotated tag thất bại và có thể do user config, suggest lightweight tag
					if (isAnnotatedTag && result.errorMessage.ToLower().Contains("committer identity unknown"))
					{
						return ApiResponse<bool>.Error($"Lỗi tạo annotated tag (committer identity unknown). " +
							$"Vui lòng configure Git user identity hoặc sử dụng lightweight tag. " +
							$"Error: {result.errorMessage}");
					}

					return ApiResponse<bool>.Error($"Lỗi tạo tag: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<bool>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Push tag lên remote repository - Refactored to use GitTagService
		/// </summary>
		public async Task<ApiResponse<bool>> PushTagAsync(string tagName, bool forceMode = false)
		{
			try
			{
				// Use the new GitTagService
				var result = await tagService.PushTagAsync(tagName, forceMode);

				if (result.IsSuccess)
				{
					Debug.Log($"[GitTagManager] {result.SuccessMessage}");
					return ApiResponse<bool>.Success(true, result.SuccessMessage);
				}
				else
				{
					Debug.LogError($"[GitTagManager] {result.ErrorMessage}");
					return ApiResponse<bool>.Error(result.ErrorMessage);
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<bool>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Tạo và push Git tag với message - Refactored to use GitTagService
		/// </summary>
		public async Task<ApiResponse<bool>> CreateAndPushTagAsync(string tagName, string message = "", bool forceMode = false)
		{
			try
			{
				Debug.Log($"[GitTagManager] Creating and pushing tag: {tagName}");

				// Create tag options
				var options = new TagCreationOptions
				{
					TagName = tagName,
					Message = message,
					IsAnnotated = !string.IsNullOrEmpty(message),
					ForceMode = forceMode,
					PushAfterCreation = true
				};

				// Use the new GitTagService
				var result = await tagService.CreateAndPushTagAsync(options);

				if (result.IsSuccess)
				{
					Debug.Log($"[GitTagManager] {result.SuccessMessage}");
					return ApiResponse<bool>.Success(true, result.SuccessMessage);
				}
				else
				{
					Debug.LogError($"[GitTagManager] {result.ErrorMessage}");
					return ApiResponse<bool>.Error(result.ErrorMessage);
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<bool>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Xóa tag local
		/// </summary>
		public async Task<ApiResponse<bool>> DeleteLocalTagAsync(string tagName)
		{
			try
			{
				var result = await ExecuteGitCommandAsync($"tag -d {tagName}");

				if (result.success)
				{
					return ApiResponse<bool>.Success(true, $"Tag '{tagName}' đã được xóa khỏi local");
				}
				else
				{
					return ApiResponse<bool>.Error($"Lỗi xóa tag: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<bool>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Kiểm tra tag có tồn tại local không
		/// </summary>
		public async Task<ApiResponse<bool>> CheckLocalTagExistsAsync(string tagName)
		{
			try
			{
				var result = await ExecuteGitCommandAsync($"tag -l {tagName}");

				if (result.success)
				{
					bool tagExists = !string.IsNullOrEmpty(result.data.Trim());
					return ApiResponse<bool>.Success(tagExists, tagExists ? "Tag tồn tại local" : "Tag không tồn tại local");
				}
				else
				{
					return ApiResponse<bool>.Error($"Lỗi kiểm tra tag local: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<bool>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Lấy commit SHA mà tag đang point tới
		/// </summary>
		public async Task<ApiResponse<string>> GetTagCommitShaAsync(string tagName)
		{
			try
			{
				var result = await ExecuteGitCommandAsync($"rev-list -n 1 {tagName}");

				if (result.success)
				{
					var commitSha = result.data.Trim();
					return ApiResponse<string>.Success(commitSha, $"Tag '{tagName}' points to commit {commitSha}");
				}
				else
				{
					return ApiResponse<string>.Error($"Lỗi lấy commit SHA của tag: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<string>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Lấy Git user name từ config
		/// </summary>
		public async Task<ApiResponse<string>> GetGitUserNameAsync()
		{
			try
			{
				var result = await ExecuteGitCommandAsync("config user.name");

				if (result.success && !string.IsNullOrEmpty(result.data.Trim()))
				{
					return ApiResponse<string>.Success(result.data.Trim(), "Git user name retrieved successfully");
				}
				else
				{
					return ApiResponse<string>.Error("Git user name not configured");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<string>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Lấy Git user email từ config
		/// </summary>
		public async Task<ApiResponse<string>> GetGitUserEmailAsync()
		{
			try
			{
				var result = await ExecuteGitCommandAsync("config user.email");

				if (result.success && !string.IsNullOrEmpty(result.data.Trim()))
				{
					return ApiResponse<string>.Success(result.data.Trim(), "Git user email retrieved successfully");
				}
				else
				{
					return ApiResponse<string>.Error("Git user email not configured");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<string>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Kiểm tra Git user đã được configure chưa
		/// </summary>
		public async Task<ApiResponse<bool>> IsGitUserConfiguredAsync()
		{
			try
			{
				var nameResult = await GetGitUserNameAsync();
				var emailResult = await GetGitUserEmailAsync();

				bool isConfigured = nameResult.success && emailResult.success;

				if (isConfigured)
				{
					return ApiResponse<bool>.Success(true, $"Git user configured: {nameResult.data} <{emailResult.data}>");
				}
				else
				{
					var missingItems = new List<string>();
					if (!nameResult.success) missingItems.Add("user.name");
					if (!emailResult.success) missingItems.Add("user.email");

					return ApiResponse<bool>.Success(false, $"Git user not configured. Missing: {string.Join(", ", missingItems)}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<bool>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Set Git user name
		/// </summary>
		public async Task<ApiResponse<bool>> SetGitUserNameAsync(string userName, bool global = false)
		{
			try
			{
				if (string.IsNullOrEmpty(userName))
				{
					return ApiResponse<bool>.Error("User name cannot be empty");
				}

				var command = global ? $"config --global user.name \"{userName}\"" : $"config user.name \"{userName}\"";
				var result = await ExecuteGitCommandAsync(command);

				if (result.success)
				{
					var scope = global ? "globally" : "for this repository";
					return ApiResponse<bool>.Success(true, $"Git user name set {scope}: {userName}");
				}
				else
				{
					return ApiResponse<bool>.Error($"Failed to set Git user name: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<bool>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Set Git user email
		/// </summary>
		public async Task<ApiResponse<bool>> SetGitUserEmailAsync(string userEmail, bool global = false)
		{
			try
			{
				if (string.IsNullOrEmpty(userEmail))
				{
					return ApiResponse<bool>.Error("User email cannot be empty");
				}

				// Basic email validation
				if (!userEmail.Contains("@") || !userEmail.Contains("."))
				{
					return ApiResponse<bool>.Error("Invalid email format");
				}

				var command = global ? $"config --global user.email \"{userEmail}\"" : $"config user.email \"{userEmail}\"";
				var result = await ExecuteGitCommandAsync(command);

				if (result.success)
				{
					var scope = global ? "globally" : "for this repository";
					return ApiResponse<bool>.Success(true, $"Git user email set {scope}: {userEmail}");
				}
				else
				{
					return ApiResponse<bool>.Error($"Failed to set Git user email: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<bool>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Configure Git user với name và email
		/// </summary>
		public async Task<ApiResponse<bool>> ConfigureGitUserAsync(string userName, string userEmail, bool global = false)
		{
			try
			{
				Debug.Log($"[GitTagManager] Configuring Git user: {userName} <{userEmail}> (global: {global})");

				var nameResult = await SetGitUserNameAsync(userName, global);
				if (!nameResult.success)
				{
					return nameResult;
				}

				var emailResult = await SetGitUserEmailAsync(userEmail, global);
				if (!emailResult.success)
				{
					return emailResult;
				}

				var scope = global ? "globally" : "for this repository";
				return ApiResponse<bool>.Success(true, $"Git user configured {scope}: {userName} <{userEmail}>");
			}
			catch (Exception ex)
			{
				return ApiResponse<bool>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Check repository authentication - Refactored to use GitAuthenticationService
		/// </summary>
		public async Task<ApiResponse<string>> CheckRepositoryAuthAsync()
		{
			try
			{
				// Use the new GitAuthenticationService
				var result = await authService.CheckAuthenticationAsync();

				if (result.IsSuccess)
				{
					var report = result.Data.GetStatusReport();

					if (result.Data.CanAccessRepository)
					{
						return ApiResponse<string>.Success(report, "Repository authentication is working");
					}
					else
					{
						return ApiResponse<string>.Error(report);
					}
				}
				else
				{
					return ApiResponse<string>.Error(result.ErrorMessage);
				}
			}
			catch (System.Exception ex)
			{
				return ApiResponse<string>.Error($"Authentication check failed: {ex.Message}");
			}
		}

		/// <summary>
		/// Kiểm tra Git repository status với commit info chi tiết
		/// </summary>
		public async Task<ApiResponse<GitStatus>> GetRepositoryStatusAsync()
		{
			try
			{
				var status = new GitStatus();

				Debug.Log("[GitTagManager] Starting parallel Git commands execution...");
				var startTime = System.DateTime.Now;

				// Execute independent Git commands in parallel
				// Note: Using diff-index instead of status to avoid Unity file locks (180x faster)
				// Using --ignore-submodules to avoid false positives from submodule state changes
				var statusTask = ExecuteGitCommandAsync("--no-optional-locks diff-index --quiet --ignore-submodules HEAD --");
				var branchTask = ExecuteGitCommandAsync("rev-parse --abbrev-ref HEAD");
				var commitTask = ExecuteGitCommandAsync("rev-parse HEAD");
				var commitInfoTask = ExecuteGitCommandAsync("log -1 --pretty=format:\"%s|%an|%ad\" --date=format:\"%Y-%m-%d %H:%M:%S\"");
				var userNameTask = ExecuteGitCommandAsync("config user.name");
				var userEmailTask = ExecuteGitCommandAsync("config user.email");

				await Task.WhenAll(statusTask, branchTask, commitTask, commitInfoTask, userNameTask, userEmailTask);

				var parallelTime = (System.DateTime.Now - startTime).TotalMilliseconds;
				Debug.Log($"[GitTagManager] Parallel Git commands completed in {parallelTime}ms");

				// Process results from parallel commands
				var statusResult = statusTask.Result;
				// diff-index returns "HAS_CHANGES" if there are uncommitted changes
				if (statusResult.success)
				{
					status.hasUncommittedChanges = (statusResult.data == "HAS_CHANGES");
					status.uncommittedFiles = new System.Collections.Generic.List<string>();
				}
				else
				{
					Debug.LogWarning($"[GitTagManager] Failed to check uncommitted changes: {statusResult.errorMessage}");
					status.hasUncommittedChanges = false;
					status.uncommittedFiles = new System.Collections.Generic.List<string>();
				}

				var branchResult = branchTask.Result;
				if (branchResult.success)
				{
					status.currentBranch = branchResult.data.Trim();
				}

				var commitResult = commitTask.Result;
				if (commitResult.success)
				{
					status.currentCommitSha = commitResult.data.Trim();
				}

				var commitInfoResult = commitInfoTask.Result;
				if (commitInfoResult.success && !string.IsNullOrEmpty(commitInfoResult.data))
				{
					var parts = commitInfoResult.data.Trim().Replace("\"", "").Split('|');
					if (parts.Length >= 3)
					{
						status.lastCommitMessage = parts[0];
						status.lastCommitAuthor = parts[1];
						status.lastCommitTimestamp = parts[2];
					}
				}

				// Set lastCommitSha from currentCommitSha for compatibility
				status.lastCommitSha = status.currentCommitSha;

				// Process Git user config results
				var userNameResult = userNameTask.Result;
				var userEmailResult = userEmailTask.Result;

				bool isUserConfigured = userNameResult.success &&
				                       !string.IsNullOrEmpty(userNameResult.data.Trim()) &&
				                       userEmailResult.success &&
				                       !string.IsNullOrEmpty(userEmailResult.data.Trim());

				status.isGitUserConfigured = isUserConfigured;
				if (isUserConfigured)
				{
					status.gitUserName = userNameResult.data.Trim();
					status.gitUserEmail = userEmailResult.data.Trim();
				}

				// ⚠️ This command depends on branch name, so execute AFTER parallel commands
				if (!string.IsNullOrEmpty(status.currentBranch))
				{
					var unpushedResult = await ExecuteGitCommandAsync($"log origin/{status.currentBranch}..HEAD --oneline");
					if (unpushedResult.success)
					{
						status.hasUnpushedCommits = !string.IsNullOrEmpty(unpushedResult.data.Trim());
					}
				}

				var totalTime = (System.DateTime.Now - startTime).TotalMilliseconds;
				Debug.Log($"[GitTagManager] Total GetRepositoryStatusAsync completed in {totalTime}ms");

				return ApiResponse<GitStatus>.Success(status, "Lấy repository status thành công");
			}
			catch (Exception ex)
			{
				return ApiResponse<GitStatus>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Suggest tag name dựa trên job type và version
		/// </summary>
		public string SuggestTagName(GitLabBuildJobType jobType, string version = "")
		{
			if (string.IsNullOrEmpty(version))
			{
				version = GetVersionForJobType(jobType);
			}

			// Sử dụng Slack User ID cho BuildSelfTest
			if (jobType == GitLabBuildJobType.BuildSelfTest)
			{
				return GitLabBuildTriggerConfig.GenerateTagName(jobType, version, config.slackUserId);
			}

			return GitLabBuildTriggerConfig.GenerateTagName(jobType, version);
		}

		/// <summary>
		/// Suggest tag name với config parameter (overload for QuickTag)
		/// </summary>
		public string SuggestTagName(GitLabBuildJobType jobType, string version, GitLabRemoteBuildConfig buildConfig)
		{
			if (string.IsNullOrEmpty(version))
			{
				version = GetVersionForJobType(jobType);
			}

			// Sử dụng Slack User ID cho BuildSelfTest
			if (jobType == GitLabBuildJobType.BuildSelfTest)
			{
				return GitLabBuildTriggerConfig.GenerateTagName(jobType, version, buildConfig.slackUserId);
			}

			return GitLabBuildTriggerConfig.GenerateTagName(jobType, version);
		}

		/// <summary>
		/// Validate tag name theo GitLab CI/CD rules
		/// </summary>
		public ValidationResult ValidateTagName(string tagName, GitLabBuildJobType jobType)
		{
			if (string.IsNullOrEmpty(tagName))
				return ValidationResult.Invalid("Tag name không được để trống");

			// Kiểm tra ký tự không hợp lệ
			if (tagName.Contains(" "))
				return ValidationResult.Invalid("Tag name không được chứa khoảng trắng");

			if (tagName.StartsWith("-") || tagName.EndsWith("-"))
				return ValidationResult.Invalid("Tag name không được bắt đầu hoặc kết thúc bằng dấu gạch ngang");

			// Kiểm tra pattern phù hợp với job type
			var expectedPattern = GitLabBuildTriggerConfig.GetTagPatternForJobType(jobType);
			if (!string.IsNullOrEmpty(expectedPattern) && !tagName.StartsWith(expectedPattern))
			{
				return ValidationResult.Invalid($"Tag name phải bắt đầu với '{expectedPattern}' cho job type {jobType}");
			}

			return ValidationResult.Valid();
		}

		/// <summary>
		/// Setup SSH-specific environment for Git operations
		/// </summary>
		private void SetupSSHEnvironment(ProcessStartInfo processInfo)
		{
			try
			{
				// Copy essential environment variables
				CopyEssentialEnvironmentVariables(processInfo);

				// SSH-specific configurations
				processInfo.EnvironmentVariables["GIT_SSH_COMMAND"] = "ssh -o BatchMode=yes -o StrictHostKeyChecking=no -o UserKnownHostsFile=/dev/null -o LogLevel=ERROR";

				// Disable all interactive prompts
				processInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
				processInfo.EnvironmentVariables["GIT_ASKPASS"] = "";
				processInfo.EnvironmentVariables["SSH_ASKPASS"] = "";
				processInfo.EnvironmentVariables["SSH_ASKPASS_REQUIRE"] = "never";

				// Disable TTY to prevent stty errors
				processInfo.EnvironmentVariables["GIT_SSH_VARIANT"] = "ssh";

				Debug.Log($"[GitTagManager] SSH environment configured with {processInfo.EnvironmentVariables.Count} variables");
			}
			catch (System.Exception ex)
			{
				Debug.LogWarning($"[GitTagManager] Failed to setup SSH environment: {ex.Message}");
			}
		}

		/// <summary>
		/// Setup basic Git environment for standard operations
		/// </summary>
		private void SetupBasicGitEnvironment(ProcessStartInfo processInfo)
		{
			try
			{
				CopyEssentialEnvironmentVariables(processInfo);

				// Disable interactive prompts
				processInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
				processInfo.EnvironmentVariables["GIT_ASKPASS"] = "";
				processInfo.EnvironmentVariables["SSH_ASKPASS"] = "";
				processInfo.EnvironmentVariables["GIT_SSH_COMMAND"] = "ssh -o BatchMode=yes -o StrictHostKeyChecking=no";
				processInfo.EnvironmentVariables["GCM_INTERACTIVE"] = "never";
				processInfo.EnvironmentVariables["GIT_CREDENTIAL_HELPER"] = "";
				processInfo.EnvironmentVariables["GIT_PAGER"] = "cat";

				// Disable Git LFS to prevent network calls (repository uses Git LFS)
				processInfo.EnvironmentVariables["GIT_LFS_SKIP_SMUDGE"] = "1";
				processInfo.EnvironmentVariables["GIT_LFS_SKIP_DOWNLOAD_ERRORS"] = "1";
			}
			catch (System.Exception ex)
			{
				Debug.LogWarning($"[GitTagManager] Failed to setup basic Git environment: {ex.Message}");
			}
		}

		/// <summary>
		/// Copy essential environment variables to process
		/// </summary>
		private void CopyEssentialEnvironmentVariables(ProcessStartInfo processInfo)
		{
			var essentialVars = new[]
			{
				"PATH", "HOME", "USERPROFILE", "HOMEDRIVE", "HOMEPATH",
				"SSH_AUTH_SOCK", "SSH_AGENT_PID", "SSH_CONNECTION",
				"GIT_SSH", "GIT_SSH_COMMAND", "GIT_CONFIG_GLOBAL"
			};

			foreach (System.Collections.DictionaryEntry env in System.Environment.GetEnvironmentVariables())
			{
				var key = env.Key.ToString();
				var value = env.Value.ToString();

				// Copy essential variables or SSH-related variables
				if (essentialVars.Contains(key) || key.StartsWith("SSH_"))
				{
					if (!processInfo.EnvironmentVariables.ContainsKey(key))
					{
						processInfo.EnvironmentVariables[key] = value;
					}
				}
			}
		}

		/// <summary>
		/// Convert repository URL to HTTPS with token
		/// </summary>
		private string ConvertToHTTPSWithToken(string originalUrl, string token)
		{
			try
			{
				if (originalUrl.StartsWith("https://"))
				{
					// Already HTTPS, just add token
					return originalUrl.Replace("https://", $"https://oauth2:{token}@");
				}
				else if (originalUrl.StartsWith("git@"))
				{
					// Convert SSH to HTTPS with token
					// git@gitlab.sperushglobal.com:sperush-game/devops/unity-ci-template.git
					// -> https://oauth2:token@gitlab.sperushglobal.com/sperush-game/devops/unity-ci-template.git
					var parts = originalUrl.Replace("git@", "").Replace(":", "/");
					return $"https://oauth2:{token}@{parts}";
				}
				else
				{
					Debug.LogWarning($"[GitTagManager] Unknown URL format: {originalUrl}");
					return originalUrl;
				}
			}
			catch (System.Exception ex)
			{
				Debug.LogError($"[GitTagManager] Failed to convert URL: {ex.Message}");
				return originalUrl;
			}
		}

		/// <summary>
		/// Get GitLab Personal Access Token - Refactored to use GitConfigManager
		/// </summary>
		private string GetGitLabPersonalAccessToken()
		{
			return configManager.GetPersonalAccessToken();
		}

		/// <summary>
		/// Set GitLab Personal Access Token - Refactored to use GitConfigManager
		/// </summary>
		public void SetGitLabPersonalAccessToken(string token)
		{
			configManager.SetPersonalAccessToken(token);
			Debug.Log("[GitTagManager] GitLab Personal Access Token updated");
		}

		///// <summary>
		///// Auto-convert repository from SSH to HTTPS - Refactored to use GitAuthenticationService
		///// </summary>
		//public async Task<ApiResponse<bool>> ConvertToHTTPSIfNeededAsync()
		//{
		//	try
		//	{
		//		// Use the new GitAuthenticationService
		//		var result = await authService.ConvertToHttpsAsync();

		//		if (result.IsSuccess)
		//		{
		//			Debug.Log($"[GitTagManager] {result.SuccessMessage}");
		//			return ApiResponse<bool>.Success(true, result.SuccessMessage);
		//		}
		//		else
		//		{
		//			Debug.LogError($"[GitTagManager] {result.ErrorMessage}");
		//			return ApiResponse<bool>.Error(result.ErrorMessage);
		//		}
		//	}
		//	catch (System.Exception ex)
		//	{
		//		return ApiResponse<bool>.Error($"Conversion failed: {ex.Message}");
		//	}
		//}

		/// <summary>
		/// Convert SSH URL to HTTPS URL
		/// </summary>
		private string ConvertSSHToHTTPS(string sshUrl)
		{
			try
			{
				// git@gitlab.sperushglobal.com:sperush-game/devops/unity-ci-template.git
				// -> https://gitlab.sperushglobal.com/sperush-game/devops/unity-ci-template.git
				if (sshUrl.StartsWith("git@"))
				{
					var parts = sshUrl.Replace("git@", "").Replace(":", "/");
					return $"https://{parts}";
				}
				return sshUrl;
			}
			catch (System.Exception ex)
			{
				Debug.LogError($"[GitTagManager] Failed to convert SSH to HTTPS: {ex.Message}");
				return sshUrl;
			}
		}

		/// <summary>
		/// Execute Git command with enhanced authentication
		/// </summary>
		private async Task<ApiResponse<string>> ExecuteGitCommandWithAuthAsync(string arguments, bool useToken = false)
		{
			try
			{
				// Get current repository URL to determine protocol
				var originalUrl = await GetRepositoryUrlAsync();
				if (!originalUrl.success)
				{
					return ApiResponse<string>.Error($"Failed to get repository URL: {originalUrl.errorMessage}");
				}

				var repoUrl = originalUrl.data;
				Debug.Log($"[GitTagManager] Repository URL: {repoUrl}");

				// Check if it's SSH or HTTPS
				bool isSSH = repoUrl.StartsWith("git@") || repoUrl.StartsWith("ssh://");
				bool isHTTPS = repoUrl.StartsWith("https://");

				if (useToken && isHTTPS)
				{
					var token = GetGitLabPersonalAccessToken();
					if (!string.IsNullOrEmpty(token))
					{
						Debug.Log("[GitTagManager] Using HTTPS with Personal Access Token");
						return await ExecuteGitCommandWithHTTPSTokenAsync(arguments, token, repoUrl);
					}
					else
					{
						Debug.LogWarning("[GitTagManager] Token requested but not available, falling back to normal execution");
					}
				}
				else if (isSSH)
				{
					Debug.Log("[GitTagManager] Using SSH authentication");
					return await ExecuteGitCommandWithSSHAsync(arguments);
				}

				// Fallback to normal execution
				Debug.Log("[GitTagManager] Using normal Git execution");
				return await ExecuteGitCommandAsync(arguments);
			}
			catch (System.Exception ex)
			{
				return ApiResponse<string>.Error($"Authentication setup failed: {ex.Message}");
			}
		}

		/// <summary>
		/// Execute Git command with HTTPS token authentication
		/// ⚠️ CRITICAL: This method temporarily changes Git remote URL and MUST restore it
		/// </summary>
		private async Task<ApiResponse<string>> ExecuteGitCommandWithHTTPSTokenAsync(string arguments, string token, string originalUrl)
		{
			try
			{
				Debug.Log($"[GitTagManager] ⚠️ Temporarily modifying Git remote URL for authentication");
				Debug.Log($"[GitTagManager] Original URL (will be restored): {originalUrl}");

				// Create URL with token for authentication
				var urlWithToken = ConvertToHTTPSWithToken(originalUrl, token);

				// Temporarily set the URL with token
				var setUrlResult = await ExecuteGitCommandAsync($"remote set-url origin \"{urlWithToken}\"");
				if (!setUrlResult.success)
				{
					return ApiResponse<string>.Error($"Failed to set temporary URL: {setUrlResult.errorMessage}");
				}

				ApiResponse<string> result;
				try
				{
					// Execute the command
					result = await ExecuteGitCommandAsync(arguments);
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

						Debug.LogError($"[GitTagManager] {criticalError}");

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
			catch (System.Exception ex)
			{
				return ApiResponse<string>.Error($"HTTPS token authentication failed: {ex.Message}");
			}
		}

		/// <summary>
		/// Restore original Git remote URL with retry mechanism
		/// </summary>
		private async Task<bool> RestoreOriginalUrlWithRetryAsync(string originalUrl, int maxRetries = 3)
		{
			for (int attempt = 1; attempt <= maxRetries; attempt++)
			{
				Debug.Log($"[GitTagManager] Restoring original URL (attempt {attempt}/{maxRetries}): {originalUrl}");

				var restoreResult = await ExecuteGitCommandAsync($"remote set-url origin \"{originalUrl}\"");

				if (restoreResult.success)
				{
					// Verify the URL was actually restored
					var verifyResult = await ExecuteGitCommandAsync("remote get-url origin");
					if (verifyResult.success && verifyResult.data.Trim() == originalUrl)
					{
						Debug.Log($"[GitTagManager] ✅ Successfully restored and verified original URL: {originalUrl}");
						return true;
					}
					else
					{
						Debug.LogWarning($"[GitTagManager] URL restore command succeeded but verification failed. Retrying...");
					}
				}
				else
				{
					Debug.LogWarning($"[GitTagManager] Restore attempt {attempt} failed: {restoreResult.errorMessage}");
				}

				// Wait before retry (except on last attempt)
				if (attempt < maxRetries)
				{
					await Task.Delay(500); // Wait 500ms before retry
				}
			}

			Debug.LogError($"[GitTagManager] ❌ Failed to restore original URL after {maxRetries} attempts!");
			return false;
		}

		/// <summary>
		/// Execute Git command with SSH authentication
		/// </summary>
		private async Task<ApiResponse<string>> ExecuteGitCommandWithSSHAsync(string arguments)
		{
			try
			{
				Debug.Log($"[GitTagManager] Executing SSH git command: git {arguments}");

				var processInfo = new ProcessStartInfo
				{
					FileName = "git",
					Arguments = arguments,
					WorkingDirectory = Application.dataPath + "/..",
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					UseShellExecute = false,
					CreateNoWindow = true
				};

				// Enhanced SSH environment setup
				SetupSSHEnvironment(processInfo);

				using (var process = Process.Start(processInfo))
				{
					var outputTask = process.StandardOutput.ReadToEndAsync();
					var errorTask = process.StandardError.ReadToEndAsync();

					await Task.Run(() => process.WaitForExit());

					var output = await outputTask;
					var error = await errorTask;

					Debug.Log($"[GitTagManager] SSH Git command result: ExitCode={process.ExitCode}, Output='{output.Trim()}', Error='{error.Trim()}'");

					if (process.ExitCode == 0)
					{
						return ApiResponse<string>.Success(output, "SSH Git command thành công");
					}
					else
					{
						// Check for common SSH errors and provide helpful messages
						if (error.Contains("Permission denied (publickey"))
						{
							return ApiResponse<string>.Error("SSH authentication failed. Please ensure your SSH key is properly configured in GitLab and added to your SSH agent.");
						}
						else if (error.Contains("Could not read from remote repository"))
						{
							return ApiResponse<string>.Error("Cannot access remote repository via SSH. Please check your SSH key configuration or consider using HTTPS with Personal Access Token.");
						}
						else
						{
							return ApiResponse<string>.Error($"SSH Git command failed: {error}");
						}
					}
				}
			}
			catch (System.Exception ex)
			{
				return ApiResponse<string>.Error($"SSH Git execution failed: {ex.Message}");
			}
		}

		/// <summary>
		/// Execute Git command
		/// </summary>
		private async Task<ApiResponse<string>> ExecuteGitCommandAsync(string arguments, int timeoutMs = 10000)
		{
			try
			{
				var processInfo = new ProcessStartInfo
				{
					FileName = "git",
					Arguments = arguments,
					WorkingDirectory = Application.dataPath + "/..",
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					RedirectStandardInput = true,  // Prevent process from waiting for stdin
					UseShellExecute = false,
					CreateNoWindow = true
				};

				SetupBasicGitEnvironment(processInfo);

				using (var process = Process.Start(processInfo))
				{
					// Close stdin immediately to prevent process from waiting for input
					process.StandardInput.Close();

					// Start reading streams immediately to prevent deadlock
					var outputTask = process.StandardOutput.ReadToEndAsync();
					var errorTask = process.StandardError.ReadToEndAsync();

					// Use WaitForExitAsync() pattern to avoid deadlock
					var processExitTask = Task.Run(() =>
					{
						process.WaitForExit();
						return true;
					});

					var timeoutTask = Task.Delay(timeoutMs);
					var firstCompleted = await Task.WhenAny(processExitTask, timeoutTask);

					if (firstCompleted == timeoutTask)
					{
						try
						{
							if (!process.HasExited)
							{
								process.Kill();
								Debug.LogWarning($"[GitTagManager] Git command timed out after {timeoutMs}ms: git {arguments}");
							}
						}
						catch (Exception killEx)
						{
							Debug.LogError($"[GitTagManager] Failed to kill process: {killEx.Message}");
						}

						return ApiResponse<string>.Error($"Git command timed out after {timeoutMs}ms");
					}

					// Wait for streams to complete
					var streamReadTimeout = Task.Delay(1000);
					var streamsCompleted = await Task.WhenAny(
						Task.WhenAll(outputTask, errorTask),
						streamReadTimeout
					);

					if (streamsCompleted == streamReadTimeout)
					{
						Debug.LogWarning($"[GitTagManager] Stream reading timed out for: git {arguments}");
						return ApiResponse<string>.Error("Stream reading timed out");
					}

					var output = await outputTask;
					var error = await errorTask;

					if (process.ExitCode == 0)
					{
						return ApiResponse<string>.Success(output, "Git command thành công");
					}
					else if (process.ExitCode == 1 && arguments.Contains("diff-index"))
					{
						// diff-index returns exit code 1 when there are uncommitted changes (not an error)
						return ApiResponse<string>.Success("HAS_CHANGES", "Git diff-index detected changes");
					}
					else
					{
						return ApiResponse<string>.Error($"Git command failed: {error}");
					}
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<string>.Error($"Exception executing git command: {ex.Message}");
			}
		}

		/// <summary>
		/// Parse git tags output
		/// </summary>
		private List<GitTag> ParseTagsOutput(string output)
		{
			var tags = new List<GitTag>();

			if (string.IsNullOrEmpty(output))
				return tags;

			var lines = output.Split('\n');

			foreach (var line in lines)
			{
				var trimmedLine = line.Trim();
				if (!string.IsNullOrEmpty(trimmedLine))
				{
					var tag = new GitTag
					{
						name = trimmedLine,
						jobType = DetermineJobTypeFromTag(trimmedLine)
					};

					tags.Add(tag);
				}
			}

			return tags;
		}

		/// <summary>
		/// Xác định job type từ tag name
		/// </summary>
		private GitLabBuildJobType DetermineJobTypeFromTag(string tagName)
		{
			if (tagName.StartsWith("release/bundle_"))
				return GitLabBuildJobType.BuildAAB;
			else if (tagName.StartsWith("develop/ver_"))
				return GitLabBuildJobType.BuildAPKByTag;
			else if (tagName.StartsWith("self_test"))
				return GitLabBuildJobType.BuildSelfTest;
			else
				return GitLabBuildJobType.BuildAPKByTag;
		}

		/// <summary>
		/// Lấy version cho job type
		/// </summary>
		private string GetVersionForJobType(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAAB:
				case GitLabBuildJobType.BuildAPKAndVerify:
				case GitLabBuildJobType.UploadInternal:
					return config.aabVersion.ToString();
				default:
					return config.apkVersion;
			}
		}

		/// <summary>
		/// Kiểm tra Git có available không
		/// </summary>
		public async Task<bool> IsGitAvailableAsync()
		{
			try
			{
				var result = await ExecuteGitCommandAsync("--version");
				return result.success;
			}
			catch
			{
				return false;
			}
		}

		/// <summary>
		/// Kiểm tra tag có tồn tại trên remote không
		/// </summary>
		public async Task<ApiResponse<bool>> CheckRemoteTagExistsAsync(string tagName)
		{
			try
			{
				var result = await ExecuteGitCommandAsync($"ls-remote --tags origin {tagName}");

				if (result.success)
				{
					bool tagExists = !string.IsNullOrEmpty(result.data.Trim());
					return ApiResponse<bool>.Success(tagExists, tagExists ? "Tag tồn tại trên remote" : "Tag không tồn tại trên remote");
				}
				else
				{
					return ApiResponse<bool>.Error($"Lỗi kiểm tra remote tag: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<bool>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Lấy Git repository URL
		/// </summary>
		public async Task<ApiResponse<string>> GetRepositoryUrlAsync()
		{
			try
			{
				var result = await ExecuteGitCommandAsync("config --get remote.origin.url");

				if (result.success)
				{
					return ApiResponse<string>.Success(result.data.Trim(), "Lấy repository URL thành công");
				}
				else
				{
					return ApiResponse<string>.Error($"Lỗi lấy repository URL: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				return ApiResponse<string>.Error($"Exception: {ex.Message}");
			}
		}
	}

	/// <summary>
	/// Thông tin Git tag
	/// </summary>
	[Serializable]
	public class GitTag
	{
		public string name;
		public GitLabBuildJobType jobType;
		public DateTime createdAt;
		public string commitSha;
		public string message;

		public GitTag()
		{
			createdAt = DateTime.MinValue;
		}

		/// <summary>
		/// Lấy icon cho tag dựa trên job type
		/// </summary>
		public string GetIcon()
		{
			return GitLabPipelineTriggerSystem.GetJobTypeIcon(jobType);
		}
	}

	/// <summary>
	/// Trạng thái Git repository
	/// </summary>
	[Serializable]
	public class GitStatus
	{
		public string currentBranch;
		public string currentCommitSha;
		public bool hasUncommittedChanges;
		public bool hasUnpushedCommits;
		public List<string> uncommittedFiles;

		// Latest commit info
		public string lastCommitSha;
		public string lastCommitMessage;
		public string lastCommitAuthor;
		public string lastCommitTimestamp;

		// Git user configuration
		public bool isGitUserConfigured;
		public string gitUserName;
		public string gitUserEmail;

		public GitStatus()
		{
			uncommittedFiles = new List<string>();
		}

		/// <summary>
		/// Kiểm tra repository có sạch không (ready for tagging)
		/// </summary>
		public bool IsCleanForTagging()
		{
			return !hasUncommittedChanges;
		}

		/// <summary>
		/// Lấy mô tả trạng thái
		/// </summary>
		public string GetStatusDescription()
		{
			var status = new List<string>();

			if (hasUncommittedChanges)
				status.Add("❌ Has uncommitted changes");
			else
				status.Add("✅ Working directory clean");

			if (hasUnpushedCommits)
				status.Add("⚠️ Has unpushed commits");
			else
				status.Add("✅ All commits pushed");

			return string.Join(" | ", status);
		}

		/// <summary>
		/// Lấy thông tin commit mới nhất
		/// </summary>
		public string GetLatestCommitInfo()
		{
			if (string.IsNullOrEmpty(lastCommitSha))
				return "No commit info available";

			var shortSha = lastCommitSha.Length > 8 ? lastCommitSha.Substring(0, 8) : lastCommitSha;
			var message = string.IsNullOrEmpty(lastCommitMessage) ? "No message" : lastCommitMessage;
			var author = string.IsNullOrEmpty(lastCommitAuthor) ? "Unknown" : lastCommitAuthor;
			var timestamp = string.IsNullOrEmpty(lastCommitTimestamp) ? "Unknown time" : lastCommitTimestamp;

			return $"[{shortSha}] - {message} by {author} ({timestamp})";
		}

		/// <summary>
		/// Lấy thông tin Git user configuration
		/// </summary>
		public string GetGitUserInfo()
		{
			if (!isGitUserConfigured)
				return "❌ Git user not configured";

			return $"✅ {gitUserName} <{gitUserEmail}>";
		}
	}
}
