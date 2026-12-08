using UnityEngine;
using UnityEditor;

namespace GitLabRemoteBuildManager
{
	/// <summary>
	/// Simple input dialog for Unity Editor
	/// </summary>
	public class EditorInputDialog : EditorWindow
	{
		private string inputText = "";
		private string dialogTitle = "";
		private string dialogMessage = "";
		private System.Action<string> onComplete;
		private bool isPassword = false;

		public static string Show(string title, string message, string defaultValue = "", bool password = false)
		{
			var window = CreateInstance<EditorInputDialog>();
			window.titleContent = new GUIContent(title);
			window.dialogTitle = title;
			window.dialogMessage = message;
			window.inputText = defaultValue ?? "";
			window.isPassword = password;
			window.minSize = new Vector2(400, 200);
			window.maxSize = new Vector2(400, 200);

			// Show as modal dialog
			window.ShowModal();

			return window.inputText;
		}

		private void OnGUI()
		{
			EditorGUILayout.Space(10);

			// Title
			EditorGUILayout.LabelField(dialogTitle, EditorStyles.boldLabel);
			EditorGUILayout.Space(5);

			// Message
			EditorGUILayout.LabelField(dialogMessage, EditorStyles.wordWrappedLabel);
			EditorGUILayout.Space(10);

			// Input field
			EditorGUILayout.LabelField("Input:");
			if (isPassword)
			{
				inputText = EditorGUILayout.PasswordField(inputText);
			}
			else
			{
				inputText = EditorGUILayout.TextField(inputText);
			}

			EditorGUILayout.Space(10);

			// Buttons
			EditorGUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();

			if (GUILayout.Button("OK", GUILayout.Width(80)))
			{
				Close();
			}

			if (GUILayout.Button("Cancel", GUILayout.Width(80)))
			{
				inputText = null; // Indicate cancellation
				Close();
			}

			EditorGUILayout.EndHorizontal();

			// Handle Enter key
			if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return)
			{
				Close();
				Event.current.Use();
			}

			// Handle Escape key
			if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
			{
				inputText = null;
				Close();
				Event.current.Use();
			}
		}
	}
}
