using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Threading.Tasks;
using System;
using GitLabRemoteBuildManager;
using GitLabCICD;

namespace GitLabRemoteBuild
{
	/// <summary>
	/// Unity Editor Window cho GitLab CICD
	/// </summary>
	public class GitLabRemoteBuildWindow : EditorWindow
	{
		private GitLabRemoteBuildConfig config;
		private GitLabPipelineApiClient apiClient;
		private GitLabPipelineTriggerSystem triggerSystem;
		private GitLabArtifactDownloadManager artifactManager;
		private GitLabGitTagManager gitTagManager;
		private RemoteBuildUIState uiState;

		// GitLab CI/CD Variables integration
		private GitLabCICD.GitLabApiClient cicdApiClient;
		private string gitlabApkVersion = "";
		private string gitlabAabVersion = "";
		private bool isLoadingVariables = false;

		// UI Data
		private List<GitLabPipeline> pipelines = new List<GitLabPipeline>();
		private List<GitLabBuildArtifact> downloadedArtifacts = new List<GitLabBuildArtifact>();
		private Vector2 scrollPosition;
		private Vector2 pipelineScrollPosition;
		private Vector2 jobScrollPosition;
		private Vector2 artifactScrollPosition;

		// Constants
		private const float BUTTON_HEIGHT = 30f;
		private const float SECTION_SPACING = 10f;

		// ========================================
		// GROUP 1: Main Window
		// ========================================

		[MenuItem("GitLab CI-CD/Build %#&b", false, 0)]
		public static void ShowWindow()
		{
			var window = GetWindow<GitLabRemoteBuildWindow>("GitLab Remote Build");
			window.minSize = new Vector2(800, 600);
			window.Show();

			// Refresh GitLab variables when window is opened
			if (window.config != null && window.cicdApiClient != null)
			{
				window.RefreshGitLabVariables();
			}
		}

		[MenuItem("GitLab CI-CD/Validate Config", false, 72)]
		public static void ValidateConfig()
		{
			var result = GitLabRemoteBuildConfigManager.ValidateConfig();

			if (result.isValid)
			{
				EditorUtility.DisplayDialog(
					"Config Validation",
					"✅ Config is valid!\n\nAll required environment variables are configured correctly.",
					"OK"
				);
			}
			else
			{
				EditorUtility.DisplayDialog(
					"Config Validation Failed",
					$"❌ Config validation failed:\n\n{result.errorMessage}\n\n" +
					"Please check your environment variables.\n\n" +
					"Use 'Tools → GitLab → Environment Variables Guide' for setup instructions.",
					"OK"
				);
			}
		}

		private void OnEnable()
		{
			LoadConfiguration();
			uiState = new RemoteBuildUIState();

			if (config != null)
			{
				apiClient = new GitLabPipelineApiClient(config);
				triggerSystem = new GitLabPipelineTriggerSystem(config);
				artifactManager = new GitLabArtifactDownloadManager(config);
				gitTagManager = new GitLabGitTagManager(config);

				// Setup artifact manager events
				artifactManager.OnDownloadProgress += (progress) => Repaint();
				artifactManager.OnDownloadComplete += (message) => { uiState.SetSuccess(message); Repaint(); };
				artifactManager.OnDownloadError += (error) => { uiState.SetError(error); Repaint(); };

				// Initialize GitLab CI/CD Variables API client
				InitializeCICDApiClient();

				// Initialize tag input fields
				if (string.IsNullOrEmpty(uiState.apkTagInput))
				{
					uiState.apkTagInput = $"develop/ver_{config.apkVersion}";
				}
				if (string.IsNullOrEmpty(uiState.aabTagInput))
				{
					uiState.aabTagInput = $"release/bundle_{config.apkVersion}";
				}

				// Load GitLab CI/CD Variables on startup
				LoadGitLabVariables();
			}
		}

		private void OnDisable()
		{
			SaveConfiguration();
		}

		private void OnGUI()
		{
			scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

			DrawHeader();
			DrawConnectionSection();
			DrawGitStatusSection();
			DrawBuildTriggersSection();
			DrawPipelineHistorySection();
			DrawArtifactManagerSection();
			DrawStatusSection();

			EditorGUILayout.EndScrollView();
		}

		private void DrawHeader()
		{
			EditorGUILayout.Space(SECTION_SPACING);

			var headerStyle = new GUIStyle(EditorStyles.boldLabel)
			{
				fontSize = 18,
				alignment = TextAnchor.MiddleCenter
			};

			EditorGUILayout.LabelField("🚀 GitLab CICD", headerStyle);
			EditorGUILayout.LabelField("Trigger và quản lý GitLab CI/CD builds từ xa", EditorStyles.centeredGreyMiniLabel);

			EditorGUILayout.Space(SECTION_SPACING);
			EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
		}

		/// <summary>
		/// Create GUIStyle for section headers (fontSize=15)
		/// </summary>
		private GUIStyle GetSectionHeaderStyle()
		{
			var sectionHeaderStyle = new GUIStyle(EditorStyles.boldLabel)
			{
				fontSize = 15,
				alignment = TextAnchor.MiddleLeft
			};
			return sectionHeaderStyle;
		}

		/// <summary>
		/// Create GUIStyle for subtitles (fontSize=14)
		/// </summary>
		private GUIStyle GetSubtitleStyle()
		{
			var subtitleStyle = new GUIStyle(EditorStyles.boldLabel)
			{
				fontSize = 14,
				alignment = TextAnchor.MiddleLeft
			};
			return subtitleStyle;
		}

		/// <summary>
		/// Create GUIStyle for input fields with border (fontSize=14)
		/// </summary>
		private GUIStyle GetInputFieldStyle()
		{
			var inputFieldStyle = new GUIStyle(EditorStyles.textField)
			{
				fontSize = 14,
				alignment = TextAnchor.MiddleLeft
			};
			return inputFieldStyle;
		}

		/// <summary>
		/// Create GUIStyle for preview labels (fontSize=14, read-only)
		/// </summary>
		private GUIStyle GetPreviewLabelStyle()
		{
			var previewLabelStyle = new GUIStyle(EditorStyles.wordWrappedLabel)
			{
				fontSize = 14,
				alignment = TextAnchor.MiddleLeft
			};
			return previewLabelStyle;
		}

		private void DrawConnectionSection()
		{
			EditorGUILayout.Space(SECTION_SPACING);

			EditorGUILayout.BeginHorizontal();
			uiState.showConnectionSettings = EditorGUILayout.Foldout(uiState.showConnectionSettings, "⚙️ GitLab Connection Settings", true);

			// Connection status indicator
			if (apiClient != null)
			{
				var statusColor = uiState.isConnecting ? Color.yellow : Color.green;
				var statusText = uiState.isConnecting ? "Đang kết nối..." : "Đã kết nối";

				var originalColor = GUI.color;
				GUI.color = statusColor;
				EditorGUILayout.LabelField($"● {statusText}", GUILayout.Width(100));
				GUI.color = originalColor;
			}
			EditorGUILayout.EndHorizontal();

			if (uiState.showConnectionSettings)
			{
				EditorGUI.indentLevel++;

				config.gitlabUrl = EditorGUILayout.TextField("GitLab URL", config.gitlabUrl);
				config.projectId = EditorGUILayout.TextField("Project ID", config.projectId);
				config.accessToken = EditorGUILayout.PasswordField("Access Token", config.accessToken);

				// Slack User ID
				config.slackUserId = EditorGUILayout.TextField("Slack User ID", config.slackUserId);
				// EditorGUILayout.LabelField("(Chỉ ảnh hưởng đến BuildSelfTest job)", EditorStyles.miniLabel);

				EditorGUILayout.Space(5);

				// GitLab Personal Access Token section
				var currentToken = EditorPrefs.GetString("GitLabRemoteBuild_PersonalAccessToken", "");
				var hasToken = !string.IsNullOrEmpty(currentToken);

				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField($"🔑 Personal Access Token: {(hasToken ? "✅ Configured" : "❌ Not set")}");

				GUI.enabled = !uiState.isConnecting;
				if (GUILayout.Button(hasToken ? "🔄 Update" : "🔑 Set Token", GUILayout.Width(100)))
				{
					ShowPersonalAccessTokenDialog();
				}
				GUI.enabled = true;
				EditorGUILayout.EndHorizontal();

				if (!hasToken)
				{
					EditorGUILayout.HelpBox("💡 Personal Access Token required for HTTPS push operations. Create at GitLab → Settings → Access Tokens with 'write_repository' scope.", MessageType.Info);
				}

				// GitLab Pipeline Trigger Token section
				EditorGUILayout.Space(5);
				var hasTriggerToken = !string.IsNullOrEmpty(config.triggerToken);

				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField($"🔗 Pipeline Trigger Token: {(hasTriggerToken ? "✅ Configured" : "❌ Not set")}");

				GUI.enabled = !uiState.isConnecting;
				if (GUILayout.Button(hasTriggerToken ? "🔄 Update" : "🔗 Set Token", GUILayout.Width(100)))
				{
					ShowPipelineTriggerTokenDialog();
				}
				GUI.enabled = true;
				EditorGUILayout.EndHorizontal();

				if (!hasTriggerToken)
				{
					EditorGUILayout.HelpBox("💡 Pipeline Trigger Token required for Clear Library Cache operations. Create at GitLab → Settings → CI/CD → Pipeline triggers.", MessageType.Info);
				}

				EditorGUILayout.Space(5);

				EditorGUILayout.BeginHorizontal();
				GUI.enabled = !uiState.isConnecting;

				if (GUILayout.Button("🔍 Check Auth", GUILayout.Height(25)))
				{
					CheckRepositoryAuthentication();
				}

				if (GUILayout.Button("🔗 Test Connection", GUILayout.Height(25)))
				{
					TestConnection();
				}

				if (GUILayout.Button("💾 Save Settings", GUILayout.Height(25)))
				{
					SaveConfiguration();
					uiState.SetSuccess("Cài đặt đã được lưu!");
				}

				GUI.enabled = true;
				EditorGUILayout.EndHorizontal();

				EditorGUI.indentLevel--;
			}
		}

		private void DrawGitStatusSection()
		{
			EditorGUILayout.Space(SECTION_SPACING);

			EditorGUILayout.BeginHorizontal();
			uiState.showGitStatus = EditorGUILayout.Foldout(uiState.showGitStatus, "📋 Git Repository Status", true);

			GUI.enabled = !uiState.isCheckingGitStatus && IsConfigValid();
			var refreshButtonText = uiState.isCheckingGitStatus ? "⏳ Refreshing..." : "🔄 Refresh";
			if (GUILayout.Button(refreshButtonText, GUILayout.Width(120)))
			{
				CheckGitStatus();
			}
			GUI.enabled = true;

			EditorGUILayout.EndHorizontal();

			if (uiState.showGitStatus)
			{
				EditorGUI.indentLevel++;

				if (uiState.gitStatus != null)
				{
					EditorGUILayout.LabelField($"Current Branch: {uiState.gitStatus.currentBranch}", EditorStyles.boldLabel);
					EditorGUILayout.LabelField($"Latest Commit: {uiState.gitStatus.GetLatestCommitInfo()}");
					EditorGUILayout.LabelField($"Status: {uiState.gitStatus.GetStatusDescription()}");

					// Git user configuration status
					EditorGUILayout.BeginHorizontal();
					EditorGUILayout.LabelField($"Git User: {uiState.gitStatus.GetGitUserInfo()}");

					if (!uiState.gitStatus.isGitUserConfigured)
					{
						GUI.enabled = !uiState.isCheckingGitStatus;
						if (GUILayout.Button("⚙️ Configure Git User", GUILayout.Width(140)))
						{
							ShowGitUserConfigDialog();
						}
						GUI.enabled = true;
					}
					EditorGUILayout.EndHorizontal();

					EditorGUILayout.Space(5);

					if (uiState.gitStatus.hasUncommittedChanges)
					{
						EditorGUILayout.HelpBox("⚠️ Repository có uncommitted changes. Nên commit trước khi tạo tag.", MessageType.Warning);
					}

					if (!uiState.gitStatus.isGitUserConfigured)
					{
						EditorGUILayout.HelpBox("⚠️ Git user identity chưa được configure. Annotated tags sẽ fallback thành lightweight tags.", MessageType.Warning);
					}
				}
				else
				{
					EditorGUILayout.HelpBox("Click 'Check Status' để kiểm tra Git repository status", MessageType.Info);
				}

				EditorGUI.indentLevel--;
			}
		}

		private void DrawBuildTriggersSection()
		{
			EditorGUILayout.Space(SECTION_SPACING);

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField("🎯 Build Triggers & Operations", GetSectionHeaderStyle());

			// Refresh GitLab Variables button
			GUI.enabled = !isLoadingVariables && IsConfigValid();
			var refreshButtonText = isLoadingVariables ? "⏳ Loading..." : "🔄 Refresh Variables";
			if (GUILayout.Button(refreshButtonText, GUILayout.Width(140)))
			{
				RefreshGitLabVariables();
			}
			GUI.enabled = true;
			EditorGUILayout.EndHorizontal();

			// Version settings with GitLab CI/CD Variables integration
			EditorGUILayout.BeginVertical("box");

			// APK Version from GitLab CI/CD Variables
			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField("APK Version (GitLab CI/CD):", GUILayout.Width(160));

			// Display GitLab value if available, otherwise show config value
			string displayApkVersion = !string.IsNullOrEmpty(gitlabApkVersion) ? gitlabApkVersion : config.apkVersion;
			var apkVersionStyle = !string.IsNullOrEmpty(gitlabApkVersion) ? EditorStyles.boldLabel : EditorStyles.label;
			EditorGUILayout.LabelField(displayApkVersion, apkVersionStyle, GUILayout.Width(100));

			if (!string.IsNullOrEmpty(gitlabApkVersion))
			{
				EditorGUILayout.LabelField("✅ From GitLab", EditorStyles.miniLabel);
			}
			else
			{
				EditorGUILayout.LabelField("⚠️ Local only", EditorStyles.miniLabel);
			}
			EditorGUILayout.EndHorizontal();

			// AAB Version from GitLab CI/CD Variables
			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField("AAB Version (GitLab CI/CD):", GUILayout.Width(160));

			// Display GitLab value if available, otherwise show config value
			string displayAabVersion = !string.IsNullOrEmpty(gitlabAabVersion) ? gitlabAabVersion : config.aabVersion.ToString();
			var aabVersionStyle = !string.IsNullOrEmpty(gitlabAabVersion) ? EditorStyles.boldLabel : EditorStyles.label;
			EditorGUILayout.LabelField(displayAabVersion, aabVersionStyle, GUILayout.Width(100));

			if (!string.IsNullOrEmpty(gitlabAabVersion))
			{
				EditorGUILayout.LabelField("✅ From GitLab", EditorStyles.miniLabel);
			}
			else
			{
				EditorGUILayout.LabelField("⚠️ Local only", EditorStyles.miniLabel);
			}
			EditorGUILayout.EndHorizontal();

			// Default Branch với auto-detect
			EditorGUILayout.BeginHorizontal();
			config.currentBranch = EditorGUILayout.TextField("Current Branch", config.currentBranch);

			GUI.enabled = !uiState.isDetectingBranch;
			if (GUILayout.Button("🔍 Auto-detect", GUILayout.Width(90)))
			{
				AutoDetectCurrentBranch();
			}
			GUI.enabled = true;
			EditorGUILayout.EndHorizontal();

			// Auto increment setting
			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.EndVertical();

			// Shared Tag Message field for all job types
			EditorGUILayout.Space(8);
			EditorGUILayout.BeginVertical("box");
			EditorGUILayout.Space(5);
			EditorGUILayout.LabelField("🏷️ Tag Message (Shared for all builds)", GetSubtitleStyle());
			EditorGUILayout.Space(3);

			// Use TextArea for better multi-line support
			EditorGUILayout.LabelField("Tag Message / Change Log: ⚠️ Required for APK & AAB builds", EditorStyles.miniLabel);
			uiState.sharedTagMessage = EditorGUILayout.TextArea(uiState.sharedTagMessage, GUILayout.Height(60));

			EditorGUILayout.Space(3);

			// Show validation status for tag message
			if (string.IsNullOrEmpty(uiState.sharedTagMessage))
			{
				EditorGUILayout.HelpBox("📝 Tag Message is REQUIRED for APK By Tag and AAB builds. \n Nhập CHANGE LOG cho bản build", MessageType.Warning);
			}
			else
			{
				EditorGUILayout.HelpBox($"✅ Tag message ready ({uiState.sharedTagMessage.Length} characters). This will be used for all tag pushes.", MessageType.Info);
			}

			EditorGUILayout.Space(5);
			EditorGUILayout.EndVertical();

			EditorGUILayout.Space(5);

			// === MAIN BUILD TRIGGERS SECTION ===
			EditorGUILayout.LabelField("🏗️ Main Build Types", GetSectionHeaderStyle());
			EditorGUILayout.Space(3);

			// APK By Tag Section
			DrawJobTypeSection(GitLabBuildJobType.BuildAPKByTag, "🏷️ APK By Tag", "Build apk và gửi lên nhóm slack của project");

			EditorGUILayout.Space(3);

			// AAB Section
			DrawJobTypeSection(GitLabBuildJobType.BuildAAB, "📦 AAB Build", "Build aab và upload lên internal");

			EditorGUILayout.Space(3);

			// Self Test Section
			DrawJobTypeSection(GitLabBuildJobType.BuildSelfTest, "🧪 Self Test", "Build và chỉ gửi đến slack của DEV");

			EditorGUILayout.Space(10);

			// === UTILITY OPERATIONS SECTION ===
			EditorGUILayout.LabelField("🛠️ Utility Operations", GetSectionHeaderStyle());
			EditorGUILayout.Space(3);

			// Clear Library Cache Section
			DrawUtilityOperationSection();
		}

		/// <summary>
		/// Draw individual job type section with enhanced layout
		/// </summary>
		private void DrawJobTypeSection(GitLabBuildJobType jobType, string title, string description)
		{
			EditorGUILayout.BeginVertical("box");

			// Header with title and description
			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField(title, EditorStyles.boldLabel, GUILayout.Width(150));
			EditorGUILayout.LabelField($"• {description}", EditorStyles.miniLabel);
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space(3);

			// Main controls row
			EditorGUILayout.BeginHorizontal();
			var jobName = GetSimplifiedJobName(jobType);

			// Check if tag message is required and missing
			bool isTagMessageRequired = IsTagMessageRequired(jobType);
			bool isTagMessageMissing = isTagMessageRequired && string.IsNullOrEmpty(uiState.sharedTagMessage);

			// Check if currently pushing tag for this job type
			var isPushingThis = uiState.isQuickTagging && uiState.quickTagJobType == jobType;

			// Determine button text based on state
			string buttonText;
			if (isPushingThis)
			{
				buttonText = "⏳ Pushing...";
			}
			else
			{
				// Use different icons/text based on job type
				switch (jobType)
				{
					case GitLabBuildJobType.BuildSelfTest:
						buttonText = "🚀 Build Self Test";
						break;
					case GitLabBuildJobType.BuildAPKByTag:
						buttonText = "🏷️ Build APK";
						break;
					case GitLabBuildJobType.BuildAAB:
						buttonText = "📦 Build AAB";
						break;
					default:
						buttonText = $"🚀 {jobName}";
						break;
				}
			}

			// Disable button if tag message is required but missing, or if already processing
			bool canPush = !uiState.isTriggering && !uiState.isQuickTagging && IsConfigValid() && !isTagMessageMissing;
			GUI.enabled = canPush;

			// Change button color if disabled due to missing tag message
			var originalColor = GUI.color;
			if (isTagMessageMissing)
			{
				GUI.color = Color.gray;
			}

			// Main button - now triggers QuickPushTag directly
			if (GUILayout.Button(buttonText, GUILayout.Height(30), GUILayout.Width(120)))
			{
				QuickPushTag(jobType);
			}

			GUI.color = originalColor;
			GUI.enabled = true;

			// Tag input/preview section
			EditorGUILayout.BeginVertical();

			if (jobType == GitLabBuildJobType.BuildAPKByTag)
			{
				// Generate hierarchical tag format if empty or using old format
				if (string.IsNullOrEmpty(uiState.apkTagInput) ||
					uiState.apkTagInput.StartsWith("develop/ver_") && !uiState.apkTagInput.Contains("/build"))
				{
					uiState.apkTagInput = GenerateJobSpecificTagName(GitLabBuildJobType.BuildAPKByTag);
				}

				EditorGUILayout.LabelField("Tag Name:", EditorStyles.miniLabel);
				var apkTagStyle = GetInputFieldStyle();
				uiState.apkTagInput = EditorGUILayout.TextField(uiState.apkTagInput, apkTagStyle, GUILayout.Width(350), GUILayout.Height(28));
			}
			else if (jobType == GitLabBuildJobType.BuildAAB)
			{
				// Generate hierarchical tag format if empty or using old format
				if (string.IsNullOrEmpty(uiState.aabTagInput) ||
					uiState.aabTagInput.StartsWith("release/bundle_") && !uiState.aabTagInput.Contains("/build"))
				{
					uiState.aabTagInput = GenerateJobSpecificTagName(GitLabBuildJobType.BuildAAB);
				}

				EditorGUILayout.LabelField("Tag Name:", EditorStyles.miniLabel);
				var aabTagStyle = GetInputFieldStyle();
				uiState.aabTagInput = EditorGUILayout.TextField(uiState.aabTagInput, aabTagStyle, GUILayout.Width(350), GUILayout.Height(28));
			}
			else if (jobType == GitLabBuildJobType.BuildSelfTest)
			{
				EditorGUILayout.LabelField("Tag Name:", EditorStyles.miniLabel);
				var previewTag = GenerateJobSpecificTagName(GitLabBuildJobType.BuildSelfTest);
				var previewLabelStyle = GetPreviewLabelStyle();
				EditorGUILayout.LabelField($"📁 {previewTag}", previewLabelStyle, GUILayout.Width(350));
				EditorGUILayout.LabelField("(Auto-generated)", EditorStyles.miniLabel);
			}

			EditorGUILayout.EndVertical();
			EditorGUILayout.EndHorizontal();

			// Tag message status and preview
			EditorGUILayout.Space(2);
			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField("Message:", EditorStyles.miniLabel, GUILayout.Width(60));

			if (isTagMessageRequired)
			{
				if (string.IsNullOrEmpty(uiState.sharedTagMessage))
				{
					EditorGUILayout.LabelField("❌ Required - Please add change log above", EditorStyles.wordWrappedLabel);
				}
				else
				{
					EditorGUILayout.LabelField($"✅ {uiState.sharedTagMessage}", EditorStyles.wordWrappedLabel);
				}
			}
			else
			{
				// For Self Test - show auto-generated message or shared message
				string autoMessage = GetAutoGeneratedTagMessage(jobType, GetTagInputForJobType(jobType));
				string displayMessage = !string.IsNullOrEmpty(uiState.sharedTagMessage) ? uiState.sharedTagMessage : autoMessage;
				EditorGUILayout.LabelField($"📝 {displayMessage}", EditorStyles.wordWrappedLabel);
			}
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.EndVertical();
		}

		/// <summary>
		/// Check if tag message is required for the given job type
		/// </summary>
		private bool IsTagMessageRequired(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAPKByTag:
				case GitLabBuildJobType.BuildAAB:
					return true; // Production builds require manual change logs
				case GitLabBuildJobType.BuildSelfTest:
					return false; // Testing builds can use auto-generated messages
				default:
					return false;
			}
		}

		/// <summary>
		/// Draw utility operations section
		/// </summary>
		private void DrawUtilityOperationSection()
		{
			EditorGUILayout.BeginVertical("box");

			// Clear Library Cache section
			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField("🧹 Clear Library Cache", GetSectionHeaderStyle(), GUILayout.Width(150));
			EditorGUILayout.LabelField("• Clear Unity Library cache to fix build issues", EditorStyles.miniLabel);
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space(3);

			EditorGUILayout.BeginHorizontal();

			// Clear cache button
			GUI.enabled = !uiState.isTriggering && !uiState.isQuickTagging && IsConfigValid();

			if (GUILayout.Button("🧹 Clear Cache", GUILayout.Height(30), GUILayout.Width(100)))
			{
				TriggerClearLibraryCache();
			}

			EditorGUILayout.BeginVertical();
			EditorGUILayout.LabelField("Operation:", EditorStyles.miniLabel);
			EditorGUILayout.LabelField("Manual trigger to clear Unity Library directory", EditorStyles.wordWrappedLabel);
			EditorGUILayout.LabelField("⚠️ Use when builds fail due to cache issues", EditorStyles.miniLabel);
			EditorGUILayout.EndVertical();

			GUI.enabled = true;
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.EndVertical();
		}

		private void DrawPipelineHistorySection()
		{
			EditorGUILayout.Space(SECTION_SPACING);

			EditorGUILayout.BeginHorizontal();
			uiState.showBuildHistory = EditorGUILayout.Foldout(uiState.showBuildHistory, "📋 Pipeline History", true);

			GUI.enabled = !uiState.isTriggering && IsConfigValid();
			if (GUILayout.Button("🔄 Refresh", GUILayout.Width(80)))
			{
				RefreshPipelines();
			}
			GUI.enabled = true;

			EditorGUILayout.EndHorizontal();

			if (uiState.showBuildHistory)
			{
				EditorGUI.indentLevel++;

				if (pipelines.Count == 0)
				{
					EditorGUILayout.HelpBox("Chưa có pipeline nào. Click 'Refresh' để tải danh sách.", MessageType.Info);
				}
				else
				{
					pipelineScrollPosition = EditorGUILayout.BeginScrollView(pipelineScrollPosition, GUILayout.Height(200));

					for (int i = 0; i < pipelines.Count; i++)
					{
						var pipeline = pipelines[i];
						DrawPipelineItem(pipeline, i);
					}

					EditorGUILayout.EndScrollView();
				}

				EditorGUI.indentLevel--;
			}
		}

		private void DrawPipelineItem(GitLabPipeline pipeline, int index)
		{
			EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

			// Status icon
			var statusIcon = GetStatusIcon(pipeline.status);
			EditorGUILayout.LabelField(statusIcon, GUILayout.Width(20));

			// Pipeline info
			EditorGUILayout.BeginVertical();
			EditorGUILayout.LabelField($"Pipeline #{pipeline.id} - {pipeline.@ref}", EditorStyles.boldLabel);
			EditorGUILayout.LabelField($"Status: {pipeline.status} | Jobs: {pipeline.jobs.Count}", EditorStyles.miniLabel);
			EditorGUILayout.EndVertical();

			// Actions
			if (GUILayout.Button("👁️ View", GUILayout.Width(60)))
			{
				Application.OpenURL(pipeline.webUrl);
			}

			if (pipeline.status == GitLabJobStatus.Running && GUILayout.Button("🚫 Cancel", GUILayout.Width(60)))
			{
				CancelPipeline(pipeline.id);
			}

			if (pipeline.HasArtifacts() && GUILayout.Button("📥 Download", GUILayout.Width(80)))
			{
				DownloadPipelineArtifacts(pipeline);
			}

			EditorGUILayout.EndHorizontal();

			// Show jobs if selected
			if (uiState.selectedPipelineIndex == index)
			{
				EditorGUI.indentLevel++;
				DrawPipelineJobs(pipeline);
				EditorGUI.indentLevel--;
			}

			// Click to expand/collapse
			var lastRect = GUILayoutUtility.GetLastRect();
			if (Event.current.type == EventType.MouseDown && lastRect.Contains(Event.current.mousePosition))
			{
				uiState.selectedPipelineIndex = (uiState.selectedPipelineIndex == index) ? -1 : index;
				Event.current.Use();
			}
		}

		private void DrawPipelineJobs(GitLabPipeline pipeline)
		{
			if (pipeline.jobs.Count == 0)
			{
				EditorGUILayout.LabelField("Không có jobs", EditorStyles.miniLabel);
				return;
			}

			foreach (var job in pipeline.jobs)
			{
				EditorGUILayout.BeginHorizontal();

				var jobIcon = job.GetStatusIcon();
				EditorGUILayout.LabelField($"{jobIcon} {job.name}", GUILayout.Width(200));
				EditorGUILayout.LabelField(job.status.ToString(), GUILayout.Width(100));

				// Show download button cho jobs completed hoặc running với artifacts
				bool canDownload = (job.status == GitLabJobStatus.Success ||
								   job.status == GitLabJobStatus.Running) &&
								   job.hasArtifacts;

				GUI.enabled = canDownload && !uiState.isDownloading;

				if (canDownload && GUILayout.Button("📥 Download", GUILayout.Width(80)))
				{
					DownloadJobArtifact(job);
				}
				else if (!canDownload && job.status == GitLabJobStatus.Running)
				{
					EditorGUILayout.LabelField("⏳ Running...", GUILayout.Width(80));
				}
				else if (!canDownload && job.status == GitLabJobStatus.Pending)
				{
					EditorGUILayout.LabelField("⏳ Pending...", GUILayout.Width(80));
				}

				GUI.enabled = true;

				if (!string.IsNullOrEmpty(job.webUrl) && GUILayout.Button("🔗", GUILayout.Width(30)))
				{
					Application.OpenURL(job.webUrl);
				}

				EditorGUILayout.EndHorizontal();
			}
		}

		private void DrawStatusSection()
		{
			if (!string.IsNullOrEmpty(uiState.lastError) || !string.IsNullOrEmpty(uiState.lastSuccess))
			{
				EditorGUILayout.Space(SECTION_SPACING);

				if (!string.IsNullOrEmpty(uiState.lastError))
				{
					EditorGUILayout.HelpBox(uiState.lastError, MessageType.Error);
				}

				if (!string.IsNullOrEmpty(uiState.lastSuccess))
				{
					EditorGUILayout.HelpBox(uiState.lastSuccess, MessageType.Info);
				}

				if (GUILayout.Button("Clear Messages"))
				{
					uiState.ClearMessages();
				}
			}

			// Show current operation status
			if (uiState.isTriggering)
			{
				EditorGUILayout.Space(5);
				EditorGUILayout.LabelField("🔄 Đang trigger build...", EditorStyles.boldLabel);
			}

			if (uiState.isDownloading)
			{
				EditorGUILayout.Space(5);
				EditorGUILayout.LabelField("📥 Đang download artifacts...", EditorStyles.boldLabel);
			}
		}

		// Event Handlers
		private async void TestConnection()
		{
			if (config == null) return;

			uiState.isConnecting = true;
			uiState.ClearMessages();

			try
			{
				apiClient = new GitLabPipelineApiClient(config);
				var result = await apiClient.TestConnectionAsync();

				if (result.success)
				{
					uiState.SetSuccess(result.message);
					triggerSystem = new GitLabPipelineTriggerSystem(config);
				}
				else
				{
					uiState.SetError(result.errorMessage);
				}
			}
			catch (Exception ex)
			{
				uiState.SetError($"Exception: {ex.Message}");
			}
			finally
			{
				uiState.isConnecting = false;
				Repaint();
			}
		}

		/// <summary>
		/// Trigger Clear Library Cache operation
		/// </summary>
		private async void TriggerClearLibraryCache()
		{
			// Show confirmation dialog
			var confirmed = EditorUtility.DisplayDialog(
				"🧹 Clear Library Cache",
				"This will trigger a GitLab CI/CD job to clear the Unity Library cache.\n\n" +
				"⚠️ This operation will:\n" +
				"• Remove all files in the Library directory on the GitLab runner\n" +
				"• Help resolve build issues caused by corrupted cache\n" +
				"• Take approximately 2 minutes to complete\n\n" +
				"Continue with cache clearing?",
				"🧹 Clear Cache",
				"❌ Cancel"
			);

			if (!confirmed) return;

			if (triggerSystem == null) return;

			uiState.isTriggering = true;
			uiState.ClearMessages();

			try
			{
				var result = await triggerSystem.TriggerBuildAsync(GitLabBuildJobType.ClearLibraryCache);

				if (result.success)
				{
					uiState.SetSuccess($"✅ Clear Library Cache operation triggered successfully!\n" +
						$"Pipeline ID: {result.data.id}\n" +
						$"🔗 Monitor progress in Pipeline History section below.");
					RefreshPipelines(); // Refresh để hiển thị pipeline mới
				}
				else
				{
					uiState.SetError($"❌ Failed to trigger Clear Library Cache: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				uiState.SetError($"❌ Exception during Clear Library Cache trigger: {ex.Message}");
			}
			finally
			{
				uiState.isTriggering = false;
				Repaint();
			}
		}

		private async void RefreshPipelines()
		{
			if (apiClient == null) return;

			try
			{
				var result = await apiClient.GetPipelinesAsync();

				if (result.success)
				{
					pipelines = result.data;

					// Load details for each pipeline
					for (int i = 0; i < pipelines.Count && i < 5; i++) // Limit to first 5 for performance
					{
						var detailResult = await apiClient.GetPipelineDetailsAsync(pipelines[i].id);
						if (detailResult.success)
						{
							pipelines[i] = detailResult.data;
						}
					}

					uiState.SetSuccess($"Đã tải {pipelines.Count} pipelines");
				}
				else
				{
					uiState.SetError(result.errorMessage);
				}
			}
			catch (Exception ex)
			{
				uiState.SetError($"Exception: {ex.Message}");
			}
			finally
			{
				Repaint();
			}
		}

		private async void CancelPipeline(int pipelineId)
		{
			if (apiClient == null) return;

			try
			{
				var result = await apiClient.CancelPipelineAsync(pipelineId);

				if (result.success)
				{
					uiState.SetSuccess($"Pipeline #{pipelineId} đã được hủy");
					RefreshPipelines();
				}
				else
				{
					uiState.SetError(result.errorMessage);
				}
			}
			catch (Exception ex)
			{
				uiState.SetError($"Exception: {ex.Message}");
			}
		}

		private void DrawArtifactManagerSection()
		{
			EditorGUILayout.Space(SECTION_SPACING);

			EditorGUILayout.BeginHorizontal();
			uiState.showArtifactManager = EditorGUILayout.Foldout(uiState.showArtifactManager, "📦 Artifact Manager", true);

			GUI.enabled = !uiState.isDownloading;
			if (GUILayout.Button("🔄 Refresh", GUILayout.Width(80)))
			{
				RefreshDownloadedArtifacts();
			}

			if (GUILayout.Button("🧹 Cleanup Old", GUILayout.Width(100)))
			{
				CleanupOldArtifacts();
			}
			GUI.enabled = true;

			EditorGUILayout.EndHorizontal();

			if (uiState.showArtifactManager)
			{
				EditorGUI.indentLevel++;

				// Download statistics
				if (artifactManager != null)
				{
					var stats = artifactManager.GetDownloadStatistics();
					EditorGUILayout.LabelField($"📊 Total: {stats.totalArtifacts} artifacts ({stats.GetReadableTotalSize()})");
					EditorGUILayout.LabelField($"📅 Today: {stats.downloadsToday} | This week: {stats.downloadsThisWeek}");
				}

				EditorGUILayout.Space(5);

				// Downloaded artifacts list
				if (downloadedArtifacts.Count == 0)
				{
					EditorGUILayout.HelpBox("Chưa có artifacts nào được download. Trigger builds và download artifacts từ Pipeline History.", MessageType.Info);
				}
				else
				{
					artifactScrollPosition = EditorGUILayout.BeginScrollView(artifactScrollPosition, GUILayout.Height(150));

					for (int i = 0; i < downloadedArtifacts.Count; i++)
					{
						var artifact = downloadedArtifacts[i];
						DrawArtifactItem(artifact);
					}

					EditorGUILayout.EndScrollView();
				}

				EditorGUI.indentLevel--;
			}
		}

		private void DrawArtifactItem(GitLabBuildArtifact artifact)
		{
			EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

			// Artifact icon based on job type
			var icon = GitLabPipelineTriggerSystem.GetJobTypeIcon(artifact.jobType);
			EditorGUILayout.LabelField(icon, GUILayout.Width(20));

			// Artifact info
			EditorGUILayout.BeginVertical();
			EditorGUILayout.LabelField(artifact.fileName, EditorStyles.boldLabel);
			EditorGUILayout.LabelField($"Version: {artifact.buildVersion} | Size: {artifact.GetReadableFileSize()} | {artifact.createdAt:MM/dd HH:mm}", EditorStyles.miniLabel);
			EditorGUILayout.EndVertical();

			// Actions
			if (GUILayout.Button("📁 Open", GUILayout.Width(60)))
			{
				artifactManager?.OpenArtifactLocation(artifact);
			}

			if (GUILayout.Button("📋 Copy Path", GUILayout.Width(80)))
			{
				EditorGUIUtility.systemCopyBuffer = artifact.filePath;
				uiState.SetSuccess("File path đã được copy!");
			}

			EditorGUILayout.EndHorizontal();
		}

		private async void DownloadPipelineArtifacts(GitLabPipeline pipeline)
		{
			if (artifactManager == null) return;

			uiState.isDownloading = true;
			uiState.ClearMessages();

			try
			{
				var result = await artifactManager.DownloadPipelineArtifactsAsync(pipeline);

				if (result.success)
				{
					RefreshDownloadedArtifacts();
				}
			}
			catch (Exception ex)
			{
				uiState.SetError($"Exception: {ex.Message}");
			}
			finally
			{
				uiState.isDownloading = false;
				Repaint();
			}
		}

		private async void DownloadJobArtifact(GitLabBuildJob job)
		{
			if (artifactManager == null) return;

			uiState.isDownloading = true;
			uiState.ClearMessages();

			try
			{
				var result = await artifactManager.DownloadJobArtifactsAsync(job);

				if (result.success)
				{
					RefreshDownloadedArtifacts();
				}
			}
			catch (Exception ex)
			{
				uiState.SetError($"Exception: {ex.Message}");
			}
			finally
			{
				uiState.isDownloading = false;
				Repaint();
			}
		}

		// Helper Methods
		private bool IsConfigValid()
		{
			return config != null && config.Validate().isValid;
		}

		private string GetStatusIcon(GitLabJobStatus status)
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

		/// <summary>
		/// Load configuration from EditorPrefs
		/// Creates default config if not exists
		/// </summary>
		private void LoadConfiguration()
		{
			// Try to load from EditorPrefs
			config = GitLabRemoteBuildConfigManager.LoadConfig();

			if (config == null)
			{
				// Create default config for first-time users
				config = new GitLabRemoteBuildConfig();

				Debug.LogWarning("[GitLabRemoteBuildWindow] Using default config. Please configure GitLab settings.");
			}
			else
			{
				Debug.Log("[GitLabRemoteBuildWindow] Config loaded successfully from file");
			}
		}

		/// <summary>
		/// Save configuration to project-based config file
		/// </summary>
		private void SaveConfiguration()
		{
			if (config != null)
			{
				bool success = GitLabRemoteBuildConfigManager.SaveConfig(config);
				if (success)
				{
					Debug.Log("[GitLabRemoteBuildWindow] Config saved successfully");
				}
				else
				{
					Debug.LogError("[GitLabRemoteBuildWindow] Failed to save config");
				}
			}
		}

		private async void CheckGitStatus()
		{
			if (gitTagManager == null) return;

			uiState.isCheckingGitStatus = true;
			uiState.ClearMessages();

			try
			{
				// ✅ OPTIMIZATION: Execute Git status and GitLab API calls in parallel
				Debug.Log("[GitLabRemoteBuildWindow] Starting parallel Git status and API calls...");
				var startTime = System.DateTime.Now;

				var gitStatusTask = gitTagManager.GetRepositoryStatusAsync();
				var apiVariablesTask = LoadGitLabVariablesAsync();

				// Wait for both operations to complete
				await Task.WhenAll(gitStatusTask, apiVariablesTask);

				var totalTime = (System.DateTime.Now - startTime).TotalMilliseconds;
				Debug.Log($"[GitLabRemoteBuildWindow] Parallel operations completed in {totalTime}ms");

				// Process Git status result
				var result = gitStatusTask.Result;
				if (result.success)
				{
					uiState.gitStatus = result.data;
					uiState.SetSuccess($"Git status đã được cập nhật ({totalTime:F0}ms)");
				}
				else
				{
					uiState.SetError(result.errorMessage);
				}
			}
			catch (Exception ex)
			{
				uiState.SetError($"Exception: {ex.Message}");
			}
			finally
			{
				uiState.isCheckingGitStatus = false;
				Repaint();
			}
		}

		private void ShowForcePushConfirmation()
		{
			var tagStatus = uiState.remoteTagExists ? "đã tồn tại" : "có thể đã tồn tại";
			var additionalWarning = uiState.remoteTagExists
				? "\n• Tag này ĐÃ ĐƯỢC XÁC NHẬN tồn tại trên remote repository"
				: "\n• Chưa kiểm tra tag trên remote (khuyến nghị click 'Check' trước)";

			var confirmed = EditorUtility.DisplayDialog(
				"⚠️ XÁC NHẬN FORCE PUSH",
				$"Bạn có CHẮC CHẮN muốn FORCE PUSH tag '{uiState.newTagName}'?\n\n" +
				$"Tag này {tagStatus} trên remote repository.\n\n" +
				"🚨 CẢNH BÁO NGHIÊM TRỌNG:\n" +
				"• Sẽ OVERWRITE tag đã tồn tại trên remote repository\n" +
				"• Có thể làm HỎNG các builds/pipelines đã trigger trước đó\n" +
				"• Các developers khác có thể bị ảnh hưởng nghiêm trọng\n" +
				"• Có thể gây CONFLICT với Git history của team\n" +
				"• Hành động này HOÀN TOÀN KHÔNG THỂ HOÀN TÁC" +
				additionalWarning + "\n\n" +
				"⚠️ CHỈ THỰC HIỆN NẾU BẠN HIỂU RÕ VÀ CHẤP NHẬN TẤT CẢ RỦI RO!\n" +
				"⚠️ KHUYẾN NGHỊ: Thông báo với team trước khi force push!",
				"🚨 FORCE PUSH (RỦI RO CAO)",
				"❌ HỦY BỎ (An toàn)"
			);

			if (confirmed)
			{
				CreateAndPushTag(forceMode: true);
			}
		}

		private async void CreateAndPushTag(bool forceMode = false)
		{
			if (gitTagManager == null) return;

			uiState.isCreatingTag = true;
			uiState.ClearMessages();

			try
			{
				var result = await gitTagManager.CreateAndPushTagAsync(uiState.newTagName, uiState.newTagMessage, forceMode);

				if (result.success)
				{
					uiState.SetSuccess(result.message);
					uiState.newTagName = "";
					uiState.newTagMessage = "";
					uiState.forcePushEnabled = false; // Reset force push option

					// Refresh git status
					CheckGitStatus();
				}
				else
				{
					uiState.SetError(result.errorMessage);
				}
			}
			catch (Exception ex)
			{
				uiState.SetError($"Exception: {ex.Message}");
			}
			finally
			{
				uiState.isCreatingTag = false;
				Repaint();
			}
		}

		private void RefreshDownloadedArtifacts()
		{
			if (artifactManager != null)
			{
				downloadedArtifacts = artifactManager.GetDownloadedArtifacts();
				Repaint();
			}
		}

		private void CleanupOldArtifacts()
		{
			if (artifactManager != null)
			{
				artifactManager.CleanupOldArtifacts(7); // Keep 7 days
				RefreshDownloadedArtifacts();
				uiState.SetSuccess("Đã cleanup artifacts cũ (>7 ngày)");
			}
		}

		private async void CheckRemoteTagExists()
		{
			if (gitTagManager == null || string.IsNullOrEmpty(uiState.newTagName)) return;

			uiState.isCheckingRemoteTag = true;
			uiState.tagExistsMessage = "";

			try
			{
				var result = await gitTagManager.CheckRemoteTagExistsAsync(uiState.newTagName);

				if (result.success)
				{
					uiState.remoteTagExists = result.data;

					if (result.data)
					{
						uiState.tagExistsMessage = $"⚠️ Tag '{uiState.newTagName}' đã tồn tại trên remote repository. Cần sử dụng Force Push để overwrite.";
					}
					else
					{
						uiState.tagExistsMessage = $"✅ Tag '{uiState.newTagName}' chưa tồn tại trên remote repository. Có thể tạo tag mới.";
					}
				}
				else
				{
					uiState.tagExistsMessage = $"❌ Không thể kiểm tra tag: {result.errorMessage}";
					uiState.remoteTagExists = false;
				}
			}
			catch (Exception ex)
			{
				uiState.tagExistsMessage = $"❌ Exception: {ex.Message}";
				uiState.remoteTagExists = false;
			}
			finally
			{
				uiState.isCheckingRemoteTag = false;
				Repaint();
			}
		}

		private void QuickPushTag(GitLabBuildJobType jobType)
		{
			if (gitTagManager == null) return;

			// Validate tag message requirement first
			if (IsTagMessageRequired(jobType) && string.IsNullOrEmpty(uiState.sharedTagMessage))
			{
				uiState.SetError($"❌ Tag message is required for {jobType} builds. Please provide a meaningful change log describing what's new in this release.");
				return;
			}

			string tagName = "";
			bool forceMode = false;

			// Determine tag name and force mode based on job type
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAPKByTag:
					tagName = uiState.apkTagInput;
					if (!ValidateTagFormat(tagName, "develop/ver_"))
					{
						uiState.SetError("❌ Invalid APK tag format. Expected: develop/ver_<version>");
						return;
					}

					// Show confirmation dialog for APK By Tag builds
					var apkConfirmed = EditorUtility.DisplayDialog(
						"🏷️ Confirm APK By Tag Build",
						$"📌 Tag Name: {tagName}\n" +
						$"📝 Tag Message:\n{uiState.sharedTagMessage}\n\n" +
						$"🎯 Job Type: APK By Tag (Development Build)\n\n" +
						"This will create a Git tag and trigger the GitLab CI/CD pipeline.\n\n" +
						"Continue?",
						"✅ Confirm & Push",
						"❌ Cancel"
					);

					if (!apkConfirmed) return;
					break;

				case GitLabBuildJobType.BuildAAB:
					tagName = uiState.aabTagInput;
					if (!ValidateTagFormat(tagName, "release/bundle_"))
					{
						uiState.SetError("❌ Invalid AAB tag format. Expected: release/bundle_<version>");
						return;
					}

					// Show confirmation dialog for AAB builds
					var aabConfirmed = EditorUtility.DisplayDialog(
						"📦 Confirm AAB Build",
						$"You are about to push tag and trigger AAB build:\n\n" +
						$"📌 Tag Name: {tagName}\n" +
						$"📝 Tag Message:\n{uiState.sharedTagMessage}\n\n" +
						$"🎯 Job Type: AAB Build (Production - Play Store)\n\n" +
						"⚠️ This is a PRODUCTION build for Google Play Store!\n" +
						"This will create a Git tag and trigger the GitLab CI/CD pipeline.\n\n" +
						"Continue?",
						"✅ Confirm & Push",
						"❌ Cancel"
					);

					if (!aabConfirmed) return;
					break;

				case GitLabBuildJobType.BuildSelfTest:
					// Auto-generate tag with Slack User ID and force mode
					tagName = string.IsNullOrEmpty(config.slackUserId)
						? $"self_test_{DateTime.Now:yyyyMMdd_HHmmss}"
						: $"self_test_{config.slackUserId}";
					forceMode = true; // Always force push for BuildSelfTest

					// Show warning about force push
					var confirmed = EditorUtility.DisplayDialog(
						"⚠️ BuildSelfTest Force Push",
						$"This will FORCE PUSH tag '{tagName}' onto the current commit.\n\n" +
						"⚠️ WARNING: This will overwrite any existing tag with the same name!\n\n" +
						"Continue?",
						"🚨 Force Push",
						"❌ Cancel"
					);

					if (!confirmed) return;
					break;

				default:
					uiState.SetError($"❌ Unsupported job type: {jobType}");
					return;
			}

			// Execute tag creation and push
			ExecuteQuickTagPush(jobType, tagName, forceMode);
		}



		private string GetTagPatternDescription(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAPKByTag:
					return "develop/ver_*";
				case GitLabBuildJobType.BuildAAB:
				case GitLabBuildJobType.BuildAPKAndVerify:
					return "release/bundle_*";
				case GitLabBuildJobType.BuildSelfTest:
					return "self_test*";
				default:
					return "unknown";
			}
		}

		private string GetSimplifiedJobName(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAPKByTag:
					return "APK By Tag";
				case GitLabBuildJobType.BuildAAB:
					return "AAB";
				case GitLabBuildJobType.BuildSelfTest:
					return "Self Test";
				default:
					return jobType.ToString();
			}
		}

		private bool ValidateTagFormat(string tagName, string expectedPrefix)
		{
			if (string.IsNullOrEmpty(tagName))
				return false;

			return tagName.StartsWith(expectedPrefix) && tagName.Length > expectedPrefix.Length;
		}

		private async void ExecuteQuickTagPush(GitLabBuildJobType jobType, string tagName, bool forceMode)
		{
			if (gitTagManager == null) return;

			uiState.isQuickTagging = true;
			uiState.quickTagJobType = jobType;
			uiState.ClearMessages();

			try
			{
				// Validate Git status first (unless force mode for BuildSelfTest)
				if (!forceMode && uiState.gitStatus != null && uiState.gitStatus.hasUncommittedChanges)
				{
					var continueWithUncommitted = EditorUtility.DisplayDialog(
						"⚠️ Uncommitted Changes",
						"Repository has uncommitted changes. This may affect the build.\n\n" +
						"Continue anyway?",
						"Continue",
						"Cancel"
					);

					if (!continueWithUncommitted)
					{
						uiState.SetError("Tag creation cancelled due to uncommitted changes");
						return;
					}
				}

				// Check if tag already exists (unless already in force mode)
				if (!forceMode)
				{
					var tagExistsResult = await gitTagManager.CheckRemoteTagExistsAsync(tagName);

					if (tagExistsResult.success && tagExistsResult.data)
					{
						var forceConfirmed = EditorUtility.DisplayDialog(
							"⚠️ Tag Already Exists",
							$"Tag '{tagName}' already exists on remote repository.\n\n" +
							"Do you want to FORCE PUSH and overwrite the existing tag?\n\n" +
							"⚠️ WARNING: This will overwrite the existing tag and may affect running builds!",
							"🚨 Force Push",
							"❌ Cancel"
						);

						if (!forceConfirmed)
						{
							uiState.SetError("Tag creation cancelled - tag already exists");
							return;
						}

						forceMode = true;
					}
				}

				// Use shared tag message or auto-generate only for Self Test builds
				string tagMessage;
				if (!string.IsNullOrEmpty(uiState.sharedTagMessage))
				{
					tagMessage = uiState.sharedTagMessage;
				}
				else if (jobType == GitLabBuildJobType.BuildSelfTest)
				{
					// Only Self Test builds can use auto-generated messages
					tagMessage = GetAutoGeneratedTagMessage(jobType, tagName);
				}
				else
				{
					// This should not happen due to validation, but provide fallback
					tagMessage = $"Production build {tagName} - {System.DateTime.Now:yyyy-MM-dd}";
				}

				var result = await gitTagManager.CreateAndPushTagAsync(tagName, tagMessage, forceMode);

				if (result.success)
				{
					var successMessage = forceMode
						? $"✅ Tag '{tagName}' force pushed successfully! GitLab CI/CD pipeline should trigger shortly."
						: $"✅ Tag '{tagName}' created and pushed successfully! GitLab CI/CD pipeline should trigger shortly.";

					uiState.SetSuccess(successMessage);

					// Show success notification popup for all job types
					string popupTitle = "";
					string popupMessage = "";

					switch (jobType)
					{
						case GitLabBuildJobType.BuildSelfTest:
							popupTitle = "🚀 Self Test Build Triggered";
							popupMessage = $"✅ Tag pushed successfully!\n\n" +
								$"📌 Tag Name: {tagName}\n" +
								$"📝 Message: {tagMessage}\n\n" +
								$"🎯 Job Type: Self Test (Personal Testing)\n\n" +
								"🔄 GitLab CI/CD pipeline is now processing your build.\n" +
								"Check the Pipeline History section below for progress.";
							break;

						case GitLabBuildJobType.BuildAPKByTag:
							popupTitle = "🏷️ APK Build Triggered";
							popupMessage = $"✅ Tag pushed successfully!\n\n" +
								$"📌 Tag Name: {tagName}\n" +
								$"📝 Message: {tagMessage}\n\n" +
								$"🎯 Job Type: APK By Tag (Development Build)\n\n" +
								"🔄 GitLab CI/CD pipeline is now building your APK.\n" +
								"Check the Pipeline History section below for progress.";
							break;

						case GitLabBuildJobType.BuildAAB:
							popupTitle = "📦 AAB Build Triggered";
							popupMessage = $"✅ Tag pushed successfully!\n\n" +
								$"📌 Tag Name: {tagName}\n" +
								$"📝 Message: {tagMessage}\n\n" +
								$"🎯 Job Type: AAB Build (Production - Play Store)\n\n" +
								"🔄 GitLab CI/CD pipeline is now building your AAB bundle.\n" +
								"This is a PRODUCTION build for Google Play Store.\n" +
								"Check the Pipeline History section below for progress.";
							break;

						default:
							popupTitle = "✅ Build Triggered";
							popupMessage = $"Tag '{tagName}' pushed successfully!\n\n" +
								"GitLab CI/CD pipeline should trigger shortly.";
							break;
					}

					EditorUtility.DisplayDialog(popupTitle, popupMessage, "OK");

					// Refresh git status and pipelines
					CheckGitStatus();
					await Task.Delay(2000); // Wait a bit for GitLab to process the tag
					RefreshPipelines();
				}
				else
				{
					uiState.SetError($"❌ Failed to create/push tag: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				uiState.SetError($"❌ Exception during quick tag push: {ex.Message}");
			}
			finally
			{
				uiState.isQuickTagging = false;
				Repaint();
			}
		}

		private async void ShowGitUserConfigDialog()
		{
			if (gitTagManager == null) return;

			// Show loading state
			uiState.SetSuccess("⏳ Fetching current Git configuration...");
			Repaint();

			try
			{
				// Fetch current Git configuration directly from Git
				var nameResult = await gitTagManager.GetGitUserNameAsync();
				var emailResult = await gitTagManager.GetGitUserEmailAsync();

				string currentName = nameResult.success ? nameResult.data : "";
				string currentEmail = emailResult.success ? emailResult.data : "";

				// Clear loading message
				uiState.ClearMessages();

				// Show custom configuration window with fetched values
				GitUserConfigWindow.ShowWindow(
					gitTagManager,
					currentName,
					currentEmail,
					() =>
					{
						// Callback when configuration is complete
						uiState.SetSuccess("✅ Git user configured successfully!");
						CheckGitStatus(); // Refresh to show updated user info
						Repaint();
					}
				);
			}
			catch (System.Exception ex)
			{
				// Handle errors gracefully
				uiState.SetError($"❌ Failed to fetch Git configuration: {ex.Message}");

				// Still show the window but with empty values
				GitUserConfigWindow.ShowWindow(
					gitTagManager,
					"",
					"",
					() =>
					{
						uiState.SetSuccess("✅ Git user configured successfully!");
						CheckGitStatus();
						Repaint();
					}
				);
			}
		}

		private void ShowPersonalAccessTokenDialog()
		{
			var currentToken = EditorPrefs.GetString("GitLabRemoteBuild_PersonalAccessToken", "");
			var hasExistingToken = !string.IsNullOrEmpty(currentToken);

			var title = hasExistingToken ? "Update GitLab Personal Access Token" : "Set GitLab Personal Access Token";
			var message = hasExistingToken
				? "Enter new Personal Access Token (leave empty to remove current token):"
				: "Enter your GitLab Personal Access Token:\n\nCreate one at GitLab → Settings → Access Tokens\nRequired scopes: write_repository";

			var newToken = EditorInputDialog.Show(title, message, hasExistingToken ? "" : currentToken);

			if (newToken != null) // User didn't cancel
			{
				if (string.IsNullOrEmpty(newToken))
				{
					// Remove token
					EditorPrefs.DeleteKey("GitLabRemoteBuild_PersonalAccessToken");
					uiState.SetSuccess("🗑️ Personal Access Token removed");
				}
				else
				{
					// Set new token
					EditorPrefs.SetString("GitLabRemoteBuild_PersonalAccessToken", newToken);
					if (gitTagManager != null)
					{
						gitTagManager.SetGitLabPersonalAccessToken(newToken);
					}
					uiState.SetSuccess("✅ Personal Access Token configured successfully!");
				}

				Repaint();
			}
		}

		private async void CheckRepositoryAuthentication()
		{
			if (gitTagManager == null) return;

			uiState.SetLoading("🔍 Checking repository authentication...");
			Repaint();

			try
			{
				var result = await gitTagManager.CheckRepositoryAuthAsync();

				if (result.success)
				{
					uiState.SetSuccess($"✅ Authentication check completed:\n{result.data}");
				}
				else
				{
					uiState.SetError($"❌ Authentication issues found:\n{result.errorMessage}");
				}
			}
			catch (System.Exception ex)
			{
				uiState.SetError($"Exception during authentication check: {ex.Message}");
			}
			finally
			{
				Repaint();
			}
		}

		private void IncrementVersion(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAPKByTag:
				case GitLabBuildJobType.BuildSelfTest:
					// Increment APK version
					if (Version.TryParse(config.apkVersion, out var apkVer))
					{
						var newVersion = new Version(apkVer.Major, apkVer.Minor, apkVer.Build + 1);
						config.apkVersion = newVersion.ToString();
					}
					break;

				case GitLabBuildJobType.BuildAAB:
				case GitLabBuildJobType.BuildAPKAndVerify:
					// Increment AAB version
					config.aabVersion++;
					break;
			}

			SaveConfiguration();
		}

		private async void AutoDetectCurrentBranch()
		{
			if (gitTagManager == null) return;

			uiState.isDetectingBranch = true;
			uiState.ClearMessages();

			try
			{
				var result = await gitTagManager.GetCurrentBranchAsync();

				if (result.success)
				{
					config.currentBranch = result.data;
					uiState.SetSuccess($"Auto-detected branch: {result.data}");
				}
				else
				{
					uiState.SetError($"Không thể detect branch: {result.errorMessage}");
				}
			}
			catch (Exception ex)
			{
				uiState.SetError($"Exception: {ex.Message}");
			}
			finally
			{
				uiState.isDetectingBranch = false;
				Repaint();
			}
		}

		/// <summary>
		/// Initialize GitLab CI/CD Variables API client
		/// </summary>
		private void InitializeCICDApiClient()
		{
			if (config == null) return;

			try
			{
				var cicdSettings = new GitLabCICD.GitLabSettings
				{
					projectId = config.projectId,
					accessToken = config.accessToken,
					gitlabUrl = config.gitlabUrl,
					useGroupVariables = false
				};

				cicdApiClient = new GitLabCICD.GitLabApiClient(cicdSettings);
				Debug.Log("[GitLabRemoteBuildWindow] GitLab CI/CD Variables API client initialized");
			}
			catch (Exception ex)
			{
				Debug.LogError($"[GitLabRemoteBuildWindow] Failed to initialize CI/CD API client: {ex.Message}");
			}
		}

		/// <summary>
		/// Load GitLab CI/CD Variables (APK_VERSION and AAB_VERSION) - Async Task version
		/// </summary>
		private async Task LoadGitLabVariablesAsync()
		{
			if (cicdApiClient == null || isLoadingVariables) return;

			isLoadingVariables = true;

			try
			{
				Debug.Log("[GitLabRemoteBuildWindow] Loading GitLab CI/CD Variables...");
				var response = await cicdApiClient.GetVariablesAsync();

				if (response.success && response.data != null)
				{
					foreach (var variable in response.data)
					{
						if (variable.key == "APK_VERSION")
						{
							gitlabApkVersion = variable.value;
							Debug.Log($"[GitLabRemoteBuildWindow] Loaded APK_VERSION: {gitlabApkVersion}");
						}
						else if (variable.key == "AAB_VERSION")
						{
							gitlabAabVersion = variable.value;
							Debug.Log($"[GitLabRemoteBuildWindow] Loaded AAB_VERSION: {gitlabAabVersion}");
						}
					}

					// Update config with GitLab values if they exist
					if (!string.IsNullOrEmpty(gitlabApkVersion))
					{
						config.apkVersion = gitlabApkVersion;
					}
					if (!string.IsNullOrEmpty(gitlabAabVersion) && int.TryParse(gitlabAabVersion, out int aabVersion))
					{
						config.aabVersion = aabVersion;
					}

					// Update tag input fields with new values
					uiState.apkTagInput = $"develop/ver_{config.apkVersion}";
					uiState.aabTagInput = $"release/bundle_{config.apkVersion}";

					Debug.Log($"[GitLabRemoteBuildWindow] GitLab Variables loaded successfully. APK: {gitlabApkVersion}, AAB: {gitlabAabVersion}");
				}
				else
				{
					Debug.LogWarning($"[GitLabRemoteBuildWindow] Failed to load GitLab Variables: {response.error}");
				}
			}
			catch (Exception ex)
			{
				Debug.LogError($"[GitLabRemoteBuildWindow] Exception loading GitLab Variables: {ex.Message}");
			}
			finally
			{
				isLoadingVariables = false;
			}
		}

		/// <summary>
		/// Load GitLab CI/CD Variables (APK_VERSION and AAB_VERSION) - Void wrapper for backward compatibility
		/// </summary>
		private async void LoadGitLabVariables()
		{
			await LoadGitLabVariablesAsync();
			Repaint();
		}

		/// <summary>
		/// Refresh GitLab CI/CD Variables
		/// </summary>
		private void RefreshGitLabVariables()
		{
			if (!isLoadingVariables)
			{
				LoadGitLabVariables();
			}
		}

		/// <summary>
		/// Get tag input value for specific job type
		/// </summary>
		private string GetTagInputForJobType(GitLabBuildJobType jobType)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAPKByTag:
					return uiState.apkTagInput;
				case GitLabBuildJobType.BuildAAB:
					return uiState.aabTagInput;
				case GitLabBuildJobType.BuildSelfTest:
					return ""; // Self test doesn't have tag input
				default:
					return "";
			}
		}

		/// <summary>
		/// Generate auto tag message based on job type
		/// </summary>
		private string GetAutoGeneratedTagMessage(GitLabBuildJobType jobType, string tagInput)
		{
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAPKByTag:
					return $"APK build {tagInput} - {System.DateTime.Now:yyyy-MM-dd}";
				case GitLabBuildJobType.BuildAAB:
					return $"AAB bundle {tagInput} - {System.DateTime.Now:yyyy-MM-dd}";
				case GitLabBuildJobType.BuildSelfTest:
					return $"Self test build - {System.DateTime.Now:yyyy-MM-dd HH:mm}";
				default:
					return $"Auto-triggered {jobType} build - {System.DateTime.Now:yyyy-MM-dd}";
			}
		}

		/// <summary>
		/// Generate hierarchical tag name with format: {branch}/{version}/{build_number}
		/// Following the same business logic as GitLabBuildTriggerConfig.GenerateTagName but with hierarchical structure
		/// Examples:
		/// - APK: develop/ver_1.3/build202401201430
		/// - AAB: release/bundle_1.3/build202401201430
		/// - Self Test: develop/self_test_user123/build202401201430
		/// </summary>
		private string GenerateHierarchicalTagName(GitLabBuildJobType jobType)
		{
			// Get current branch name for hierarchical structure
			string branchName = GetCurrentBranchForTag(jobType);

			// Get current version

			// Generate timestamp-based build number for uniqueness
			string buildNumber = $"build_{System.DateTime.Now:MMdd_HHmm}";

			switch (jobType)
			{
				case GitLabBuildJobType.BuildAAB:
					string aabBundle = GetCurrentAABBundle();
					// Reference: return $"release/bundle_{version}";
					return $"{branchName}/bundle_{aabBundle}/{buildNumber}";

				case GitLabBuildJobType.BuildAPKByTag:
					string currentVersion = GetCurrentVersion();
					// Strip patch version to group all patches under same tag folder
					// Example: "1.114.1" → "develop/ver_1.114/build_1017_0927"
					// This allows builds 1.114.1, 1.114.2, 1.114.3 to be grouped under develop/ver_1.114/
					string majorMinorVersion = VersionUtility.StripPatchVersion(currentVersion);
					return $"{branchName}/ver_{majorMinorVersion}/{buildNumber}";

				default:
					// Reference: return $"self_test_{slackUserId}" or $"self_test_{DateTime.Now:yyyyMMdd_HHmmss}";
					string selfTestIdentifier;
					if (!string.IsNullOrEmpty(config.slackUserId))
					{
						selfTestIdentifier = $"self_test_{config.slackUserId}";
					}
					else
					{
						selfTestIdentifier = "self_test";
					}
					return $"{selfTestIdentifier}";
			}
		}

		/// <summary>
		/// Get appropriate branch name for tag generation based on job type
		/// </summary>
		private string GetCurrentBranchForTag(GitLabBuildJobType jobType)
		{
			// Default branch based on job type (following reference logic)
			string defaultBranch;
			switch (jobType)
			{
				case GitLabBuildJobType.BuildAAB:
				case GitLabBuildJobType.BuildAPKAndVerify:
					defaultBranch = "release";
					break;
				case GitLabBuildJobType.BuildAPKByTag:
					defaultBranch = "develop";
					break;
				default:
					defaultBranch = "develop";
					break;
			}

			// Try to get actual current branch if available
			if (uiState.gitStatus != null && !string.IsNullOrEmpty(uiState.gitStatus.currentBranch))
			{
				string currentBranch = uiState.gitStatus.currentBranch;
				// Clean branch name for tag usage
				currentBranch = currentBranch.Replace("origin/", "").Replace("refs/heads/", "");

				// For certain job types, respect the expected branch pattern
				switch (jobType)
				{
					case GitLabBuildJobType.BuildAAB:
					case GitLabBuildJobType.BuildAPKAndVerify:
						// Use current branch if it's a release branch, otherwise use default
						return currentBranch.Contains("release") ? currentBranch : defaultBranch;
					case GitLabBuildJobType.BuildAPKByTag:
						// Use current branch if it's develop or feature branch, otherwise use default
						return (currentBranch.Contains("develop") || currentBranch.Contains("feature")) ? currentBranch : defaultBranch;
					default:
						return currentBranch;
				}
			}

			return defaultBranch;
		}

		/// <summary>
		/// Generate job-specific hierarchical tag name
		/// </summary>
		private string GenerateJobSpecificTagName(GitLabBuildJobType jobType)
		{
			string baseTag = GenerateHierarchicalTagName(jobType);

			//switch (jobType)
			//{
			//	case GitLabBuildJobType.BuildAPKByTag:
			//		return baseTag.Replace("/build", "/apk_build");
			//	case GitLabBuildJobType.BuildAAB:
			//		return baseTag.Replace("/build", "/aab_build");
			//	case GitLabBuildJobType.BuildSelfTest:
			//		return baseTag.Replace("/build", "/test_build");
			//	default:
			//}
			return baseTag;
		}

		/// <summary>
		/// Get current version for display
		/// </summary>
		private string GetCurrentVersion()
		{
			if (!string.IsNullOrEmpty(gitlabApkVersion))
			{
				return gitlabApkVersion;
			}
			else if (!string.IsNullOrEmpty(config.apkVersion))
			{
				return config.apkVersion;
			}
			return "1.0";
		}
		private string GetCurrentAABBundle()
		{
			if (!string.IsNullOrEmpty(gitlabAabVersion))
			{
				return gitlabAabVersion;
			}
			else if (!string.IsNullOrEmpty(config.aabVersion.ToString()))
			{
				return config.aabVersion.ToString();
			}
			return "0";
		}

		/// <summary>
		/// Show dialog để nhập Pipeline Trigger Token
		/// </summary>
		private void ShowPipelineTriggerTokenDialog()
		{
			var hasExistingToken = !string.IsNullOrEmpty(config.triggerToken);
			var title = hasExistingToken ? "Update Pipeline Trigger Token" : "Set Pipeline Trigger Token";
			var message = hasExistingToken
				? "Enter new Pipeline Trigger Token (leave empty to remove):"
				: "Enter Pipeline Trigger Token for API-based pipeline triggering:\n\n" +
				  "1. Go to GitLab → Settings → CI/CD → Pipeline triggers\n" +
				  "2. Create a new trigger token\n" +
				  "3. Copy the token and paste it here\n\n" +
				  "This token is used for Clear Library Cache operations.";

			var newToken = EditorInputDialog.Show(title, message, hasExistingToken ? "" : config.triggerToken);

			if (newToken != null) // User didn't cancel
			{
				if (string.IsNullOrEmpty(newToken))
				{
					// Remove token
					config.triggerToken = "";
					SaveConfiguration();
					uiState.SetSuccess("🗑️ Pipeline Trigger Token removed");
				}
				else
				{
					// Set new token
					config.triggerToken = newToken;
					SaveConfiguration();
					uiState.SetSuccess("✅ Pipeline Trigger Token configured successfully!");
				}

				Repaint();
			}
		}
	}
}
