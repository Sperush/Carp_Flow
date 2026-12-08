using UnityEngine;
using UnityEditor;
using System.Threading.Tasks;
using GitLabRemoteBuild;

namespace GitLabRemoteBuildManager
{
	/// <summary>
	/// Custom EditorWindow for Git user configuration
	/// </summary>
	public class GitUserConfigWindow : EditorWindow
	{
		private string userName = "";
		private string userEmail = "";
		private bool configureGlobally = true;
		private bool isConfiguring = false;
		private string statusMessage = "";
		private MessageType statusType = MessageType.Info;

		private GitLabGitTagManager gitTagManager;
		private System.Action onConfigurationComplete;

		// Auto-population state
		private bool hasExistingConfig = false;
		private string originalName = "";
		private string originalEmail = "";

		public static void ShowWindow(GitLabGitTagManager tagManager, string currentName = "", string currentEmail = "", System.Action onComplete = null)
		{
			var window = GetWindow<GitUserConfigWindow>("Configure Git User");
			window.minSize = new Vector2(450, 380);
			window.maxSize = new Vector2(450, 380);

			window.gitTagManager = tagManager;
			window.userName = currentName ?? "";
			window.userEmail = currentEmail ?? "";
			window.onConfigurationComplete = onComplete;

			// Track if we have existing configuration
			window.hasExistingConfig = !string.IsNullOrEmpty(currentName) || !string.IsNullOrEmpty(currentEmail);
			window.originalName = currentName ?? "";
			window.originalEmail = currentEmail ?? "";

			// Set initial status message based on existing config
			if (window.hasExistingConfig)
			{
				window.statusMessage = "✅ Current Git configuration loaded successfully";
				window.statusType = MessageType.Info;
			}
			else
			{
				window.statusMessage = "ℹ️ No existing Git configuration found. Please enter your details.";
				window.statusType = MessageType.Warning;
			}

			window.Show();
		}

		private void OnGUI()
		{
			EditorGUILayout.Space(10);

			// Title
			EditorGUILayout.LabelField("⚙️ Configure Git User Identity", EditorStyles.boldLabel);
			EditorGUILayout.Space(5);

			// Show different help text based on existing configuration
			if (hasExistingConfig)
			{
				EditorGUILayout.HelpBox(
					"Current Git configuration has been loaded. You can review and modify the values below. " +
					"This information will be used for commits and tags created from Unity Editor.",
					MessageType.Info
				);
			}
			else
			{
				EditorGUILayout.HelpBox(
					"Git user identity is required for creating annotated tags. " +
					"Please enter your information below. This will be used for commits and tags created from Unity Editor.",
					MessageType.Info
				);
			}

			EditorGUILayout.Space(10);

			// Show existing configuration info if available
			if (hasExistingConfig)
			{
				EditorGUILayout.LabelField("📋 Current Configuration:", EditorStyles.boldLabel);
				EditorGUILayout.BeginVertical(EditorStyles.helpBox);
				EditorGUILayout.LabelField($"Name: {(string.IsNullOrEmpty(originalName) ? "Not set" : originalName)}");
				EditorGUILayout.LabelField($"Email: {(string.IsNullOrEmpty(originalEmail) ? "Not set" : originalEmail)}");
				EditorGUILayout.EndVertical();
				EditorGUILayout.Space(5);
			}

			// User Name
			EditorGUILayout.LabelField("User Name:", EditorStyles.boldLabel);
			GUI.enabled = !isConfiguring;
			userName = EditorGUILayout.TextField(userName);
			GUI.enabled = true;

			if (string.IsNullOrEmpty(userName))
			{
				EditorGUILayout.HelpBox("⚠️ User name is required", MessageType.Warning);
			}

			EditorGUILayout.Space(5);

			// User Email
			EditorGUILayout.LabelField("User Email:", EditorStyles.boldLabel);
			GUI.enabled = !isConfiguring;
			userEmail = EditorGUILayout.TextField(userEmail);
			GUI.enabled = true;

			if (string.IsNullOrEmpty(userEmail))
			{
				EditorGUILayout.HelpBox("⚠️ User email is required", MessageType.Warning);
			}
			else if (!IsValidEmail(userEmail))
			{
				EditorGUILayout.HelpBox("⚠️ Invalid email format", MessageType.Warning);
			}

			EditorGUILayout.Space(10);

			// Configuration Scope
			EditorGUILayout.LabelField("Configuration Scope:", EditorStyles.boldLabel);
			GUI.enabled = !isConfiguring;
			configureGlobally = EditorGUILayout.Toggle("Configure Globally", configureGlobally);
			GUI.enabled = true;

			var scopeHelp = configureGlobally
				? "Apply to all Git repositories on this machine"
				: "Apply only to this Unity project repository";
			EditorGUILayout.HelpBox(scopeHelp, MessageType.Info);

			EditorGUILayout.Space(10);

			// Status Message
			if (!string.IsNullOrEmpty(statusMessage))
			{
				EditorGUILayout.HelpBox(statusMessage, statusType);
				EditorGUILayout.Space(5);
			}

			// Buttons
			EditorGUILayout.BeginHorizontal();

			GUI.enabled = !isConfiguring && IsFormValid();
			var configureButtonText = GetConfigureButtonText();
			if (GUILayout.Button(configureButtonText))
			{
				ConfigureGitUser();
			}
			GUI.enabled = true;

			GUI.enabled = !isConfiguring;
			if (GUILayout.Button("❌ Cancel"))
			{
				Close();
			}
			GUI.enabled = true;

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space(10);

			// Auto-fill suggestions
			if (!isConfiguring)
			{
				EditorGUILayout.LabelField("💡 Quick Fill:", EditorStyles.boldLabel);
				EditorGUILayout.BeginHorizontal();

				// System username option
				if (GUILayout.Button("Use System Username"))
				{
					var systemUser = System.Environment.UserName;
					if (!string.IsNullOrEmpty(systemUser))
					{
						userName = systemUser;
						if (string.IsNullOrEmpty(userEmail))
						{
							userEmail = $"{systemUser.Replace(" ", ".").ToLower()}@company.com";
						}
					}
				}

				// Restore original values option (if we had existing config)
				if (hasExistingConfig)
				{
					if (GUILayout.Button("Restore Original"))
					{
						userName = originalName;
						userEmail = originalEmail;
					}
				}

				// Clear fields option
				if (GUILayout.Button("Clear Fields"))
				{
					userName = "";
					userEmail = "";
				}

				EditorGUILayout.EndHorizontal();
			}
		}

		private bool IsFormValid()
		{
			return !string.IsNullOrEmpty(userName) &&
				   !string.IsNullOrEmpty(userEmail) &&
				   IsValidEmail(userEmail);
		}

		private bool IsValidEmail(string email)
		{
			return !string.IsNullOrEmpty(email) &&
				   email.Contains("@") &&
				   email.Contains(".") &&
				   email.IndexOf("@") < email.LastIndexOf(".");
		}

		private string GetConfigureButtonText()
		{
			if (isConfiguring)
				return "⏳ Configuring...";

			if (hasExistingConfig)
			{
				// Check if values have changed
				bool hasChanges = userName != originalName || userEmail != originalEmail;
				return hasChanges ? "💾 Update Git User" : "✅ Confirm Configuration";
			}
			else
			{
				return "✅ Configure Git User";
			}
		}

		private bool HasConfigurationChanged()
		{
			return hasExistingConfig && (userName != originalName || userEmail != originalEmail);
		}

		private async void ConfigureGitUser()
		{
			if (gitTagManager == null) return;

			isConfiguring = true;
			statusMessage = "Configuring Git user...";
			statusType = MessageType.Info;
			Repaint();

			try
			{
				var result = await gitTagManager.ConfigureGitUserAsync(userName, userEmail, configureGlobally);

				if (result.success)
				{
					statusMessage = $"✅ {result.message}";
					statusType = MessageType.Info;

					// Wait a moment to show success message
					await Task.Delay(1500);

					// Notify completion and close
					onConfigurationComplete?.Invoke();
					Close();
				}
				else
				{
					statusMessage = $"❌ Configuration failed: {result.errorMessage}";
					statusType = MessageType.Error;
				}
			}
			catch (System.Exception ex)
			{
				statusMessage = $"❌ Exception: {ex.Message}";
				statusType = MessageType.Error;
			}
			finally
			{
				isConfiguring = false;
				Repaint();
			}
		}
	}
}
