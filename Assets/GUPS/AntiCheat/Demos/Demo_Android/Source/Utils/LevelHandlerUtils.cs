// System
using System;
using System.Collections;

// Unity
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Helpers for loading and unloading individual level scenes additively inside the LevelHandler scene.
	/// </summary>
	public class LevelHandlerUtils : MonoBehaviour 
	{
		private static Level _level;

		/// <summary>
		/// Project folder where the level scenes live; used to build the full scene path when running in the editor.
		/// </summary>
		public static String LevelRootPath = "Assets/GUPS/AntiCheat/Demos/Demo_Android/Scenes/Levels/";

		/// <summary>
		/// Additively loads the level scene whose file name is <paramref name="sceneName"/> and caches the spawned <see cref="Level"/> instance.
		/// </summary>
		/// <param name="sceneName">Scene file name without extension.</param>
		/// <returns>The coroutine enumerator.</returns>
		public static IEnumerator LoadLevel(string sceneName) 
		{
			String levelPath = LevelRootPath + sceneName + ".unity";

#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(levelPath, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.None));
#else
            SceneManager.LoadScene(System.IO.Path.GetFileNameWithoutExtension(levelPath), LoadSceneMode.Additive);
#endif
            yield return 0;

#if UNITY_2023_1_OR_NEWER
            _level = FindFirstObjectByType<Level>(FindObjectsInactive.Include);
#else
            _level = GameObject.FindObjectOfType<Level>();
#endif
        }

		/// <summary>
		/// Destroys the currently loaded level GameObject, if any.
		/// </summary>
        public static void DestroyLevel() {
			if(_level != null) {
				Destroy(_level.gameObject);
			}
		}
	}
}
