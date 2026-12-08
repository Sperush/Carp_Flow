using UnityEditor;
using UnityEngine;
using System.IO;

namespace Sperush.Advertisement.AdmobAoa.Editor
{
    public static class AoaDocumentationEditor
    {
        [MenuItem("Sperush/Documentation/Admob AOA Documentation")]
        public static void OpenDocumentation()
        {
            // Path relative to the project root
            string relativePath = "Packages/com.sperush.advertisement.admob-aoa-module/Documentation/README.md";
            string absolutePath = Path.GetFullPath(relativePath);

            if (File.Exists(absolutePath))
            {
                Application.OpenURL(absolutePath);
            }
            else
            {
                Debug.LogError($"Could not find documentation at: {absolutePath}");

                // Fallback trying to find asset if file path fails (e.g. embedded package)
                var obj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(relativePath);
                if (obj != null)
                {
                    AssetDatabase.OpenAsset(obj);
                }
            }
        }
    }
}
