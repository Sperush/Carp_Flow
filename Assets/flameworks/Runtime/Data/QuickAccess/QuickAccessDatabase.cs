using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Flameworks.Runtime.Data.QuickAccess
{
    /// <summary>
    /// Credit: KhanhND/Sperush 2025
    /// </summary>
    [CreateAssetMenu(fileName = "QuickAccessDatabase", menuName = "Flameworks/QuickAccess/QuickAccessDatabase")]
    public class QuickAccessDatabase : ScriptableSetting<QuickAccessDatabase>
    {
#if UNITY_EDITOR
        
        [System.Serializable]
        public class QuickAccessCategory
        {
            public string name;
            public Object[] objects;
        }
        [FormerlySerializedAs("_entryScene")] [SerializeField] private Object entryScene;
        [FormerlySerializedAs("_categories")] [SerializeField] private List<QuickAccessCategory> categories = new();
        
        public List<QuickAccessCategory> Categories => categories;
        public Object EntryScene => entryScene;
#endif
    }
}