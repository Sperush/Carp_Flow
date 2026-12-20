using System;
using CarpFlow.Core;
using UnityEngine;

namespace CarpFlow
{
    [CreateAssetMenu(menuName = "CarpFlow/Profile Config", fileName = "ProfileConfig")]
    public class ProfileConfig : ScriptableObject
    {
        [Serializable]
        public class AvatarEntry
        {
            public int index;
            public string displayName = "Avatar";
            public AvatarLockKind lockKind = AvatarLockKind.Free;
            [Min(0)] public int gemCost;
        }

        [Serializable]
        public class FrameEntry
        {
            public int index;
            public string displayName = "Frame";
            public string shortLabel = "Frame";
            public FrameLockKind lockKind = FrameLockKind.Free;
            [Min(0)] public int unlockParam;
        }

        [Header("Player Profile Defaults")]
        public string supportId = "#CF-402";
        [Min(4)] public int maxNameLength = 16;
        public string defaultPlayerName = "Sperush_VN";

        [Header("Avatars")]
        public AvatarEntry[] avatars = Array.Empty<AvatarEntry>();

        [Header("Avatar Frames")]
        public FrameEntry[] frames = Array.Empty<FrameEntry>();

        public void PopulateDefaults()
        {
            supportId = "#CF-402";
            maxNameLength = 16;
            defaultPlayerName = "Sperush_VN";
            avatars = new[]
            {
                new AvatarEntry { index = 0, displayName = "Koi Girl", lockKind = AvatarLockKind.Free, gemCost = 0 },
                new AvatarEntry { index = 1, displayName = "Dragon Prince", lockKind = AvatarLockKind.Gems, gemCost = 100 },
                new AvatarEntry { index = 2, displayName = "Aqua Spirit", lockKind = AvatarLockKind.Gems, gemCost = 150 },
                new AvatarEntry { index = 3, displayName = "Jade Monk", lockKind = AvatarLockKind.Gems, gemCost = 200 },
                new AvatarEntry { index = 4, displayName = "Lavender Maiden", lockKind = AvatarLockKind.Gems, gemCost = 300 },
                new AvatarEntry { index = 5, displayName = "Koi Samurai", lockKind = AvatarLockKind.Gems, gemCost = 400 },
                new AvatarEntry { index = 6, displayName = "Ocean Mage", lockKind = AvatarLockKind.Gems, gemCost = 500 },
                new AvatarEntry { index = 7, displayName = "Celestial Dragon", lockKind = AvatarLockKind.DragonPass, gemCost = 0 },
            };
            frames = new[]
            {
                new FrameEntry { index = 0, displayName = "Classic Gold", shortLabel = "Classic Gold", lockKind = FrameLockKind.Free, unlockParam = 0 },
                new FrameEntry { index = 1, displayName = "Jade Lotus", shortLabel = "Jade Lotus", lockKind = FrameLockKind.Level, unlockParam = 10 },
                new FrameEntry { index = 2, displayName = "Sakura Breeze", shortLabel = "Sakura", lockKind = FrameLockKind.Gems, unlockParam = 150 },
                new FrameEntry { index = 3, displayName = "Azure Wave", shortLabel = "Azure Wave", lockKind = FrameLockKind.Gems, unlockParam = 250 },
                new FrameEntry { index = 4, displayName = "Spooky Harvest", shortLabel = "Halloween", lockKind = FrameLockKind.Chapter, unlockParam = 2 },
                new FrameEntry { index = 5, displayName = "Winter Frost", shortLabel = "Winter Frost", lockKind = FrameLockKind.Chapter, unlockParam = 3 },
                new FrameEntry { index = 6, displayName = "Lunar Fortune", shortLabel = "Lunar Fortune", lockKind = FrameLockKind.Chapter, unlockParam = 4 },
                new FrameEntry { index = 7, displayName = "Dragon Sovereign", shortLabel = "Dragon", lockKind = FrameLockKind.DragonPass, unlockParam = 0 },
            };
        }
    }
}
