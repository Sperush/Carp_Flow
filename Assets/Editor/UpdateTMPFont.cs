using UnityEngine;
using UnityEditor;
using TMPro;

public class UpdateTMPFont : EditorWindow
{
    public TMP_FontAsset newFont;

    [MenuItem("Tools/Update All TMP Fonts")]
    public static void ShowWindow()
    {
        GetWindow<UpdateTMPFont>("Update TMP Fonts");
    }

    void OnGUI()
    {
        GUILayout.Label("Cập nhật Font cho toàn bộ TMP trong Scene", EditorStyles.boldLabel);

        newFont = (TMP_FontAsset)EditorGUILayout.ObjectField("Font Mới", newFont, typeof(TMP_FontAsset), false);

        if (GUILayout.Button("Cập nhật ngay"))
        {
            if (newFont == null)
            {
                Debug.LogWarning("Vui lòng gắn Font Asset mới vào trước khi cập nhật!");
                return;
            }

            // Tìm toàn bộ các component TMP_Text (Bao gồm cả UI và 3D Text)
            TMP_Text[] allText = FindObjectsOfType<TMP_Text>(true);
            int count = 0;

            foreach (TMP_Text txt in allText)
            {
                // Có thể thêm điều kiện: if (txt.font == oldFont) để chỉ đổi những text dùng font cũ
                txt.font = newFont;
                EditorUtility.SetDirty(txt); // Đánh dấu object đã bị thay đổi để Unity lưu lại
                count++;
            }

            Debug.Log($"Đã cập nhật thành công {count} TextMeshPro object sang font {newFont.name}.");
        }
    }
}