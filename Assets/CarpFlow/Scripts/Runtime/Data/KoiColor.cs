using System;
using UnityEngine;

namespace CarpFlow
{
    /// <summary>
    /// Koi identity: two palette indices. a == b means a mono-color koi (7 kinds), a != b a bi-color koi (21 kinds, C(7,2)).
    /// Always constructed through <see cref="Mono"/> / <see cref="Bi"/> so (a,b) is normalized (a &lt;= b).
    /// </summary>
    [Serializable]
    public struct KoiColor : IEquatable<KoiColor>
    {
        [Range(0, 6)] public byte a;
        [Range(0, 6)] public byte b;

        public bool IsMono => a == b;
        public int Key => a * 8 + b;

        /// <summary>
        /// Bi-color pattern archetype:
        /// 0 = Mono-color (solid body + dorsal rim light)
        /// 1 = Type A: Half-Split (55% front Color A, 45% rear/tail Color B with wavy cut)
        /// 2 = Type B: Bold Kohaku Saddle (Color A body, large dorsal Color B saddle with 2px white border)
        /// 3 = Type C: Glowing V-Fin & Spine (Color A body, vibrant +20% saturated Color B along spine & pectoral V-fins)
        /// </summary>
        public int PatternType
        {
            get
            {
                if (a == b) return 0;
                int lo = a < b ? a : b;
                int hi = a < b ? b : a;
                // Low-contrast neighbors always use Type B (2px white border saddle) or Type A (Half-Split) for maximum separation
                if ((lo == 0 && hi == 2) || (lo == 1 && hi == 2) || (lo == 0 && hi == 6) || (lo == 4 && hi == 5))
                {
                    return ((lo + hi) & 1) == 0 ? 2 : 1;
                }
                return ((lo * 3 + hi) % 3) + 1;
            }
        }

        /// <summary>
        /// Deterministic shader _Seed:
        /// - Mono-color (a == b): 0f (pure solid body)
        /// - Bi-color (a != b): fixed 0.37f so all 2-color fish and TaskSlot icons share the exact same Kohaku spotted pattern layout.
        /// </summary>
        public float PatternSeed => IsMono ? 0f : 0.37f;

        public static KoiColor Mono(int i) => new KoiColor { a = (byte)i, b = (byte)i };

        public static KoiColor Bi(int i, int j)
        {
            if (i > j) (i, j) = (j, i);
            return new KoiColor { a = (byte)i, b = (byte)j };
        }

        public KoiColor Normalized() => Bi(a, b);

        public bool Equals(KoiColor other) => Normalized().Key == other.Normalized().Key;
        public override bool Equals(object obj) => obj is KoiColor o && Equals(o);
        public override int GetHashCode() => Normalized().Key;
        public static bool operator ==(KoiColor x, KoiColor y) => x.Equals(y);
        public static bool operator !=(KoiColor x, KoiColor y) => !x.Equals(y);
        public override string ToString() => IsMono ? $"M{a}" : $"B{a}{b}";
    }
}
