using System.IO;
using UnityEditor;
using UnityEngine;

namespace Sperush.Editor
{
    [InitializeOnLoad]
    public class AutoReimporterOnLoad
    {
        // === THAY ĐỔI DÒNG NÀY ===
        // Đặt đường dẫn đến thư mục bạn muốn re-import.
        private const string FOLDER_TO_REIMPORT = "Packages/com.sperush.core"; // <-- THAY ĐỔI TẠI ĐÂY

        // Constructor tĩnh này sẽ chạy MỖI KHI project mở HOẶC recompile
        static AutoReimporterOnLoad()
        {
            // Đăng ký lắng nghe sự kiện Package Manager
            UnityEditor.PackageManager.Events.registeredPackages += OnPackagesRegistered;
        }
 
        /// <summary>
        /// Được gọi khi có package mới được cài đặt hoặc cập nhật
        /// </summary>
        private static void OnPackagesRegistered(UnityEditor.PackageManager.PackageRegistrationEventArgs args)
        {
            // Kiểm tra xem có package nào được thêm mới không
            bool hasNewPackages = args.added != null && args.added.Count > 0;
            bool hasRemovedPackages = args.removed != null && args.removed.Count > 0;

            if (hasNewPackages || hasRemovedPackages)
            {
                Debug.Log($"[AutoReimporterOnLoad] Phát hiện package thay đổi:");
                if (hasNewPackages)
                {
                    foreach (var package in args.added)
                    {
                        Debug.Log($"  - Package mới: {package.name} v{package.version}");
                    }
                }
                if (hasRemovedPackages)
                {
                    foreach (var package in args.removed)
                    {
                        Debug.Log($"  - Package đã xóa: {package.name} v{package.version}");
                    }
                }

                // Delay một chút để đảm bảo package đã được cài đặt hoàn toàn
                EditorApplication.delayCall += () => {
                    EditorApplication.delayCall += RunAutoReimport;
                };
            }
        }

        private static void RunAutoReimport()
        {
            Debug.Log("[AutoReimporterOnLoad] Bắt đầu re-import do package thay đổi");
            // Kiểm tra xem thư mục có tồn tại không
            if (Directory.Exists(FOLDER_TO_REIMPORT))
            {
                Debug.Log($"[AutoReimporterOnLoad] Đang re-import thư mục: {FOLDER_TO_REIMPORT} (Do package mới được cài)");
                ReimportDirectory(FOLDER_TO_REIMPORT);
            }
            else
            {
                Debug.LogWarning($"[AutoReimporterOnLoad] Không tìm thấy thư mục: {FOLDER_TO_REIMPORT}. Bỏ qua re-import.");
            }
        }

        /// <summary>
        /// Hàm này tìm và re-import tất cả các tệp bên trong một thư mục.
        /// </summary>
        private static void ReimportDirectory(string directoryPath)
        {
            directoryPath = directoryPath.Replace("\\", "/");

            try
            {
                AssetDatabase.StartAssetEditing(); // Tạm dừng import tự động

                string[] allAssetPaths = AssetDatabase.GetAllAssetPaths();

                foreach (string assetPath in allAssetPaths)
                {
                    if (assetPath.StartsWith(directoryPath + "/"))
                    {
                        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[AutoReimporterOnLoad] Lỗi: {e.Message}");
            }
            finally
            {
                AssetDatabase.StopAssetEditing(); // Bật lại import tự động
                AssetDatabase.Refresh(); // Yêu cầu Unity làm mới
                Debug.Log($"[AutoReimporterOnLoad] Hoàn tất re-import cho: {directoryPath}");
            }
        }
    }
}