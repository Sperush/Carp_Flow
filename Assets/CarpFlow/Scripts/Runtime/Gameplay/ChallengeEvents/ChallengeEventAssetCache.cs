using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Shared zero-GC resource cache for Challenge Event sprites loaded from
    /// <c>Resources/Art/ChallengeEvents/</c>, decoupling UI widgets from VFX rigs.
    /// </summary>
    public static class ChallengeEventAssetCache
    {
        private static readonly Dictionary<string, Sprite> Cache = new(16);

        public static Sprite LoadSprite(string resourceName, Vector4 border = default)
        {
            if (string.IsNullOrEmpty(resourceName)) return null;
            if (Cache.TryGetValue(resourceName, out var cached) && cached != null)
                return cached;

            var sp = Resources.Load<Sprite>($"Art/ChallengeEvents/{resourceName}");
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>($"Art/ChallengeEvents/{resourceName}");
                if (tex != null)
                {
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
                    sp.name = resourceName;
                    sp.hideFlags = HideFlags.HideAndDontSave;
                }
            }

            if (sp != null) Cache[resourceName] = sp;
            return sp;
        }
    }
}
