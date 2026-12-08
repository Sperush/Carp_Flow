using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace GitLabRemoteBuild
{
    /// <summary>
    /// GitLab Pipeline API Client để trigger và monitor builds từ xa
    /// </summary>
    public class GitLabPipelineApiClient
    {
        private GitLabRemoteBuildConfig config;
        
        public GitLabPipelineApiClient(GitLabRemoteBuildConfig buildConfig)
        {
            config = buildConfig;
        }
        
        /// <summary>
        /// Test connection đến GitLab API
        /// </summary>
        public async Task<ApiResponse<bool>> TestConnectionAsync()
        {
            try
            {
                string url = $"{config.GetApiBaseUrl()}/projects/{config.projectId}";
                
                using (UnityWebRequest request = UnityWebRequest.Get(url))
                {
                    request.SetRequestHeader("PRIVATE-TOKEN", config.accessToken);
                    
                    var operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        await Task.Yield();
                    }
                    
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        return ApiResponse<bool>.Success(true, "Kết nối GitLab thành công!");
                    }
                    else
                    {
                        return ApiResponse<bool>.Error($"Lỗi kết nối: {request.error}");
                    }
                }
            }
            catch (Exception ex)
            {
                return ApiResponse<bool>.Error($"Exception: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Trigger pipeline trực tiếp qua API (không tạo tag)
        /// Uses GitLab Pipelines API instead of Trigger API to support CI config in submodules
        /// </summary>
        public async Task<ApiResponse<GitLabPipeline>> TriggerPipelineDirectAsync(GitLabBuildTriggerConfig triggerConfig)
        {
            try
            {
                // Use Pipelines API instead of Trigger API
                // This supports CI config in submodules via root .gitlab-ci.yml include
                string url = $"{config.GetApiBaseUrl()}/projects/{config.projectId}/pipeline";

                // Build JSON manually since JsonUtility doesn't support anonymous types or Dictionary
                string jsonData = BuildPipelineJson(triggerConfig.branchName, triggerConfig.variables);

                Debug.Log($"[TriggerPipelineDirectAsync] Using Pipelines API (supports submodule CI config)");
                Debug.Log($"[TriggerPipelineDirectAsync] URL: {url}");
                Debug.Log($"[TriggerPipelineDirectAsync] JSON Data: {jsonData}");

                using (UnityWebRequest request = UnityWebRequest.Post(url, jsonData, "application/json"))
                {
                    // Use Access Token for authentication (not Trigger Token)
                    request.SetRequestHeader("PRIVATE-TOKEN", config.accessToken);

                    var operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        await Task.Yield();
                    }

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        Debug.Log($"[TriggerPipelineDirectAsync] Success: {request.downloadHandler.text}");
                        var pipeline = ParsePipelineResponse(request.downloadHandler.text);
                        return ApiResponse<GitLabPipeline>.Success(pipeline, "Pipeline triggered successfully via Pipelines API!");
                    }
                    else
                    {
                        Debug.LogError($"[TriggerPipelineDirectAsync] Failed: {request.error}");
                        Debug.LogError($"[TriggerPipelineDirectAsync] Response: {request.downloadHandler.text}");
                        return ApiResponse<GitLabPipeline>.Error($"Failed to trigger pipeline: {request.error} - {request.downloadHandler.text}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[TriggerPipelineDirectAsync] Exception: {ex.Message}");
                return ApiResponse<GitLabPipeline>.Error($"Exception: {ex.Message}");
            }
        }

        /// <summary>
        /// Build JSON string for Pipelines API request
        /// Uses Pipelines API format (not Trigger API format)
        /// JsonUtility doesn't support anonymous types or Dictionary serialization
        /// </summary>
        private string BuildPipelineJson(string refBranch, Dictionary<string, string> variables)
        {
            var jsonBuilder = new System.Text.StringBuilder();
            jsonBuilder.Append("{");

            // Add ref (branch)
            jsonBuilder.Append($"\"ref\":\"{EscapeJsonString(refBranch)}\"");

            // Add variables if any
            if (variables != null && variables.Count > 0)
            {
                jsonBuilder.Append(",\"variables\":[");
                bool first = true;
                foreach (var kvp in variables)
                {
                    if (!first) jsonBuilder.Append(",");
                    // Pipelines API uses array format for variables
                    jsonBuilder.Append("{");
                    jsonBuilder.Append($"\"key\":\"{EscapeJsonString(kvp.Key)}\",");
                    jsonBuilder.Append($"\"value\":\"{EscapeJsonString(kvp.Value)}\"");
                    jsonBuilder.Append("}");
                    first = false;
                }
                jsonBuilder.Append("]");
            }

            jsonBuilder.Append("}");

            Debug.Log($"[BuildPipelineJson] Generated JSON: {jsonBuilder.ToString()}");
            return jsonBuilder.ToString();
        }

        /// <summary>
        /// Build JSON string manually for trigger pipeline request (legacy - for Trigger API)
        /// JsonUtility doesn't support anonymous types or Dictionary serialization
        /// </summary>
        private string BuildTriggerPipelineJson(string token, string refBranch, Dictionary<string, string> variables)
        {
            var jsonBuilder = new System.Text.StringBuilder();
            jsonBuilder.Append("{");

            // Add token
            jsonBuilder.Append($"\"token\":\"{EscapeJsonString(token)}\"");

            // Add ref (branch)
            jsonBuilder.Append($",\"ref\":\"{EscapeJsonString(refBranch)}\"");

            // Add variables if any
            if (variables != null && variables.Count > 0)
            {
                jsonBuilder.Append(",\"variables\":{");
                bool first = true;
                foreach (var kvp in variables)
                {
                    if (!first) jsonBuilder.Append(",");
                    jsonBuilder.Append($"\"{EscapeJsonString(kvp.Key)}\":\"{EscapeJsonString(kvp.Value)}\"");
                    first = false;
                }
                jsonBuilder.Append("}");
            }

            jsonBuilder.Append("}");
            return jsonBuilder.ToString();
        }

        /// <summary>
        /// Escape special characters in JSON strings
        /// </summary>
        private string EscapeJsonString(string str)
        {
            if (string.IsNullOrEmpty(str)) return str;

            return str
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\n", "\\n")
                .Replace("\r", "\\r")
                .Replace("\t", "\\t");
        }

        /// <summary>
        /// Trigger pipeline bằng cách tạo tag
        /// </summary>
        public async Task<ApiResponse<GitLabPipeline>> TriggerPipelineByTagAsync(GitLabBuildTriggerConfig triggerConfig)
        {
            try
            {
                // Bước 1: Tạo tag nếu cần
                if (triggerConfig.createTag)
                {
                    var tagResult = await CreateTagAsync(triggerConfig.tagName, triggerConfig.branchName, triggerConfig.tagMessage);
                    if (!tagResult.success)
                    {
                        return ApiResponse<GitLabPipeline>.Error($"Không thể tạo tag: {tagResult.errorMessage}");
                    }
                }
                
                // Bước 2: Đợi pipeline được trigger tự động bởi tag
                await Task.Delay(2000); // Đợi 2 giây để GitLab xử lý tag
                
                // Bước 3: Tìm pipeline mới nhất cho tag
                var pipeline = await GetLatestPipelineForTagAsync(triggerConfig.tagName);
                if (pipeline.success)
                {
                    return ApiResponse<GitLabPipeline>.Success(pipeline.data, "Pipeline đã được trigger thành công!");
                }
                else
                {
                    return ApiResponse<GitLabPipeline>.Error($"Không tìm thấy pipeline cho tag: {triggerConfig.tagName}");
                }
            }
            catch (Exception ex)
            {
                return ApiResponse<GitLabPipeline>.Error($"Exception: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Tạo Git tag
        /// </summary>
        public async Task<ApiResponse<bool>> CreateTagAsync(string tagName, string branchName, string message = "")
        {
            try
            {
                string url = $"{config.GetApiBaseUrl()}/projects/{config.projectId}/repository/tags";
                
                var tagData = new
                {
                    tag_name = tagName,
                    @ref = branchName,
                    message = string.IsNullOrEmpty(message) ? $"Auto-created tag for build: {tagName}" : message
                };
                
                string jsonData = JsonUtility.ToJson(tagData);
                
                using (UnityWebRequest request = UnityWebRequest.Post(url, jsonData, "application/json"))
                {
                    request.SetRequestHeader("PRIVATE-TOKEN", config.accessToken);
                    
                    var operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        await Task.Yield();
                    }
                    
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        return ApiResponse<bool>.Success(true, $"Tag '{tagName}' đã được tạo thành công!");
                    }
                    else if (request.responseCode == 409)
                    {
                        return ApiResponse<bool>.Success(true, $"Tag '{tagName}' đã tồn tại.");
                    }
                    else
                    {
                        return ApiResponse<bool>.Error($"Lỗi tạo tag: {request.error} - {request.downloadHandler.text}");
                    }
                }
            }
            catch (Exception ex)
            {
                return ApiResponse<bool>.Error($"Exception: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Lấy danh sách pipelines
        /// </summary>
        public async Task<ApiResponse<List<GitLabPipeline>>> GetPipelinesAsync(int page = 1, int perPage = 20)
        {
            try
            {
                string url = $"{config.GetApiBaseUrl()}/projects/{config.projectId}/pipelines?page={page}&per_page={perPage}&order_by=id&sort=desc";
                
                using (UnityWebRequest request = UnityWebRequest.Get(url))
                {
                    request.SetRequestHeader("PRIVATE-TOKEN", config.accessToken);
                    
                    var operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        await Task.Yield();
                    }
                    
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        var pipelines = ParsePipelinesResponse(request.downloadHandler.text);
                        return ApiResponse<List<GitLabPipeline>>.Success(pipelines, "Lấy danh sách pipelines thành công!");
                    }
                    else
                    {
                        return ApiResponse<List<GitLabPipeline>>.Error($"Lỗi lấy pipelines: {request.error}");
                    }
                }
            }
            catch (Exception ex)
            {
                return ApiResponse<List<GitLabPipeline>>.Error($"Exception: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Lấy chi tiết pipeline và jobs
        /// </summary>
        public async Task<ApiResponse<GitLabPipeline>> GetPipelineDetailsAsync(int pipelineId)
        {
            try
            {
                // Lấy thông tin pipeline
                string pipelineUrl = $"{config.GetApiBaseUrl()}/projects/{config.projectId}/pipelines/{pipelineId}";
                
                using (UnityWebRequest pipelineRequest = UnityWebRequest.Get(pipelineUrl))
                {
                    pipelineRequest.SetRequestHeader("PRIVATE-TOKEN", config.accessToken);
                    
                    var pipelineOperation = pipelineRequest.SendWebRequest();
                    while (!pipelineOperation.isDone)
                    {
                        await Task.Yield();
                    }
                    
                    if (pipelineRequest.result != UnityWebRequest.Result.Success)
                    {
                        return ApiResponse<GitLabPipeline>.Error($"Lỗi lấy pipeline: {pipelineRequest.error}");
                    }
                    
                    var pipeline = ParsePipelineResponse(pipelineRequest.downloadHandler.text);
                    
                    // Lấy danh sách jobs
                    string jobsUrl = $"{config.GetApiBaseUrl()}/projects/{config.projectId}/pipelines/{pipelineId}/jobs";
                    
                    using (UnityWebRequest jobsRequest = UnityWebRequest.Get(jobsUrl))
                    {
                        jobsRequest.SetRequestHeader("PRIVATE-TOKEN", config.accessToken);
                        
                        var jobsOperation = jobsRequest.SendWebRequest();
                        while (!jobsOperation.isDone)
                        {
                            await Task.Yield();
                        }
                        
                        if (jobsRequest.result == UnityWebRequest.Result.Success)
                        {
                            pipeline.jobs = ParseJobsResponse(jobsRequest.downloadHandler.text);
                        }
                        
                        return ApiResponse<GitLabPipeline>.Success(pipeline, "Lấy chi tiết pipeline thành công!");
                    }
                }
            }
            catch (Exception ex)
            {
                return ApiResponse<GitLabPipeline>.Error($"Exception: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Lấy pipeline mới nhất cho tag
        /// </summary>
        public async Task<ApiResponse<GitLabPipeline>> GetLatestPipelineForTagAsync(string tagName)
        {
            try
            {
                string url = $"{config.GetApiBaseUrl()}/projects/{config.projectId}/pipelines?ref={tagName}&order_by=id&sort=desc&per_page=1";
                
                using (UnityWebRequest request = UnityWebRequest.Get(url))
                {
                    request.SetRequestHeader("PRIVATE-TOKEN", config.accessToken);
                    
                    var operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        await Task.Yield();
                    }
                    
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        var pipelines = ParsePipelinesResponse(request.downloadHandler.text);
                        if (pipelines.Count > 0)
                        {
                            // Lấy chi tiết pipeline đầu tiên
                            var detailResult = await GetPipelineDetailsAsync(pipelines[0].id);
                            return detailResult;
                        }
                        else
                        {
                            return ApiResponse<GitLabPipeline>.Error($"Không tìm thấy pipeline cho tag: {tagName}");
                        }
                    }
                    else
                    {
                        return ApiResponse<GitLabPipeline>.Error($"Lỗi tìm pipeline: {request.error}");
                    }
                }
            }
            catch (Exception ex)
            {
                return ApiResponse<GitLabPipeline>.Error($"Exception: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Download artifact từ job
        /// </summary>
        public async Task<ApiResponse<byte[]>> DownloadArtifactAsync(int jobId)
        {
            try
            {
                string url = $"{config.GetApiBaseUrl()}/projects/{config.projectId}/jobs/{jobId}/artifacts";
                
                using (UnityWebRequest request = UnityWebRequest.Get(url))
                {
                    request.SetRequestHeader("PRIVATE-TOKEN", config.accessToken);
                    
                    var operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        await Task.Yield();
                    }
                    
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        return ApiResponse<byte[]>.Success(request.downloadHandler.data, "Download artifact thành công!");
                    }
                    else
                    {
                        return ApiResponse<byte[]>.Error($"Lỗi download artifact: {request.error}");
                    }
                }
            }
            catch (Exception ex)
            {
                return ApiResponse<byte[]>.Error($"Exception: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Cancel pipeline
        /// </summary>
        public async Task<ApiResponse<bool>> CancelPipelineAsync(int pipelineId)
        {
            try
            {
                string url = $"{config.GetApiBaseUrl()}/projects/{config.projectId}/pipelines/{pipelineId}/cancel";
                
                using (UnityWebRequest request = UnityWebRequest.PostWwwForm(url, ""))
                {
                    request.SetRequestHeader("PRIVATE-TOKEN", config.accessToken);
                    
                    var operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        await Task.Yield();
                    }
                    
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        return ApiResponse<bool>.Success(true, "Pipeline đã được hủy thành công!");
                    }
                    else
                    {
                        return ApiResponse<bool>.Error($"Lỗi hủy pipeline: {request.error}");
                    }
                }
            }
            catch (Exception ex)
            {
                return ApiResponse<bool>.Error($"Exception: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Parse JSON response thành danh sách pipelines
        /// </summary>
        private List<GitLabPipeline> ParsePipelinesResponse(string jsonResponse)
        {
            var pipelines = new List<GitLabPipeline>();
            
            try
            {
                // Simple JSON parsing - trong thực tế nên dùng JSON library tốt hơn
                // Đây là implementation đơn giản để demo
                var lines = jsonResponse.Split('\n');
                GitLabPipeline currentPipeline = null;
                
                foreach (var line in lines)
                {
                    var trimmedLine = line.Trim();
                    
                    if (trimmedLine.Contains("\"id\":"))
                    {
                        if (currentPipeline != null)
                        {
                            pipelines.Add(currentPipeline);
                        }
                        currentPipeline = new GitLabPipeline();
                        
                        // Extract ID
                        var idStr = ExtractJsonValue(trimmedLine, "id");
                        if (int.TryParse(idStr, out int id))
                        {
                            currentPipeline.id = id;
                        }
                    }
                    else if (currentPipeline != null)
                    {
                        if (trimmedLine.Contains("\"sha\":"))
                        {
                            currentPipeline.sha = ExtractJsonValue(trimmedLine, "sha");
                        }
                        else if (trimmedLine.Contains("\"ref\":"))
                        {
                            currentPipeline.@ref = ExtractJsonValue(trimmedLine, "ref");
                        }
                        else if (trimmedLine.Contains("\"status\":"))
                        {
                            var statusStr = ExtractJsonValue(trimmedLine, "status");
                            if (Enum.TryParse<GitLabJobStatus>(statusStr, true, out var status))
                            {
                                currentPipeline.status = status;
                            }
                        }
                        else if (trimmedLine.Contains("\"web_url\":"))
                        {
                            currentPipeline.webUrl = ExtractJsonValue(trimmedLine, "web_url");
                        }
                    }
                }
                
                if (currentPipeline != null)
                {
                    pipelines.Add(currentPipeline);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"Lỗi parse pipelines response: {ex.Message}");
            }
            
            return pipelines;
        }
        
        /// <summary>
        /// Parse JSON response thành pipeline object
        /// </summary>
        private GitLabPipeline ParsePipelineResponse(string jsonResponse)
        {
            var pipeline = new GitLabPipeline();
            
            try
            {
                // Simple JSON parsing implementation
                var lines = jsonResponse.Split('\n');
                
                foreach (var line in lines)
                {
                    var trimmedLine = line.Trim();
                    
                    if (trimmedLine.Contains("\"id\":"))
                    {
                        var idStr = ExtractJsonValue(trimmedLine, "id");
                        if (int.TryParse(idStr, out int id))
                        {
                            pipeline.id = id;
                        }
                    }
                    else if (trimmedLine.Contains("\"sha\":"))
                    {
                        pipeline.sha = ExtractJsonValue(trimmedLine, "sha");
                    }
                    else if (trimmedLine.Contains("\"ref\":"))
                    {
                        pipeline.@ref = ExtractJsonValue(trimmedLine, "ref");
                    }
                    else if (trimmedLine.Contains("\"status\":"))
                    {
                        var statusStr = ExtractJsonValue(trimmedLine, "status");
                        if (Enum.TryParse<GitLabJobStatus>(statusStr, true, out var status))
                        {
                            pipeline.status = status;
                        }
                    }
                    else if (trimmedLine.Contains("\"web_url\":"))
                    {
                        pipeline.webUrl = ExtractJsonValue(trimmedLine, "web_url");
                    }
                    else if (trimmedLine.Contains("\"source\":"))
                    {
                        pipeline.source = ExtractJsonValue(trimmedLine, "source");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"Lỗi parse pipeline response: {ex.Message}");
            }
            
            return pipeline;
        }
        
        /// <summary>
        /// Parse JSON response thành danh sách jobs
        /// </summary>
        private List<GitLabBuildJob> ParseJobsResponse(string jsonResponse)
        {
            var jobs = new List<GitLabBuildJob>();
            
            try
            {
                // Simple JSON parsing implementation
                var lines = jsonResponse.Split('\n');
                GitLabBuildJob currentJob = null;
                
                foreach (var line in lines)
                {
                    var trimmedLine = line.Trim();
                    
                    if (trimmedLine.Contains("\"id\":"))
                    {
                        if (currentJob != null)
                        {
                            jobs.Add(currentJob);
                        }
                        currentJob = new GitLabBuildJob();
                        
                        var idStr = ExtractJsonValue(trimmedLine, "id");
                        if (int.TryParse(idStr, out int id))
                        {
                            currentJob.id = id;
                        }
                    }
                    else if (currentJob != null)
                    {
                        if (trimmedLine.Contains("\"name\":"))
                        {
                            currentJob.name = ExtractJsonValue(trimmedLine, "name");
                            currentJob.jobType = GetJobTypeFromName(currentJob.name);
                        }
                        else if (trimmedLine.Contains("\"status\":"))
                        {
                            var statusStr = ExtractJsonValue(trimmedLine, "status");
                            if (Enum.TryParse<GitLabJobStatus>(statusStr, true, out var status))
                            {
                                currentJob.status = status;
                            }
                        }
                        else if (trimmedLine.Contains("\"stage\":"))
                        {
                            currentJob.stage = ExtractJsonValue(trimmedLine, "stage");
                        }
                        else if (trimmedLine.Contains("\"web_url\":"))
                        {
                            currentJob.webUrl = ExtractJsonValue(trimmedLine, "web_url");
                        }
                    }
                }
                
                if (currentJob != null)
                {
                    jobs.Add(currentJob);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"Lỗi parse jobs response: {ex.Message}");
            }
            
            return jobs;
        }
        
        /// <summary>
        /// Extract giá trị từ JSON line
        /// </summary>
        private string ExtractJsonValue(string line, string key)
        {
            var keyPattern = $"\"{key}\":";
            var startIndex = line.IndexOf(keyPattern);
            if (startIndex == -1) return "";
            
            startIndex += keyPattern.Length;
            var valueStart = line.IndexOf('"', startIndex);
            if (valueStart == -1) return "";
            
            valueStart++;
            var valueEnd = line.IndexOf('"', valueStart);
            if (valueEnd == -1) return "";
            
            return line.Substring(valueStart, valueEnd - valueStart);
        }
        
        /// <summary>
        /// Xác định job type từ tên job
        /// </summary>
        private GitLabBuildJobType GetJobTypeFromName(string jobName)
        {
            switch (jobName)
            {
                case "build_apk_and_verify": return GitLabBuildJobType.BuildAPKAndVerify;
                case "build_aab": return GitLabBuildJobType.BuildAAB;
                case "build_apk_by_tag": return GitLabBuildJobType.BuildAPKByTag;
                case "build_self_test": return GitLabBuildJobType.BuildSelfTest;
                case "check_build_failure": return GitLabBuildJobType.CheckBuildFailure;
                case "upload_internal": return GitLabBuildJobType.UploadInternal;
                case "clear_library_cache": return GitLabBuildJobType.ClearLibraryCache;
                default: return GitLabBuildJobType.BuildAPKByTag;
            }
        }
    }
    
    /// <summary>
    /// Generic API response wrapper
    /// </summary>
    public class ApiResponse<T>
    {
        public bool success;
        public T data;
        public string message;
        public string errorMessage;
        
        public static ApiResponse<T> Success(T data, string message = "")
        {
            return new ApiResponse<T>
            {
                success = true,
                data = data,
                message = message
            };
        }
        
        public static ApiResponse<T> Error(string error)
        {
            return new ApiResponse<T>
            {
                success = false,
                errorMessage = error
            };
        }
    }
}
