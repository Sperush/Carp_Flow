using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow
{
    /// <summary>A named level curve (one LevelDatabase). The id is the value of Remote Config key 'level_curve'.</summary>
    [System.Serializable]
    public class LevelCurve
    {
        public string id = "curve_b";
        public LevelDatabase database;
    }

    [CreateAssetMenu(menuName = "CarpFlow/Level Database", fileName = "LevelDatabase")]
    public class LevelDatabase : ScriptableObject
    {
        public List<LevelDefinition> levels = new();
        [Tooltip("After the last authored level, levels are generated procedurally from templates in this range (1-based, inclusive).")]
        public Vector2Int endlessTemplateRange = new Vector2Int(31, 50);

        private readonly Dictionary<int, LevelDefinition> _runtimeCache = new();

        public int Count => levels.Count;

        public LevelDefinition Get(int levelNumber)
        {
            if (levelNumber >= 1 && levelNumber <= levels.Count) return levels[levelNumber - 1];
            if (_runtimeCache.TryGetValue(levelNumber, out var cached)) return cached;

            int from = Mathf.Clamp(endlessTemplateRange.x, 1, levels.Count);
            int to = Mathf.Clamp(endlessTemplateRange.y, from, levels.Count);
            var template = levels[from - 1 + (levelNumber - 1) % (to - from + 1)];

            var def = CreateInstance<LevelDefinition>();
            def.name = $"Level_{levelNumber:000}_runtime";
            def.levelNumber = levelNumber;
            def.difficulty = template.difficulty;
            def.rewardGems = template.rewardGems;
            def.gen = JsonUtility.FromJson<LevelGenParams>(JsonUtility.ToJson(template.gen));
            def.gen.seed = levelNumber * 7919 + 13;
            def.Apply(LevelGenerator.Generate(def.gen));
            _runtimeCache[levelNumber] = def;
            return def;
        }
    }
}
