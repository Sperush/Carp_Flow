namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Title-screen controller; advances to the level select scene when the start zone is tapped.
	/// </summary>
	public class TitleScene : BaseScene {

		/// <summary>
		/// Hooked to the start-button OnClick; loads the level select scene.
		/// </summary>
		public void ActiveZoneOnClick() {
			GoToScene (Scene.LevelSelect);
		}
	}
}
