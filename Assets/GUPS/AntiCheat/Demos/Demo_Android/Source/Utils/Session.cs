// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Persistent session state; tracks the active level inside the loaded <see cref="LevelsPackage"/>.
	/// </summary>
	public class Session : Singleton<Session>  
	{
		private LevelsPackage _levels;
		private int _currentLevelId = 0;

		private void Awake() {
			_levels = Resources.Load<LevelsPackage>(LevelsPackage.ResourcePath);
		}

		/// <summary>
		/// Selects the level with the given 1-based id as the next to play.
		/// </summary>
		/// <param name="id">1-based level id.</param>
		public void PlayLevel(int id) {
			_currentLevelId = id;
		}

		/// <summary>
		/// Advances to the next level in the package.
		/// </summary>
		public void PlayNext() {
			_currentLevelId++;
		}

		/// <summary>
		/// Returns the <see cref="LevelMetadata"/> for the active level.
		/// </summary>
		/// <returns>The metadata for the currently selected level.</returns>
		public LevelMetadata GetLevelMetadata() {
			return _levels.metadataList[_currentLevelId -1];
		}

		/// <summary>
		/// Returns <c>true</c> if the package contains a level after the current one.
		/// </summary>
		/// <returns><c>true</c> when there is a next level.</returns>
		public bool HasNext() {
			return (_currentLevelId < _levels.metadataList.Count);
		}

		/// <summary>
		/// Returns the 1-based id of the active level.
		/// </summary>
		/// <returns>The active level id.</returns>
		public int GetLevelId() {
			return _currentLevelId;
		}

		/// <summary>
		/// Returns the total number of levels in the loaded package.
		/// </summary>
		/// <returns>The number of available levels.</returns>
		public int GetTotalLevels() {
			return _levels.metadataList.Count;
		}
	}

}
