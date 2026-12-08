// System
using System.Collections.Generic;

// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// <see cref="ScriptableObject"/> bundle holding the metadata of every level the demo can play.
	/// </summary>
	public class LevelsPackage : ScriptableObject 
	{
		/// <summary>
		/// Suffix appended to scene names that belong to a level.
		/// </summary>
		public const string Suffix = "_level";

		/// <summary>
		/// Resources-relative path used by <see cref="Session"/> to load the package at runtime.
		/// </summary>
		public const string ResourcePath = "Levels/LevelsPackage";

		/// <summary>
		/// Ordered metadata for every level included in this package.
		/// </summary>
		public List<LevelMetadata> metadataList;

		/// <summary>
		/// Editor-only flag set to <c>true</c> when the package has unsaved changes.
		/// </summary>
		public bool hasChanges = false;
	}	
}
