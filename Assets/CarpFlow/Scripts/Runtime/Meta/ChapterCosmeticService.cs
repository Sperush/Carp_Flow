using System;
using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Data;
using UnityEngine;

namespace CarpFlow.Meta
{
    public enum ThemeOwnershipState
    {
        Equipped = 0,
        Owned = 1,
        ActiveChapterTrial = 2,
        InShop = 3,
        LockedByLevel = 4,
    }

    public enum SoundPackOwnershipState
    {
        Equipped = 0,
        Owned = 1,
        TrialActive = 2,
        Purchasable = 3,
        ExclusiveLocked = 4,
        ExclusiveMissed = 5,
    }

    /// <summary>
    /// Decoupled service orchestrating Chapter Themes, 24h Chapter-Clear Flash Sales,
    /// and the 18-Pack Sound &amp; BGM Store / Collection / Daily 1-Level Free Trial.
    /// Zero references to UI components; communicates strictly via <see cref="EventBus{T}"/>.
    /// </summary>
    public class ChapterCosmeticService
    {
        private readonly SaveService _save;
        private readonly ChapterMonetizationConfig _config;
        private readonly EconomyService _eco;
        private readonly ThemeService _theme;
        private readonly IFeedbackService _feedback;
        private readonly ProgressService _progress;
        private readonly Transform _hostRoot;

        private AudioSource _previewSource;
        private int _pendingUnlockedChapterNumber;

        public ChapterMonetizationConfig Config => _config;
        public int PendingUnlockedThemeChapter => _pendingUnlockedChapterNumber;
        public bool HasPendingChapterThemeUnlock => _pendingUnlockedChapterNumber > 0;
        public ChapterMonetizationConfig.ChapterOfferDefinition PendingUnlockedChapterDef =>
            _pendingUnlockedChapterNumber > 0 ? _config?.GetByChapter(_pendingUnlockedChapterNumber) : null;
        private PlayerData D => _save?.Data;

        public ChapterCosmeticService(
            SaveService save,
            ChapterMonetizationConfig config,
            EconomyService eco,
            ThemeService theme,
            IFeedbackService feedback,
            ProgressService progress,
            Transform hostRoot = null)
        {
            _save = save;
            _config = config;
            _eco = eco;
            _theme = theme;
            _feedback = feedback;
            _progress = progress;
            _hostRoot = hostRoot;

            EnsureInitialized();
            EventBus<LevelWonEvent>.Subscribe(OnLevelWon);
        }

        private void EnsureInitialized()
        {
            if (D == null) return;
            D.unlockedThemeIds ??= new List<string>();
            D.chapterOfferTriggered ??= new List<int>();
            D.chapterOfferPurchased ??= new List<int>();
            if (!IsThemeUnlocked("default"))
            {
                D.unlockedThemeIds.Add("default");
            }
            PurgeExpiredOfferInternal();
        }

        // ── Theme Ownership & Chapter Auto-Experience ───────────────────────

        public int CurrentPlayerLevel => _progress != null ? _progress.CurrentLevel : (D != null ? Mathf.Max(1, D.level) : 1);

        public ChapterMonetizationConfig.ChapterOfferDefinition CurrentChapter => _config?.GetChapterForLevel(CurrentPlayerLevel);

        public int OwnedThemeCount
        {
            get
            {
                if (_config?.chapters == null) return 1;
                int count = 0;
                for (int i = 0; i < _config.chapters.Count; i++)
                {
                    var c = _config.chapters[i];
                    if (c != null && IsThemeUnlocked(c.themeId)) count++;
                }
                return Mathf.Max(1, count);
            }
        }

        public int TotalThemeCount => _config?.chapters != null && _config.chapters.Count > 0 ? _config.chapters.Count : 4;

        public bool IsThemeUnlocked(string themeId)
        {
            if (string.IsNullOrEmpty(themeId)) return false;
            var ch = _config?.GetByThemeId(themeId);
            if (ch != null && ch.isDefaultFree) return true;
            if (string.Equals(themeId, "default", StringComparison.OrdinalIgnoreCase)) return true;

            if (D?.unlockedThemeIds == null) return false;
            for (int i = 0; i < D.unlockedThemeIds.Count; i++)
            {
                if (string.Equals(D.unlockedThemeIds[i], themeId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public string ActiveEffectiveThemeId
        {
            get
            {
                if (!string.IsNullOrEmpty(D?.equippedThemeOverrideId) && IsThemeUnlocked(D.equippedThemeOverrideId))
                    return D.equippedThemeOverrideId;

                var activeV4 = _theme?.CurrentV4ThemeId;
                return !string.IsNullOrEmpty(activeV4) ? activeV4 : "default";
            }
        }

        public ThemeOwnershipState GetThemeState(ChapterMonetizationConfig.ChapterOfferDefinition ch)
        {
            if (ch == null) return ThemeOwnershipState.LockedByLevel;

            string activeTheme = ActiveEffectiveThemeId;
            if (IsThemeUnlocked(ch.themeId))
            {
                return string.Equals(activeTheme, ch.themeId, StringComparison.OrdinalIgnoreCase)
                    ? ThemeOwnershipState.Equipped
                    : ThemeOwnershipState.Owned;
            }

            int lv = CurrentPlayerLevel;
            if (lv >= ch.startLevel && lv <= ch.clearLevel)
            {
                return ThemeOwnershipState.ActiveChapterTrial;
            }

            if (lv > ch.clearLevel)
            {
                return ThemeOwnershipState.InShop;
            }

            return ThemeOwnershipState.LockedByLevel;
        }

        public bool IsChapterTrialSoundPack(string packId)
        {
            if (string.IsNullOrEmpty(packId) || _config == null) return false;
            if (_feedback != null && _feedback.IsSoundPackUnlocked(packId)) return false;
            var ch = _config.GetBySoundPackId(packId);
            if (ch == null || ch.isDefaultFree) return false;
            int lv = CurrentPlayerLevel;
            return lv >= ch.startLevel && lv <= ch.clearLevel;
        }

        private void SyncChapterTrialSoundPack(
            ChapterMonetizationConfig.ChapterOfferDefinition chapter,
            bool activateTrialSfx,
            bool immediateBgmSwap)
        {
            if (_feedback == null || D == null) return;
            if (!string.IsNullOrEmpty(D.activeTrialSoundPackId)) return;

            if (activateTrialSfx && chapter != null && !string.IsNullOrEmpty(chapter.exclusiveSoundPackId))
            {
                _feedback.SwitchSoundPack(chapter.exclusiveSoundPackId, persistToSave: false, immediateBgmSwap: immediateBgmSwap);
            }
            else
            {
                string activeId = _feedback.ActiveSoundPackId;
                if (!string.IsNullOrEmpty(activeId) && !_feedback.IsSoundPackUnlocked(activeId))
                {
                    string fallbackId = !string.IsNullOrEmpty(D.soundPackId)
                        ? D.soundPackId
                        : (SoundCatalog != null && !string.IsNullOrEmpty(SoundCatalog.defaultPackId)
                            ? SoundCatalog.defaultPackId
                            : "zen_classic");
                    _feedback.SwitchSoundPack(fallbackId, persistToSave: false, immediateBgmSwap: immediateBgmSwap);
                }
            }
        }

        public bool TryEquipTheme(string themeId)
        {
            if (D == null || string.IsNullOrEmpty(themeId)) return false;

            if (IsThemeUnlocked(themeId))
            {
                D.equippedThemeOverrideId = themeId;
                _save.Save();
                _theme?.SetV4Theme(themeId, save: true);
                SyncChapterTrialSoundPack(null, activateTrialSfx: false, immediateBgmSwap: true);
                EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
                EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent { type = "theme", action = "equip", itemId = themeId });
                return true;
            }

            var ch = _config?.GetByThemeId(themeId);
            if (ch != null && GetThemeState(ch) == ThemeOwnershipState.ActiveChapterTrial)
            {
                D.equippedThemeOverrideId = "";
                _save.Save();
                SyncActiveThemeForProgress();
                SyncChapterTrialSoundPack(ch, activateTrialSfx: true, immediateBgmSwap: true);
                EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
                EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent { type = "theme", action = "equip", itemId = themeId });
                return true;
            }

            return false;
        }

        public bool TryBuyShopThemeWithGems(string themeId)
        {
            var ch = _config?.GetByThemeId(themeId);
            if (ch == null || ch.isDefaultFree || IsThemeUnlocked(themeId)) return false;
            if (GetThemeState(ch) == ThemeOwnershipState.LockedByLevel) return false;
            if (_eco == null || ch.shopGemCost <= 0) return false;
            if (!_eco.TrySpendGems(ch.shopGemCost, Placements.ShopTheme)) return false;

            GrantThemeAndOptionallyEquip(ch.themeId, equipNow: true);
            EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent { type = "theme", action = "buy_gem", itemId = ch.themeId });
            return true;
        }

        public void SyncActiveThemeForProgress()
        {
            if (_config == null || _theme == null || D == null) return;
            if (!string.IsNullOrEmpty(D.equippedThemeOverrideId) && IsThemeUnlocked(D.equippedThemeOverrideId))
            {
                if (!string.Equals(_theme.CurrentV4ThemeId, D.equippedThemeOverrideId, StringComparison.OrdinalIgnoreCase))
                {
                    _theme.SetV4Theme(D.equippedThemeOverrideId, save: true);
                    EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
                }
                SyncChapterTrialSoundPack(null, activateTrialSfx: false, immediateBgmSwap: false);
                return;
            }

            var chapter = _config.GetChapterForLevel(CurrentPlayerLevel);
            if (chapter != null && !string.IsNullOrEmpty(chapter.themeId))
            {
                bool themeChanged = !string.Equals(_theme.CurrentV4ThemeId, chapter.themeId, StringComparison.OrdinalIgnoreCase);
                if (themeChanged)
                {
                    _theme.SetV4Theme(chapter.themeId, save: false);
                    EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
                }

                bool isTrialChapter = !chapter.isDefaultFree
                    && !IsThemeUnlocked(chapter.themeId)
                    && CurrentPlayerLevel >= chapter.startLevel
                    && CurrentPlayerLevel <= chapter.clearLevel;
                SyncChapterTrialSoundPack(chapter, activateTrialSfx: isTrialChapter, immediateBgmSwap: themeChanged);
            }
        }

        public bool OnPlayerLevelChanged(int previousLevel, int newLevel)
        {
            if (_config == null || D == null) return false;
            var prevCh = _config.GetChapterForLevel(Mathf.Max(1, previousLevel));
            var newCh = _config.GetChapterForLevel(Mathf.Max(1, newLevel));
            bool chapterChanged = newCh != null && (prevCh == null || newCh.chapterNumber != prevCh.chapterNumber);

            if (chapterChanged && !string.IsNullOrEmpty(D.equippedThemeOverrideId))
            {
                D.equippedThemeOverrideId = "";
                _save.Save();
            }

            SyncActiveThemeForProgress();
            EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
            return prevCh != null && newCh != null && newCh.chapterNumber > prevCh.chapterNumber;
        }

        private void GrantThemeAndOptionallyEquip(string themeId, bool equipNow)
        {
            if (D == null || string.IsNullOrEmpty(themeId)) return;
            D.unlockedThemeIds ??= new List<string>();
            if (!IsThemeUnlocked(themeId))
                D.unlockedThemeIds.Add(themeId);
            if (equipNow)
                D.equippedThemeOverrideId = themeId;
            _save.Save();

            if (equipNow)
                _theme?.SetV4Theme(themeId, save: true);

            EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
        }

        // ── 24h Chapter Clear Flash Sale ─────────────────────────────────────

        private void PurgeExpiredOfferInternal()
        {
            if (D == null || D.activeOfferChapter <= 0) return;
            if (D.activeOfferExpiryUtcTicks <= DateTime.UtcNow.Ticks)
            {
                D.activeOfferChapter = 0;
                D.activeOfferExpiryUtcTicks = 0;
                _save.Save();
            }
        }

        public bool HasActiveFlashOffer
        {
            get
            {
                PurgeExpiredOfferInternal();
                if (D == null || D.activeOfferChapter <= 0) return false;
                var ch = _config?.GetByChapter(D.activeOfferChapter);
                if (ch == null || IsOfferFullyPurchased(D.activeOfferChapter)) return false;
                return D.activeOfferExpiryUtcTicks > DateTime.UtcNow.Ticks;
            }
        }

        public ChapterMonetizationConfig.ChapterOfferDefinition ActiveOffer =>
            HasActiveFlashOffer ? _config?.GetByChapter(D.activeOfferChapter) : null;

        public TimeSpan GetActiveOfferRemaining()
        {
            if (!HasActiveFlashOffer) return TimeSpan.Zero;
            long rem = D.activeOfferExpiryUtcTicks - DateTime.UtcNow.Ticks;
            return rem > 0 ? TimeSpan.FromTicks(rem) : TimeSpan.Zero;
        }

        public string FormatOfferCountdown(bool shortHomeFormat)
        {
            TimeSpan t = GetActiveOfferRemaining();
            if (t <= TimeSpan.Zero) return shortHomeFormat ? "00:00" : "00:00:00";
            int totalH = (int)t.TotalHours;
            return shortHomeFormat
                ? $"{totalH:D2}:{t.Minutes:D2}"
                : $"{totalH:D2}:{t.Minutes:D2}:{t.Seconds:D2}";
        }

        public bool IsOfferPurchased(int chapterNumber) =>
            D?.chapterOfferPurchased != null && D.chapterOfferPurchased.Contains(chapterNumber);

        private bool IsOfferFullyPurchased(int chapterNumber)
        {
            var ch = _config?.GetByChapter(chapterNumber);
            if (ch == null) return false;
            bool themeOwned = IsThemeUnlocked(ch.themeId);
            bool sfxOwned = string.IsNullOrEmpty(ch.exclusiveSoundPackId) ||
                            (_feedback != null && _feedback.IsSoundPackUnlocked(ch.exclusiveSoundPackId));
            return themeOwned && sfxOwned;
        }

        public bool CheckAndTriggerChapterClearOffer(int wonLevel)
        {
            if (_config == null || D == null) return false;
            var ch = _config.GetByClearLevel(wonLevel);
            if (ch == null) return false;
            if (IsOfferFullyPurchased(ch.chapterNumber)) return false;
            if (D.chapterOfferTriggered != null && D.chapterOfferTriggered.Contains(ch.chapterNumber))
                return HasActiveFlashOffer && D.activeOfferChapter == ch.chapterNumber;

            return TriggerOfferInternal(ch);
        }

        public bool DebugTriggerChapterOffer(int chapterNumber)
        {
            var ch = _config?.GetByChapter(chapterNumber);
            if (ch == null || ch.isDefaultFree) return false;
            return TriggerOfferInternal(ch);
        }

        private bool TriggerOfferInternal(ChapterMonetizationConfig.ChapterOfferDefinition ch)
        {
            if (D == null || ch == null) return false;
            D.chapterOfferTriggered ??= new List<int>();
            if (!D.chapterOfferTriggered.Contains(ch.chapterNumber))
                D.chapterOfferTriggered.Add(ch.chapterNumber);
            D.activeOfferChapter = ch.chapterNumber;
            D.activeOfferExpiryUtcTicks = DateTime.UtcNow.AddHours(Mathf.Max(1, ch.offerDurationHours)).Ticks;
            _save.Save();
            EventBus<ChapterOfferChangedEvent>.Raise(new ChapterOfferChangedEvent { chapterNumber = ch.chapterNumber });
            EventBus<ChapterOfferTrackedEvent>.Raise(new ChapterOfferTrackedEvent
            {
                action = "trigger", chapter = ch.chapterNumber, tier = "", themeId = ch.themeId
            });
            return true;
        }

        public bool TryBuyBasicWithGems(int chapterNumber)
        {
            var ch = _config?.GetByChapter(chapterNumber);
            if (ch == null || ch.isDefaultFree || ch.basicGemCost <= 0 || _eco == null) return false;
            if (!_eco.TrySpendGems(ch.basicGemCost, Placements.ChapterOfferBasic)) return false;

            CompleteOfferPurchase(ch, includeBundleRewards: false, tier: "basic_gem");
            return true;
        }

        public bool TryFulfillIap(string productId)
        {
            if (string.IsNullOrEmpty(productId) || _config?.chapters == null) return false;
            for (int i = 0; i < _config.chapters.Count; i++)
            {
                var ch = _config.chapters[i];
                if (ch == null || ch.isDefaultFree) continue;

                if (string.Equals(productId, ch.basicIapProductId, StringComparison.Ordinal))
                {
                    CompleteOfferPurchase(ch, includeBundleRewards: false, tier: "basic_iap");
                    return true;
                }
                if (string.Equals(productId, ch.bundleIapProductId, StringComparison.Ordinal))
                {
                    CompleteOfferPurchase(ch, includeBundleRewards: true, tier: "bundle_iap");
                    return true;
                }
                if (string.Equals(productId, ch.shopIapProductId, StringComparison.Ordinal))
                {
                    GrantThemeAndOptionallyEquip(ch.themeId, equipNow: true);
                    EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent { type = "theme", action = "buy_iap", itemId = ch.themeId });
                    return true;
                }
            }
            return false;
        }

        private void CompleteOfferPurchase(ChapterMonetizationConfig.ChapterOfferDefinition ch, bool includeBundleRewards, string tier = "basic_gem")
        {
            if (D == null || ch == null) return;
            GrantThemeAndOptionallyEquip(ch.themeId, equipNow: true);

            if (includeBundleRewards)
            {
                if (!string.IsNullOrEmpty(ch.exclusiveSoundPackId))
                {
                    _feedback?.UnlockSoundPack(ch.exclusiveSoundPackId);
                    _feedback?.SwitchSoundPack(ch.exclusiveSoundPackId, persistToSave: true, immediateBgmSwap: true);
                }
                if (ch.bundleBoosterEach > 0 && _eco != null)
                {
                    _eco.AddBooster(BoosterId.DragonStorm, ch.bundleBoosterEach, Placements.ChapterOfferBundle);
                    _eco.AddBooster(BoosterId.RainbowFish, ch.bundleBoosterEach, Placements.ChapterOfferBundle);
                    _eco.AddBooster(BoosterId.Vortex, ch.bundleBoosterEach, Placements.ChapterOfferBundle);
                }
            }

            D.chapterOfferPurchased ??= new List<int>();
            if (!D.chapterOfferPurchased.Contains(ch.chapterNumber))
                D.chapterOfferPurchased.Add(ch.chapterNumber);
            if (D.activeOfferChapter == ch.chapterNumber && (!includeBundleRewards || IsOfferFullyPurchased(ch.chapterNumber)))
            {
                // Close active popup banner once purchased (keep active if user only bought Basic? Best UX: close active flash offer cleanly)
                D.activeOfferChapter = 0;
                D.activeOfferExpiryUtcTicks = 0;
            }
            _save.Save();
            EventBus<ChapterOfferChangedEvent>.Raise(new ChapterOfferChangedEvent { chapterNumber = ch.chapterNumber });
            EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
            EventBus<ChapterOfferTrackedEvent>.Raise(new ChapterOfferTrackedEvent
            {
                action = "purchase", chapter = ch.chapterNumber, tier = tier, themeId = ch.themeId
            });
        }

        // ── 18 Sound Packs (15 Core + 3 Chapter Exclusive + Daily Trial) ───────

        public SoundPackCatalog SoundCatalog => _feedback?.SoundPackCatalog;

        public void GetCorePacks(List<SoundPackDefinition> dest)
        {
            dest?.Clear();
            var cat = SoundCatalog;
            if (cat?.packs == null || dest == null) return;
            for (int i = 0; i < cat.packs.Count; i++)
            {
                var p = cat.packs[i];
                if (p != null && !p.isChapterExclusive) dest.Add(p);
            }
        }

        public void GetChapterExclusivePacks(List<SoundPackDefinition> dest)
        {
            dest?.Clear();
            var cat = SoundCatalog;
            if (cat?.packs == null || dest == null) return;
            for (int i = 0; i < cat.packs.Count; i++)
            {
                var p = cat.packs[i];
                if (p != null && p.isChapterExclusive) dest.Add(p);
            }
        }

        public (int unlockedCore, int totalCore, int unlockedExclusive, int totalExclusive) GetSoundPackCounts()
        {
            var cat = SoundCatalog;
            if (cat?.packs == null) return (1, 15, 0, 3);
            int uCore = 0, tCore = 0, uExcl = 0, tExcl = 0;
            for (int i = 0; i < cat.packs.Count; i++)
            {
                var p = cat.packs[i];
                if (p == null) continue;
                bool unlocked = _feedback != null && _feedback.IsSoundPackUnlocked(p.packId);
                if (p.isChapterExclusive)
                {
                    tExcl++;
                    if (unlocked) uExcl++;
                }
                else
                {
                    tCore++;
                    if (unlocked) uCore++;
                }
            }
            return (uCore, tCore, uExcl, tExcl);
        }

        public SoundPackOwnershipState GetSoundPackState(SoundPackDefinition pack)
        {
            if (pack == null) return SoundPackOwnershipState.Purchasable;
            string activeId = _feedback?.ActiveSoundPackId ?? "";
            bool isDailyTrial = D != null && string.Equals(D.activeTrialSoundPackId, pack.packId, StringComparison.OrdinalIgnoreCase);
            bool isChapterTrial = IsChapterTrialSoundPack(pack.packId);

            if (string.Equals(activeId, pack.packId, StringComparison.OrdinalIgnoreCase))
                return (isDailyTrial || isChapterTrial) ? SoundPackOwnershipState.TrialActive : SoundPackOwnershipState.Equipped;

            if (_feedback != null && _feedback.IsSoundPackUnlocked(pack.packId))
                return SoundPackOwnershipState.Owned;

            if (isChapterTrial)
                return SoundPackOwnershipState.TrialActive;

            if (pack.isChapterExclusive)
            {
                var ch = _config?.GetBySoundPackId(pack.packId);
                if (ch != null && CurrentPlayerLevel > ch.clearLevel && (!HasActiveFlashOffer || D.activeOfferChapter != ch.chapterNumber))
                    return SoundPackOwnershipState.ExclusiveMissed;
                return SoundPackOwnershipState.ExclusiveLocked;
            }

            return SoundPackOwnershipState.Purchasable;
        }

        public bool TryBuySoundPackWithGems(string packId)
        {
            var cat = SoundCatalog;
            var pack = cat?.Get(packId);
            if (pack == null || pack.isChapterExclusive || !pack.availableInShop || _eco == null || _feedback == null)
                return false;
            if (_feedback.IsSoundPackUnlocked(pack.packId)) return false;
            if (pack.gemPrice > 0 && !_eco.TrySpendGems(pack.gemPrice, Placements.ShopSoundPack))
                return false;

            _feedback.UnlockSoundPack(pack.packId);
            bool trialChanged = false;
            if (D != null && string.Equals(D.activeTrialSoundPackId, pack.packId, StringComparison.OrdinalIgnoreCase))
            {
                D.activeTrialSoundPackId = "";
                D.preTrialSoundPackId = "";
                trialChanged = true;
            }
            if (D != null && string.Equals(D.dailyTrialSoundPackId, pack.packId, StringComparison.OrdinalIgnoreCase))
            {
                D.lastDailyTrialSoundPackId = pack.packId;
                D.dailyTrialSoundPackId = "";
                trialChanged = true;
            }
            if (trialChanged) _save.Save();
            _feedback.SwitchSoundPack(pack.packId, persistToSave: true, immediateBgmSwap: false);
            EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
            EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent { type = "sfx", action = "buy_gem", itemId = pack.packId });
            return true;
        }

        public bool TryEquipSoundPack(string packId)
        {
            if (_feedback == null || string.IsNullOrEmpty(packId)) return false;
            bool isDailyTrial = D != null && string.Equals(D.activeTrialSoundPackId, packId, StringComparison.OrdinalIgnoreCase);
            bool isChapterTrial = IsChapterTrialSoundPack(packId);
            bool isTrial = isDailyTrial || isChapterTrial;
            if (!_feedback.IsSoundPackUnlocked(packId) && !isTrial) return false;
            _feedback.SwitchSoundPack(packId, persistToSave: !isTrial, immediateBgmSwap: isChapterTrial);
            EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
            EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent { type = "sfx", action = "equip", itemId = packId });
            return true;
        }

        private void RefreshDailyTrial()
        {
            if (D == null) return;
            if (D.soundTrialDate == SaveService.Today) return;
            if (!string.IsNullOrEmpty(D.dailyTrialSoundPackId))
                D.lastDailyTrialSoundPackId = D.dailyTrialSoundPackId;
            D.soundTrialDate = SaveService.Today;
            D.soundTrialAdsUsed = 0;
            D.dailyTrialSoundPackId = "";
            _save.Save();
        }

        public int SoundTrialAdsLeft
        {
            get
            {
                RefreshDailyTrial();
                int cap = _config != null ? _config.dailySoundTrialAdsPerDay : 3;
                return Mathf.Max(0, cap - (D != null ? D.soundTrialAdsUsed : 0));
            }
        }

        private bool IsEligibleDailyTrialPack(SoundPackDefinition pack)
        {
            return pack != null
                && !pack.isChapterExclusive
                && !pack.unlockedByDefault
                && (_feedback == null || !_feedback.IsSoundPackUnlocked(pack.packId));
        }

        private int GetDailyTrialCount(string packId)
        {
            if (D == null || string.IsNullOrEmpty(packId) || D.soundTrialHistoryPackIds == null || D.soundTrialHistoryCounts == null)
                return 0;
            int n = Mathf.Min(D.soundTrialHistoryPackIds.Count, D.soundTrialHistoryCounts.Count);
            for (int i = 0; i < n; i++)
            {
                if (string.Equals(D.soundTrialHistoryPackIds[i], packId, StringComparison.OrdinalIgnoreCase))
                    return Mathf.Max(0, D.soundTrialHistoryCounts[i]);
            }
            return 0;
        }

        private void IncrementDailyTrialCount(string packId)
        {
            if (D == null || string.IsNullOrEmpty(packId)) return;
            D.soundTrialHistoryPackIds ??= new List<string>();
            D.soundTrialHistoryCounts ??= new List<int>();
            while (D.soundTrialHistoryCounts.Count < D.soundTrialHistoryPackIds.Count)
                D.soundTrialHistoryCounts.Add(0);
            if (D.soundTrialHistoryCounts.Count > D.soundTrialHistoryPackIds.Count)
                D.soundTrialHistoryCounts.RemoveRange(
                    D.soundTrialHistoryPackIds.Count,
                    D.soundTrialHistoryCounts.Count - D.soundTrialHistoryPackIds.Count);

            for (int i = 0; i < D.soundTrialHistoryPackIds.Count; i++)
            {
                if (string.Equals(D.soundTrialHistoryPackIds[i], packId, StringComparison.OrdinalIgnoreCase))
                {
                    D.soundTrialHistoryCounts[i] = Mathf.Max(0, D.soundTrialHistoryCounts[i]) + 1;
                    return;
                }
            }

            D.soundTrialHistoryPackIds.Add(packId);
            D.soundTrialHistoryCounts.Add(1);
        }

        public SoundPackDefinition GetDailyTrialTargetPack()
        {
            RefreshDailyTrial();
            var cat = SoundCatalog;
            if (cat == null || cat.packs == null || cat.packs.Count == 0) return null;

            if (D != null && !string.IsNullOrEmpty(D.dailyTrialSoundPackId))
            {
                var existing = cat.Get(D.dailyTrialSoundPackId);
                if (IsEligibleDailyTrialPack(existing))
                    return existing;
                D.lastDailyTrialSoundPackId = D.dailyTrialSoundPackId;
                D.dailyTrialSoundPackId = "";
            }

            var eligible = new List<SoundPackDefinition>(cat.packs.Count);
            for (int i = 0; i < cat.packs.Count; i++)
            {
                var p = cat.packs[i];
                if (IsEligibleDailyTrialPack(p))
                    eligible.Add(p);
            }

            if (eligible.Count == 0)
            {
                if (D != null && !string.IsNullOrEmpty(D.dailyTrialSoundPackId))
                {
                    D.dailyTrialSoundPackId = "";
                    _save.Save();
                }
                else if (D != null)
                {
                    _save.Save();
                }
                return null;
            }

            int minCount = int.MaxValue;
            for (int i = 0; i < eligible.Count; i++)
            {
                int c = GetDailyTrialCount(eligible[i].packId);
                if (c < minCount) minCount = c;
            }

            var candidates = new List<SoundPackDefinition>(eligible.Count);
            for (int i = 0; i < eligible.Count; i++)
            {
                if (GetDailyTrialCount(eligible[i].packId) == minCount)
                    candidates.Add(eligible[i]);
            }

            if (candidates.Count > 1 && D != null && !string.IsNullOrEmpty(D.lastDailyTrialSoundPackId))
            {
                var nonRepeat = new List<SoundPackDefinition>(candidates.Count);
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (!string.Equals(candidates[i].packId, D.lastDailyTrialSoundPackId, StringComparison.OrdinalIgnoreCase))
                        nonRepeat.Add(candidates[i]);
                }
                if (nonRepeat.Count > 0)
                    candidates = nonRepeat;
            }

            var chosen = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            if (D != null)
            {
                D.dailyTrialSoundPackId = chosen.packId;
                D.lastDailyTrialSoundPackId = chosen.packId;
                IncrementDailyTrialCount(chosen.packId);
                _save.Save();
            }
            return chosen;
        }

        public bool TryStartOneLevelSoundTrial(string packId)
        {
            if (D == null || _feedback == null || SoundTrialAdsLeft <= 0) return false;
            var pack = SoundCatalog?.Get(packId);
            if (!IsEligibleDailyTrialPack(pack)) return false;

            if (string.IsNullOrEmpty(D.activeTrialSoundPackId))
            {
                D.preTrialSoundPackId = _feedback.ActiveSoundPackId;
            }
            D.soundTrialDate = SaveService.Today;
            D.soundTrialAdsUsed++;
            D.activeTrialSoundPackId = pack.packId;
            _save.Save();

            _feedback.SwitchSoundPack(pack.packId, persistToSave: false, immediateBgmSwap: true);
            EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
            EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent { type = "sfx", action = "trial_ad", itemId = pack.packId });
            return true;
        }

        private void OnLevelWon(LevelWonEvent e)
        {
            if (D == null) return;

            if (!string.IsNullOrEmpty(D.activeTrialSoundPackId))
            {
                string restoreId = !string.IsNullOrEmpty(D.preTrialSoundPackId) ? D.preTrialSoundPackId : "zen_classic";
                D.activeTrialSoundPackId = "";
                D.preTrialSoundPackId = "";
                _save.Save();
                _feedback?.SwitchSoundPack(restoreId, persistToSave: true, immediateBgmSwap: false);
            }

            var prevCh = _config?.GetChapterForLevel(Mathf.Max(1, e.level));
            var newCh = _config?.GetChapterForLevel(Mathf.Max(1, CurrentPlayerLevel));
            if (prevCh != null && newCh != null && newCh.chapterNumber > prevCh.chapterNumber)
            {
                _pendingUnlockedChapterNumber = newCh.chapterNumber;
                EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
                return;
            }

            OnPlayerLevelChanged(e.level, CurrentPlayerLevel);
        }

        public void QueueThemeUnlockPreview(int chapterNumber)
        {
            var ch = _config?.GetByChapter(chapterNumber);
            if (ch == null) return;
            _pendingUnlockedChapterNumber = ch.chapterNumber;
        }

        public void CommitPendingChapterThemeUnlock(int chapterNumber = 0)
        {
            int targetCh = chapterNumber > 0 ? chapterNumber : _pendingUnlockedChapterNumber;
            _pendingUnlockedChapterNumber = 0;

            if (_config == null || _theme == null || D == null) return;

            var ch = targetCh > 0 ? _config.GetByChapter(targetCh) : null;
            if (ch != null && CurrentPlayerLevel < ch.startLevel)
            {
                _theme.SetV4Theme(ch.themeId, save: false);
                SyncChapterTrialSoundPack(ch, activateTrialSfx: true, immediateBgmSwap: true);
                EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
                return;
            }

            if (!string.IsNullOrEmpty(D.equippedThemeOverrideId))
            {
                D.equippedThemeOverrideId = "";
                _save.Save();
            }

            SyncActiveThemeForProgress();
            if (ch != null && !ch.isDefaultFree && !string.IsNullOrEmpty(ch.exclusiveSoundPackId))
            {
                SyncChapterTrialSoundPack(ch, activateTrialSfx: true, immediateBgmSwap: true);
            }
            EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
        }

        public void PreviewSoundPack(string packId)
        {
            var pack = SoundCatalog?.Get(packId);
            if (pack == null) return;

            AudioClip clip = null;
            float vol = 0.9f;

            FeedbackId[] preferred =
            {
                FeedbackId.SFX_CORE_DRAGON_ASCEND,
                FeedbackId.SFX_CORE_FISH_TAP,
                FeedbackId.SFX_RESULT_WIN_FANFARE,
                FeedbackId.SFX_META_SHOP_PURCHASE,
            };
            for (int i = 0; i < preferred.Length && clip == null; i++)
            {
                if (pack.TryGetSfx(preferred[i], out var cue) && cue?.clips != null && cue.clips.Length > 0)
                {
                    clip = cue.clips[0];
                    vol = cue.volumeScale * pack.sfxMasterGain;
                }
            }
            if (clip == null && pack.sfxCues != null)
            {
                for (int i = 0; i < pack.sfxCues.Count && clip == null; i++)
                {
                    var cue = pack.sfxCues[i];
                    if (cue?.clips != null && cue.clips.Length > 0)
                    {
                        clip = cue.clips[0];
                        vol = cue.volumeScale * pack.sfxMasterGain;
                    }
                }
            }
            if (clip == null && pack.bgmTracks != null && pack.bgmTracks.Count > 0)
            {
                clip = pack.bgmTracks[0].mainClip;
            }
            if (clip == null) return;

            if (_previewSource == null)
            {
                var hostGo = _hostRoot != null ? _hostRoot.gameObject : GameObject.Find("[CarpFlow Services]");
                if (hostGo == null)
                {
                    hostGo = new GameObject("[CosmeticAudioPreview]");
                    UnityEngine.Object.DontDestroyOnLoad(hostGo);
                }
                _previewSource = hostGo.AddComponent<AudioSource>();
                _previewSource.playOnAwake = false;
                _previewSource.spatialBlend = 0f;
            }

            float sfxGain = _feedback != null ? _feedback.SfxVolume : 1f;
            _previewSource.Stop();
            _previewSource.PlayOneShot(clip, Mathf.Clamp01(vol * sfxGain));
        }

        public void DebugUnlockAllSoundPacks()
        {
            var cat = SoundCatalog;
            if (cat?.packs == null || _feedback == null) return;
            for (int i = 0; i < cat.packs.Count; i++)
            {
                var p = cat.packs[i];
                if (p != null) _feedback.UnlockSoundPack(p.packId);
            }
            EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
        }
    }
}
