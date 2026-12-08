// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Generic <see cref="MonoBehaviour"/> singleton base; creates the instance lazily as a child of <see cref="SingletonManager.Go"/>.
	/// </summary>
	/// <typeparam name="T">The concrete singleton type.</typeparam>
	public class Singleton<T> : MonoBehaviour where T: class 
	{
		private static T instance = null;

		/// <summary>
		/// Gets the singleton instance, creating it on first access.
		/// </summary>
		public static T Instance {
			get {
				if (instance == null)
					instance = SingletonManager.Go.AddComponent (typeof(T)) as T;
				return instance;
			}
		}
		
		/// <summary>
		/// Forces eager creation of the singleton instance.
		/// </summary>
		public static void Instantiate () {
			instance = Instance;
		}
		
		/// <summary>
		/// Initializes the singleton; assigns <c>this</c> as the active instance.
		/// </summary>
		public Singleton () {
			instance = this as T;
		}
	}

	/// <summary>
	/// Holds the shared <see cref="DontDestroyOnLoad"/> GameObject that hosts every <see cref="Singleton{T}"/>.
	/// </summary>
	public class SingletonManager {

		private static GameObject go = null;

		/// <summary>
		/// Returns the persistent GameObject used as parent for all singletons, creating it on first access.
		/// </summary>
		public static GameObject Go {
			get {
				if (go == null) {
					go = new GameObject ("Singleton");
					Object.DontDestroyOnLoad (go);
				}
				return go;
			}
		}
	}
}