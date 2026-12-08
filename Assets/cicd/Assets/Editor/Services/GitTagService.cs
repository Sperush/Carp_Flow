using System;
using System.Threading.Tasks;
using UnityEngine;
using GitLabRemoteBuild.Core;

namespace GitLabRemoteBuild.Services
{
    /// <summary>
    /// High-level Git tag operations service
    /// Handles tag creation, pushing, and validation
    /// </summary>
    public class GitTagService
    {
        private readonly GitAuthenticationService authService;
        private readonly GitCommandExecutor commandExecutor;

        public GitTagService()
        {
            authService = new GitAuthenticationService();
            commandExecutor = new GitCommandExecutor();
        }

        /// <summary>
        /// Create and push a Git tag
        /// </summary>
        public async Task<GitResult> CreateAndPushTagAsync(TagCreationOptions options)
        {
            try
            {
                Debug.Log($"[GitTagService] Creating tag: {options.TagName}");

                // Validate tag name
                var validation = ValidateTagName(options.TagName);
                if (!validation.IsSuccess)
                {
                    return validation;
                }

                // Create tag
                var createResult = await CreateTagAsync(options);
                if (!createResult.IsSuccess)
                {
                    return createResult;
                }

                // Push tag if requested
                if (options.PushAfterCreation)
                {
                    var pushResult = await PushTagAsync(options.TagName, options.ForceMode);
                    if (!pushResult.IsSuccess)
                    {
                        // If push failed and not force mode, clean up local tag
                        if (!options.ForceMode)
                        {
                            Debug.Log($"[GitTagService] Cleaning up local tag due to push failure...");
                            await DeleteLocalTagAsync(options.TagName);
                        }
                        return pushResult;
                    }
                }

                var successMessage = options.PushAfterCreation
                    ? $"Tag '{options.TagName}' created and pushed successfully"
                    : $"Tag '{options.TagName}' created successfully";

                return GitResult.Success(successMessage, successMessage);
            }
            catch (Exception ex)
            {
                return GitResult.Error($"Tag creation failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Create a Git tag locally
        /// </summary>
        public async Task<GitResult> CreateTagAsync(TagCreationOptions options)
        {
            try
            {
                var tagCommand = BuildTagCommand(options);
                Debug.Log($"[GitTagService] Executing tag command: git {tagCommand}");

                var result = await commandExecutor.ExecuteAsync(tagCommand);

                if (result.IsSuccess)
                {
                    var tagType = options.IsAnnotated ? "annotated" : "lightweight";
                    var successMessage = options.ForceMode
                        ? $"Tag '{options.TagName}' ({tagType}) created/overwritten successfully"
                        : $"Tag '{options.TagName}' ({tagType}) created successfully";

                    Debug.Log($"[GitTagService] {successMessage}");
                    return GitResult.Success(result.Output, successMessage);
                }
                else
                {
                    return GitResult.Error($"Failed to create tag: {result.ErrorMessage}");
                }
            }
            catch (Exception ex)
            {
                return GitResult.Error($"Tag creation failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Push a tag to remote repository
        /// </summary>
        public async Task<GitResult> PushTagAsync(string tagName, bool forceMode = false)
        {
            try
            {
                var pushCommand = forceMode
                    ? $"push origin {tagName} --force"
                    : $"push origin {tagName}";

                Debug.Log($"[GitTagService] Pushing tag: {tagName}");

                var result = await authService.ExecuteWithAuthAsync(pushCommand, requiresAuth: true);

                if (result.IsSuccess)
                {
                    var message = forceMode
                        ? $"Tag '{tagName}' force pushed to remote (overwritten)"
                        : $"Tag '{tagName}' pushed to remote";
                    
                    Debug.Log($"[GitTagService] {message}");
                    return GitResult.Success(result.Output, message);
                }
                else
                {
                    return GitResult.Error($"Failed to push tag: {result.ErrorMessage}");
                }
            }
            catch (Exception ex)
            {
                return GitResult.Error($"Tag push failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Delete a local tag
        /// </summary>
        public async Task<GitResult> DeleteLocalTagAsync(string tagName)
        {
            try
            {
                var result = await commandExecutor.ExecuteAsync($"tag -d {tagName}");
                
                if (result.IsSuccess)
                {
                    Debug.Log($"[GitTagService] Local tag '{tagName}' deleted");
                    return GitResult.Success(result.Output, $"Local tag '{tagName}' deleted");
                }
                else
                {
                    return GitResult.Error($"Failed to delete local tag: {result.ErrorMessage}");
                }
            }
            catch (Exception ex)
            {
                return GitResult.Error($"Tag deletion failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Check if a tag exists locally
        /// </summary>
        public async Task<GitResult<bool>> TagExistsAsync(string tagName)
        {
            try
            {
                var result = await commandExecutor.ExecuteAsync($"tag -l {tagName}");
                var exists = !string.IsNullOrEmpty(result.Output.Trim());
                
                return GitResult<bool>.Success(exists, 
                    exists ? $"Tag '{tagName}' exists" : $"Tag '{tagName}' does not exist");
            }
            catch (Exception ex)
            {
                return GitResult<bool>.Error($"Tag existence check failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Get repository status
        /// </summary>
        public async Task<GitResult<GitRepositoryStatus>> GetRepositoryStatusAsync()
        {
            try
            {
                var status = new GitRepositoryStatus();

                // Check uncommitted changes
                var statusResult = await commandExecutor.ExecuteAsync("status --porcelain");
                if (statusResult.IsSuccess)
                {
                    status.HasUncommittedChanges = !string.IsNullOrEmpty(statusResult.Output.Trim());
                    status.UncommittedFiles = ParseStatusOutput(statusResult.Output);
                }

                // Get current branch
                var branchResult = await commandExecutor.ExecuteAsync("branch --show-current");
                if (branchResult.IsSuccess)
                {
                    status.CurrentBranch = branchResult.Output.Trim();
                }

                // Get current commit SHA
                var commitResult = await commandExecutor.ExecuteAsync("rev-parse HEAD");
                if (commitResult.IsSuccess)
                {
                    status.CurrentCommitSha = commitResult.Output.Trim();
                }

                // Get latest commit info
                var commitInfoResult = await commandExecutor.ExecuteAsync("log -1 --pretty=format:\"%s|%an|%ad\" --date=format:\"%Y-%m-%d %H:%M:%S\"");
                if (commitInfoResult.IsSuccess && !string.IsNullOrEmpty(commitInfoResult.Output))
                {
                    var parts = commitInfoResult.Output.Trim().Replace("\"", "").Split('|');
                    if (parts.Length >= 3)
                    {
                        status.LastCommitMessage = parts[0];
                        status.LastCommitAuthor = parts[1];
                        status.LastCommitTimestamp = parts[2];
                    }
                }

                // Set lastCommitSha from currentCommitSha for compatibility
                status.LastCommitSha = status.CurrentCommitSha;

                // Check for unpushed commits with improved remote tracking
                status.HasUnpushedCommits = await CheckForUnpushedCommitsAsync(status.CurrentBranch);

                // Check Git user configuration
                var userNameResult = await commandExecutor.ExecuteAsync("config user.name");
                var userEmailResult = await commandExecutor.ExecuteAsync("config user.email");

                status.IsGitUserConfigured = userNameResult.IsSuccess && userEmailResult.IsSuccess;
                if (status.IsGitUserConfigured)
                {
                    status.GitUserName = userNameResult.Output.Trim();
                    status.GitUserEmail = userEmailResult.Output.Trim();
                }

                return GitResult<GitRepositoryStatus>.Success(status, "Repository status retrieved successfully");
            }
            catch (Exception ex)
            {
                return GitResult<GitRepositoryStatus>.Error($"Failed to get repository status: {ex.Message}");
            }
        }

        /// <summary>
        /// Check for unpushed commits with improved remote tracking detection
        /// </summary>
        private async Task<bool> CheckForUnpushedCommitsAsync(string currentBranch)
        {
            if (string.IsNullOrEmpty(currentBranch))
            {
                return false;
            }

            try
            {
                // Method 1: Try to get the upstream branch
                var upstreamResult = await commandExecutor.ExecuteAsync($"rev-parse --abbrev-ref {currentBranch}@{{upstream}}");
                if (upstreamResult.IsSuccess)
                {
                    var upstreamBranch = upstreamResult.Output.Trim();
                    var unpushedResult = await commandExecutor.ExecuteAsync($"log {upstreamBranch}..HEAD --oneline");
                    if (unpushedResult.IsSuccess)
                    {
                        return !string.IsNullOrEmpty(unpushedResult.Output.Trim());
                    }
                }

                // Method 2: Try common remote branch patterns
                var commonRemoteBranches = new[]
                {
                    $"origin/{currentBranch}",
                    "origin/main",
                    "origin/master",
                    "origin/develop",
                    "origin/cicd"
                };

                foreach (var remoteBranch in commonRemoteBranches)
                {
                    var checkRemoteResult = await commandExecutor.ExecuteAsync($"rev-parse --verify {remoteBranch}");
                    if (checkRemoteResult.IsSuccess)
                    {
                        var unpushedResult = await commandExecutor.ExecuteAsync($"log {remoteBranch}..HEAD --oneline");
                        if (unpushedResult.IsSuccess)
                        {
                            return !string.IsNullOrEmpty(unpushedResult.Output.Trim());
                        }
                    }
                }

                // Method 3: Check if there are any remotes at all
                var remotesResult = await commandExecutor.ExecuteAsync("remote");
                if (!remotesResult.IsSuccess || string.IsNullOrEmpty(remotesResult.Output.Trim()))
                {
                    // No remotes configured, so no unpushed commits by definition
                    return false;
                }

                // Method 4: Fallback - assume no unpushed commits if we can't determine
                Debug.LogWarning($"[GitTagService] Could not determine unpushed commits status for branch '{currentBranch}'. Assuming no unpushed commits.");
                return false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GitTagService] Error checking unpushed commits: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Get the default remote branch name for the current repository
        /// </summary>
        private async Task<string> GetDefaultRemoteBranchAsync()
        {
            try
            {
                // Try to get the default branch from remote
                var remoteHeadResult = await commandExecutor.ExecuteAsync("symbolic-ref refs/remotes/origin/HEAD");
                if (remoteHeadResult.IsSuccess)
                {
                    var remoteBranch = remoteHeadResult.Output.Trim();
                    if (remoteBranch.StartsWith("refs/remotes/"))
                    {
                        return remoteBranch.Substring("refs/remotes/".Length);
                    }
                }

                // Fallback to common branch names
                var commonBranches = new[] { "origin/main", "origin/master", "origin/develop" };
                foreach (var branch in commonBranches)
                {
                    var checkResult = await commandExecutor.ExecuteAsync($"rev-parse --verify {branch}");
                    if (checkResult.IsSuccess)
                    {
                        return branch;
                    }
                }

                return "origin/main"; // Final fallback
            }
            catch
            {
                return "origin/main";
            }
        }

        #region Private Methods

        private GitResult ValidateTagName(string tagName)
        {
            if (string.IsNullOrEmpty(tagName))
            {
                return GitResult.Error("Tag name cannot be empty");
            }

            if (tagName.Contains(" "))
            {
                return GitResult.Error("Tag name cannot contain spaces");
            }

            // Add more validation rules as needed
            return GitResult.Success();
        }

        private string BuildTagCommand(TagCreationOptions options)
        {
            if (string.IsNullOrEmpty(options.Message) || !options.IsAnnotated)
            {
                // Lightweight tag
                return options.ForceMode ? $"tag -f {options.TagName}" : $"tag {options.TagName}";
            }
            else
            {
                // Annotated tag
                return options.ForceMode 
                    ? $"tag -f -a {options.TagName} -m \"{options.Message}\""
                    : $"tag -a {options.TagName} -m \"{options.Message}\"";
            }
        }

        private System.Collections.Generic.List<string> ParseStatusOutput(string statusOutput)
        {
            var files = new System.Collections.Generic.List<string>();
            
            if (string.IsNullOrEmpty(statusOutput))
                return files;

            var lines = statusOutput.Split('\n');
            foreach (var line in lines)
            {
                if (!string.IsNullOrEmpty(line.Trim()))
                {
                    // Extract filename from Git status format (e.g., " M filename" or "?? filename")
                    var filename = line.Length > 3 ? line.Substring(3).Trim() : line.Trim();
                    files.Add(filename);
                }
            }

            return files;
        }

        #endregion
    }
}
