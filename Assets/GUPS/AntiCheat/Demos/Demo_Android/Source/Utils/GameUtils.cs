namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Miscellaneous static helpers shared across the Android demo.
	/// </summary>
	public class GameUtils 
	{
		/// <summary>
		/// Formats a non-negative duration in seconds as <c>m:ss</c>.
		/// </summary>
		/// <param name="timeInSeconds">Duration in seconds; negative values are clamped to zero.</param>
		/// <returns>The formatted duration string.</returns>
		public static string TimeFormat(int timeInSeconds) {
			timeInSeconds = (timeInSeconds < 0) ? 0 : timeInSeconds;
			string minutes = (timeInSeconds / 60).ToString();
			string seconds = (timeInSeconds % 60).ToString();
			seconds = (seconds.Length == 1) ? ("0" + seconds) : seconds; 
			return string.Format("{0}:{1}", minutes, seconds);
		}
	}
}