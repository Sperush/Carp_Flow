using System;
using System.Collections.Generic;
using UnityEngine;

namespace GitLabCICD
{
	/// <summary>
	/// Represents a GitLab CI/CD variable
	/// </summary>
	[Serializable]
	public class GitLabVariable
	{
		public string key;
		public string value;
		public string variable_type;
		public bool @protected;
		public bool masked;
		public string environment_scope;
		public string description;

		public GitLabVariable()
		{
			key = "";
			value = "";
			variable_type = "env_var";
			@protected = false;
			masked = false;
			environment_scope = "*";
			description = "";
		}

		public GitLabVariable(string key, string value, string variableType = "env_var",
			bool isProtected = false, bool isMasked = false, string envScope = "*", string desc = "")
		{
			this.key = key;
			this.value = value;
			this.variable_type = variableType;
			this.@protected = isProtected;
			this.masked = isMasked;
			this.environment_scope = envScope;
			this.description = desc;
		}

		public GitLabVariable Clone()
		{
			return new GitLabVariable(key, value, variable_type, @protected, masked, environment_scope, description);
		}
	}

	/// <summary>
	/// Response wrapper for GitLab API calls
	/// </summary>
	[Serializable]
	public class GitLabApiResponse<T>
	{
		public bool success;
		public string error;
		public T data;
		public int statusCode;

		public GitLabApiResponse()
		{
			success = false;
			error = "";
			data = default(T);
			statusCode = 0;
		}
	}

	/// <summary>
	/// GitLab connection settings
	/// </summary>
	[Serializable]
	public class GitLabSettings
	{
		public string projectId;
		public string accessToken;
		public string gitlabUrl;
		public bool useGroupVariables;
		public string groupId;

		public GitLabSettings()
		{
			projectId = "";
			accessToken = "";
			gitlabUrl = "https://gitlab.com";
			useGroupVariables = false;
			groupId = "";
		}

		public bool IsValid()
		{
			return !string.IsNullOrEmpty(projectId) &&
				   !string.IsNullOrEmpty(accessToken) &&
				   !string.IsNullOrEmpty(gitlabUrl);
		}

		public string GetApiBaseUrl()
		{
			string baseUrl = gitlabUrl.TrimEnd('/');
			if (!baseUrl.StartsWith("http://") && !baseUrl.StartsWith("https://"))
			{
				baseUrl = "https://" + baseUrl;
			}
			return baseUrl + "/api/v4";
		}
	}

	/// <summary>
	/// Variable types supported by GitLab
	/// </summary>
	public static class GitLabVariableTypes
	{
		public const string ENV_VAR = "env_var";
		public const string FILE = "file";

		public static readonly string[] All = { ENV_VAR, FILE };

		public static string GetDisplayName(string type)
		{
			switch (type)
			{
				case ENV_VAR:
					return "Environment Variable";
				case FILE:
					return "File";
				default:
					return type;
			}
		}
	}

	/// <summary>
	/// Operation states for UI feedback
	/// </summary>
	public enum OperationState
	{
		Idle,
		Loading,
		Success,
		Error
	}

	/// <summary>
	/// UI state for the editor window
	/// </summary>
	[Serializable]
	public class EditorUIState
	{
		public OperationState currentOperation;
		public string statusMessage;
		public Vector2 scrollPosition;
		public int selectedVariableIndex;
		public bool showAddVariableDialog;
		public bool showEditVariableDialog;
		public bool showDeleteConfirmation;
		public bool showSyncProgressDialog;
		public GitLabVariable editingVariable;
		public GitLabVariable newVariable;
		public bool maskSensitiveValues;

		// Sync progress tracking
		public SyncProgressState syncProgress;

		public EditorUIState()
		{
			currentOperation = OperationState.Idle;
			statusMessage = "";
			scrollPosition = Vector2.zero;
			selectedVariableIndex = -1;
			showAddVariableDialog = false;
			showEditVariableDialog = false;
			showDeleteConfirmation = false;
			showSyncProgressDialog = false;
			editingVariable = null;
			newVariable = new GitLabVariable();
			syncProgress = new SyncProgressState();
		}

		public void Reset()
		{
			currentOperation = OperationState.Idle;
			statusMessage = "";
			selectedVariableIndex = -1;
			showAddVariableDialog = false;
			showEditVariableDialog = false;
			showDeleteConfirmation = false;
			editingVariable = null;
			newVariable = new GitLabVariable();
		}

		public void SetLoading(string message = "Loading...")
		{
			currentOperation = OperationState.Loading;
			statusMessage = message;
		}

		public void SetSuccess(string message)
		{
			currentOperation = OperationState.Success;
			statusMessage = message;
		}

		public void SetError(string message)
		{
			currentOperation = OperationState.Error;
			statusMessage = message;
		}

		public void SetIdle()
		{
			currentOperation = OperationState.Idle;
			statusMessage = "";
		}
	}

	/// <summary>
	/// Validation result for input fields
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
	/// Represents a CI/CD variable from local config files (variables_config.json or variables_config.enc)
	/// Extends GitLabVariable with additional fields for local configuration
	/// </summary>
	[Serializable]
	public class LocalVariableConfig
	{
		public string key;
		public string value;
		public string variable_type;
		public bool @protected;
		public bool masked_and_hidden;  // Local config uses masked_and_hidden instead of masked
		public string environment_scope;
		public bool raw;
		public bool need_manual_enter;  // Indicates if user needs to manually enter value
		public string description;

		public LocalVariableConfig()
		{
			key = "";
			value = "";
			variable_type = "env_var";
			@protected = false;
			masked_and_hidden = false;
			environment_scope = "*";
			raw = false;
			need_manual_enter = false;
			description = "";
		}

		/// <summary>
		/// Convert LocalVariableConfig to GitLabVariable for API calls
		/// Maps masked_and_hidden to masked field
		/// </summary>
		public GitLabVariable ToGitLabVariable()
		{
			return new GitLabVariable
			{
				key = this.key,
				value = this.value,
				variable_type = this.variable_type,
				@protected = this.@protected,
				masked = this.masked_and_hidden,  // Map masked_and_hidden to masked
				environment_scope = this.environment_scope,
				description = this.description
			};
		}
	}

	/// <summary>
	/// Wrapper for array of LocalVariableConfig (for JSON deserialization)
	/// </summary>
	[Serializable]
	public class LocalVariableConfigArrayWrapper
	{
		public LocalVariableConfig[] variables;
	}

	/// <summary>
	/// State for tracking sync progress
	/// </summary>
	[Serializable]
	public class SyncProgressState
	{
		public int totalCount;
		public int processedCount;
		public int createdCount;
		public int skippedCount;
		public int errorCount;
		public string currentVariable;
		public List<string> errors;

		public SyncProgressState()
		{
			Reset();
		}

		public void Reset()
		{
			totalCount = 0;
			processedCount = 0;
			createdCount = 0;
			skippedCount = 0;
			errorCount = 0;
			currentVariable = "";
			errors = new List<string>();
		}

		public float GetProgress()
		{
			if (totalCount == 0) return 0f;
			return (float)processedCount / totalCount;
		}

		public string GetProgressText()
		{
			return $"{processedCount}/{totalCount}";
		}

		public string GetSummary()
		{
			return $"✅ Created: {createdCount}  |  ⏭️ Skipped: {skippedCount}  |  ❌ Errors: {errorCount}";
		}
	}
}
