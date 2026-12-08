// System
using System.Collections.Generic;

// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Tiles a background sprite into a grid that sits behind the active <see cref="LevelCamera"/>.
	/// </summary>
	public class Background : MonoBehaviour 
	{
		private Sprite _bg;
		private Camera _boundsCam;
		private List<Transform> _bgTransforms;
		private List<SpriteRenderer> _bgRenderers;

		private int _totalX = 3;
		private int _totalY = 1;

		/// <summary>
		/// Initializes the background with a sprite and the camera it should follow.
		/// </summary>
		/// <param name="bg">Sprite to tile.</param>
		/// <param name="boundsCam">Camera the background is parented to.</param>
		public void Init(Sprite bg, Camera boundsCam) {
			if(bg == null) {
				Debug.LogErrorFormat(this, "There isn't a sprite asociated!");
				return;
			}
			_bg = bg;
			_boundsCam = boundsCam;
			CreateInstances();
		}
		 
		private void CreateInstances () {
			_bgTransforms = new List<Transform>();
			_bgRenderers = new List<SpriteRenderer>();
			for (int i = 0 ; i < _totalX ; i++) {
				for (int j = 0 ; j < _totalY ; j++) {
					CreateInstance(i, j);
				}
			}
			// FIXME: QUICK FIX
			gameObject.transform.parent = _boundsCam.transform;
			gameObject.transform.position += new Vector3(0, -5, 20);

		}

		private void CreateInstance(int xPos, int yPos) {
			GameObject go = new GameObject ("bg");
			SpriteRenderer sp = go.AddComponent<SpriteRenderer> ();
			sp.sprite = _bg;
			sp.sortingOrder = -1;
			go.transform.parent = transform;
			go.transform.position = _boundsCam.transform.position + new Vector3 ((_bg.bounds.extents.x * 2) * (xPos - _totalX / 2), (_bg.bounds.extents.y * 2) * (yPos - _totalY / 2), 0);
			_bgTransforms.Add (go.transform);
			_bgRenderers.Add(sp);
		}
	}
}
