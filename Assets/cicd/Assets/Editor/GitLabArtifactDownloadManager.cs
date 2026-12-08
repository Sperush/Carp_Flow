using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using System.Linq;

namespace GitLabRemoteBuild
{
	/// <summary>
	/// Quản lý download và extract artifacts từ GitLab builds
	/// </summary>
	public class GitLabArtifactDownloadManager
	{
		private GitLabRemoteBuildConfig config;
		private GitLabPipelineApiClient apiClient;

		// Events
		public event Action<float> OnDownloadProgress;
		public event Action<string> OnDownloadComplete;
		public event Action<string> OnDownloadError;

		public GitLabArtifactDownloadManager(GitLabRemoteBuildConfig buildConfig)
		{
			config = buildConfig;
			apiClient = new GitLabPipelineApiClient(config);
		}

		/// <summary>
		/// Download artifacts từ một job cụ thể
		/// </summary>
		public async Task<ApiResponse<List<GitLabBuildArtifact>>> DownloadJobArtifactsAsync(GitLabBuildJob job)
		{
			try
			{
				OnDownloadProgress?.Invoke(0f);

				// Download artifact zip file
				var downloadResult = await apiClient.DownloadArtifactAsync(job.id);

				if (!downloadResult.success)
				{
					OnDownloadError?.Invoke($"Lỗi download artifacts: {downloadResult.errorMessage}");
					return ApiResponse<List<GitLabBuildArtifact>>.Error(downloadResult.errorMessage);
				}

				OnDownloadProgress?.Invoke(0.5f);

				// Tạo thư mục download
				var downloadDir = GetDownloadDirectory(job);
				if (!Directory.Exists(downloadDir))
				{
					Directory.CreateDirectory(downloadDir);
				}

				// Lưu zip file tạm thời
				var tempZipPath = Path.Combine(downloadDir, $"artifacts_{job.id}.zip");
				File.WriteAllBytes(tempZipPath, downloadResult.data);

				OnDownloadProgress?.Invoke(0.7f);

				// Extract artifacts
				var extractedArtifacts = await ExtractArtifactsAsync(tempZipPath, downloadDir, job);

				// Xóa zip file tạm thời
				if (File.Exists(tempZipPath))
				{
					File.Delete(tempZipPath);
				}

				OnDownloadProgress?.Invoke(1f);
				OnDownloadComplete?.Invoke($"Đã download {extractedArtifacts.Count} artifacts từ job {job.name}");

				// Mở thư mục download nếu được cấu hình
				if (config.openDownloadFolderAfterDownload)
				{
					EditorUtility.RevealInFinder(downloadDir);
				}

				return ApiResponse<List<GitLabBuildArtifact>>.Success(extractedArtifacts, "Download thành công!");
			}
			catch (Exception ex)
			{
				OnDownloadError?.Invoke($"Exception khi download artifacts: {ex.Message}");
				return ApiResponse<List<GitLabBuildArtifact>>.Error($"Exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Download artifacts từ tất cả jobs trong pipeline
		/// </summary>
		public async Task<ApiResponse<List<GitLabBuildArtifact>>> DownloadPipelineArtifactsAsync(GitLabPipeline pipeline)
		{
			var allArtifacts = new List<GitLabBuildArtifact>();
			var errors = new List<string>();

			var jobsWithArtifacts = pipeline.jobs.FindAll(j => j.hasArtifacts);

			if (jobsWithArtifacts.Count == 0)
			{
				return ApiResponse<List<GitLabBuildArtifact>>.Error("Pipeline không có artifacts nào");
			}

			for (int i = 0; i < jobsWithArtifacts.Count; i++)
			{
				var job = jobsWithArtifacts[i];

				try
				{
					OnDownloadProgress?.Invoke((float)i / jobsWithArtifacts.Count);

					var result = await DownloadJobArtifactsAsync(job);

					if (result.success)
					{
						allArtifacts.AddRange(result.data);
					}
					else
					{
						errors.Add($"{job.name}: {result.errorMessage}");
					}
				}
				catch (Exception ex)
				{
					errors.Add($"{job.name}: {ex.Message}");
				}

				// Đợi một chút giữa các downloads
				await Task.Delay(500);
			}

			OnDownloadProgress?.Invoke(1f);

			if (errors.Count > 0)
			{
				var errorMessage = $"Một số downloads thất bại:\n{string.Join("\n", errors)}";
				OnDownloadError?.Invoke(errorMessage);
				return ApiResponse<List<GitLabBuildArtifact>>.Error(errorMessage);
			}

			OnDownloadComplete?.Invoke($"Đã download {allArtifacts.Count} artifacts từ pipeline #{pipeline.id}");
			return ApiResponse<List<GitLabBuildArtifact>>.Success(allArtifacts, "Download pipeline artifacts thành công!");
		}

		/// <summary>
		/// Extract artifacts từ zip file
		/// </summary>
		private async Task<List<GitLabBuildArtifact>> ExtractArtifactsAsync(string zipPath, string extractDir, GitLabBuildJob job)
		{
			var artifacts = new List<GitLabBuildArtifact>();

			try
			{
				using (var archive = ZipFile.OpenRead(zipPath))
				{
					foreach (var entry in archive.Entries)
					{
						if (entry.Length == 0) continue; // Skip directories

						var extractPath = Path.Combine(extractDir, entry.FullName);
						var extractFileDir = Path.GetDirectoryName(extractPath);

						// Tạo thư mục nếu cần
						if (!Directory.Exists(extractFileDir))
						{
							Directory.CreateDirectory(extractFileDir);
						}

						// Extract file
						entry.ExtractToFile(extractPath, true);

						// Tạo artifact info
						var artifact = new GitLabBuildArtifact
						{
							fileName = Path.GetFileName(entry.FullName),
							filePath = extractPath,
							fileSize = entry.Length,
							createdAt = DateTime.Now,
							jobType = job.jobType,
							buildVersion = ExtractVersionFromFileName(entry.FullName)
						};

						artifacts.Add(artifact);

						Debug.Log($"Extracted: {entry.FullName} ({artifact.GetReadableFileSize()})");
					}
				}
			}
			catch (Exception ex)
			{
				Debug.LogError($"Lỗi extract artifacts: {ex.Message}");
				throw;
			}

			return artifacts;
		}

		/// <summary>
		/// Lấy thư mục download cho job
		/// </summary>
		private string GetDownloadDirectory(GitLabBuildJob job)
		{
			var baseDir = Path.IsPathRooted(config.downloadPath)
				? config.downloadPath
				: Path.Combine(Application.dataPath, "..", config.downloadPath);

			var jobDir = Path.Combine(baseDir,
				$"{job.jobType}_{DateTime.Now:yyyyMMdd}",
				$"Job_{job.id}_{job.name}");

			return jobDir;
		}

		/// <summary>
		/// Extract version từ tên file
		/// </summary>
		private string ExtractVersionFromFileName(string fileName)
		{
			try
			{
				// Tìm pattern version trong tên file (ví dụ: ColoringASMR_v1.2.3.apk)
				var patterns = new[]
				{
					@"_v(\d+\.\d+\.\d+)",           // _v1.2.3
                    @"_version_(\d+\.\d+\.\d+)",    // _version_1.2.3
                    @"bundle_(\d+)_version",        // bundle_1_version
                };

				foreach (var pattern in patterns)
				{
					var match = System.Text.RegularExpressions.Regex.Match(fileName, pattern);
					if (match.Success)
					{
						return match.Groups[1].Value;
					}
				}

				return "Unknown";
			}
			catch
			{
				return "Unknown";
			}
		}

		/// <summary>
		/// Lấy danh sách artifacts đã download
		/// </summary>
		public List<GitLabBuildArtifact> GetDownloadedArtifacts()
		{
			var artifacts = new List<GitLabBuildArtifact>();

			try
			{
				var baseDir = Path.IsPathRooted(config.downloadPath)
					? config.downloadPath
					: Path.Combine(Application.dataPath, "..", config.downloadPath);

				if (!Directory.Exists(baseDir))
					return artifacts;

				// Scan thư mục download
				var jobDirs = Directory.GetDirectories(baseDir, "*", SearchOption.AllDirectories);

				foreach (var jobDir in jobDirs)
				{
					var files = Directory.GetFiles(jobDir, "*", SearchOption.AllDirectories);

					foreach (var file in files)
					{
						var fileInfo = new FileInfo(file);

						var artifact = new GitLabBuildArtifact
						{
							fileName = fileInfo.Name,
							filePath = file,
							fileSize = fileInfo.Length,
							createdAt = fileInfo.CreationTime,
							buildVersion = ExtractVersionFromFileName(fileInfo.Name)
						};

						// Xác định job type từ đường dẫn
						artifact.jobType = DetermineJobTypeFromPath(jobDir);

						artifacts.Add(artifact);
					}
				}

				// Sắp xếp theo thời gian tạo (mới nhất trước)
				artifacts.Sort((a, b) => b.createdAt.CompareTo(a.createdAt));
			}
			catch (Exception ex)
			{
				Debug.LogError($"Lỗi scan downloaded artifacts: {ex.Message}");
			}

			return artifacts;
		}

		/// <summary>
		/// Xác định job type từ đường dẫn
		/// </summary>
		private GitLabBuildJobType DetermineJobTypeFromPath(string path)
		{
			var pathUpper = path.ToUpper();

			if (pathUpper.Contains("BUILDAAB")) return GitLabBuildJobType.BuildAAB;
			if (pathUpper.Contains("BUILDAPKANDVERIFY")) return GitLabBuildJobType.BuildAPKAndVerify;
			if (pathUpper.Contains("BUILDAPKBYTAG")) return GitLabBuildJobType.BuildAPKByTag;
			if (pathUpper.Contains("BUILDSELFTEST")) return GitLabBuildJobType.BuildSelfTest;
			if (pathUpper.Contains("UPLOADINTERNAL")) return GitLabBuildJobType.UploadInternal;

			return GitLabBuildJobType.BuildAPKByTag; // Default
		}

		/// <summary>
		/// Xóa artifacts cũ
		/// </summary>
		public void CleanupOldArtifacts(int keepDays = 7)
		{
			try
			{
				var baseDir = Path.IsPathRooted(config.downloadPath)
					? config.downloadPath
					: Path.Combine(Application.dataPath, "..", config.downloadPath);

				if (!Directory.Exists(baseDir))
					return;

				var cutoffDate = DateTime.Now.AddDays(-keepDays);
				var directories = Directory.GetDirectories(baseDir);

				foreach (var dir in directories)
				{
					var dirInfo = new DirectoryInfo(dir);

					if (dirInfo.CreationTime < cutoffDate)
					{
						try
						{
							Directory.Delete(dir, true);
							Debug.Log($"Deleted old artifacts directory: {dir}");
						}
						catch (Exception ex)
						{
							Debug.LogWarning($"Không thể xóa thư mục {dir}: {ex.Message}");
						}
					}
				}
			}
			catch (Exception ex)
			{
				Debug.LogError($"Lỗi cleanup old artifacts: {ex.Message}");
			}
		}

		/// <summary>
		/// Lấy tổng kích thước artifacts đã download
		/// </summary>
		public long GetTotalDownloadedSize()
		{
			long totalSize = 0;

			try
			{
				var baseDir = Path.IsPathRooted(config.downloadPath)
					? config.downloadPath
					: Path.Combine(Application.dataPath, "..", config.downloadPath);

				if (Directory.Exists(baseDir))
				{
					var files = Directory.GetFiles(baseDir, "*", SearchOption.AllDirectories);

					foreach (var file in files)
					{
						totalSize += new FileInfo(file).Length;
					}
				}
			}
			catch (Exception ex)
			{
				Debug.LogError($"Lỗi tính tổng kích thước: {ex.Message}");
			}

			return totalSize;
		}

		/// <summary>
		/// Mở thư mục chứa artifact
		/// </summary>
		public void OpenArtifactLocation(GitLabBuildArtifact artifact)
		{
			try
			{
				if (File.Exists(artifact.filePath))
				{
					EditorUtility.RevealInFinder(artifact.filePath);
				}
				else
				{
					Debug.LogWarning($"File không tồn tại: {artifact.filePath}");
				}
			}
			catch (Exception ex)
			{
				Debug.LogError($"Lỗi mở file location: {ex.Message}");
			}
		}

		/// <summary>
		/// Copy artifact đến thư mục khác
		/// </summary>
		public bool CopyArtifactTo(GitLabBuildArtifact artifact, string destinationPath)
		{
			try
			{
				if (!File.Exists(artifact.filePath))
				{
					Debug.LogError($"Source file không tồn tại: {artifact.filePath}");
					return false;
				}

				var destDir = Path.GetDirectoryName(destinationPath);
				if (!Directory.Exists(destDir))
				{
					Directory.CreateDirectory(destDir);
				}

				File.Copy(artifact.filePath, destinationPath, true);
				Debug.Log($"Copied artifact to: {destinationPath}");

				return true;
			}
			catch (Exception ex)
			{
				Debug.LogError($"Lỗi copy artifact: {ex.Message}");
				return false;
			}
		}

		/// <summary>
		/// Lấy thống kê downloads
		/// </summary>
		public DownloadStatistics GetDownloadStatistics()
		{
			var stats = new DownloadStatistics();
			var artifacts = GetDownloadedArtifacts();

			stats.totalArtifacts = artifacts.Count;
			stats.totalSize = GetTotalDownloadedSize();

			// Thống kê theo job type
			foreach (var artifact in artifacts)
			{
				if (!stats.artifactsByJobType.ContainsKey(artifact.jobType))
				{
					stats.artifactsByJobType[artifact.jobType] = 0;
				}
				stats.artifactsByJobType[artifact.jobType]++;
			}

			// Thống kê theo ngày
			var today = DateTime.Today;
			stats.downloadsToday = artifacts.Count(a => a.createdAt.Date == today);
			stats.downloadsThisWeek = artifacts.Count(a => a.createdAt >= today.AddDays(-7));

			return stats;
		}
	}

	/// <summary>
	/// Thống kê downloads
	/// </summary>
	public class DownloadStatistics
	{
		public int totalArtifacts;
		public long totalSize;
		public int downloadsToday;
		public int downloadsThisWeek;
		public Dictionary<GitLabBuildJobType, int> artifactsByJobType = new Dictionary<GitLabBuildJobType, int>();

		public string GetReadableTotalSize()
		{
			if (totalSize < 1024) return $"{totalSize} B";
			if (totalSize < 1024 * 1024) return $"{totalSize / 1024:F1} KB";
			if (totalSize < 1024 * 1024 * 1024) return $"{totalSize / (1024 * 1024):F1} MB";
			return $"{totalSize / (1024 * 1024 * 1024):F1} GB";
		}
	}
}
