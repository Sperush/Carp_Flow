using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using System.Threading.Tasks;
using GitLabRemoteBuild;
using System; // Add reference to GitLabRemoteBuild namespace

namespace GitLabCICD
{
	/// <summary>
	/// Unity Editor Window for managing GitLab CI/CD variables
	/// Uses shared config from GitLabRemoteBuildConfigManager (environment variables with auto-detected prefix)
	/// </summary>
	public class GitLabCICDVariablesWindow : EditorWindow
	{
		private GitLabSettings settings;
		private GitLabApiClient apiClient;
		private EditorUIState uiState;
		private List<GitLabVariable> variables;

		// Config info for display
		private string configPrefix;
		private string configSource;

		// Auto-sync flag to prevent multiple auto-sync calls
		private bool hasAutoSynced = false;

		// UI Constants
		private const float BUTTON_HEIGHT = 25f;
		private const float FIELD_HEIGHT = 20f;
		private const float SPACING = 5f;
		private const float MIN_COLUMN_WIDTH = 100f;
		private const float FIXED_COLUMNS_WIDTH = 310f; // Type(80) + Protected(70) + Masked(60) + Actions(100)

		// Styles
		private GUIStyle headerStyle;
		private GUIStyle errorStyle;
		private GUIStyle successStyle;
		private GUIStyle loadingStyle;

		[MenuItem("GitLab CI-CD/CI-CD Variables Manager", priority = 15)]
		public static void ShowWindow()
		{
			var window = GetWindow<GitLabCICDVariablesWindow>("GitLab CI/CI-CD Variables");
			window.minSize = new Vector2(800, 600);
			window.Show();
		}

		private void OnEnable()
		{
			InitializeData();
			LoadSettingsFromSharedConfig();

			// Auto-sync variables on first open if settings are valid
			if (!hasAutoSynced && settings.IsValid())
			{
				hasAutoSynced = true;
				Debug.Log("[GitLabCICDVariablesWindow] Auto-syncing CI/CD variables on window open...");
				_ = LoadVariablesAsync();
			}
			else if (!settings.IsValid())
			{
				Debug.LogWarning("[GitLabCICDVariablesWindow] Skipping auto-sync: GitLab connection settings not configured");
			}
		}

		private void OnDisable()
		{
			// Reset auto-sync flag when window is closed
			// This allows auto-sync to happen again when window is reopened
			hasAutoSynced = false;

			// No need to save settings - they come from environment variables
			// Settings are read-only in this window
		}

		private void InitializeData()
		{
			settings = new GitLabSettings();
			uiState = new EditorUIState();
			variables = new List<GitLabVariable>();

			// Get config info for display
			configPrefix = GitLabRemoteBuildConfigManager.GetProjectPrefix();
			configSource = "EditorPrefs (project-specific)";
		}

		private void InitializeStyles()
		{
			if (headerStyle == null)
			{
				headerStyle = new GUIStyle(EditorStyles.boldLabel)
				{
					fontSize = 14,
					alignment = TextAnchor.MiddleCenter
				};
			}

			if (errorStyle == null)
			{
				errorStyle = new GUIStyle(EditorStyles.helpBox)
				{
					normal = { textColor = Color.red }
				};
			}

			if (successStyle == null)
			{
				successStyle = new GUIStyle(EditorStyles.helpBox)
				{
					normal = { textColor = Color.green }
				};
			}

			if (loadingStyle == null)
			{
				loadingStyle = new GUIStyle(EditorStyles.helpBox)
				{
					normal = { textColor = Color.yellow }
				};
			}
		}

		private void OnGUI()
		{
			InitializeStyles();

			// Check if any dialog is open for modal behavior
			bool isDialogOpen = uiState.showAddVariableDialog || uiState.showEditVariableDialog ||
								uiState.showDeleteConfirmation || uiState.showSyncProgressDialog;

			// Disable GUI interaction when dialog is open
			GUI.enabled = !isDialogOpen;

			EditorGUILayout.BeginVertical();

			DrawHeader();
			DrawConnectionSettings();
			DrawStatusMessage();
			DrawActionButtons();
			DrawVariablesList();

			EditorGUILayout.EndVertical();

			// Re-enable GUI for dialogs
			GUI.enabled = true;

			// Handle dialogs - these will be drawn on top and be interactive
			if (uiState.showAddVariableDialog)
				DrawAddVariableDialog();
			if (uiState.showEditVariableDialog)
				DrawEditVariableDialog();
			if (uiState.showDeleteConfirmation)
				DrawDeleteConfirmationDialog();
			if (uiState.showSyncProgressDialog)
				DrawSyncProgressDialog();

			// Handle keyboard input for dialogs
			HandleDialogKeyboardInput();
		}

		private void DrawHeader()
		{
			EditorGUILayout.Space();
			EditorGUILayout.LabelField("GitLab CICD/CD Variables Manager", headerStyle);
			EditorGUILayout.Space();
		}

		private void DrawConnectionSettings()
		{
			EditorGUILayout.LabelField("Connection Settings", EditorStyles.boldLabel);
			EditorGUILayout.LabelField("(Read from shared config - Environment Variables)", EditorStyles.miniLabel);

			EditorGUILayout.BeginVertical("box");

			// Show config source info
			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField("Config Prefix:", GUILayout.Width(120));
			EditorGUILayout.LabelField(configPrefix, EditorStyles.boldLabel);
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField("Prefix Source:", GUILayout.Width(120));
			EditorGUILayout.LabelField(configSource, EditorStyles.miniLabel);
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space();

			// Warning if config is not set
			if (string.IsNullOrEmpty(settings.projectId) || string.IsNullOrEmpty(settings.accessToken))
			{
				EditorGUILayout.HelpBox(
					"⚠️ WARNING: Environment variables are not set!\n\n" +
					"Settings will appear empty or incorrect until you setup environment variables.\n\n" +
					"Click 'Open Environment Variables Guide' button below to setup.",
					MessageType.Warning
				);
				EditorGUILayout.Space();
			}

			// Display settings (read-only)
			GUI.enabled = false;

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.TextField("GitLab URL:", settings.gitlabUrl);
			var urlValidation = GitLabCICDUtilities.ValidateGitLabUrl(settings.gitlabUrl);
			if (!urlValidation.isValid && !string.IsNullOrEmpty(settings.gitlabUrl))
			{
				EditorGUILayout.LabelField("⚠", GUILayout.Width(20));
			}
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.TextField("Project ID:", settings.projectId);
			var projectValidation = GitLabCICDUtilities.ValidateProjectId(settings.projectId);
			if (!projectValidation.isValid && !string.IsNullOrEmpty(settings.projectId))
			{
				EditorGUILayout.LabelField("⚠", GUILayout.Width(20));
			}
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.PasswordField("Access Token:", settings.accessToken);
			var tokenValidation = GitLabCICDUtilities.ValidateAccessToken(settings.accessToken);
			if (!tokenValidation.isValid && !string.IsNullOrEmpty(settings.accessToken))
			{
				EditorGUILayout.LabelField("⚠", GUILayout.Width(20));
			}
			EditorGUILayout.EndHorizontal();

			GUI.enabled = true;

			EditorGUILayout.Space();

			EditorGUILayout.BeginHorizontal();

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space();

			EditorGUILayout.EndVertical();
			EditorGUILayout.Space();
		}

		private void DrawStatusMessage()
		{
			if (!string.IsNullOrEmpty(uiState.statusMessage))
			{
				GUIStyle style = uiState.currentOperation switch
				{
					OperationState.Error => errorStyle,
					OperationState.Success => successStyle,
					OperationState.Loading => loadingStyle,
					_ => EditorStyles.helpBox
				};

				EditorGUILayout.LabelField(uiState.statusMessage, style);
				EditorGUILayout.Space();
			}
		}

		private void DrawActionButtons()
		{
			// First row of buttons
			EditorGUILayout.BeginHorizontal();

			// Reload config button
			if (GUILayout.Button("🔄 Reload Config", GUILayout.Height(BUTTON_HEIGHT), GUILayout.Width(120)))
			{
				LoadSettingsFromSharedConfig();
				uiState.SetSuccess("Config reloaded from environment variables");
			}

			GUI.enabled = settings.IsValid() && uiState.currentOperation != OperationState.Loading;

			if (GUILayout.Button("Test Connection", GUILayout.Height(BUTTON_HEIGHT)))
			{
				_ = TestConnectionAsync();
			}

			if (GUILayout.Button("Sync CI/CD Variables", GUILayout.Height(BUTTON_HEIGHT)))
			{
				_ = LoadVariablesAsync();
			}

			GUI.enabled = uiState.currentOperation != OperationState.Loading;

			if (GUILayout.Button("Add New Variable", GUILayout.Height(BUTTON_HEIGHT)))
			{
				OpenAddVariableDialog();
			}

			GUI.enabled = true;

			EditorGUILayout.EndHorizontal();

			// Second row - Sync Local Variables button
			EditorGUILayout.BeginHorizontal();

			GUI.enabled = settings.IsValid() && uiState.currentOperation != OperationState.Loading;

			// Sync Local Variables to Remote button
			if (GUILayout.Button("📤 Sync Local Variables to Remote", GUILayout.Height(BUTTON_HEIGHT)))
			{
				_ = SyncLocalVariablesToGitLabAsync();
			}

			GUI.enabled = true;

			EditorGUILayout.EndHorizontal();
			EditorGUILayout.Space();
		}

		private void DrawVariablesList()
		{
			if (variables.Count == 0)
			{
				EditorGUILayout.LabelField("No variables loaded. Click 'Sync CI/CD Variables' to fetch from GitLab.", EditorStyles.centeredGreyMiniLabel);
				return;
			}

			EditorGUILayout.LabelField($"Variables ({variables.Count})", EditorStyles.boldLabel);

			// Calculate dynamic column widths based on window size
			float availableWidth = position.width - 40; // Account for padding and scrollbar
			float dynamicColumnWidth = Mathf.Max(MIN_COLUMN_WIDTH, (availableWidth - FIXED_COLUMNS_WIDTH) / 2);

			// Table header
			EditorGUILayout.BeginHorizontal("box");
			EditorGUILayout.LabelField("Key", EditorStyles.boldLabel, GUILayout.Width(dynamicColumnWidth));
			EditorGUILayout.LabelField("Value", EditorStyles.boldLabel, GUILayout.Width(dynamicColumnWidth));
			EditorGUILayout.LabelField("Type", EditorStyles.boldLabel, GUILayout.Width(80));
			EditorGUILayout.LabelField("Protected", EditorStyles.boldLabel, GUILayout.Width(70));
			EditorGUILayout.LabelField("Masked", EditorStyles.boldLabel, GUILayout.Width(60));
			EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel, GUILayout.Width(100));
			EditorGUILayout.EndHorizontal();

			// Variables list with scroll
			uiState.scrollPosition = EditorGUILayout.BeginScrollView(uiState.scrollPosition);

			// Group variables by category
			var groupedVariables = GroupVariablesByCategory(variables);

			// Draw each group with separator
			bool isFirstGroup = true;
			foreach (var group in groupedVariables)
			{
				// Draw separator line before each group (except first)
				if (!isFirstGroup)
				{
					DrawGroupSeparator();
				}
				isFirstGroup = false;

				// Draw group header
				DrawGroupHeader(group.Key, group.Value.Count);

				// Draw variables in this group
				foreach (var variable in group.Value)
				{
					int originalIndex = variables.IndexOf(variable);
					DrawVariableRow(variable, originalIndex, dynamicColumnWidth);
				}
			}

			EditorGUILayout.EndScrollView();
		}

		/// <summary>
		/// Group variables by category based on key patterns
		/// </summary>
		private Dictionary<string, List<GitLabVariable>> GroupVariablesByCategory(List<GitLabVariable> vars)
		{
			var groups = new Dictionary<string, List<GitLabVariable>>();

			foreach (var variable in vars)
			{
				string category = DetermineVariableCategory(variable.key);

				if (!groups.ContainsKey(category))
				{
					groups[category] = new List<GitLabVariable>();
				}

				groups[category].Add(variable);
			}

			// Sort groups by predefined order
			var orderedGroups = new Dictionary<string, List<GitLabVariable>>();
			string[] categoryOrder = new string[]
			{
				"Version Management",
				"Project Settings",
				"Android Keystore",
				"Slack/Notification",
				"Build Configuration",
				"Authentication",
				"Mobile App Store",
			};

			foreach (var category in categoryOrder)
			{
				if (groups.ContainsKey(category))
				{
					orderedGroups[category] = groups[category];
				}
			}

			return orderedGroups;
		}

		/// <summary>
		/// Determine category for a variable based on its key
		/// </summary>
		private string DetermineVariableCategory(string key)
		{
			// Version Management
			if (key.EndsWith("_VERSION"))
				return "Version Management";

			// Build Configuration
			if (key.StartsWith("ADD_") || key.StartsWith("REMOVE_") || key.Contains("_DEFINE_"))
				return "Build Configuration";

			// Slack/Notification
			if (key.StartsWith("SLACK_") || key.StartsWith("NOTIFY_"))
				return "Slack/Notification";

			// Authentication
			if (key.Contains("_TOKEN") || key.Contains("_API_"))
				return "Authentication";

			// Android Keystore
			if (key.StartsWith("KEYSTORE_") || key.StartsWith("KEY_"))
				return "Android Keystore";

			// Mobile App Store (iOS + Android)
			if (key.StartsWith("APP_STORE_") || key.StartsWith("IOS_") || key.StartsWith("GOOGLE_PLAY_") || key.StartsWith("GCP_SA_KEY"))
				return "Mobile App Store";

			// Project Settings
			if (key.StartsWith("PROJECT_"))
				return "Project Settings";

			// Default
			return "Other";
		}

		/// <summary>
		/// Check if a variable contains sensitive data that should be masked in UI and protected from editing
		/// Returns TRUE for sensitive variables (tokens, passwords, keys, etc.)
		/// Returns FALSE for normal variables (versions, flags, project settings, etc.)
		/// </summary>
		private bool IsSensitiveVariable(string key)
		{
			if (string.IsNullOrEmpty(key))
				return false;

			string keyUpper = key.ToUpper();

			// Keys (base64 encoded or otherwise)
			if (keyUpper.Contains("BASE64") || keyUpper.Contains("APP_STORE"))
				return true;

			return false;
		}

		/// <summary>
		/// Check if a variable should be masked when syncing to GitLab
		/// </summary>
		private bool ShouldMaskVariable(string key)
		{
			// All sensitive variables should be masked
			return IsSensitiveVariable(key);
		}

		/// <summary>
		/// Draw separator line between groups
		/// </summary>
		private void DrawGroupSeparator()
		{
			EditorGUILayout.Space(10);

			// Draw a horizontal line
			Rect rect = EditorGUILayout.GetControlRect(false, 2);
			EditorGUI.DrawRect(rect, new Color(0.5f, 0.5f, 0.5f, 0.5f));

			EditorGUILayout.Space(5);
		}

		/// <summary>
		/// Draw group header with category name and count
		/// </summary>
		private void DrawGroupHeader(string categoryName, int count)
		{
			// Create a style for group header
			var headerStyle = new GUIStyle(EditorStyles.boldLabel)
			{
				fontSize = 12,
				normal = { textColor = new Color(0.3f, 0.6f, 0.9f) }
			};

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField($"📁 {categoryName} ({count})", headerStyle);
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space(3);
		}

		private void DrawVariableRow(GitLabVariable variable, int index, float columnWidth)
		{
			EditorGUILayout.BeginHorizontal("box");

			// Key
			EditorGUILayout.LabelField(variable.key, GUILayout.Width(columnWidth));

			// Check if this is a sensitive variable (tokens, passwords, keys, etc.)
			bool isSensitive = IsSensitiveVariable(variable.key);

			// Value - ALWAYS mask sensitive variables, ALWAYS show real value for non-sensitive variables
			// Ignore uiState.maskSensitiveValues toggle and variable.masked flag from GitLab
			string displayValue = GitLabCICDUtilities.FormatVariableValue(
				variable.value,
				isSensitive,  // Mask if sensitive, show if not sensitive
				variable.key
			);
			EditorGUILayout.LabelField(displayValue, GUILayout.Width(columnWidth));

			// Type
			EditorGUILayout.LabelField(GitLabVariableTypes.GetDisplayName(variable.variable_type), GUILayout.Width(80));

			// Protected
			EditorGUILayout.LabelField(variable.@protected ? "Yes" : "No", GUILayout.Width(70));

			// Masked
			EditorGUILayout.LabelField(variable.masked ? "Yes" : "No", GUILayout.Width(60));

			// Actions
			EditorGUILayout.BeginHorizontal(GUILayout.Width(100));

			// CRITICAL FIX: Save current GUI.enabled state before modifying
			bool previousGUIEnabled = GUI.enabled;

			// Disable Edit button for sensitive variables
			GUI.enabled = previousGUIEnabled && !isSensitive;

			if (GUILayout.Button(new GUIContent("Edit", isSensitive ? "Cannot edit sensitive credentials directly" : ""), GUILayout.Width(45)))
			{
				OpenEditVariableDialog(index);
			}

			// CRITICAL FIX: Restore previous GUI.enabled state instead of forcing true
			GUI.enabled = previousGUIEnabled;

			if (GUILayout.Button("Del", GUILayout.Width(45)))
			{
				OpenDeleteConfirmationDialog(index);
			}

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.EndHorizontal();
		}

		#region Dialog Methods

		private void DrawModalOverlay(Rect dialogRect)
		{
			// Draw semi-transparent overlay to block interaction with background
			var overlayRect = new Rect(0, 0, position.width, position.height);
			var overlayColor = new Color(0, 0, 0, 0.5f);
			EditorGUI.DrawRect(overlayRect, overlayColor);

			// CRITICAL FIX: Only block mouse events OUTSIDE the dialog rect
			// This allows dialog buttons to receive clicks while blocking background UI
			if (overlayRect.Contains(Event.current.mousePosition) && !dialogRect.Contains(Event.current.mousePosition))
			{
				// Consume all mouse events (clicks, drags, scrolls, etc.)
				if (Event.current.type == EventType.MouseDown ||
					Event.current.type == EventType.MouseUp ||
					Event.current.type == EventType.MouseDrag ||
					Event.current.type == EventType.ScrollWheel ||
					Event.current.type == EventType.MouseMove)
				{
					Event.current.Use();
				}
			}
		}

		private void DrawAddVariableDialog()
		{
			var rect = new Rect(position.width / 2 - 200, position.height / 2 - 150, 400, 300);

			// Draw semi-transparent overlay (pass dialog rect to exclude it from event blocking)
			DrawModalOverlay(rect);

			// Draw dialog with proper window style
			GUI.Box(rect, "", "window");
			GUILayout.BeginArea(new Rect(rect.x + 10, rect.y + 20, rect.width - 20, rect.height - 30));

			EditorGUILayout.LabelField("Add New Variable", EditorStyles.boldLabel);

			EditorGUILayout.Space();

			EditorGUILayout.BeginHorizontal();
			uiState.newVariable.key = EditorGUILayout.TextField("Key:", uiState.newVariable.key);
			if (GUILayout.Button("Sanitize", GUILayout.Width(70)))
			{
				uiState.newVariable.key = GitLabCICDUtilities.SanitizeVariableKey(uiState.newVariable.key);
			}
			EditorGUILayout.EndHorizontal();

			uiState.newVariable.value = EditorGUILayout.TextArea(uiState.newVariable.value, GUILayout.Height(60));

			int typeIndex = System.Array.IndexOf(GitLabVariableTypes.All, uiState.newVariable.variable_type);
			typeIndex = EditorGUILayout.Popup("Type:", typeIndex, System.Array.ConvertAll(GitLabVariableTypes.All, GitLabVariableTypes.GetDisplayName));
			if (typeIndex >= 0) uiState.newVariable.variable_type = GitLabVariableTypes.All[typeIndex];

			uiState.newVariable.@protected = EditorGUILayout.Toggle("Protected:", uiState.newVariable.@protected);
			uiState.newVariable.masked = EditorGUILayout.Toggle("Masked:", uiState.newVariable.masked);
			uiState.newVariable.environment_scope = EditorGUILayout.TextField("Environment Scope:", uiState.newVariable.environment_scope);
			uiState.newVariable.description = EditorGUILayout.TextField("Description:", uiState.newVariable.description);

			EditorGUILayout.Space();

			EditorGUILayout.BeginHorizontal();

			if (GUILayout.Button("Create"))
			{
				var validation = ValidateVariable(uiState.newVariable);
				if (validation.isValid)
				{
					_ = CreateVariableAsync(uiState.newVariable);
					CloseAddVariableDialog();
				}
				else
				{
					uiState.SetError(validation.errorMessage);
				}
			}

			if (GUILayout.Button("Cancel"))
			{
				CloseAddVariableDialog();
			}

			EditorGUILayout.EndHorizontal();

			GUILayout.EndArea();
		}

		/// <summary>
		/// Open Add Variable Dialog with fresh state
		/// </summary>
		private void OpenAddVariableDialog()
		{
			uiState.newVariable = new GitLabVariable();
			uiState.showAddVariableDialog = true;
		}

		/// <summary>
		/// Close Add Variable Dialog and reset state to prevent stale data
		/// </summary>
		private void CloseAddVariableDialog()
		{
			// CRITICAL: Clear GUI focus to prevent Unity from caching control values
			GUI.FocusControl(null);
			EditorGUIUtility.editingTextField = false;

			uiState.showAddVariableDialog = false;
			uiState.newVariable = new GitLabVariable();

			// Force repaint to ensure UI updates immediately
			Repaint();
		}

		private void DrawEditVariableDialog()
		{
			// CRITICAL: Null check to prevent drawing with stale data
			if (uiState.editingVariable == null)
			{
				Debug.LogError("[GitLabCICDVariablesWindow] DrawEditVariableDialog called with null editingVariable!");
				CloseEditVariableDialog();
				return;
			}

			// DEBUG: Log current editing variable on first draw (Layout event)
			if (Event.current.type == EventType.Layout)
			{
				Debug.Log($"[GitLabCICDVariablesWindow] Drawing Edit Dialog - key='{uiState.editingVariable.key}', value='{uiState.editingVariable.value}'");
			}

			var rect = new Rect(position.width / 2 - 200, position.height / 2 - 150, 400, 300);

			// Draw semi-transparent overlay (pass dialog rect to exclude it from event blocking)
			DrawModalOverlay(rect);

			// Draw dialog with proper window style
			GUI.Box(rect, "", "window");
			GUILayout.BeginArea(new Rect(rect.x + 10, rect.y + 20, rect.width - 20, rect.height - 30));

			EditorGUILayout.LabelField("Edit Variable", EditorStyles.boldLabel);

			EditorGUILayout.Space();

			EditorGUILayout.LabelField("Key:", uiState.editingVariable.key);
			uiState.editingVariable.value = EditorGUILayout.TextArea(uiState.editingVariable.value, GUILayout.Height(60));

			int typeIndex = System.Array.IndexOf(GitLabVariableTypes.All, uiState.editingVariable.variable_type);
			typeIndex = EditorGUILayout.Popup("Type:", typeIndex, System.Array.ConvertAll(GitLabVariableTypes.All, GitLabVariableTypes.GetDisplayName));
			if (typeIndex >= 0) uiState.editingVariable.variable_type = GitLabVariableTypes.All[typeIndex];

			uiState.editingVariable.@protected = EditorGUILayout.Toggle("Protected:", uiState.editingVariable.@protected);
			uiState.editingVariable.masked = EditorGUILayout.Toggle("Masked:", uiState.editingVariable.masked);
			uiState.editingVariable.environment_scope = EditorGUILayout.TextField("Environment Scope:", uiState.editingVariable.environment_scope);
			uiState.editingVariable.description = EditorGUILayout.TextField("Description:", uiState.editingVariable.description);

			EditorGUILayout.Space();

			EditorGUILayout.BeginHorizontal();

			if (GUILayout.Button("Update"))
			{
				var validation = ValidateVariable(uiState.editingVariable, true);
				if (validation.isValid)
				{
					_ = UpdateVariableAsync(uiState.editingVariable);
					CloseEditVariableDialog();
				}
				else
				{
					uiState.SetError(validation.errorMessage);
				}
			}

			if (GUILayout.Button("Cancel"))
			{
				CloseEditVariableDialog();
			}

			EditorGUILayout.EndHorizontal();

			GUILayout.EndArea();
		}

		/// <summary>
		/// Open Edit Variable Dialog with fresh cloned data
		/// </summary>
		private void OpenEditVariableDialog(int variableIndex)
		{
			if (variableIndex < 0 || variableIndex >= variables.Count)
			{
				Debug.LogError($"[GitLabCICDVariablesWindow] Invalid variable index: {variableIndex}");
				return;
			}

			var variable = variables[variableIndex];
			Debug.Log($"[GitLabCICDVariablesWindow] Opening Edit Dialog for variable '{variable.key}' with value: '{variable.value}'");

			uiState.selectedVariableIndex = variableIndex;
			uiState.editingVariable = variable.Clone();
			uiState.showEditVariableDialog = true;

			Debug.Log($"[GitLabCICDVariablesWindow] editingVariable set to: key='{uiState.editingVariable.key}', value='{uiState.editingVariable.value}'");
		}

		/// <summary>
		/// Close Edit Variable Dialog and reset state to prevent stale data
		/// </summary>
		private void CloseEditVariableDialog()
		{
			Debug.Log($"[GitLabCICDVariablesWindow] Closing Edit Dialog. Current editingVariable: {(uiState.editingVariable != null ? $"key='{uiState.editingVariable.key}', value='{uiState.editingVariable.value}'" : "null")}");

			// CRITICAL: Clear GUI focus to prevent Unity from caching control values
			GUI.FocusControl(null);
			EditorGUIUtility.editingTextField = false;

			uiState.showEditVariableDialog = false;
			uiState.editingVariable = null;
			uiState.selectedVariableIndex = -1;

			// Force repaint to ensure UI updates immediately
			Repaint();

			Debug.Log("[GitLabCICDVariablesWindow] Edit Dialog closed. editingVariable reset to null.");
		}

		private void DrawDeleteConfirmationDialog()
		{
			var rect = new Rect(position.width / 2 - 150, position.height / 2 - 75, 300, 150);

			// Draw semi-transparent overlay (pass dialog rect to exclude it from event blocking)
			DrawModalOverlay(rect);

			// Draw dialog with proper window style
			GUI.Box(rect, "", "window");
			GUILayout.BeginArea(new Rect(rect.x + 10, rect.y + 20, rect.width - 20, rect.height - 30));

			EditorGUILayout.LabelField("Confirm Delete", EditorStyles.boldLabel);

			EditorGUILayout.Space();

			var variable = variables[uiState.selectedVariableIndex];
			EditorGUILayout.LabelField($"Are you sure you want to delete the variable:", EditorStyles.wordWrappedLabel);
			EditorGUILayout.LabelField($"'{variable.key}'?", EditorStyles.boldLabel);

			EditorGUILayout.Space();

			EditorGUILayout.BeginHorizontal();

			if (GUILayout.Button("Delete", GUILayout.Height(30)))
			{
				_ = DeleteVariableAsync(variable.key);
				CloseDeleteConfirmationDialog();
			}

			if (GUILayout.Button("Cancel", GUILayout.Height(30)))
			{
				CloseDeleteConfirmationDialog();
			}

			EditorGUILayout.EndHorizontal();

			GUILayout.EndArea();
		}

		/// <summary>
		/// Open Delete Confirmation Dialog for a specific variable
		/// </summary>
		private void OpenDeleteConfirmationDialog(int variableIndex)
		{
			if (variableIndex < 0 || variableIndex >= variables.Count)
			{
				Debug.LogError($"[GitLabCICDVariablesWindow] Invalid variable index: {variableIndex}");
				return;
			}

			uiState.selectedVariableIndex = variableIndex;
			uiState.showDeleteConfirmation = true;
		}

		/// <summary>
		/// Close Delete Confirmation Dialog and reset state to prevent stale data
		/// </summary>
		private void CloseDeleteConfirmationDialog()
		{
			uiState.showDeleteConfirmation = false;
			uiState.selectedVariableIndex = -1;
		}

		#endregion

		#region Async Methods

		private async Task TestConnectionAsync()
		{
			// Validate settings before attempting connection
			var urlValidation = GitLabCICDUtilities.ValidateGitLabUrl(settings.gitlabUrl);
			if (!urlValidation.isValid)
			{
				uiState.SetError($"Invalid GitLab URL: {urlValidation.errorMessage}");
				return;
			}

			var projectValidation = GitLabCICDUtilities.ValidateProjectId(settings.projectId);
			if (!projectValidation.isValid)
			{
				uiState.SetError($"Invalid Project ID: {projectValidation.errorMessage}");
				return;
			}

			var tokenValidation = GitLabCICDUtilities.ValidateAccessToken(settings.accessToken);
			if (!tokenValidation.isValid)
			{
				uiState.SetError($"Invalid Access Token: {tokenValidation.errorMessage}");
				return;
			}

			uiState.SetLoading("Testing connection...");
			apiClient = new GitLabApiClient(settings);

			try
			{
				var response = await apiClient.TestConnectionAsync();

				if (response.success)
				{
					uiState.SetSuccess("Connection successful! GitLab API is accessible.");
				}
				else
				{
					string friendlyError = GitLabCICDUtilities.GetFriendlyErrorMessage(response.error, response.statusCode);
					uiState.SetError($"Connection failed: {friendlyError}");
				}
			}
			catch (System.Exception ex)
			{
				uiState.SetError($"Connection error: {ex.Message}");
			}

			Repaint();
		}

		private async Task LoadVariablesAsync()
		{
			if (!settings.IsValid())
			{
				uiState.SetError("Please fill in all required connection settings.");
				return;
			}

			uiState.SetLoading("Loading variables...");
			apiClient = new GitLabApiClient(settings);

			try
			{
				var response = await apiClient.GetVariablesAsync();

				if (response.success)
				{
					variables = response.data ?? new List<GitLabVariable>();
					uiState.SetSuccess($"Loaded {variables.Count} variables successfully.");
				}
				else
				{
					uiState.SetError($"Failed to load variables: {response.error}");
				}
			}
			catch (System.Exception ex)
			{
				uiState.SetError($"Error loading variables: {ex.Message}");
			}

			Repaint();
		}

		private async Task CreateVariableAsync(GitLabVariable variable)
		{
			uiState.SetLoading("Creating variable...");

			try
			{
				// Auto-mask sensitive variables before creating
				if (IsSensitiveVariable(variable.key))
				{
					variable.masked = true;
					Debug.Log($"[GitLabCICDVariablesWindow] Auto-masking sensitive variable '{variable.key}' before create");
				}

				var response = await apiClient.CreateVariableAsync(variable);

				if (response.success)
				{
					variables.Add(response.data ?? variable); // Use response data or fallback to our variable
					uiState.SetSuccess($"Variable '{variable.key}' created successfully.");

					// Force UI refresh
					Repaint();
				}
				else
				{
					uiState.SetError($"Failed to create variable: {response.error}");
				}
			}
			catch (System.Exception ex)
			{
				uiState.SetError($"Error creating variable: {ex.Message}");
			}

			Repaint();
		}

		private async Task UpdateVariableAsync(GitLabVariable variable)
		{
			uiState.SetLoading("Updating variable...");

			try
			{
				// Auto-mask sensitive variables before updating
				if (IsSensitiveVariable(variable.key))
				{
					variable.masked = true;
					Debug.Log($"[GitLabCICDVariablesWindow] Auto-masking sensitive variable '{variable.key}' before update");
				}

				var response = await apiClient.UpdateVariableAsync(variable);

				if (response.success)
				{
					// Update the variable in our local list
					var index = variables.FindIndex(v => v.key == variable.key);
					if (index >= 0)
					{
						variables[index] = response.data ?? variable; // Use response data or fallback to our variable
					}
					uiState.SetSuccess($"Variable '{variable.key}' updated successfully.");

					// Force UI refresh
					Repaint();
				}
				else
				{
					uiState.SetError($"Failed to update variable: {response.error}");
				}
			}
			catch (System.Exception ex)
			{
				uiState.SetError($"Error updating variable: {ex.Message}");
			}

			Repaint();
		}

		private async Task DeleteVariableAsync(string variableKey)
		{
			uiState.SetLoading("Deleting variable...");

			try
			{
				var response = await apiClient.DeleteVariableAsync(variableKey);

				if (response.success)
				{
					variables.RemoveAll(v => v.key == variableKey);
					uiState.SetSuccess($"Variable '{variableKey}' deleted successfully.");

					// Force UI refresh
					Repaint();
				}
				else
				{
					uiState.SetError($"Failed to delete variable: {response.error}");
				}
			}
			catch (System.Exception ex)
			{
				uiState.SetError($"Error deleting variable: {ex.Message}");
			}

			Repaint();
		}

		#endregion

		#region Validation and Utility Methods

		private ValidationResult ValidateVariable(GitLabVariable variable, bool isEdit = false)
		{
			// Validate key
			var keyValidation = GitLabCICDUtilities.ValidateVariableKey(variable.key);
			if (!keyValidation.isValid)
			{
				return keyValidation;
			}

			// Check for duplicate keys (only for new variables)
			if (!isEdit && variables.Any(v => v.key == variable.key))
			{
				return ValidationResult.Invalid($"Variable with key '{variable.key}' already exists.");
			}

			// Validate value
			var valueValidation = GitLabCICDUtilities.ValidateVariableValue(variable.value);
			if (!valueValidation.isValid)
			{
				return valueValidation;
			}

			// Set default environment scope if empty
			if (string.IsNullOrWhiteSpace(variable.environment_scope))
			{
				variable.environment_scope = "*";
			}

			// Validate variable type
			if (!GitLabVariableTypes.All.Contains(variable.variable_type))
			{
				variable.variable_type = GitLabVariableTypes.ENV_VAR;
			}

			return ValidationResult.Valid();
		}

		/// <summary>
		/// Load settings from shared config (GitLabRemoteBuildConfigManager)
		/// This uses environment variables with auto-detected prefix
		/// </summary>
		private void LoadSettingsFromSharedConfig()
		{
			try
			{
				Debug.Log($"[GitLabCICDVariablesWindow] Loading config from environment variables...");
				Debug.Log($"[GitLabCICDVariablesWindow] Prefix: {configPrefix}");
				Debug.Log($"[GitLabCICDVariablesWindow] Prefix Source: {configSource}");

				// Load config from environment variables
				var config = GitLabRemoteBuildConfigManager.LoadConfig();

				if (config != null)
				{
					settings.projectId = config.projectId;
					settings.accessToken = config.accessToken;
					settings.gitlabUrl = config.gitlabUrl;

					Debug.Log($"[GitLabCICDVariablesWindow] ✅ Loaded config successfully:");
					Debug.Log($"  - GitLab URL: {settings.gitlabUrl}");
					Debug.Log($"  - Project ID: {(string.IsNullOrEmpty(settings.projectId) ? "❌ EMPTY" : settings.projectId)}");
					Debug.Log($"  - Access Token: {(string.IsNullOrEmpty(settings.accessToken) ? "❌ EMPTY" : "✅ SET")}");
				}
				else
				{
					Debug.LogWarning("[GitLabCICDVariablesWindow] ❌ No config found in environment variables");
					Debug.LogWarning($"  Expected env var: {configPrefix}_GITLAB_PROJECT_ID");
				}

				// Check for old EditorPrefs (for debugging)
				string oldProjectId = EditorPrefs.GetString("GitLabCICD_ProjectId", "");
				if (!string.IsNullOrEmpty(oldProjectId))
				{
					Debug.LogWarning($"[GitLabCICDVariablesWindow] ⚠️ Old EditorPrefs found: GitLabCICD_ProjectId = {oldProjectId}");
					Debug.LogWarning("  This should be cleared! Use: Tools → GitLab → Debug → Clear Old EditorPrefs");
				}

				// Group variables settings (not in shared config, use EditorPrefs)
				settings.useGroupVariables = EditorPrefs.GetBool("GitLabCICD_UseGroupVariables", false);
				settings.groupId = EditorPrefs.GetString("GitLabCICD_GroupId", "");
			}
			catch (System.Exception ex)
			{
				Debug.LogError($"[GitLabCICDVariablesWindow] Error loading settings: {ex.Message}");
				Debug.LogError($"  Stack trace: {ex.StackTrace}");
			}
		}

		private void DrawSyncProgressDialog()
		{
			var rect = new Rect(position.width / 2 - 250, position.height / 2 - 150, 500, 300);

			// Draw semi-transparent overlay (pass dialog rect to exclude it from event blocking)
			DrawModalOverlay(rect);

			// Draw dialog with proper window style
			GUI.Box(rect, "", "window");
			GUILayout.BeginArea(new Rect(rect.x + 10, rect.y + 20, rect.width - 20, rect.height - 30));

			EditorGUILayout.LabelField("Syncing Local Variables to GitLab", EditorStyles.boldLabel);
			EditorGUILayout.Space();

			// Progress bar
			var progress = uiState.syncProgress.GetProgress();
			EditorGUI.ProgressBar(
				new Rect(10, 40, rect.width - 40, 20),
				progress,
				uiState.syncProgress.GetProgressText()
			);

			GUILayout.Space(30);

			// Current variable being processed
			EditorGUILayout.LabelField("Current:", EditorStyles.boldLabel);
			EditorGUILayout.LabelField(uiState.syncProgress.currentVariable, EditorStyles.wordWrappedLabel);
			EditorGUILayout.Space();

			// Summary
			EditorGUILayout.LabelField("Progress:", EditorStyles.boldLabel);
			EditorGUILayout.LabelField(uiState.syncProgress.GetSummary(), EditorStyles.wordWrappedLabel);
			EditorGUILayout.Space();

			// Error list (if any)
			if (uiState.syncProgress.errors.Count > 0)
			{
				EditorGUILayout.LabelField("Errors:", EditorStyles.boldLabel);

				// Show first few errors
				int maxErrorsToShow = 3;
				for (int i = 0; i < Math.Min(maxErrorsToShow, uiState.syncProgress.errors.Count); i++)
				{
					EditorGUILayout.LabelField($"• {uiState.syncProgress.errors[i]}", errorStyle);
				}

				if (uiState.syncProgress.errors.Count > maxErrorsToShow)
				{
					EditorGUILayout.LabelField($"... and {uiState.syncProgress.errors.Count - maxErrorsToShow} more errors", EditorStyles.miniLabel);
				}
			}

			GUILayout.EndArea();
		}

		private void HandleDialogKeyboardInput()
		{
			if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
			{
				if (uiState.showAddVariableDialog)
				{
					CloseAddVariableDialog();
					Event.current.Use();
				}
				else if (uiState.showEditVariableDialog)
				{
					CloseEditVariableDialog();
					Event.current.Use();
				}
				else if (uiState.showDeleteConfirmation)
				{
					CloseDeleteConfirmationDialog();
					Event.current.Use();
				}
				// Don't allow closing sync progress dialog with ESC while syncing
			}
		}

		#endregion

		#region Sync Local Variables to GitLab

		/// <summary>
		/// Sync local variables from config files to GitLab remote
		/// Only creates variables that don't exist on remote (no overwrite)
		/// </summary>
		private async Task SyncLocalVariablesToGitLabAsync()
		{
			if (!settings.IsValid())
			{
				uiState.SetError("Please configure GitLab connection settings first.");
				return;
			}

			// Check if config files exist
			if (!GitLabLocalVariablesReader.ConfigFilesExist())
			{
				uiState.SetError("Local config files not found. Please check:\n" +
					"- Assets/cicd/ci/gitlab-variables/variables_config.json\n" +
					"- Assets/cicd/ci/gitlab-variables/variables_config.enc");
				return;
			}

			uiState.SetLoading("Reading local config files...");
			Repaint();

			// Read all variables from local config files
			var localVariables = GitLabLocalVariablesReader.ReadAllVariables();

			if (localVariables == null || localVariables.Count == 0)
			{
				uiState.SetError("No variables found in local config files.");
				return;
			}

			Debug.Log($"[GitLabCICDVariablesWindow] Found {localVariables.Count} variables in local config files");

			// Initialize API client
			apiClient = new GitLabApiClient(settings);

			// Initialize sync progress
			uiState.syncProgress.Reset();
			uiState.syncProgress.totalCount = localVariables.Count;
			uiState.showSyncProgressDialog = true;
			uiState.SetLoading("Syncing variables to GitLab...");
			Repaint();

			// Process each variable
			for (int i = 0; i < localVariables.Count; i++)
			{
				var localVar = localVariables[i];

				try
				{
					// Update progress
					uiState.syncProgress.currentVariable = localVar.key;
					uiState.syncProgress.processedCount = i;
					Repaint();

					// Check if variable already exists on GitLab
					bool exists = await apiClient.CheckVariableExistsAsync(localVar.key);

					if (exists)
					{
						// Skip if already exists
						uiState.syncProgress.skippedCount++;
						Debug.Log($"[GitLabCICDVariablesWindow] Skipped '{localVar.key}' (already exists on remote)");
					}
					else
					{
						// Create new variable on GitLab
						var gitlabVar = localVar.ToGitLabVariable();

						// Apply masking for sensitive variables
						// Priority: 1) masked_and_hidden from local config, 2) auto-detect sensitive keys
						if (localVar.masked_and_hidden || ShouldMaskVariable(localVar.key))
						{
							gitlabVar.masked = true;
							Debug.Log($"[GitLabCICDVariablesWindow] Masking sensitive variable '{localVar.key}'");
						}

						var response = await apiClient.CreateVariableAsync(gitlabVar);

						if (response.success)
						{
							uiState.syncProgress.createdCount++;
							Debug.Log($"[GitLabCICDVariablesWindow] Created '{localVar.key}' on remote (masked: {gitlabVar.masked})");
						}
						else
						{
							uiState.syncProgress.errorCount++;
							string errorMsg = $"'{localVar.key}': {response.error}";
							uiState.syncProgress.errors.Add(errorMsg);
							Debug.LogError($"[GitLabCICDVariablesWindow] Failed to create {errorMsg}");
						}
					}
				}
				catch (Exception ex)
				{
					uiState.syncProgress.errorCount++;
					string errorMsg = $"'{localVar.key}': {ex.Message}";
					uiState.syncProgress.errors.Add(errorMsg);
					Debug.LogError($"[GitLabCICDVariablesWindow] Error processing {errorMsg}");
				}

				// Update processed count
				uiState.syncProgress.processedCount = i + 1;
				Repaint();

				// Small delay to avoid rate limiting
				await Task.Delay(100);
			}

			// Show final results
			string resultMessage = $"Sync completed!\n\n" +
				$"Total: {uiState.syncProgress.totalCount}\n" +
				$"✅ Created: {uiState.syncProgress.createdCount}\n" +
				$"⏭️ Skipped (already exists): {uiState.syncProgress.skippedCount}\n" +
				$"❌ Errors: {uiState.syncProgress.errorCount}";

			if (uiState.syncProgress.errors.Count > 0)
			{
				resultMessage += "\n\nErrors:\n" + string.Join("\n", uiState.syncProgress.errors.ToArray());
				uiState.SetError(resultMessage);
			}
			else
			{
				uiState.SetSuccess(resultMessage);
			}

			// Keep dialog open for a moment to show final results
			await Task.Delay(1000);
			uiState.showSyncProgressDialog = false;

			// Reload variables from GitLab to show updated list
			if (uiState.syncProgress.createdCount > 0)
			{
				await Task.Delay(500);
				await LoadVariablesAsync();
			}

			Repaint();
		}

		#endregion
	}
}
