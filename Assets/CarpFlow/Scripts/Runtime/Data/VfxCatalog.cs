using System;
using UnityEngine;

namespace CarpFlow
{
    [CreateAssetMenu(menuName = "CarpFlow/Vfx Catalog", fileName = "VfxCatalog")]
    public class VfxCatalog : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public VfxId id;
            public GameObject prefab;
            public float scale = 1f;
            public float lifetime = 2f;
            [Tooltip("Sorting order applied to all renderers so particles draw above sprites.")]
            public int sortingOrder = 50;
        }

        public Entry[] entries = Array.Empty<Entry>();

        public Entry Get(VfxId id)
        {
            foreach (var e in entries)
                if (e.id == id)
                    return e;
            return null;
        }
    }
}
