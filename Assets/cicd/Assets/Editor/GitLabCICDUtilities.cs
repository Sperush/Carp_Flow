using System;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GitLabCICD
{
	/// <summary>
	/// Utility methods for GitLab CI/CD Variables Manager
	/// </summary>
	public static class GitLabCICDUtilities
	{
		/// <summary>
		/// Validates a GitLab project ID
		/// </summary>
		public static ValidationResult ValidateProjectId(string projectId)
		{
			if (string.IsNullOrWhiteSpace(projectId))
			{
				return ValidationResult.Invalid("Project ID cannot be empty.");
			}

			// Project ID can be numeric or in format "group/project"
			if (!Regex.IsMatch(projectId, @"^(\d+|[\w\-\.]+\/[\w\-\.]+)$"))
			{
				return ValidationResult.Invalid("Project ID must be numeric or in format 'group/project'.");
			}

			return ValidationResult.Valid();
		}

		/// <summary>
		/// Validates a GitLab access token
		/// </summary>
		public static ValidationResult ValidateAccessToken(string token)
		{
			if (string.IsNullOrWhiteSpace(token))
			{
				return ValidationResult.Invalid("Access token cannot be empty.");
			}

			// GitLab tokens are typically 20-26 characters long
			if (token.Length < 10)
			{
				return ValidationResult.Invalid("Access token appears to be too short.");
			}

			return ValidationResult.Valid();
		}

		/// <summary>
		/// Validates a GitLab URL
		/// </summary>
		public static ValidationResult ValidateGitLabUrl(string url)
		{
			if (string.IsNullOrWhiteSpace(url))
			{
				return ValidationResult.Invalid("GitLab URL cannot be empty.");
			}

			try
			{
				var uri = new Uri(url);
				if (uri.Scheme != "http" && uri.Scheme != "https")
				{
					return ValidationResult.Invalid("GitLab URL must use HTTP or HTTPS protocol.");
				}
			}
			catch (UriFormatException)
			{
				return ValidationResult.Invalid("Invalid GitLab URL format.");
			}

			return ValidationResult.Valid();
		}

		/// <summary>
		/// Validates a variable key according to GitLab rules
		/// </summary>
		public static ValidationResult ValidateVariableKey(string key)
		{
			if (string.IsNullOrWhiteSpace(key))
			{
				return ValidationResult.Invalid("Variable key cannot be empty.");
			}

			// GitLab variable keys must contain only letters, digits, and underscores
			if (!Regex.IsMatch(key, @"^[A-Za-z_][A-Za-z0-9_]*$"))
			{
				return ValidationResult.Invalid("Variable key can only contain letters, digits, and underscores, and must start with a letter or underscore.");
			}

			if (key.Length > 255)
			{
				return ValidationResult.Invalid("Variable key cannot exceed 255 characters.");
			}

			return ValidationResult.Valid();
		}

		/// <summary>
		/// Validates a variable value
		/// </summary>
		public static ValidationResult ValidateVariableValue(string value)
		{
			if (value == null)
			{
				return ValidationResult.Invalid("Variable value cannot be null.");
			}

			// GitLab allows empty values, but warn about it
			if (string.IsNullOrEmpty(value))
			{
				return ValidationResult.Valid(); // Allow empty values but could add warning
			}

			// Check for reasonable length limits
			if (value.Length > 10000)
			{
				return ValidationResult.Invalid("Variable value is too long (max 10,000 characters).");
			}

			return ValidationResult.Valid();
		}

		/// <summary>
		/// Sanitizes a variable key to make it GitLab-compliant
		/// </summary>
		public static string SanitizeVariableKey(string key)
		{
			if (string.IsNullOrWhiteSpace(key))
				return "";

			// Replace invalid characters with underscores
			string sanitized = Regex.Replace(key.Trim(), @"[^A-Za-z0-9_]", "_");

			// Ensure it starts with a letter or underscore
			if (sanitized.Length > 0 && char.IsDigit(sanitized[0]))
			{
				sanitized = "_" + sanitized;
			}

			// Remove consecutive underscores
			sanitized = Regex.Replace(sanitized, @"_{2,}", "_");

			// Trim underscores from the end
			sanitized = sanitized.TrimEnd('_');

			return sanitized;
		}

		/// <summary>
		/// Determines if a variable key/value pair should be considered sensitive
		/// </summary>
		public static bool IsSensitiveVariable(string key, string value)
		{
			if (string.IsNullOrEmpty(key))
				return false;

			string lowerKey = key.ToLower();

			// Common patterns for sensitive variables
			string[] sensitivePatterns = {
				"password", "passwd", "pwd",
				"token", "key", "secret",
				"api_key", "apikey",
				"private", "credential", "auth",
				"certificate", "cert",
				"signature", "hash"
			};

			foreach (string pattern in sensitivePatterns)
			{
				if (lowerKey.Contains(pattern))
					return true;
			}

			// Check if value looks like a token/key (long alphanumeric string)
			if (!string.IsNullOrEmpty(value) && value.Length > 20 &&
				Regex.IsMatch(value, @"^[A-Za-z0-9+/=_-]+$"))
			{
				return true;
			}

			return false;
		}

		/// <summary>
		/// Formats a variable value for display
		/// </summary>
		public static string FormatVariableValue(string value, bool maskSensitive, string key = "")
		{
			if (string.IsNullOrEmpty(value))
				return "<empty>";

			if (maskSensitive && IsSensitiveVariable(key, value))
			{
				return new string('*', Math.Min(value.Length, 12));
			}

			// Truncate long values for display
			if (value.Length > 50)
			{
				return value.Substring(0, 47) + "...";
			}

			// Replace newlines with visible characters for single-line display
			return value.Replace('\n', '↵').Replace('\r', '↵');
		}

		/// <summary>
		/// Gets a user-friendly error message for common GitLab API errors
		/// </summary>
		public static string GetFriendlyErrorMessage(string apiError, int statusCode)
		{
			if (string.IsNullOrEmpty(apiError))
				return "Unknown error occurred.";

			switch (statusCode)
			{
				case 401:
					return "Authentication failed. Please check your access token.";
				case 403:
					return "Access denied. Your token may not have sufficient permissions.";
				case 404:
					return "Project or resource not found. Please check your Project ID.";
				case 422:
					return "Invalid data provided. Please check your input values.";
				case 429:
					return "Rate limit exceeded. Please wait before making more requests.";
				case 500:
					return "GitLab server error. Please try again later.";
				default:
					return $"API Error ({statusCode}): {apiError}";
			}
		}

		/// <summary>
		/// Generates a secure random string for testing purposes
		/// </summary>
		public static string GenerateRandomValue(int length = 16)
		{
			const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
			var random = new System.Random();
			return new string(Enumerable.Repeat(chars, length)
				.Select(s => s[random.Next(s.Length)]).ToArray());
		}
	}
}
