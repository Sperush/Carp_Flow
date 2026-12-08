// System
using System;

// Unity
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Base class for every demo scene controller; provides scene-switching helpers and ensures the <see cref="Session"/> singleton is alive.
	/// </summary>
	public class BaseScene : MonoBehaviour 
	{
		/// <summary>
		/// Logical identifier for the demo's three scenes.
		/// </summary>
		public enum Scene 
		{
			/// <summary>The title screen.</summary>
			Title,

			/// <summary>The level select grid.</summary>
			LevelSelect,

			/// <summary>The gameplay scene that hosts the currently selected level.</summary>
			LevelHandler
		}

		/// <summary>
		/// Project path to the title scene; used when running in the editor where scene paths are required.
		/// </summary>
		public String TitleScene = "Assets/GUPS/AntiCheat/Demos/Demo_Android/Scenes/Title/Title.unity";

		/// <summary>
		/// Project path to the level select scene.
		/// </summary>
        public String LevelSelectScene = "Assets/GUPS/AntiCheat/Demos/Demo_Android/Scenes/LevelSelect/LevelSelect.unity";

		/// <summary>
		/// Project path to the level handler scene.
		/// </summary>
        public String LevelHandlerScene = "Assets/GUPS/AntiCheat/Demos/Demo_Android/Scenes/LevelHandler/LevelHandler.unity";

        protected virtual void Awake() 
		{
			Session.Instantiate();
		}

		/// <summary>
		/// Loads the scene identified by <paramref name="scene"/>, using the editor scene manager in play mode and the runtime scene manager in builds.
		/// </summary>
		/// <param name="scene">Target scene.</param>
		protected void GoToScene(Scene scene) 
		{
			String scenePath = null;

			switch(scene)
			{
                case Scene.Title:
                    scenePath = TitleScene;
                    break;
                case Scene.LevelSelect:
                    scenePath = LevelSelectScene;
                    break;
                case Scene.LevelHandler:
                    scenePath = LevelHandlerScene;
                    break;
            }

#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single, LocalPhysicsMode.None));
#else
            SceneManager.LoadScene(System.IO.Path.GetFileNameWithoutExtension(scenePath));
#endif
        }
    }
}