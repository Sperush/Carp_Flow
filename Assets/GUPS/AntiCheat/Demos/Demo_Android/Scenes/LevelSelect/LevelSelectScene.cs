// System
using System.Collections.Generic;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Level-select screen; populates a row of <see cref="LevelSlot"/> buttons and launches the chosen level.
	/// </summary>
	public class LevelSelectScene : BaseScene {
		
		/// <summary>
		/// Slot buttons assigned in the Inspector, one per playable level.
		/// </summary>
		public List<LevelSlot> LevelSlots;

		private void Start() {
			InitLevelSlots ();
		}

		private void InitLevelSlots() {
			for (int i = 0; i < LevelSlots.Count; i++) {
				LevelSlots[i].Init((i < Session.Instance.GetTotalLevels()), i + 1, LevelSlotOnClick);
			}
		}

		private void LevelSlotOnClick(int levelId) {
			Session.Instance.PlayLevel(levelId);
			GoToScene (Scene.LevelHandler);
		}
	}
}