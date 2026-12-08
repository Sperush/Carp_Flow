using System;
using System.Collections.Generic;

namespace GitLabRemoteBuild.Core
{
	/// <summary>
	/// Unified result type for Git operations
	/// </summary>
	public class GitResult
	{
		public bool IsSuccess { get; private set; }
		public string Output { get; private set; }
		public string ErrorMessage { get; private set; }
		public string SuccessMessage { get; private set; }

		// Change the constructor from private to protected to allow access from derived classes
		protected GitResult(bool isSuccess, string output, string errorMessage, string successMessage)
		{
			IsSuccess = isSuccess;
			Output = output ?? string.Empty;
			ErrorMessage = errorMessage ?? string.Empty;
			SuccessMessage = successMessage ?? string.Empty;
		}

		public static GitResult Success(string output = "", string message = "")
		{
			return new GitResult(true, output, null, message);
		}

		public static GitResult Error(string errorMessage)
		{
			return new GitResult(false, null, errorMessage, null);
		}
	}

	/// <summary>
	/// Generic result type for Git operations with typed data
	/// </summary>
	public class GitResult<T> : GitResult
	{
		public T Data { get; private set; }

		private GitResult(bool isSuccess, T data, string output, string errorMessage, string successMessage)
			: base(isSuccess, output, errorMessage, successMessage)
		{
			Data = data;
		}

		public static GitResult<T> Success(T data, string message = "", string output = "")
		{
			return new GitResult<T>(true, data, output, null, message);
		}

		public static new GitResult<T> Error(string errorMessage)
		{
			return new GitResult<T>(false, default(T), null, errorMessage, null);
		}
	}

	/// <summary>
	/// Git protocol types
	/// </summary>
	public enum GitProtocol
	{
		Unknown,
		SSH,
		HTTPS
	}

	/// <summary>
	/// Authentication strategies
	/// </summary>
	public enum AuthenticationStrategy
	{
		None,
		SSH,
		HttpsBasic,
		HttpsToken
	}

	/// <summary>
	/// Repository information
	/// </summary>
	public class RepositoryInfo
	{
		public string Url { get; set; }
		public GitProtocol Protocol { get; set; }
	}

	/// <summary>
	/// Authentication status and diagnostics
	/// </summary>
	public class AuthenticationStatus
	{
		public string RepositoryUrl { get; set; }
		public GitProtocol Protocol { get; set; }
		public bool HasPersonalAccessToken { get; set; }
		public bool PersonalAccessTokenConfigured { get; set; }
		public bool CanAccessRepository { get; set; }
		public string LastError { get; set; }
		public List<string> Recommendations { get; set; }

		public AuthenticationStatus()
		{
			Recommendations = new List<string>();
		}

		public string GetStatusReport()
		{
			var report = new System.Text.StringBuilder();
			report.AppendLine("🔍 Repository Authentication Status:");
			report.AppendLine($"📍 Repository URL: {RepositoryUrl}");
			report.AppendLine($"🔐 Protocol: {Protocol}");
			report.AppendLine($"🎫 Personal Access Token: {(PersonalAccessTokenConfigured ? "✅ Configured" : "❌ Not configured")}");
			report.AppendLine($"🌐 Repository Access: {(CanAccessRepository ? "✅ Working" : "❌ Failed")}");

			if (!string.IsNullOrEmpty(LastError))
			{
				report.AppendLine($"❌ Last Error: {LastError}");
			}

			if (Recommendations.Count > 0)
			{
				report.AppendLine();
				report.AppendLine("💡 Recommendations:");
				foreach (var recommendation in Recommendations)
				{
					report.AppendLine($"   {recommendation}");
				}
			}

			return report.ToString();
		}
	}

	/// <summary>
	/// Git repository status
	/// </summary>
	public class GitRepositoryStatus
	{
		public string CurrentBranch { get; set; }
		public string CurrentCommitSha { get; set; }
		public bool HasUncommittedChanges { get; set; }
		public bool HasUnpushedCommits { get; set; }
		public List<string> UncommittedFiles { get; set; }

		// Latest commit info
		public string LastCommitSha { get; set; }
		public string LastCommitMessage { get; set; }
		public string LastCommitAuthor { get; set; }
		public string LastCommitTimestamp { get; set; }

		// Git user configuration
		public bool IsGitUserConfigured { get; set; }
		public string GitUserName { get; set; }
		public string GitUserEmail { get; set; }

		public GitRepositoryStatus()
		{
			UncommittedFiles = new List<string>();
		}

		/// <summary>
		/// Check if repository is clean for tagging
		/// </summary>
		public bool IsCleanForTagging()
		{
			return !HasUncommittedChanges;
		}
	}

	/// <summary>
	/// Tag creation options
	/// </summary>
	public class TagCreationOptions
	{
		public string TagName { get; set; }
		public string Message { get; set; }
		public bool IsAnnotated { get; set; }
		public bool ForceMode { get; set; }
		public bool PushAfterCreation { get; set; }

		public TagCreationOptions()
		{
			IsAnnotated = true;
			ForceMode = false;
			PushAfterCreation = true;
		}
	}
}
