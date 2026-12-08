using Flameworks.Runtime.Data.QuickAccess;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Flameworks.Editor
{
    /// <summary>
    /// Credit: KhanhND/Sperush 2025
    /// </summary>
    public class QuickAccessWindow : EditorWindow
    {
        private static GUIStyle _titleStyle;
        private static GUIStyle _buttonStyle;
        private Object _entryScene;
        private QuickAccessDatabase _quickAccessDatabase;

        [MenuItem("Flameworks/Window/QuickAccess")]
        private static void ShowWindow()
        {
            var window = GetWindow<QuickAccessWindow>();
            window.titleContent = new GUIContent("Quick Access");
            window.Show();
        }

        private void OnEnable()
        {
            _titleStyle = new GUIStyle();
            _titleStyle.fontSize = 20;
            _titleStyle.normal.textColor = Color.green;
            _titleStyle.fontStyle = FontStyle.Bold;
            _titleStyle.alignment = TextAnchor.MiddleCenter;
        }

        private Vector2 _scrollPosition;

        private void OnGUI()
        {
            if( _quickAccessDatabase == null)
            {
                _quickAccessDatabase = QuickAccessDatabase.Instance;
            }

            if (_entryScene == null)
            {
                _entryScene = _quickAccessDatabase?.EntryScene;
            }

            HandleMiddleMouseScroll();

            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition, GUILayout.Width(position.width), GUILayout.Height(position.height));

            GUILayout.Label("Play", _titleStyle);
            EditorGUILayout.BeginHorizontal();
            _entryScene = EditorGUILayout.ObjectField(_entryScene, typeof(Object), false, GUILayout.Width(Screen.width * 0.3f));

            if(!Application.isPlaying)
            {
                if (GUILayout.Button("Play From Entry Scene"))
                {
                    OpenAndPlayScene(_entryScene);
                }
            }
            else
            {
                var textStyle = new GUIStyle();
                textStyle.normal.textColor = Color.white;
                textStyle.alignment = TextAnchor.MiddleCenter;
                GUILayout.Label("Cannot play scene while in play mode", textStyle);
            }
            EditorGUILayout.EndHorizontal();

            if (_quickAccessDatabase != null)
            {
                foreach (var category in _quickAccessDatabase.Categories)
                {
                    GUILayout.Space(10);
                    GUILayout.Label(category.name, _titleStyle);
                    foreach (var obj in category.objects)
                    {
                        DrawOpenAsset(obj);
                    }
                }
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label("QuickAccess Database", _titleStyle);

            EditorGUILayout.BeginHorizontal();
            _quickAccessDatabase = EditorGUILayout.ObjectField(_quickAccessDatabase, typeof(QuickAccessDatabase), false) as QuickAccessDatabase;

            if(_quickAccessDatabase == null)
            {
                if(GUILayout.Button("Create", GUILayout.MaxWidth(50)))
                {
                    _quickAccessDatabase = CreateInstance<QuickAccessDatabase>();
                    AssetDatabase.CreateAsset(_quickAccessDatabase, "Assets/Resources/QuickAccessDatabase.asset");
                    AssetDatabase.SaveAssets();
                }
            }

            EditorGUILayout.EndHorizontal();

            GUILayout.EndScrollView();
        }

        private void HandleMiddleMouseScroll()
        {
            if (Event.current.type == EventType.ScrollWheel && Event.current.button == 2)
            {
                _scrollPosition += Event.current.delta * 10;
                Event.current.Use();
            }
        }

        void DrawOpenAsset(Object target)
        {
            if (target == null) return;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(target.name, GUILayout.MinWidth(200)))
            {
                // open prefab
                AssetDatabase.OpenAsset(target);
            }

            if (GUILayout.Button("Ping", GUILayout.MaxWidth(50)))
            {
                // ping prefab
                EditorGUIUtility.PingObject(target);
            }

            GUILayout.EndHorizontal();
        }

        void OpenAndPlayScene(Object scene)
        {
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            EditorSceneManager.OpenScene(AssetDatabase.GetAssetPath(scene));

            EditorApplication.isPlaying = true;
        }
    }
}