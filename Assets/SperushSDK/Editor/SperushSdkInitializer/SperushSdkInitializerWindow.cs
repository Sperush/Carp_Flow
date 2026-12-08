using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;

public class SperushSdkInitializerWindow : EditorWindow
{
    private Vector2 scrollPosition;
    private bool isProcessing = false;
    private string statusMessage = "Ready to initialize";
    private Color statusColor = Color.white;

    // Các biến dùng cho Giai đoạn 2 (Tuần tự)
    private Queue<string> gitPackagesQueue = new Queue<string>();
    private AddRequest addRequest;

    [MenuItem("Window/Sperush SDK/Initializer")]
    public static void ShowWindow()
    {
        GetWindow<SperushSdkInitializerWindow>("Sperush SDK Initializer");
    }

    private void OnGUI()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("Sperush SDK Initializer (Smart Git Mode)", new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, alignment = TextAnchor.MiddleCenter });
        EditorGUILayout.EndVertical();

        scrollPosition = GUILayout.BeginScrollView(scrollPosition);

        DisplayScopeInfo();
        EditorGUILayout.Space();
        DisplayPackageInfo();
        EditorGUILayout.Space();
        DisplayStatusMessage();

        EditorGUILayout.Space();

        GUI.enabled = !isProcessing;
        GUI.backgroundColor = isProcessing ? Color.gray : new Color(0.2f, 0.8f, 0.2f);
        if (GUILayout.Button(isProcessing ? "Processing..." : "START INIT / UPDATE", GUILayout.Height(45)))
        {
            ExecuteSmartInitialization();
        }
        GUI.backgroundColor = Color.white;
        GUI.enabled = true;

        GUILayout.EndScrollView();
    }

    private void ExecuteSmartInitialization()
    {
        isProcessing = true;
        statusMessage = "Phase 1: Updating Manifest...";
        statusColor = Color.cyan;
        gitPackagesQueue.Clear();

        try
        {
            string manifestPath = Path.Combine(Application.dataPath, "../Packages/manifest.json");
            if (!File.Exists(manifestPath))
            {
                FinishWithError("manifest.json not found!");
                return;
            }

            string jsonContent = File.ReadAllText(manifestPath);
            bool manifestModified = false;

            // 1. Cài đặt Scoped Registries
            foreach (var scope in ScopedRegistryConfig.GetRequiredScopes())
            {
                if (!jsonContent.Contains(scope.url))
                {
                    jsonContent = InjectScope(jsonContent, scope);
                    manifestModified = true;
                }
            }

            // 2. Lọc Package
            foreach (var target in ScopedRegistryConfig.GetPackagesToAdd())
            {
                // Nếu là link Git -> Đưa vào hàng đợi để cài tuần tự bằng Client.Add
                if (target.Contains(".git") || target.Contains("http"))
                {
                    string pkgName = ExtractPackageNameFromGitUrl(target);
                    if (string.IsNullOrEmpty(pkgName)) continue;

                    string pattern = $"\"{pkgName}\"\\s*:\\s*\"([^\"]+)\"";
                    Match match = Regex.Match(jsonContent, pattern);

                    if (match.Success)
                    {
                        if (match.Groups[1].Value != target) gitPackagesQueue.Enqueue(target); // Update
                    }
                    else
                    {
                        gitPackagesQueue.Enqueue(target); // Add new
                    }
                }
                else
                {
                    // Nếu là package Registry -> Ghi thẳng vào Manifest
                    string[] parts = target.Split('@');
                    string pkgName = parts[0];
                    string pkgSource = parts.Length > 1 ? parts[1] : "latest";

                    string pattern = $"\"{pkgName}\"\\s*:\\s*\"([^\"]+)\"";
                    Match match = Regex.Match(jsonContent, pattern);

                    if (match.Success)
                    {
                        string currentVer = match.Groups[1].Value;
                        if (currentVer != pkgSource)
                        {
                            jsonContent = jsonContent.Replace($"\"{pkgName}\": \"{currentVer}\"", $"\"{pkgName}\": \"{pkgSource}\"");
                            manifestModified = true;
                        }
                    }
                    else
                    {
                        string newDep = $"\"{pkgName}\": \"{pkgSource}\",";
                        jsonContent = Regex.Replace(jsonContent, @"(""dependencies""\s*:\s*\{)", "$1\n    " + newDep);
                        manifestModified = true;
                    }
                }
            }

            // 3. Lưu Manifest nếu có thay đổi
            if (manifestModified)
            {
                File.WriteAllText(manifestPath, jsonContent);
                AssetDatabase.Refresh();

                // Kích hoạt Resolve (chỉ gọi hàm, không cần track biến ResolveRequest)
                Client.Resolve();
            }

            // Chuyển luôn sang Giai đoạn 2. 
            // UPM sẽ tự động đợi file manifest cập nhật xong mới chạy các lệnh Add.
            StartGitQueue();
        }
        catch (System.Exception e)
        {
            FinishWithError($"Error: {e.Message}");
        }
    }

    // --- XỬ LÝ HÀNG ĐỢI GIT (TUẦN TỰ) ---

    private void StartGitQueue()
    {
        if (gitPackagesQueue.Count > 0)
        {
            ProcessNextGitPackage();
        }
        else
        {
            FinishSuccess();
        }
    }

    private void ProcessNextGitPackage()
    {
        if (gitPackagesQueue.Count == 0)
        {
            FinishSuccess();
            return;
        }

        string gitUrl = gitPackagesQueue.Dequeue();
        string pkgName = ExtractPackageNameFromGitUrl(gitUrl);

        statusMessage = $"Phase 2: Downloading {pkgName}...\n(Git clone is heavy, please wait 1-2 mins)";
        statusColor = Color.yellow;
        Repaint();

        // Cài tuần tự 1 Git package mỗi lần
        addRequest = Client.Add(gitUrl);
        EditorApplication.update += CheckAddProgress;
    }

    private void CheckAddProgress()
    {
        if (addRequest != null && addRequest.IsCompleted)
        {
            EditorApplication.update -= CheckAddProgress;

            if (addRequest.Status == StatusCode.Success)
            {
                Debug.Log($"[Sperush] Successfully installed: {addRequest.Result.packageId}");
                ProcessNextGitPackage();
            }
            else
            {
                FinishWithError($"Failed to install Git package: {addRequest.Error.message}");
            }
        }
    }

    // --- UTILITIES ---

    private string ExtractPackageNameFromGitUrl(string url)
    {
        Match pathMatch = Regex.Match(url, @"path=([^/&?#]+)");
        if (pathMatch.Success) return pathMatch.Groups[1].Value;
        Match gitMatch = Regex.Match(url, @"/([^/]+)\.git");
        if (gitMatch.Success) return gitMatch.Groups[1].Value;
        return "";
    }

    private string InjectScope(string json, ScopedRegistryConfig.ScopedRegistry scope)
    {
        string entry = $"{{\"name\": \"{scope.name}\", \"url\": \"{scope.url}\", \"scopes\": [\"{string.Join("\", \"", scope.scopes)}\"]}}";
        if (json.Contains("\"scopedRegistries\""))
            return Regex.Replace(json, @"(""scopedRegistries""\s*:\s*\[)", "$1\n    " + entry + ",");
        return json.Replace("\"dependencies\": {", $"\"scopedRegistries\": [\n    {entry}\n  ],\n  \"dependencies\": {{");
    }

    private void FinishSuccess()
    {
        isProcessing = false;
        statusMessage = "✓ DONE! All packages installed successfully.";
        statusColor = Color.green;
        Repaint();
    }

    private void FinishWithError(string error)
    {
        isProcessing = false;
        statusMessage = $"✗ {error}";
        statusColor = Color.red;
        Debug.LogError($"[Sperush SDK] {error}");
        Repaint();
    }

    private void DisplayScopeInfo()
    {
        GUILayout.Label("1. Registries", EditorStyles.boldLabel);
        foreach (var s in ScopedRegistryConfig.GetRequiredScopes())
            EditorGUILayout.LabelField($"- {s.name}", EditorStyles.miniLabel);
    }

    private void DisplayPackageInfo()
    {
        GUILayout.Label("2. Target Packages", EditorStyles.boldLabel);
        foreach (var p in ScopedRegistryConfig.GetPackagesToAdd())
        {
            string displayName = p.Contains("http") ? ExtractPackageNameFromGitUrl(p) + " (Git)" : p;
            EditorGUILayout.LabelField($"• {displayName}", EditorStyles.label);
        }
    }

    private void DisplayStatusMessage()
    {
        GUI.color = statusColor;
        EditorGUILayout.HelpBox(statusMessage, MessageType.None);
        GUI.color = Color.white;
    }

    private void OnUpdate() { if (isProcessing) Repaint(); }
    private void OnEnable() => EditorApplication.update += OnUpdate;
    private void OnDisable() => EditorApplication.update -= OnUpdate;
}