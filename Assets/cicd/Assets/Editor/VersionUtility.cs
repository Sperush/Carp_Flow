using System;

namespace GitLabRemoteBuild
{
	/// <summary>
	/// Utility class for version string manipulation
	/// </summary>
	public static class VersionUtility
	{
		/// <summary>
		/// Strip patch version (third component) from version string
		/// This is used to group all patch versions under the same tag folder
		/// 
		/// Examples:
		/// - "1.114.1" → "1.114"
		/// - "1.114.25" → "1.114"
		/// - "2.0.0" → "2.0"
		/// - "1.114" → "1.114" (unchanged - already major.minor)
		/// - "5" → "5" (unchanged - single component)
		/// - null/empty → returns as-is
		/// 
		/// Use case:
		/// When creating Git tags, we want to group all builds of different patch versions
		/// (e.g., 1.114.1, 1.114.2, 1.114.3) under the same tag folder (develop/ver_1.114/)
		/// while keeping the build number unique (build_1017_0927, build_1018_1030, etc.)
		/// </summary>
		/// <param name="version">Version string in format MAJOR.MINOR.PATCH or MAJOR.MINOR</param>
		/// <returns>Version string with only MAJOR.MINOR components</returns>
		public static string StripPatchVersion(string version)
		{
			if (string.IsNullOrEmpty(version))
				return version;

			var parts = version.Split('.');

			// If version has 3 or more parts (MAJOR.MINOR.PATCH[.BUILD...]), return only MAJOR.MINOR
			if (parts.Length >= 3)
			{
				return $"{parts[0]}.{parts[1]}";
			}

			// Otherwise return as-is (already MAJOR.MINOR or single component)
			return version;
		}

		/// <summary>
		/// Get major.minor version for tag naming (alias for StripPatchVersion)
		/// </summary>
		/// <param name="version">Version string</param>
		/// <returns>Major.Minor version string</returns>
		public static string GetMajorMinorVersion(string version)
		{
			return StripPatchVersion(version);
		}

		/// <summary>
		/// Parse version string into components
		/// </summary>
		/// <param name="version">Version string</param>
		/// <param name="major">Major version component</param>
		/// <param name="minor">Minor version component</param>
		/// <param name="patch">Patch version component</param>
		/// <returns>True if parsing succeeded</returns>
		public static bool TryParseVersion(string version, out int major, out int minor, out int patch)
		{
			major = 0;
			minor = 0;
			patch = 0;

			if (string.IsNullOrEmpty(version))
				return false;

			var parts = version.Split('.');

			if (parts.Length >= 1 && int.TryParse(parts[0], out major))
			{
				if (parts.Length >= 2 && int.TryParse(parts[1], out minor))
				{
					if (parts.Length >= 3 && int.TryParse(parts[2], out patch))
					{
						return true;
					}
					return true; // Valid with just major.minor
				}
				return true; // Valid with just major
			}

			return false;
		}
	}
}

