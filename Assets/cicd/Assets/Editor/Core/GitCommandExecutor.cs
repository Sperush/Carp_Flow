using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace GitLabRemoteBuild.Core
{
	/// <summary>
	/// Low-level Git command executor with environment management
	/// </summary>
	public class GitCommandExecutor
	{
		private readonly string workingDirectory;

		public GitCommandExecutor()
		{
			workingDirectory = UnityEngine.Application.dataPath + "/..";
		}

		/// <summary>
		/// Execute Git command with optional environment variables
		/// </summary>
		public async Task<GitResult> ExecuteAsync(string arguments, Dictionary<string, string> environmentVariables = null)
		{
			try
			{
				Debug.Log($"[GitCommandExecutor] Executing: git {arguments}");

				var processInfo = new ProcessStartInfo
				{
					FileName = "git",
					Arguments = arguments,
					WorkingDirectory = workingDirectory,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					UseShellExecute = false,
					CreateNoWindow = true
				};

				// Setup environment variables
				SetupEnvironment(processInfo, environmentVariables);

				using (var process = Process.Start(processInfo))
				{
					var outputTask = process.StandardOutput.ReadToEndAsync();
					var errorTask = process.StandardError.ReadToEndAsync();

					await Task.Run(() => process.WaitForExit());

					var output = await outputTask;
					var error = await errorTask;

					Debug.Log($"[GitCommandExecutor] Result: ExitCode={process.ExitCode}, Output='{output.Trim()}', Error='{error.Trim()}'");

					if (process.ExitCode == 0)
					{
						return GitResult.Success(output.Trim());
					}
					else
					{
						return GitResult.Error(error.Trim());
					}
				}
			}
			catch (Exception ex)
			{
				Debug.LogError($"[GitCommandExecutor] Exception: {ex.Message}");
				return GitResult.Error($"Git command execution failed: {ex.Message}");
			}
		}

		private void SetupEnvironment(ProcessStartInfo processInfo, Dictionary<string, string> customEnvironment)
		{
			// Copy essential environment variables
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

				if (Array.Exists(essentialVars, var => var.Equals(key, StringComparison.OrdinalIgnoreCase)) ||
					key.StartsWith("SSH_", StringComparison.OrdinalIgnoreCase))
				{
					if (!processInfo.EnvironmentVariables.ContainsKey(key))
					{
						processInfo.EnvironmentVariables[key] = value;
					}
				}
			}

			// Apply custom environment variables
			if (customEnvironment != null)
			{
				foreach (var kvp in customEnvironment)
				{
					processInfo.EnvironmentVariables[kvp.Key] = kvp.Value;
				}
			}

			// Basic Git configurations (always applied)
			processInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
			processInfo.EnvironmentVariables["GIT_ASKPASS"] = "";

			Debug.Log($"[GitCommandExecutor] Environment configured with {processInfo.EnvironmentVariables.Count} variables");
		}
	}
}
