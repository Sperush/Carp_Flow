using System;
using System.Collections.Generic;
using UnityEngine;

namespace GitLabRemoteBuild
{
	/// <summary>
	/// Các loại build jobs được định nghĩa trong unity-android.yml
	/// </summary>
	public enum GitLabBuildJobType
	{
		BuildAPKAndVerify,      // build_apk_and_verify - triggered by release/bundle_* tags
		BuildAAB,               // build_aab - triggered by release/bundle_* tags  
		BuildAPKByTag,          // build_apk_by_tag - triggered by develop/ver_* tags
		BuildSelfTest,          // build_self_test - triggered by self_test* tags
		CheckBuildFailure,      // check_build_failure - scheduled builds
		UploadInternal,         // upload_internal - depends on build_aab
		ClearLibraryCache       // clear_library_cache - manual trigger
	}

	/// <summary>
	/// Trạng thái của GitLab pipeline/job
	/// </summary>
	public enum GitLabJobStatus
	{
		Created,
		Waiting_For_Resource,
		Preparing,
		Pending,
		Running,
		Success,
		Failed,
		Canceled,
		Skipped,
		Manual
	}

	/// <summary>
	/// Thông tin về GitLab build job
	/// </summary>
	[Serializable]
	public class GitLabBuildJob
	{
		public int id;
		public string name;
		public GitLabBuildJobType jobType;
		public GitLabJobStatus status;
		public string stage;
		public DateTime createdAt;
		public DateTime startedAt;
		public DateTime finishedAt;
		public float duration; // in seconds
		public string webUrl;
		public string commitSha;
		public string commitMessage;
		public string tagName;
		public string artifactsUrl;
		public bool hasArtifacts;

		public GitLabBuildJob()
		{
			createdAt = DateTime.MinValue;
			startedAt = DateTime.MinValue;
			finishedAt = DateTime.MinValue;
		}

		/// <summary>
		/// Lấy mô tả job type
		/// </summary>
		public string GetJobTypeDescription()
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAPKAndVerify:
					return "📱 APK Build & Verify - Release build with token verification";
				case GitLabBuildJobType.BuildAAB:
					return "📦 AAB Build - Android App Bundle for Play Store";
				case GitLabBuildJobType.BuildAPKByTag:
					return "🏷️ APK by Tag - Development APK triggered by tag";
				case GitLabBuildJobType.BuildSelfTest:
					return "🧪 Self Test - Internal testing APK";
				case GitLabBuildJobType.CheckBuildFailure:
					return "⏰ Daily Build Check - Scheduled build verification";
				case GitLabBuildJobType.UploadInternal:
					return "☁️ Upload Internal - Deploy AAB to internal storage";
				case GitLabBuildJobType.ClearLibraryCache:
					return "🧹 Clear Library Cache - Clear Unity Library cache to fix build issues";
				default:
					return "Unknown job type";
			}
		}

		/// <summary>
		/// Lấy icon cho trạng thái
		/// </summary>
		public string GetStatusIcon()
		{
			switch (status)
			{
				case GitLabJobStatus.Success: return "✅";
				case GitLabJobStatus.Failed: return "❌";
				case GitLabJobStatus.Running: return "🔄";
				case GitLabJobStatus.Pending: return "⏳";
				case GitLabJobStatus.Canceled: return "🚫";
				case GitLabJobStatus.Manual: return "👤";
				default: return "⚪";
			}
		}
	}

	/// <summary>
	/// Thông tin về GitLab pipeline
	/// </summary>
	[Serializable]
	public class GitLabPipeline
	{
		public int id;
		public string sha;
		public string @ref; // branch or tag name
		public GitLabJobStatus status;
		public DateTime createdAt;
		public DateTime updatedAt;
		public string webUrl;
		public List<GitLabBuildJob> jobs;
		public string source; // push, web, schedule, etc.

		public GitLabPipeline()
		{
			jobs = new List<GitLabBuildJob>();
			createdAt = DateTime.MinValue;
			updatedAt = DateTime.MinValue;
		}

		/// <summary>
		/// Lấy tổng thời gian chạy pipeline
		/// </summary>
		public float GetTotalDuration()
		{
			float total = 0f;
			foreach (var job in jobs)
			{
				total += job.duration;
			}
			return total;
		}

		/// <summary>
		/// Kiểm tra pipeline có artifacts không
		/// </summary>
		public bool HasArtifacts()
		{
			foreach (var job in jobs)
			{
				if (job.hasArtifacts) return true;
			}
			return false;
		}
	}

	/// <summary>
	/// Cấu hình trigger build
	/// </summary>
	[Serializable]
	public class GitLabBuildTriggerConfig
	{
		public GitLabBuildJobType jobType;
		public string tagPattern;
		public string branchName;
		public bool createTag;
		public string tagName;
		public string tagMessage;
		public Dictionary<string, string> variables;

		public GitLabBuildTriggerConfig()
		{
			variables = new Dictionary<string, string>();
			branchName = "main";
		}

		/// <summary>
		/// Lấy tag pattern cho job type
		/// </summary>
		public static string GetTagPatternForJobType(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAAB:
				case GitLabBuildJobType.BuildAPKAndVerify:
				case GitLabBuildJobType.UploadInternal:
					return "release/bundle_";
				case GitLabBuildJobType.BuildAPKByTag:
					return "develop/ver_";
				case GitLabBuildJobType.BuildSelfTest:
					return "self_test";
				case GitLabBuildJobType.ClearLibraryCache:
					return "clear_cache";
				default:
					return "";
			}
		}

		/// <summary>
		/// Tạo tag name tự động
		/// </summary>
		public static string GenerateTagName(GitLabBuildJobType jobType, string version, string slackUserId = "")
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAAB:
					return $"release/bundle_{version}";
				case GitLabBuildJobType.BuildAPKByTag:
				case GitLabBuildJobType.BuildAPKAndVerify:
					// Strip patch version to group all patches under same tag folder
					// Example: "1.114.1" → "develop/ver_1.114"
					// This allows builds 1.114.1, 1.114.2, 1.114.3 to be grouped under develop/ver_1.114/
					string majorMinorVersion = VersionUtility.StripPatchVersion(version);
					return $"develop/ver_{majorMinorVersion}";
				case GitLabBuildJobType.BuildSelfTest:
					// Sử dụng Slack User ID cho self test builds
					if (!string.IsNullOrEmpty(slackUserId))
						return $"self_test_{slackUserId}";
					else
						return $"self_test";
				case GitLabBuildJobType.ClearLibraryCache:
					return $"clear_cache_{version}";
				default:
					return $"build_{DateTime.Now:yyyyMMdd_HHmmss}";
			}
		}

		/// <summary>
		/// Tạo tag name với config đầy đủ (cho QuickTag)
		/// </summary>
		public static string GenerateTagName(GitLabBuildJobType jobType, GitLabRemoteBuildConfig config)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAAB:
				case GitLabBuildJobType.BuildAPKAndVerify:
					return $"release/bundle_{config.apkVersion}";
				case GitLabBuildJobType.BuildAPKByTag:
					// Strip patch version to group all patches under same tag folder
					// Example: config.apkVersion "1.114.1" → "develop/ver_1.114"
					string majorMinorVersion = VersionUtility.StripPatchVersion(config.apkVersion);
					return $"develop/ver_{majorMinorVersion}";
				case GitLabBuildJobType.BuildSelfTest:
					// Sử dụng Slack User ID cho self test builds
					if (!string.IsNullOrEmpty(config.slackUserId))
						return $"self_test_{config.slackUserId}";
					else
						return $"self_test_{DateTime.Now:yyyyMMdd_HHmmss}";
				case GitLabBuildJobType.ClearLibraryCache:
					return $"clear_cache_{DateTime.Now:yyyyMMdd_HHmmss}";
				default:
					return $"build_{DateTime.Now:yyyyMMdd_HHmmss}";
			}
		}
	}

	/// <summary>
	/// Thông tin artifact build
	/// </summary>
	[Serializable]
	public class GitLabBuildArtifact
	{
		public string fileName;
		public string filePath;
		public long fileSize;
		public string downloadUrl;
		public DateTime createdAt;
		public GitLabBuildJobType jobType;
		public string buildVersion;

		public GitLabBuildArtifact()
		{
			createdAt = DateTime.MinValue;
		}

		/// <summary>
		/// Lấy kích thước file dạng readable
		/// </summary>
		public string GetReadableFileSize()
		{
			if (fileSize < 1024) return $"{fileSize} B";
			if (fileSize < 1024 * 1024) return $"{fileSize / 1024:F1} KB";
			if (fileSize < 1024 * 1024 * 1024) return $"{fileSize / (1024 * 1024):F1} MB";
			return $"{fileSize / (1024 * 1024 * 1024):F1} GB";
		}

		/// <summary>
		/// Kiểm tra có phải file APK/AAB không
		/// </summary>
		public bool IsBuildFile()
		{
			return fileName.EndsWith(".apk") || fileName.EndsWith(".aab");
		}
	}

	/// <summary>
	/// Cấu hình GitLab connection
	/// </summary>
	[Serializable]
	public class GitLabRemoteBuildConfig
	{
		[Header("GitLab Configuration")]
		public string gitlabUrl = "https://gitlab.sperushglobal.com";
		public string projectId = "";
		public string accessToken = "";
		public string triggerToken = ""; // Pipeline trigger token for API-based triggering

		[Header("Project Settings")]
		public string projectName = "ColoringASMR";
		public string currentBranch = "main";
		public string slackUserId = "";

		[Header("Build Settings")]
		public string apkVersion = "0.0.1";
		public int aabVersion = 1;

		[Header("Download Settings")]
		public string downloadPath = "Downloads/GitLabBuilds";
		public bool autoDownloadArtifacts = true;
		public bool openDownloadFolderAfterDownload = true;

		/// <summary>
		/// Validate cấu hình
		/// </summary>
		public ValidationResult Validate()
		{
			if (string.IsNullOrEmpty(gitlabUrl))
				return ValidationResult.Invalid("GitLab URL không được để trống");

			if (string.IsNullOrEmpty(projectId))
				return ValidationResult.Invalid("Project ID không được để trống");

			if (string.IsNullOrEmpty(accessToken))
				return ValidationResult.Invalid("Access Token không được để trống");

			if (string.IsNullOrEmpty(projectName))
				return ValidationResult.Invalid("Project Name không được để trống");

			return ValidationResult.Valid();
		}

		/// <summary>
		/// Lấy API base URL
		/// </summary>
		public string GetApiBaseUrl()
		{
			return $"{gitlabUrl.TrimEnd('/')}/api/v4";
		}
	}

	/// <summary>
	/// Kết quả validation
	/// </summary>
	public class ValidationResult
	{
		public bool isValid;
		public string errorMessage;

		public ValidationResult(bool valid, string error = "")
		{
			isValid = valid;
			errorMessage = error;
		}

		public static ValidationResult Valid()
		{
			return new ValidationResult(true);
		}

		public static ValidationResult Invalid(string error)
		{
			return new ValidationResult(false, error);
		}
	}

	/// <summary>
	/// Trạng thái UI cho remote build manager
	/// </summary>
	[Serializable]
	public class RemoteBuildUIState
	{
		public bool showConnectionSettings = false;
		public bool showGitStatus = true;
		public bool showBuildHistory = true;
		public bool showArtifactManager = false;
		public bool isConnecting = false;
		public bool isTriggering = false;
		public bool isDownloading = false;
		public bool isCheckingGitStatus = false;
		public bool isCreatingTag = false;
		public bool isDetectingBranch = false;
		public string lastError = "";
		public string lastSuccess = "";
		public string lastLoading = "";
		public int selectedPipelineIndex = -1;
		public int selectedJobIndex = -1;

		// Git-related UI state
		public GitStatus gitStatus;

		// [DEPRECATED] General tag creation UI removed from Git Status section
		// These fields are kept for backward compatibility but no longer used in UI
		public string newTagName = "";
		public string newTagMessage = "";
		public bool forcePushEnabled = false;
		public bool remoteTagExists = false;
		public string tagExistsMessage = "";
		public bool isCheckingRemoteTag = false;

		// Quick tag creation
		public bool isQuickTagging = false;
		public GitLabBuildJobType quickTagJobType = GitLabBuildJobType.BuildAPKByTag;

		// Tag input fields for each job type
		public string apkTagInput = "";
		public string aabTagInput = "";

		// Shared tag message field for all job types
		public string sharedTagMessage = "";

		public void ClearMessages()
		{
			lastError = "";
			lastSuccess = "";
		}

		public void SetError(string error)
		{
			lastError = error;
			lastSuccess = "";
		}

		public void SetSuccess(string success)
		{
			lastSuccess = success;
			lastError = "";
		}
		public void SetLoading(string loading)
		{
			lastLoading = loading;
			lastError = "";
		}
	}

	/// <summary>
	/// Quick Tag Creation Dialog Data
	/// </summary>
	public class QuickTagDialogData
	{
		public string tagName = "";
		public string tagMessage = "";
		public GitLabBuildJobType jobType;
		public bool confirmed = false;
		public bool cancelled = false;

		public QuickTagDialogData(GitLabBuildJobType jobType, string suggestedTagName)
		{
			this.jobType = jobType;
			this.tagName = suggestedTagName;
			this.tagMessage = $"Auto-triggered {jobType} build";
		}
	}
}
