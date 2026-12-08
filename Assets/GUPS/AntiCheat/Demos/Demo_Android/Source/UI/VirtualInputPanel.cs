// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Forwards touch events from on-screen buttons into <see cref="InputWrapper.Instance"/> as virtual left, right, and jump states.
	/// </summary>
	public class VirtualInputPanel : MonoBehaviour 
	{
		/// <summary>Pointer-down handler for the on-screen left button.</summary>
		public void LeftOnPress() {
			InputWrapper.Instance.VirtualLeft = true;
		}
		
		/// <summary>Pointer-up handler for the on-screen left button.</summary>
		public void LeftOnRelease() {
			InputWrapper.Instance.VirtualLeft = false;
		}
		
		/// <summary>Pointer-down handler for the on-screen right button.</summary>
		public void RightOnPress() {
			InputWrapper.Instance.VirtualRight = true;
		}
		
		/// <summary>Pointer-up handler for the on-screen right button.</summary>
		public void RightOnRelease() {
			InputWrapper.Instance.VirtualRight = false;
		}
		
		/// <summary>Pointer-down handler for the on-screen jump button.</summary>
		public void UpOnPress() {
			InputWrapper.Instance.VirtualUp =  true;
		}

		/// <summary>Pointer-up handler for the on-screen jump button.</summary>
		public void UpOnRelease() {
			InputWrapper.Instance.VirtualUp =  false;
		}
	}
}