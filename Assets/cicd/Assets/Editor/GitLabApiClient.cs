using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using System.Threading.Tasks;

namespace GitLabCICD
{
    /// <summary>
    /// GitLab API client for managing CI/CD variables
    /// </summary>
    public class GitLabApiClient
    {
        private GitLabSettings settings;
        
        public GitLabApiClient(GitLabSettings settings)
        {
            this.settings = settings;
        }
        
        /// <summary>
        /// Get all CI/CD variables for the project or group
        /// </summary>
        public async Task<GitLabApiResponse<List<GitLabVariable>>> GetVariablesAsync()
        {
            string endpoint = settings.useGroupVariables 
                ? $"/groups/{settings.groupId}/variables"
                : $"/projects/{settings.projectId}/variables";
                
            return await SendGetRequestAsync<List<GitLabVariable>>(endpoint);
        }
        
        /// <summary>
        /// Create a new CI/CD variable
        /// </summary>
        public async Task<GitLabApiResponse<GitLabVariable>> CreateVariableAsync(GitLabVariable variable)
        {
            string endpoint = settings.useGroupVariables
                ? $"/groups/{settings.groupId}/variables"
                : $"/projects/{settings.projectId}/variables";

            var requestData = GitLabVariableRequest.FromGitLabVariable(variable);

            return await SendPostRequestAsync<GitLabVariable>(endpoint, requestData);
        }
        
        /// <summary>
        /// Update an existing CI/CD variable
        /// </summary>
        public async Task<GitLabApiResponse<GitLabVariable>> UpdateVariableAsync(GitLabVariable variable)
        {
            string encodedKey = UnityWebRequest.EscapeURL(variable.key);
            string endpoint = settings.useGroupVariables
                ? $"/groups/{settings.groupId}/variables/{encodedKey}"
                : $"/projects/{settings.projectId}/variables/{encodedKey}";

            var requestData = GitLabVariableRequest.FromGitLabVariable(variable);
            // Don't include key in update request
            requestData.key = null;

            return await SendPutRequestAsync<GitLabVariable>(endpoint, requestData);
        }
        
        /// <summary>
        /// Delete a CI/CD variable
        /// </summary>
        public async Task<GitLabApiResponse<object>> DeleteVariableAsync(string variableKey)
        {
            string encodedKey = UnityWebRequest.EscapeURL(variableKey);
            string endpoint = settings.useGroupVariables
                ? $"/groups/{settings.groupId}/variables/{encodedKey}"
                : $"/projects/{settings.projectId}/variables/{encodedKey}";

            return await SendDeleteRequestAsync(endpoint);
        }

        /// <summary>
        /// Check if a CI/CD variable exists
        /// Returns true if variable exists, false otherwise
        /// </summary>
        public async Task<bool> CheckVariableExistsAsync(string variableKey)
        {
            try
            {
                string encodedKey = UnityWebRequest.EscapeURL(variableKey);
                string endpoint = settings.useGroupVariables
                    ? $"/groups/{settings.groupId}/variables/{encodedKey}"
                    : $"/projects/{settings.projectId}/variables/{encodedKey}";

                var response = await SendGetRequestAsync<GitLabVariable>(endpoint);

                // Variable exists if response is successful (200 OK)
                return response.success && response.statusCode == 200;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GitLabApiClient] Error checking variable existence: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Test the connection to GitLab API
        /// </summary>
        public async Task<GitLabApiResponse<object>> TestConnectionAsync()
        {
            string endpoint = settings.useGroupVariables
                ? $"/groups/{settings.groupId}"
                : $"/projects/{settings.projectId}";

            return await SendGetRequestAsync<object>(endpoint);
        }
        
        private async Task<GitLabApiResponse<T>> SendGetRequestAsync<T>(string endpoint)
        {
            string url = settings.GetApiBaseUrl() + endpoint;
            
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.SetRequestHeader("PRIVATE-TOKEN", settings.accessToken);
                request.SetRequestHeader("Content-Type", "application/json");
                
                var operation = request.SendWebRequest();
                
                while (!operation.isDone)
                {
                    await Task.Yield();
                }
                
                return ProcessResponse<T>(request);
            }
        }
        
        private async Task<GitLabApiResponse<T>> SendPostRequestAsync<T>(string endpoint, object data)
        {
            string url = settings.GetApiBaseUrl() + endpoint;
            string jsonData = SerializeToJson(data);

            // Debug logging
            UnityEngine.Debug.Log($"POST Request to: {url}");
            UnityEngine.Debug.Log($"JSON Data: {jsonData}");

            using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonData);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("PRIVATE-TOKEN", settings.accessToken);
                request.SetRequestHeader("Content-Type", "application/json");

                var operation = request.SendWebRequest();

                while (!operation.isDone)
                {
                    await Task.Yield();
                }

                return ProcessResponse<T>(request);
            }
        }
        
        private async Task<GitLabApiResponse<T>> SendPutRequestAsync<T>(string endpoint, object data)
        {
            string url = settings.GetApiBaseUrl() + endpoint;
            string jsonData = SerializeToJson(data);

            // Debug logging
            UnityEngine.Debug.Log($"PUT Request to: {url}");
            UnityEngine.Debug.Log($"JSON Data: {jsonData}");

            using (UnityWebRequest request = new UnityWebRequest(url, "PUT"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonData);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("PRIVATE-TOKEN", settings.accessToken);
                request.SetRequestHeader("Content-Type", "application/json");

                var operation = request.SendWebRequest();

                while (!operation.isDone)
                {
                    await Task.Yield();
                }

                return ProcessResponse<T>(request);
            }
        }
        
        private async Task<GitLabApiResponse<object>> SendDeleteRequestAsync(string endpoint)
        {
            string url = settings.GetApiBaseUrl() + endpoint;
            
            using (UnityWebRequest request = UnityWebRequest.Delete(url))
            {
                request.SetRequestHeader("PRIVATE-TOKEN", settings.accessToken);
                request.SetRequestHeader("Content-Type", "application/json");
                
                var operation = request.SendWebRequest();
                
                while (!operation.isDone)
                {
                    await Task.Yield();
                }
                
                return ProcessResponse<object>(request);
            }
        }
        
        private GitLabApiResponse<T> ProcessResponse<T>(UnityWebRequest request)
        {
            var response = new GitLabApiResponse<T>();
            response.statusCode = (int)request.responseCode;
            
            if (request.result == UnityWebRequest.Result.Success)
            {
                response.success = true;
                
                if (!string.IsNullOrEmpty(request.downloadHandler.text))
                {
                    try
                    {
                        if (typeof(T) == typeof(List<GitLabVariable>))
                        {
                            // Handle array response
                            var wrapper = JsonUtility.FromJson<GitLabVariableArrayWrapper>("{\"variables\":" + request.downloadHandler.text + "}");
                            response.data = (T)(object)wrapper.variables;
                        }
                        else if (typeof(T) != typeof(object))
                        {
                            response.data = JsonUtility.FromJson<T>(request.downloadHandler.text);
                        }
                    }
                    catch (Exception ex)
                    {
                        response.success = false;
                        response.error = $"Failed to parse response: {ex.Message}";
                    }
                }
            }
            else
            {
                response.success = false;
                response.error = GetErrorMessage(request);
            }
            
            return response;
        }
        
        private string GetErrorMessage(UnityWebRequest request)
        {
            string baseError = $"HTTP {request.responseCode}: {request.error}";
            
            if (!string.IsNullOrEmpty(request.downloadHandler?.text))
            {
                try
                {
                    var errorResponse = JsonUtility.FromJson<GitLabErrorResponse>(request.downloadHandler.text);
                    if (!string.IsNullOrEmpty(errorResponse.message))
                    {
                        return $"{baseError} - {errorResponse.message}";
                    }
                }
                catch
                {
                    // If we can't parse the error response, just return the base error
                }
            }
            
            return baseError;
        }

        /// <summary>
        /// Custom JSON serialization to handle GitLab variable requests properly
        /// </summary>
        public string SerializeToJson(object data)
        {
            if (data is GitLabVariableRequest variable)
            {
                return SerializeGitLabVariable(variable);
            }

            // Fallback to Unity's JsonUtility for other objects
            return JsonUtility.ToJson(data);
        }

        /// <summary>
        /// Manually serialize GitLab variable to JSON to handle the @protected keyword
        /// </summary>
        private string SerializeGitLabVariable(GitLabVariableRequest variable)
        {
            var json = new System.Text.StringBuilder();
            json.Append("{");

            bool first = true;

            // Only include key for create operations (not for updates)
            if (!string.IsNullOrEmpty(variable.key))
            {
                json.Append($"\"key\":\"{EscapeJsonString(variable.key)}\"");
                first = false;
            }

            if (!first) json.Append(",");
            json.Append($"\"value\":\"{EscapeJsonString(variable.value ?? "")}\"");

            json.Append($",\"variable_type\":\"{EscapeJsonString(variable.variable_type ?? "env_var")}\"");
            json.Append($",\"protected\":{(variable.@protected ? "true" : "false")}");
            json.Append($",\"masked\":{(variable.masked ? "true" : "false")}");
            json.Append($",\"environment_scope\":\"{EscapeJsonString(variable.environment_scope ?? "*")}\"");

            if (!string.IsNullOrEmpty(variable.description))
            {
                json.Append($",\"description\":\"{EscapeJsonString(variable.description)}\"");
            }

            json.Append("}");
            return json.ToString();
        }

        /// <summary>
        /// Escape special characters in JSON strings
        /// </summary>
        private string EscapeJsonString(string str)
        {
            if (string.IsNullOrEmpty(str))
                return "";

            return str.Replace("\\", "\\\\")
                     .Replace("\"", "\\\"")
                     .Replace("\n", "\\n")
                     .Replace("\r", "\\r")
                     .Replace("\t", "\\t");
        }
    }
    
    [Serializable]
    public class GitLabVariableArrayWrapper
    {
        public List<GitLabVariable> variables;
    }
    
    [Serializable]
    public class GitLabErrorResponse
    {
        public string message;
        public string[] error;
    }

    /// <summary>
    /// Request model for creating/updating GitLab variables (handles the @protected keyword issue)
    /// </summary>
    public class GitLabVariableRequest
    {
        public string key;
        public string value;
        public string variable_type;
        public bool @protected;
        public bool masked;
        public string environment_scope;
        public string description;

        public GitLabVariableRequest()
        {
            key = "";
            value = "";
            variable_type = "env_var";
            @protected = false;
            masked = false;
            environment_scope = "*";
            description = "";
        }

        public static GitLabVariableRequest FromGitLabVariable(GitLabVariable variable)
        {
            return new GitLabVariableRequest
            {
                key = variable.key,
                value = variable.value,
                variable_type = variable.variable_type,
                @protected = variable.@protected,
                masked = variable.masked,
                environment_scope = variable.environment_scope,
                description = variable.description
            };
        }
    }
}
