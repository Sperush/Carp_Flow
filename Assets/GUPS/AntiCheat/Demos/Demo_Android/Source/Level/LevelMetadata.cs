// System
using System;

// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
    /// <summary>
    /// Serializable descriptor for a single level entry inside a <see cref="LevelsPackage"/>.
    /// </summary>
    [Serializable]
    public class LevelMetadata
    {
        [SerializeField]
        private string sceneName;

        [SerializeField]
        private string levelName;

        /// <summary>
        /// Display name shown in the UI. Falls back to "Untitled" when unset.
        /// </summary>
        public string LevelName
        {
            get { return (levelName == null || levelName == "") ? "Untitled" : levelName; }
            set { levelName = value; }
        }

        /// <summary>
        /// Name of the scene file backing this level (without extension).
        /// </summary>
        public string SceneName
        {
            get
            {
                Debug.Log("Scene Name : " + this.sceneName);
                return this.sceneName;
            }
        }
    }
}