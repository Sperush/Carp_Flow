// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Per-level configuration component holding the level duration, gravity, and parallax background sprite.
	/// </summary>
	/// <remarks>
	/// Runtime behavior (singleton lookup, camera/background setup) lives in the matching partial class file.
	/// </remarks>
	public partial class Level : MonoBehaviour 
	{
		[SerializeField]
		public int _totalTime = 60;
		[SerializeField]
		private float _gravity = -30;
		[SerializeField]
		private Sprite _background;

		/// <summary>
		/// Total time, in seconds, the player has to finish the level.
		/// </summary>
		public int TotalTime 
		{
			get { return _totalTime; }
			set { _totalTime = value; }
		}

		/// <summary>
		/// Vertical gravity applied to <see cref="Physics2D"/> while this level is active.
		/// </summary>
		public float Gravity 
		{
			get { return _gravity; }
			set { _gravity = value; }
		}

		/// <summary>
		/// Background sprite tiled by the <see cref="Demo_Android.Background"/> helper.
		/// </summary>
		public Sprite Background 
		{
			get { return _background; }
			set { _background = value; }
		}
	}
}