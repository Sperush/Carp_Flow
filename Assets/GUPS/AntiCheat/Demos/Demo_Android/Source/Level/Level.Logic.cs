// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	public partial class Level : MonoBehaviour {

		#region SINGLETON
		
		private static Level _instance;

		/// <summary>
		/// Cached scene instance of the active <see cref="Level"/>.
		/// </summary>
		public static Level Instance {
			get {
				if(_instance == null)
				{
#if UNITY_2023_1_OR_NEWER
                    var instances = FindObjectsByType<Level>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
                    var instances = FindObjectOfType<Level>();
#endif
				}
				return _instance;
			}
		}
		
		#endregion

		private PlayerController player;
		private LevelCamera playerCamera;
		private Background background;

		private void Awake() {
			_instance = this as Level;
		}

		private void Start () {
			CheckForPlayer ();
			AddCamera ();
			AddBackground ();
			SetGravity ();
		}

		/// <summary>
		/// Applies <see cref="Level.Gravity"/> to <see cref="Physics2D.gravity"/> if it differs from the current setting.
		/// </summary>
		public void SetGravity () {
			if(Physics2D.gravity.y != Gravity) {
				Physics2D.gravity = new Vector3 (0, Gravity);
			}
		}
		
		private void CheckForPlayer () {
#if UNITY_2023_1_OR_NEWER
            this.player = FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
#else
            this.player = FindObjectOfType<PlayerController>();
#endif
            if (player == null) {
				Debug.LogError ("Error: There must to be one CharacterController in the level!");
			}
		}
		
		private void AddCamera () {
			GameObject cameraGO = new GameObject ("PlayerCamera");
			cameraGO.transform.parent = transform;
			playerCamera = cameraGO.AddComponent<LevelCamera> ();
			playerCamera.SetTarget (player.transform);
			playerCamera.Offset = new Vector3 (0, 1, 0);
		}
		
		private void AddBackground () {
			GameObject backgroundGO = new GameObject ("Background");
			backgroundGO.transform.parent = transform;
			background = backgroundGO.AddComponent<Background> ();
			background.Init(Background, playerCamera.Camera);

		}
	}
}