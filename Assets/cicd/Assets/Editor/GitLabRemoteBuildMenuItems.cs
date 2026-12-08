using UnityEngine;
using UnityEditor;
using System.IO;

namespace GitLabRemoteBuild
{
	/// <summary>
	/// Menu items cho GitLab CICD
	/// </summary>
	public static class GitLabRemoteBuildMenuItems
	{
		[MenuItem("GitLab CI-CD/Init", priority = 55)]
		public static void InitGitLabCI()
		{
			// Đường dẫn tới file .gitlab-ci.yml ở thư mục gốc repository
			var gitlabCiPath = Path.Combine(Application.dataPath, "..", ".gitlab-ci.yml");
			var gitlabCiFullPath = Path.GetFullPath(gitlabCiPath);

			// Đường dẫn tới file template
			var templatePath = Path.Combine(Application.dataPath, "cicd", "gitlab-ci.init");
			var templateFullPath = Path.GetFullPath(templatePath);

			try
			{
				// Kiểm tra file template có tồn tại không
				if (!File.Exists(templatePath))
				{
					EditorUtility.DisplayDialog(
						"Lỗi: Template không tồn tại",
						$"Không tìm thấy file template:\n{templateFullPath}\n\nVui lòng kiểm tra lại đường dẫn.",
						"OK"
					);
					return;
				}

				// Kiểm tra file .gitlab-ci.yml đã tồn tại chưa
				if (File.Exists(gitlabCiPath))
				{
					EditorUtility.DisplayDialog(
						"File đã tồn tại",
						$"File .gitlab-ci.yml đã tồn tại:\n{gitlabCiFullPath}\n\nKhông cần khởi tạo lại.",
						"OK"
					);
					return;
				}

				// Đọc nội dung từ template
				var templateContent = File.ReadAllText(templatePath);

				// Tạo file .gitlab-ci.yml mới
				File.WriteAllText(gitlabCiPath, templateContent);

				EditorUtility.DisplayDialog(
					"Khởi tạo thành công",
					$"File .gitlab-ci.yml đã được tạo thành công!\n\nĐường dẫn:\n{gitlabCiFullPath}",
					"OK"
				);

				Debug.Log($"[GitLab CI-CD Init] File .gitlab-ci.yml đã được tạo tại: {gitlabCiFullPath}");
			}
			catch (System.Exception ex)
			{
				EditorUtility.DisplayDialog(
					"Lỗi khởi tạo",
					$"Đã xảy ra lỗi khi khởi tạo file .gitlab-ci.yml:\n\n{ex.Message}",
					"OK"
				);

				Debug.LogError($"[GitLab CI-CD Init] Lỗi: {ex.Message}\n{ex.StackTrace}");
			}
		}

		[MenuItem("GitLab CI-CD/Open Documentation", priority = 122)]
		public static void OpenDocumentation()
		{
			// Correct path: Assets/cicd/Assets/Editor/GitLabRemoteBuildDocumentation.md
			var docPath = Path.Combine(Application.dataPath, "cicd", "Assets", "Editor", "GitLabRemoteBuildDocumentation.md");

			if (File.Exists(docPath))
			{
				// Open with default markdown viewer
				Application.OpenURL("file://" + docPath);
			}
			else
			{
				EditorUtility.DisplayDialog(
					"Documentation Not Found",
					$"GitLabRemoteBuildDocumentation.md không tìm thấy.\n\nExpected path:\n{docPath}",
					"OK"
				);
			}
		}

		[MenuItem("GitLab CI-CD/Open Download Folder", priority = 42)]
		public static void OpenDownloadFolder()
		{
			var downloadPath = Path.Combine(Application.dataPath, "..", "GitLabBuilds");

			if (Directory.Exists(downloadPath))
			{
				EditorUtility.RevealInFinder(downloadPath);
			}
			else
			{
				Directory.CreateDirectory(downloadPath);
				EditorUtility.RevealInFinder(downloadPath);
			}
		}

		[MenuItem("GitLab CI-CD/Settings/Clear All Settings", priority = 31)]
		public static void ClearAllSettings()
		{
			if (EditorUtility.DisplayDialog(
				"Clear All Settings",
				"Bạn có chắc muốn xóa tất cả cài đặt GitLab CICD?\n\nHành động này không thể hoàn tác.",
				"Clear Settings",
				"Cancel"))
			{
				EditorPrefs.DeleteKey("GitLabRemoteBuildWindow_Config");
				EditorPrefs.DeleteKey("GitLabCICDVariablesWindow_Settings");

				EditorUtility.DisplayDialog(
					"Settings Cleared",
					"Tất cả cài đặt đã được xóa. Restart Unity Editor để áp dụng thay đổi.",
					"OK"
				);
			}
		}

		[MenuItem("GitLab CI-CD/Settings/Export Settings", priority = 32)]
		public static void ExportSettings()
		{
			var configJson = EditorPrefs.GetString("GitLabRemoteBuildWindow_Config", "");

			if (string.IsNullOrEmpty(configJson))
			{
				EditorUtility.DisplayDialog(
					"No Settings Found",
					"Không có cài đặt nào để export. Vui lòng cấu hình GitLab connection trước.",
					"OK"
				);
				return;
			}

			var exportPath = EditorUtility.SaveFilePanel(
				"Export GitLab Settings",
				Application.dataPath,
				"gitlab-remote-build-settings.json",
				"json"
			);

			if (!string.IsNullOrEmpty(exportPath))
			{
				try
				{
					// Remove sensitive data before export
					var config = JsonUtility.FromJson<GitLabRemoteBuildConfig>(configJson);
					config.accessToken = ""; // Don't export access token for security

					var sanitizedJson = JsonUtility.ToJson(config, true);
					File.WriteAllText(exportPath, sanitizedJson);

					EditorUtility.DisplayDialog(
						"Settings Exported",
						$"Cài đặt đã được export thành công!\n\nLưu ý: Access Token đã được loại bỏ vì lý do bảo mật.\n\nFile: {exportPath}",
						"OK"
					);
				}
				catch (System.Exception ex)
				{
					EditorUtility.DisplayDialog(
						"Export Failed",
						$"Lỗi export settings: {ex.Message}",
						"OK"
					);
				}
			}
		}

		[MenuItem("GitLab CI-CD/Settings/Import Settings", priority = 33)]
		public static void ImportSettings()
		{
			var importPath = EditorUtility.OpenFilePanel(
				"Import GitLab Settings",
				Application.dataPath,
				"json"
			);

			if (!string.IsNullOrEmpty(importPath))
			{
				try
				{
					var importedJson = File.ReadAllText(importPath);
					var config = JsonUtility.FromJson<GitLabRemoteBuildConfig>(importedJson);

					// Validate imported config
					if (string.IsNullOrEmpty(config.gitlabUrl) || string.IsNullOrEmpty(config.projectId))
					{
						EditorUtility.DisplayDialog(
							"Invalid Settings",
							"File settings không hợp lệ. Vui lòng kiểm tra lại file JSON.",
							"OK"
						);
						return;
					}

					// Save imported settings
					EditorPrefs.SetString("GitLabRemoteBuildWindow_Config", importedJson);

					EditorUtility.DisplayDialog(
						"Settings Imported",
						$"Cài đặt đã được import thành công!\n\nLưu ý: Bạn cần nhập lại Access Token trong GitLab Connection Settings.\n\nRestart Unity Editor để áp dụng thay đổi.",
						"OK"
					);
				}
				catch (System.Exception ex)
				{
					EditorUtility.DisplayDialog(
						"Import Failed",
						$"Lỗi import settings: {ex.Message}",
						"OK"
					);
				}
			}
		}

		[MenuItem("GitLab CI-CD/Utilities/Cleanup Old Artifacts", priority = 43)]
		public static void CleanupOldArtifacts()
		{
			var downloadPath = Path.Combine(Application.dataPath, "..", "GitLabBuilds");

			if (!Directory.Exists(downloadPath))
			{
				EditorUtility.DisplayDialog(
					"No Artifacts Found",
					"Không tìm thấy thư mục artifacts để cleanup.",
					"OK"
				);
				return;
			}

			if (EditorUtility.DisplayDialog(
				"Cleanup Old Artifacts",
				"Bạn có muốn xóa tất cả artifacts cũ hơn 7 ngày?\n\nHành động này không thể hoàn tác.",
				"Cleanup",
				"Cancel"))
			{
				try
				{
					var cutoffDate = System.DateTime.Now.AddDays(-7);
					var directories = Directory.GetDirectories(downloadPath);
					int deletedCount = 0;

					foreach (var dir in directories)
					{
						var dirInfo = new DirectoryInfo(dir);

						if (dirInfo.CreationTime < cutoffDate)
						{
							Directory.Delete(dir, true);
							deletedCount++;
						}
					}

					EditorUtility.DisplayDialog(
						"Cleanup Complete",
						$"Đã xóa {deletedCount} thư mục artifacts cũ.",
						"OK"
					);
				}
				catch (System.Exception ex)
				{
					EditorUtility.DisplayDialog(
						"Cleanup Failed",
						$"Lỗi cleanup artifacts: {ex.Message}",
						"OK"
					);
				}
			}
		}

		[MenuItem("GitLab CI-CD/Open Gitlab", priority = 252)]
		public static void ReportIssue()
		{
			Application.OpenURL("https://gitlab.sperushglobal.com/");
		}

	}
}
