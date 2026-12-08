using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace GitLabRemoteBuild
{
	/// <summary>
	/// Hệ thống trigger GitLab pipelines dựa trên job types và tag patterns
	/// </summary>
	public class GitLabPipelineTriggerSystem
	{
		private GitLabRemoteBuildConfig config;
		private GitLabPipelineApiClient apiClient;

		public GitLabPipelineTriggerSystem(GitLabRemoteBuildConfig buildConfig)
		{
			config = buildConfig;
			apiClient = new GitLabPipelineApiClient(config);
		}

		/// <summary>
		/// Trigger build dựa trên job type
		/// </summary>
		public async Task<ApiResponse<GitLabPipeline>> TriggerBuildAsync(GitLabBuildJobType jobType, string customVersion = "")
		{
			try
			{
				var triggerConfig = CreateTriggerConfig(jobType, customVersion);

				// Different logging for ClearLibraryCache (no tag involved)
				if (jobType == GitLabBuildJobType.ClearLibraryCache)
				{
					Debug.Log($"🧹 Triggering {jobType} operation via API call (no Git tag)");
				}
				else
				{
					Debug.Log($"🚀 Triggering {jobType} build với tag: {triggerConfig.tagName}");
				}

				// Validate trigger config
				//var validation = ValidateTriggerConfig(triggerConfig);
				//if (!validation.isValid)
				//{
				//	return ApiResponse<GitLabPipeline>.Error($"Cấu hình trigger không hợp lệ: {validation.errorMessage}");
				//}

				// Trigger pipeline - use different methods based on job type
				ApiResponse<GitLabPipeline> result;
				if (jobType == GitLabBuildJobType.ClearLibraryCache)
				{
					// Use direct API trigger for ClearLibraryCache (no tag creation)
					result = await apiClient.TriggerPipelineDirectAsync(triggerConfig);
				}
				else
				{
					// Use tag-based trigger for other job types
					result = await apiClient.TriggerPipelineByTagAsync(triggerConfig);
				}

				if (result.success)
				{
					Debug.Log($"✅ Pipeline triggered thành công! Pipeline ID: {result.data.id}");

					// Auto-increment version nếu được bật
					//if (config.autoIncrementVersion)
					//{
					//	IncrementVersionForJobType(jobType);
					//}
				}

				return result;
			}
			catch (Exception ex)
			{
				return ApiResponse<GitLabPipeline>.Error($"Exception khi trigger build: {ex.Message}");
			}
		}

		/// <summary>
		/// Trigger multiple builds cùng lúc (ví dụ: AAB + Upload)
		/// </summary>
		public async Task<ApiResponse<List<GitLabPipeline>>> TriggerMultipleBuildsAsync(List<GitLabBuildJobType> jobTypes, string customVersion = "")
		{
			var results = new List<GitLabPipeline>();
			var errors = new List<string>();

			foreach (var jobType in jobTypes)
			{
				var result = await TriggerBuildAsync(jobType, customVersion);

				if (result.success)
				{
					results.Add(result.data);
				}
				else
				{
					errors.Add($"{jobType}: {result.errorMessage}");
				}

				// Đợi một chút giữa các triggers để tránh rate limiting
				await Task.Delay(1000);
			}

			if (errors.Count > 0)
			{
				return ApiResponse<List<GitLabPipeline>>.Error($"Một số builds thất bại:\n{string.Join("\n", errors)}");
			}

			return ApiResponse<List<GitLabPipeline>>.Success(results, $"Đã trigger {results.Count} builds thành công!");
		}

		/// <summary>
		/// Tạo cấu hình trigger cho job type
		/// </summary>
		private GitLabBuildTriggerConfig CreateTriggerConfig(GitLabBuildJobType jobType, string customVersion = "")
		{
			var triggerConfig = new GitLabBuildTriggerConfig
			{
				jobType = jobType,
				branchName = config.currentBranch,
				createTag = true
			};

			// Special handling for ClearLibraryCache - Use API triggering instead of tags
			if (jobType == GitLabBuildJobType.ClearLibraryCache)
			{
				triggerConfig.createTag = false; // Don't create Git tags for cache operations
				triggerConfig.tagName = ""; // No tag needed
				triggerConfig.tagMessage = ""; // No tag message needed
				triggerConfig.tagPattern = "clear_cache";
				triggerConfig.variables = new Dictionary<string, string>
				{
					["OPERATION_TYPE"] = "CLEAR_CACHE",
					["TRIGGERED_BY"] = Environment.UserName,
					["TRIGGER_TIME"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
					["TRIGGER_SOURCE"] = "UNITY_EDITOR"
				};
				return triggerConfig;
			}

			// Xác định version để sử dụng
			string version = string.IsNullOrEmpty(customVersion) ? GetVersionForJobType(jobType) : customVersion;

			// Tạo tag name và pattern (sử dụng Slack User ID cho BuildSelfTest)
			if (jobType == GitLabBuildJobType.BuildSelfTest)
			{
				triggerConfig.tagName = GitLabBuildTriggerConfig.GenerateTagName(jobType, version, config.slackUserId);
				triggerConfig.tagMessage = string.IsNullOrEmpty(config.slackUserId)
					? $"Auto-triggered {jobType} build - Version: {version}"
					: $"Auto-triggered {jobType} build for @{config.slackUserId}";
			}
			else
			{
				triggerConfig.tagName = GitLabBuildTriggerConfig.GenerateTagName(jobType, version);
				triggerConfig.tagMessage = $"Auto-triggered {jobType} build - Version: {version}";
			}

			triggerConfig.tagPattern = GitLabBuildTriggerConfig.GetTagPatternForJobType(jobType);

			// Thêm variables nếu cần
			triggerConfig.variables = CreateVariablesForJobType(jobType, version);

			return triggerConfig;
		}

		/// <summary>
		/// Lấy version phù hợp cho job type
		/// </summary>
		private string GetVersionForJobType(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAAB:
				case GitLabBuildJobType.BuildAPKAndVerify:
				case GitLabBuildJobType.UploadInternal:
					return config.aabVersion.ToString();

				case GitLabBuildJobType.BuildAPKByTag:
				case GitLabBuildJobType.BuildSelfTest:
				case GitLabBuildJobType.CheckBuildFailure:
					return config.apkVersion;

				case GitLabBuildJobType.ClearLibraryCache:
					return DateTime.Now.ToString("yyyyMMdd_HHmmss"); // Use timestamp as version for cache operations

				default:
					return config.apkVersion;
			}
		}

		/// <summary>
		/// Tạo variables cho job type
		/// </summary>
		private Dictionary<string, string> CreateVariablesForJobType(GitLabBuildJobType jobType, string version)
		{
			var variables = new Dictionary<string, string>();

			// Common variables
			variables["PROJECT_NAME"] = config.projectName;
			variables["APK_VERSION"] = config.apkVersion;
			variables["AAB_VERSION"] = config.aabVersion.ToString();

			// Job-specific variables
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAAB:
				case GitLabBuildJobType.UploadInternal:
					variables["BUILD_TYPE"] = "📦AAB";
					variables["VERSION_INFO"] = $"bundle_{config.aabVersion}_version_{config.apkVersion}";
					break;

				case GitLabBuildJobType.BuildAPKAndVerify:
					variables["BUILD_TYPE"] = "📱APK";
					variables["VERSION_INFO"] = config.apkVersion;
					break;

				case GitLabBuildJobType.BuildAPKByTag:
					variables["BUILD_TYPE"] = "📱APK";
					variables["VERSION_INFO"] = config.apkVersion;
					break;

				case GitLabBuildJobType.BuildSelfTest:
					variables["BUILD_TYPE"] = "📱APK_SelfTest";
					variables["VERSION_INFO"] = config.apkVersion;
					break;

				case GitLabBuildJobType.CheckBuildFailure:
					variables["BUILD_TYPE"] = "📱Check_Build_Daily";
					variables["VERSION_INFO"] = config.apkVersion;
					break;
			}

			return variables;
		}

		///// <summary>
		///// Validate trigger configuration
		///// </summary>
		//private ValidationResult ValidateTriggerConfig(GitLabBuildTriggerConfig triggerConfig)
		//{
		//	if (string.IsNullOrEmpty(triggerConfig.tagName))
		//		return ValidationResult.Invalid("Tag name không được để trống");

		//	if (string.IsNullOrEmpty(triggerConfig.branchName))
		//		return ValidationResult.Invalid("Branch name không được để trống");

		//	// Validate tag pattern cho job type
		//	if (!IsValidTagForJobType(triggerConfig.tagName, triggerConfig.jobType))
		//		return ValidationResult.Invalid($"Tag '{triggerConfig.tagName}' không phù hợp với job type {triggerConfig.jobType}");

		//	return ValidationResult.Valid();
		//}

		/// <summary>
		/// Kiểm tra tag có phù hợp với job type không
		/// </summary>
		private bool IsValidTagForJobType(string tagName, GitLabBuildJobType jobType)
		{
			var expectedPattern = GitLabBuildTriggerConfig.GetTagPatternForJobType(jobType);

			if (string.IsNullOrEmpty(expectedPattern))
				return true; // Không có pattern cụ thể

			return tagName.StartsWith(expectedPattern);
		}

		/// <summary>
		/// Increment version sau khi trigger thành công
		/// </summary>
		private void IncrementVersionForJobType(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAAB:
				case GitLabBuildJobType.UploadInternal:
					config.aabVersion++;
					Debug.Log($"AAB Version incremented to: {config.aabVersion}");
					break;

				case GitLabBuildJobType.BuildAPKByTag:
					IncrementAPKVersion();
					break;
				case GitLabBuildJobType.BuildSelfTest:
					break;
				case GitLabBuildJobType.BuildAPKAndVerify:
					// Không auto-increment cho verify builds
					break;
			}
		}

		/// <summary>
		/// Increment APK version (semantic versioning)
		/// </summary>
		private void IncrementAPKVersion()
		{
			try
			{
				var parts = config.apkVersion.Split('.');
				if (parts.Length >= 3)
				{
					if (int.TryParse(parts[2], out int patch))
					{
						patch++;
						config.apkVersion = $"{parts[0]}.{parts[1]}.{patch}";
						Debug.Log($"APK Version incremented to: {config.apkVersion}");
					}
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning($"Không thể increment APK version: {ex.Message}");
			}
		}

		/// <summary>
		/// Lấy danh sách job types có thể trigger
		/// </summary>
		public static List<GitLabBuildJobType> GetTriggerableJobTypes()
		{
			return new List<GitLabBuildJobType>
			{
				GitLabBuildJobType.BuildAPKByTag,
				GitLabBuildJobType.BuildAAB,
				GitLabBuildJobType.BuildSelfTest
			};
		}

		/// <summary>
		/// Estimate build time cho job type
		/// </summary>
		public static TimeSpan EstimateBuildTime(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAPKByTag:
					return TimeSpan.FromMinutes(15); // 15 phút

				case GitLabBuildJobType.BuildAAB:
					return TimeSpan.FromMinutes(25); // 25 phút

				case GitLabBuildJobType.BuildAPKAndVerify:
					return TimeSpan.FromMinutes(20); // 20 phút

				case GitLabBuildJobType.BuildSelfTest:
					return TimeSpan.FromMinutes(12); // 12 phút

				case GitLabBuildJobType.CheckBuildFailure:
					return TimeSpan.FromMinutes(8); // 8 phút

				case GitLabBuildJobType.UploadInternal:
					return TimeSpan.FromMinutes(5); // 5 phút

				case GitLabBuildJobType.ClearLibraryCache:
					return TimeSpan.FromMinutes(2); // 2 phút

				default:
					return TimeSpan.FromMinutes(15);
			}
		}

		/// <summary>
		/// Kiểm tra job type có cần keystore không
		/// </summary>
		public static bool RequiresKeystore(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAAB:
				case GitLabBuildJobType.BuildAPKAndVerify:
				case GitLabBuildJobType.UploadInternal:
					return true;
				default:
					return false;
			}
		}

		/// <summary>
		/// Lấy icon cho job type
		/// </summary>
		public static string GetJobTypeIcon(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAPKByTag: return "🏷️";
				case GitLabBuildJobType.BuildAAB: return "📦";
				case GitLabBuildJobType.BuildAPKAndVerify: return "📱";
				case GitLabBuildJobType.BuildSelfTest: return "🧪";
				case GitLabBuildJobType.CheckBuildFailure: return "⏰";
				case GitLabBuildJobType.UploadInternal: return "☁️";
				case GitLabBuildJobType.ClearLibraryCache: return "🧹";
				default: return "❓";
			}
		}
	}
}
