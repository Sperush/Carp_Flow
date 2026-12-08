using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>Object pool for koi instances.</summary>
    public class FishPool : MonoBehaviour
    {
        [SerializeField] private Fish prefab;
        private readonly Stack<Fish> _free = new();
        private readonly List<Fish> _active = new();

        public IReadOnlyList<Fish> Active => _active;

        public Fish Get(KoiColor color, bool hidden, KoiPalette palette, Vector3 position)
        {
            var f = _free.Count > 0 ? _free.Pop() : Instantiate(prefab, transform);
            f.transform.position = position;
            f.gameObject.SetActive(true);
            f.Setup(color, hidden, palette);
            _active.Add(f);
            return f;
        }

        public void Release(Fish f)
        {
            if (f == null || !f.gameObject.activeSelf) return;
            f.State = FishState.Gone;
            f.Lane = null;
            f.gameObject.SetActive(false);
            _active.Remove(f);
            _free.Push(f);
        }

        public void ReleaseAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--) Release(_active[i]);
        }
    }
}
