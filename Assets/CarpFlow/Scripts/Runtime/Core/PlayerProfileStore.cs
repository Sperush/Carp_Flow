using System;
using UnityEngine;

namespace CarpFlow.Core
{
    public struct ProfileChangedEvent
    {
        public string playerName;
        public int avatarIndex;
        public int frameIndex;
    }

    public enum AvatarLockKind
    {
        Free = 0,
        Gems = 1,
        DragonPass = 2,
        Mystery = 3,
    }

    public enum FrameLockKind
    {
        Free = 0,
        Level = 1,
        Gems = 2,
        Chapter = 3,
        DragonPass = 4,
    }

    public readonly struct AvatarMeta
    {
        public readonly int Index;
        public readonly string DisplayName;
        public readonly AvatarLockKind LockKind;
        public readonly int GemCost;

        public AvatarMeta(int index, string displayName, AvatarLockKind lockKind, int gemCost = 0)
        {
            Index = index;
            DisplayName = displayName;
            LockKind = lockKind;
            GemCost = gemCost;
        }
    }

    public readonly struct AvatarFrameMeta
    {
        public readonly int Index;
        public readonly string DisplayName;
        public readonly string ShortLabel;
        public readonly FrameLockKind LockKind;
        public readonly int UnlockParam;

        public AvatarFrameMeta(int index, string displayName, string shortLabel, FrameLockKind lockKind, int unlockParam = 0)
        {
            Index = index;
            DisplayName = displayName;
            ShortLabel = shortLabel;
            LockKind = lockKind;
            UnlockParam = unlockParam;
        }
    }

    /// <summary>
    /// Stores lightweight player profile settings (display name, chosen avatar index, and unlocked avatars)
    /// in PlayerPrefs so PlayerData and ShadowStateLedger remain completely untouched.
    /// </summary>
    public static class PlayerProfileStore
    {
        private static readonly AvatarMeta[] DefaultCatalog =
        {
            new AvatarMeta(0, "Koi Girl", AvatarLockKind.Free),
            new AvatarMeta(1, "Dragon Prince", AvatarLockKind.Gems, 100),
            new AvatarMeta(2, "Aqua Spirit", AvatarLockKind.Gems, 150),
            new AvatarMeta(3, "Jade Monk", AvatarLockKind.Gems, 200),
            new AvatarMeta(4, "Lavender Maiden", AvatarLockKind.Gems, 300),
            new AvatarMeta(5, "Koi Samurai", AvatarLockKind.Gems, 400),
            new AvatarMeta(6, "Ocean Mage", AvatarLockKind.Gems, 500),
            new AvatarMeta(7, "Sakura Fairy", AvatarLockKind.DragonPass),
        };

        private static readonly AvatarFrameMeta[] DefaultFrameCatalog =
        {
            new AvatarFrameMeta(0, "Classic Gold", "Classic Gold", FrameLockKind.Free, 0),
            new AvatarFrameMeta(1, "Jade Lotus", "Jade Lotus", FrameLockKind.Level, 10),
            new AvatarFrameMeta(2, "Sakura Breeze", "Sakura", FrameLockKind.Gems, 150),
            new AvatarFrameMeta(3, "Azure Wave", "Azure Wave", FrameLockKind.Gems, 250),
            new AvatarFrameMeta(4, "Spooky Harvest", "Halloween", FrameLockKind.Chapter, 2),
            new AvatarFrameMeta(5, "Winter Frost", "Winter Frost", FrameLockKind.Chapter, 3),
            new AvatarFrameMeta(6, "Lunar Fortune", "Lunar Fortune", FrameLockKind.Chapter, 4),
            new AvatarFrameMeta(7, "Dragon Sovereign", "Dragon", FrameLockKind.DragonPass, 0),
        };

        private static ProfileConfig _cachedProfileCfg;
        private static AvatarMeta[] _cachedCatalog;
        private static ProfileConfig _cachedFrameCfg;
        private static AvatarFrameMeta[] _cachedFrameCatalog;

        private static ProfileConfig Cfg => GameServices.Config != null ? GameServices.Config.profile : null;

        public static string SupportId => Cfg != null && !string.IsNullOrEmpty(Cfg.supportId) ? Cfg.supportId : "#CF-402";
        public static bool HasCustomLocalProfile =>
            PlayerPrefs.HasKey(NameKey) || PlayerPrefs.HasKey(AvatarKey) || PlayerPrefs.HasKey(FrameKey);
        public static int MaxNameLength => Cfg != null && Cfg.maxNameLength >= 4 ? Cfg.maxNameLength : 16;
        private static string DefaultName => Cfg != null && !string.IsNullOrWhiteSpace(Cfg.defaultPlayerName) ? Cfg.defaultPlayerName : "Sperush_VN";

        public static AvatarMeta[] Catalog
        {
            get
            {
                var cfg = Cfg;
                if (cfg == null || cfg.avatars == null || cfg.avatars.Length == 0)
                    return DefaultCatalog;

                if (!ReferenceEquals(_cachedProfileCfg, cfg) || _cachedCatalog == null || _cachedCatalog.Length != cfg.avatars.Length)
                {
                    _cachedProfileCfg = cfg;
                    _cachedCatalog = new AvatarMeta[cfg.avatars.Length];
                    for (int i = 0; i < cfg.avatars.Length; i++)
                    {
                        var a = cfg.avatars[i];
                        _cachedCatalog[i] = a != null
                            ? new AvatarMeta(a.index, a.displayName, a.lockKind, a.gemCost)
                            : new AvatarMeta(i, $"Avatar {i}", AvatarLockKind.Free);
                    }
                }
                return _cachedCatalog;
            }
        }

        public static AvatarFrameMeta[] FrameCatalog
        {
            get
            {
                var cfg = Cfg;
                if (cfg == null || cfg.frames == null || cfg.frames.Length == 0)
                    return DefaultFrameCatalog;

                if (!ReferenceEquals(_cachedFrameCfg, cfg) || _cachedFrameCatalog == null || _cachedFrameCatalog.Length != cfg.frames.Length)
                {
                    _cachedFrameCfg = cfg;
                    _cachedFrameCatalog = new AvatarFrameMeta[cfg.frames.Length];
                    for (int i = 0; i < cfg.frames.Length; i++)
                    {
                        var f = cfg.frames[i];
                        _cachedFrameCatalog[i] = f != null
                            ? new AvatarFrameMeta(f.index, f.displayName, string.IsNullOrEmpty(f.shortLabel) ? f.displayName : f.shortLabel, f.lockKind, f.unlockParam)
                            : new AvatarFrameMeta(i, $"Frame {i}", $"Frame {i}", FrameLockKind.Free);
                    }
                }
                return _cachedFrameCatalog;
            }
        }

        public static int AvatarCount => Catalog.Length;
        public static int FrameCount => FrameCatalog.Length;

        private const string NameKey = "carpflow.profile.name";
        private const string AvatarKey = "carpflow.profile.avatar";
        private const string FrameKey = "carpflow.profile.frame";
        private const string UnlockedAvatarsKey = "carpflow.profile.unlocked_avatars";
        private const string UnlockedFramesKey = "carpflow.profile.unlocked_frames";

        public static AvatarMeta GetMeta(int index)
        {
            int clamped = Mathf.Clamp(index, 0, Catalog.Length - 1);
            return Catalog[clamped];
        }

        public static AvatarFrameMeta GetFrameMeta(int index)
        {
            int clamped = Mathf.Clamp(index, 0, FrameCatalog.Length - 1);
            return FrameCatalog[clamped];
        }

        private static bool IsFramePurchasedBitSet(int index)
        {
            if (index < 0 || index >= FrameCount) return false;
            int mask = PlayerPrefs.GetInt(UnlockedFramesKey, 0);
            return (mask & (1 << index)) != 0;
        }

        public static bool IsFrameUnlocked(int index, int currentLevel, bool hasDragonPass, Func<int, bool> isChapterOwned = null)
        {
            var meta = GetFrameMeta(index);
            if (IsFramePurchasedBitSet(meta.Index)) return true;
            switch (meta.LockKind)
            {
                case FrameLockKind.Free:
                    return true;
                case FrameLockKind.Level:
                    return currentLevel >= meta.UnlockParam;
                case FrameLockKind.Gems:
                    return false;
                case FrameLockKind.Chapter:
                    if (isChapterOwned != null && isChapterOwned(meta.UnlockParam)) return true;
                    int minLv = meta.UnlockParam switch { 2 => 16, 3 => 31, 4 => 46, _ => 1 };
                    return currentLevel >= minLv;
                case FrameLockKind.DragonPass:
                    return hasDragonPass;
                default:
                    return false;
            }
        }

        public static int CountUnlockedFrames(int currentLevel, bool hasDragonPass, Func<int, bool> isChapterOwned = null)
        {
            int count = 0;
            for (int i = 0; i < FrameCount; i++)
            {
                if (IsFrameUnlocked(i, currentLevel, hasDragonPass, isChapterOwned)) count++;
            }
            return count;
        }

        public static void UnlockFrame(int index)
        {
            if (index < 0 || index >= FrameCount) return;
            int mask = PlayerPrefs.GetInt(UnlockedFramesKey, 0);
            mask |= (1 << index);
            PlayerPrefs.SetInt(UnlockedFramesKey, mask);
            PlayerPrefs.Save();
        }

        public static void ResetUnlockedFrames()
        {
            PlayerPrefs.DeleteKey(UnlockedFramesKey);
            PlayerPrefs.SetInt(FrameKey, 0);
            PlayerPrefs.Save();
        }

        private static bool IsPurchasedBitSet(int index)
        {
            if (index < 0 || index >= AvatarCount) return false;
            int mask = PlayerPrefs.GetInt(UnlockedAvatarsKey, 0);
            return (mask & (1 << index)) != 0;
        }

        public static bool IsAvatarUnlocked(int index, bool hasDragonPass)
        {
            var meta = GetMeta(index);
            return meta.LockKind switch
            {
                AvatarLockKind.Free => true,
                AvatarLockKind.DragonPass => hasDragonPass || IsPurchasedBitSet(meta.Index),
                AvatarLockKind.Gems => IsPurchasedBitSet(meta.Index),
                AvatarLockKind.Mystery => IsPurchasedBitSet(meta.Index),
                _ => false,
            };
        }

        public static int CountUnlocked(bool hasDragonPass)
        {
            int count = 0;
            for (int i = 0; i < AvatarCount; i++)
            {
                if (IsAvatarUnlocked(i, hasDragonPass)) count++;
            }
            return count;
        }

        public static void UnlockAvatar(int index)
        {
            if (index < 0 || index >= AvatarCount) return;
            int mask = PlayerPrefs.GetInt(UnlockedAvatarsKey, 0);
            mask |= (1 << index);
            PlayerPrefs.SetInt(UnlockedAvatarsKey, mask);
            PlayerPrefs.Save();
        }

        public static void ResetUnlockedAvatars()
        {
            PlayerPrefs.DeleteKey(UnlockedAvatarsKey);
            if (!IsAvatarUnlocked(PlayerPrefs.GetInt(AvatarKey, 0), false))
            {
                PlayerPrefs.SetInt(AvatarKey, 0);
            }
            PlayerPrefs.Save();
        }

        public static void ResetAllProfile()
        {
            PlayerPrefs.DeleteKey(NameKey);
            PlayerPrefs.DeleteKey(AvatarKey);
            PlayerPrefs.DeleteKey(FrameKey);
            PlayerPrefs.DeleteKey(UnlockedAvatarsKey);
            PlayerPrefs.DeleteKey(UnlockedFramesKey);
            PlayerPrefs.Save();
        }

        public static string PlayerName
        {
            get
            {
                string val = PlayerPrefs.GetString(NameKey, DefaultName);
                return string.IsNullOrWhiteSpace(val) ? DefaultName : SanitizeName(val);
            }
        }

        public static int AvatarIndex => Mathf.Clamp(PlayerPrefs.GetInt(AvatarKey, 0), 0, AvatarCount - 1);
        public static int FrameIndex => Mathf.Clamp(PlayerPrefs.GetInt(FrameKey, 0), 0, FrameCount - 1);

        public static string SanitizeName(string raw)
        {
            return PlayerNameValidator.SanitizeOrFallback(raw, DefaultName, MaxNameLength);
        }

        public static void Save(string name, int avatarIndex)
        {
            Save(name, avatarIndex, FrameIndex);
        }

        public static void Save(string name, int avatarIndex, int frameIndex)
        {
            string cleanName = SanitizeName(name);
            int cleanAvatar = Mathf.Clamp(avatarIndex, 0, AvatarCount - 1);
            int cleanFrame = Mathf.Clamp(frameIndex, 0, FrameCount - 1);

            PlayerPrefs.SetString(NameKey, cleanName);
            PlayerPrefs.SetInt(AvatarKey, cleanAvatar);
            PlayerPrefs.SetInt(FrameKey, cleanFrame);
            PlayerPrefs.Save();

            EventBus<ProfileChangedEvent>.Raise(new ProfileChangedEvent
            {
                playerName = cleanName,
                avatarIndex = cleanAvatar,
                frameIndex = cleanFrame
            });
        }
    }
}
