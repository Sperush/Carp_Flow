using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CarpFlow.Core;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Builds, imports, wires, switches, and auditions all modular <see cref="SoundPackDefinition"/> assets
    /// under <c>Assets/CarpFlow/Data/SoundPacks/</c> and registers <see cref="SoundPackCatalog"/> on <see cref="GameConfig"/>.
    /// </summary>
    public static class SoundPackBuilder
    {
        public const string PacksAudioRoot = "Assets/CarpFlow/Audio/Packs";
        public const string SynthAudioRoot = "Assets/CarpFlow/Audio/Synthesized";
        public const string DataRoot = "Assets/CarpFlow/Data";
        public const string SoundPacksDataDir = "Assets/CarpFlow/Data/SoundPacks";
        public const string CatalogAssetPath = "Assets/CarpFlow/Data/SoundPackCatalog.asset";
        public const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";
        public const string FeedbackConfigPath = "Assets/CarpFlow/Data/FeedbackConfig.asset";
        public const string AudioCatalogPath = "Assets/CarpFlow/Data/AudioCatalog.asset";

        private static readonly FeedbackId[] AllFeedbackIds = ResolveAllFeedbackIds();
        private static readonly BgmStateId[] AllBgmStates = ResolveAllBgmStates();

        private static FeedbackId[] ResolveAllFeedbackIds()
        {
            var raw = (FeedbackId[])Enum.GetValues(typeof(FeedbackId));
            var list = new List<FeedbackId>(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i] != FeedbackId.None) list.Add(raw[i]);
            }
            return list.ToArray();
        }

        private static BgmStateId[] ResolveAllBgmStates()
        {
            var raw = (BgmStateId[])Enum.GetValues(typeof(BgmStateId));
            var list = new List<BgmStateId>(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i] != BgmStateId.None) list.Add(raw[i]);
            }
            return list.ToArray();
        }

        [MenuItem("CarpFlow/Audio/Select Sound Pack Catalog")]
        public static void SelectCatalog()
        {
            var cat = AssetDatabase.LoadAssetAtPath<SoundPackCatalog>(CatalogAssetPath);
            if (cat == null)
            {
                BuildAndSyncAllSoundPacks();
                cat = AssetDatabase.LoadAssetAtPath<SoundPackCatalog>(CatalogAssetPath);
            }
            if (cat != null)
            {
                Selection.activeObject = cat;
                EditorGUIUtility.PingObject(cat);
            }
        }

        [MenuItem("CarpFlow/Audio/Build & Sync All Sound Packs")]
        public static void BuildAndSyncAllSoundPacks()
        {
            EnsureFolder(SoundPacksDataDir);
            ConfigurePackAudioImporters();

            var feedbackCfg = AssetDatabase.LoadAssetAtPath<FeedbackConfig>(FeedbackConfigPath);
            var fallbackAudio = AssetDatabase.LoadAssetAtPath<AudioCatalog>(AudioCatalogPath);
            FeedbackRuntimeData baselineRuntime = feedbackCfg != null
                ? feedbackCfg.BuildRuntimeData(fallbackAudio, null)
                : null;

            var catalog = AssetDatabase.LoadAssetAtPath<SoundPackCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<SoundPackCatalog>();
                catalog.defaultPackId = "zen_classic";
                catalog.forceCatalogDefaultAtRuntime = true;
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }

            string prevDefault = string.IsNullOrEmpty(catalog.defaultPackId) ? "zen_classic" : catalog.defaultPackId;
            catalog.packs ??= new List<SoundPackDefinition>();
            catalog.packs.Clear();

            var zenPack = BuildOrUpdateZenClassicPack(baselineRuntime);
            catalog.AddOrUpdate(zenPack);

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_ThemeTet.asset",
                packId: "theme_tet_xuan",
                title: "Tết Sum Vầy",
                moodTag: "Theme Tết",
                moodDesc: "Dành riêng cho Theme Tết: Đàn Tranh tươi vui, Đàn Bầu luyến láy, Trống Lân + Chũm Chọe & Pháo Tết rộn ràng.",
                musicalKey: "D Major Xuân",
                bpmSummary: "96 / 116 BPM",
                accent: new Color(0.95f, 0.22f, 0.18f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 650,
                linkedThemeId: "tet",
                overrideScale: false,
                pentatonic: null,
                triad: null));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_ThemeChristmas.asset",
                packId: "theme_christmas_noel",
                title: "Giáng Sinh An Lành",
                moodTag: "Theme Noel",
                moodDesc: "Dành riêng cho Theme Noel: Lục lạc tuần lộc (Sleigh Bells), Glockenspiel lấp lánh, Chuông nhà thờ & Dây ấm.",
                musicalKey: "F Major Festive",
                bpmSummary: "104 / 122 BPM",
                accent: new Color(0.22f, 0.72f, 0.96f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 650,
                linkedThemeId: "christmas",
                overrideScale: false,
                pentatonic: null,
                triad: null));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_ThemeHalloween.asset",
                packId: "theme_halloween_party",
                title: "Đêm Hội Ma Quái",
                moodTag: "Theme Halloween",
                moodDesc: "Dành riêng cho Theme Halloween: Xương gõ lộp cộp, Theremin ma mị, Vạc phép sủi bọt, Cú đêm & Harpsichord!",
                musicalKey: "D Harmonic Minor",
                bpmSummary: "100 / 116 BPM",
                accent: new Color(0.96f, 0.50f, 0.16f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 650,
                linkedThemeId: "halloween",
                overrideScale: true,
                pentatonic: new[] { 1.000f, 1.1892f, 1.3348f, 1.4983f, 1.7818f, 2.0000f },
                triad: new[] { 1.000f, 1.1892f, 1.4983f }));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_LunarFestival.asset",
                packId: "lunar_festival",
                title: "Lunar Lantern Festival",
                moodTag: "Lễ Hội",
                moodDesc: "Rộn ràng lễ hội Đêm Trăng: Đàn Tỳ Bà & Tranh réo rắt, Sáo Trúc bay bổng, Trống Lân & Chũm Chọe.",
                musicalKey: "G Major Pentatonic",
                bpmSummary: "84 / 112 BPM",
                accent: new Color(0.96f, 0.36f, 0.26f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 450,
                linkedThemeId: "",
                overrideScale: false,
                pentatonic: null,
                triad: null));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_LofiRainGarden.asset",
                packId: "lofi_rain_garden",
                title: "Lo-Fi Rain Garden",
                moodTag: "Mưa Chill",
                moodDesc: "Thư giãn mưa rơi bên hiên: Piano điện Rhodes ấm áp, tiếng mưa tí tách ASMR, trống lofi êm tai.",
                musicalKey: "F Major 9 / D Minor 9",
                bpmSummary: "68 / 84 BPM",
                accent: new Color(0.37f, 0.62f, 0.55f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 600,
                linkedThemeId: "",
                overrideScale: false,
                pentatonic: null,
                triad: null));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_MoonlitHalloween.asset",
                packId: "moonlit_halloween",
                title: "Moonlit Spook",
                moodTag: "Ma Mị",
                moodDesc: "Ma mị tinh nghịch đêm trăng: Hộp nhạc Celesta rùng rợn, Harpsichord cổ điển, Organ & bọt vạc phép.",
                musicalKey: "A Harmonic Minor",
                bpmSummary: "76 / 102 BPM",
                accent: new Color(0.62f, 0.40f, 0.92f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 550,
                linkedThemeId: "",
                overrideScale: true,
                pentatonic: new[] { 1.000f, 1.1892f, 1.3348f, 1.4983f, 1.7818f, 2.0000f },
                triad: new[] { 1.000f, 1.1892f, 1.4983f }));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_CrystalAurora.asset",
                packId: "crystal_aurora",
                title: "Crystal Aurora",
                moodTag: "Huyền Ảo",
                moodDesc: "Bắc Cực Quang lấp lánh huyền ảo: Đàn ly pha lê (Glass Harp), Đàn hạc thiên thần & chuông băng.",
                musicalKey: "Eb Lydian",
                bpmSummary: "70 / 94 BPM",
                accent: new Color(0.39f, 0.84f, 1.00f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 650,
                linkedThemeId: "",
                overrideScale: false,
                pentatonic: null,
                triad: null));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_MidnightHealing.asset",
                packId: "deep_heal_singing_bowl",
                title: "Midnight Healing",
                moodTag: "Chữa Lành",
                moodDesc: "Chữa lành & ngủ ngon: Chuông xoay Tây Tạng, trống Handpan ngân vang & Felt Piano siêu dịu êm tai.",
                musicalKey: "A Warm Pentatonic",
                bpmSummary: "58 / 68 BPM",
                accent: new Color(0.45f, 0.56f, 0.82f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 550,
                linkedThemeId: "",
                overrideScale: false,
                pentatonic: null,
                triad: null,
                sfxGain: 0.88f));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_SunnyKalimba.asset",
                packId: "tropical_kalimba_breeze",
                title: "Sunny Kalimba Breeze",
                moodTag: "Tươi Vui",
                moodDesc: "Năng lượng tích cực ban mai: Đàn ngón cái Kalimba gỗ mộc & Marimba nhiệt đới giòn tan vui vẻ.",
                musicalKey: "C Major",
                bpmSummary: "92 / 108 BPM",
                accent: new Color(0.98f, 0.72f, 0.24f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 450,
                linkedThemeId: "",
                overrideScale: false,
                pentatonic: null,
                triad: null));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_SakuraPiano.asset",
                packId: "sakura_musicbox_dream",
                title: "Sakura Studio Piano",
                moodTag: "Mộng Mơ",
                moodDesc: "Hoài niệm anime anh đào: Dương cầm đại dương cầm biểu cảm, Ocarina ngọt ngào & dây đàn ấm.",
                musicalKey: "E Major / C# Minor",
                bpmSummary: "74 / 92 BPM",
                accent: new Color(0.98f, 0.60f, 0.76f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 650,
                linkedThemeId: "",
                overrideScale: false,
                pentatonic: null,
                triad: null));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_VelvetJazz.asset",
                packId: "velvet_jazz_lounge",
                title: "Velvet Midnight Jazz",
                moodTag: "Lãng Mạn",
                moodDesc: "Quán lounge nửa đêm sang trọng: Vibraphone rung nhẹ, Contrebasse đi bộ & nhịp Swing quyến rũ.",
                musicalKey: "Bb Major 7",
                bpmSummary: "78 / 98 Swing",
                accent: new Color(0.76f, 0.42f, 0.56f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 700,
                linkedThemeId: "",
                overrideScale: false,
                pentatonic: null,
                triad: null));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_DragonEpic.asset",
                packId: "samurai_taiko_epic",
                title: "Dragon Emperor Epic",
                moodTag: "Hào Hùng",
                moodDesc: "Khí thế leo BXH kịch tính: Trống chiến O-Daiko dồn dập, Koto sắc bén & kèn đồng sử thi.",
                musicalKey: "D Dorian",
                bpmSummary: "88 / 118 BPM",
                accent: new Color(0.88f, 0.24f, 0.24f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 750,
                linkedThemeId: "",
                overrideScale: true,
                pentatonic: new[] { 1.000f, 1.1892f, 1.3348f, 1.4983f, 1.7818f, 2.0000f },
                triad: new[] { 1.000f, 1.1892f, 1.4983f }));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_RetroArcade.asset",
                packId: "neon_arcade_8bit",
                title: "8-Bit Retro Arcade",
                moodTag: "Phấn Khích",
                moodDesc: "Hoài cổ máy game 8-bit: Sóng vuông Chiptune, bass tam giác NES & SFX ăn xu cực đã tay.",
                musicalKey: "C Mixolydian",
                bpmSummary: "110 / 132 BPM",
                accent: new Color(0.24f, 0.90f, 0.62f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 500,
                linkedThemeId: "",
                overrideScale: false,
                pentatonic: null,
                triad: null));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_StreetHipHop.asset",
                packId: "street_hiphop_koi",
                title: "Street Koi Hip-Hop",
                moodTag: "Tinh Nghịch",
                moodDesc: "Chất chơi đường phố kiểu Hip-Hop: Bass 808 nảy nhịp, chà đĩa Vinyl DJ, trống Boom-Bap & kèn Brass cực ngầu.",
                musicalKey: "G Minor Blues",
                bpmSummary: "86 / 96 BPM",
                accent: new Color(0.98f, 0.52f, 0.16f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 650,
                linkedThemeId: "",
                overrideScale: true,
                pentatonic: new[] { 1.000f, 1.1892f, 1.3348f, 1.4983f, 1.7818f, 2.0000f },
                triad: new[] { 1.000f, 1.1892f, 1.4983f }));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_CartoonComedy.asset",
                packId: "cartoon_boing_comedy",
                title: "Boing! Cartoon Comedy",
                moodTag: "Hài Hước",
                moodDesc: "Hoạt hình lầy lội vui nhộn: Lò xo Boing!, còi trượt Slide Whistle, Tuba oom-pah, kèn vịt & thua cuộc kiểu wah-wah!",
                musicalKey: "C Major",
                bpmSummary: "104 / 124 BPM",
                accent: new Color(1.00f, 0.84f, 0.18f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 550,
                linkedThemeId: "",
                overrideScale: false,
                pentatonic: null,
                triad: null));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_CheekyPrank.asset",
                packId: "cheeky_pizzicato_prank",
                title: "Cheeky Tiptoe Mischief",
                moodTag: "Dí Dỏm",
                moodDesc: "Dí dỏm lém lỉnh kiểu rón rén bày trò: Dây gảy Pizzicato tinh quái, kèn Bassoon hài & búng tay cực cuốn.",
                musicalKey: "E Minor Caper",
                bpmSummary: "92 / 110 BPM",
                accent: new Color(0.86f, 0.36f, 0.72f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 600,
                linkedThemeId: "",
                overrideScale: true,
                pentatonic: new[] { 1.000f, 1.1892f, 1.3348f, 1.4983f, 1.7818f, 2.0000f },
                triad: new[] { 1.000f, 1.1892f, 1.4983f }));

            catalog.AddOrUpdate(BuildOrUpdateGeneratedPack(
                assetFileName: "SoundPack_FunkyDisco.asset",
                packId: "funky_disco_groove",
                title: "Funky Disco Bounce",
                moodTag: "Sôi Động",
                moodDesc: "Nhún nhảy sảng khoái kiểu Funk/Disco: Slap Bass giòn tan, phím Clavinet auto-wah & kèn tiệc cực bắt tai.",
                musicalKey: "E Dorian Funk",
                bpmSummary: "106 / 118 BPM",
                accent: new Color(0.96f, 0.32f, 0.62f, 1f),
                unlockedByDefault: true,
                availableInShop: true,
                gemPrice: 650,
                linkedThemeId: "",
                overrideScale: true,
                pentatonic: new[] { 1.000f, 1.1892f, 1.3348f, 1.4983f, 1.7818f, 2.0000f },
                triad: new[] { 1.000f, 1.1892f, 1.4983f }));

            if (catalog.Get(prevDefault) != null)
                catalog.defaultPackId = prevDefault;
            else
                catalog.defaultPackId = "zen_classic";

            EditorUtility.SetDirty(catalog);

            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (gameCfg != null && gameCfg.soundPacks != catalog)
            {
                gameCfg.soundPacks = catalog;
                EditorUtility.SetDirty(gameCfg);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[SoundPackBuilder] Synced {catalog.packs.Count} sound packs into '{CatalogAssetPath}' (active: '{catalog.defaultPackId}').");
        }

        private static SoundPackDefinition BuildOrUpdateZenClassicPack(FeedbackRuntimeData baseline)
        {
            string assetPath = $"{SoundPacksDataDir}/SoundPack_ZenClassic.asset";
            var pack = GetOrCreatePackAsset(assetPath);
            pack.packId = "zen_classic";
            pack.displayNameKey = "ui.soundpack.zen_classic";
            pack.fallbackDisplayName = "Classic Zen";
            pack.moodTag = "Thanh Tịnh";
            pack.moodDescription = "Hồ Cá Thiền Tĩnh Mặc Định: Tiếng suối róc rách, chuông đồng, Đàn Tranh & Tiêu Trúc thanh tịnh.";
            pack.musicalKey = "D Major Pentatonic";
            pack.bpmSummary = "72 / 96 BPM";
            pack.accentColor = new Color(0.22f, 0.76f, 0.84f, 1f);
            pack.unlockedByDefault = true;
            pack.availableInShop = false;
            pack.gemPrice = 0;
            pack.linkedThemeId = "default";
            pack.overrideScaleRatios = false;
            pack.bgmMasterGain = 1f;
            pack.sfxMasterGain = 1f;

            var menuZen = LoadClip($"{SynthAudioRoot}/BGM_MENU_ZEN.wav");
            var codex = LoadClip($"{SynthAudioRoot}/BGM_CODEX_SANCTUARY.wav");
            var gameFlow = LoadClip($"{SynthAudioRoot}/BGM_GAME_FLOW.wav");
            var climax = LoadClip($"{SynthAudioRoot}/BGM_STEM_CLIMAX.wav");
            var danger = LoadClip($"{SynthAudioRoot}/BGM_STEM_DANGER.wav");
            var winLoop = LoadClip($"{SynthAudioRoot}/BGM_RESULT_WIN_LOOP.wav");
            var loseAmb = LoadClip($"{SynthAudioRoot}/BGM_RESULT_LOSE_AMBIENCE.wav");

            pack.bgmTracks.Clear();
            for (int i = 0; i < AllBgmStates.Length; i++)
            {
                var st = AllBgmStates[i];
                var tr = new SoundPackDefinition.BgmPackTrack { state = st, volumeOverride = -1f };
                switch (st)
                {
                    case BgmStateId.BGM_MENU_ZEN: tr.mainClip = menuZen; break;
                    case BgmStateId.BGM_CODEX_SANCTUARY: tr.mainClip = codex; break;
                    case BgmStateId.BGM_GAME_FLOW:
                    case BgmStateId.BGM_GAME_CLIMAX:
                    case BgmStateId.BGM_GAME_DANGER:
                    case BgmStateId.BGM_GAME_FOCUS:
                        tr.mainClip = gameFlow;
                        tr.climaxStemClip = climax;
                        tr.dangerStemClip = danger;
                        break;
                    case BgmStateId.BGM_RESULT_WIN: tr.mainClip = winLoop; break;
                    case BgmStateId.BGM_RESULT_LOSE: tr.mainClip = loseAmb; break;
                }
                if (tr.mainClip == null && baseline != null && baseline.TryGetBgmState(st, out var bEntry) && bEntry != null)
                {
                    tr.mainClip = bEntry.mainClip;
                    tr.climaxStemClip = bEntry.climaxStemClip;
                    tr.dangerStemClip = bEntry.dangerStemClip;
                }
                pack.bgmTracks.Add(tr);
            }

            pack.sfxCues.Clear();
            for (int i = 0; i < AllFeedbackIds.Length; i++)
            {
                var id = AllFeedbackIds[i];
                AudioClip[] clips = null;

                if (id == FeedbackId.SFX_CORE_POND_SPLASH)
                {
                    var list = new List<AudioClip>(3);
                    for (int v = 1; v <= 3; v++)
                    {
                        var c = LoadClip($"{SynthAudioRoot}/SFX_CORE_POND_SPLASH_{v}.wav");
                        if (c != null) list.Add(c);
                    }
                    if (list.Count > 0) clips = list.ToArray();
                }
                else
                {
                    var c = LoadClip($"{SynthAudioRoot}/{id}.wav");
                    if (c != null) clips = new[] { c };
                }

                if ((clips == null || clips.Length == 0) && baseline != null && baseline.TryGetEvent(id, out var fbEntry) && fbEntry?.clips != null && fbEntry.clips.Length > 0)
                {
                    clips = fbEntry.clips;
                }

                if (clips != null && clips.Length > 0)
                {
                    pack.sfxCues.Add(new SoundPackDefinition.SfxPackCue
                    {
                        id = id,
                        clips = clips,
                        volumeScale = 1f
                    });
                }
            }

            pack.InvalidateCache();
            EditorUtility.SetDirty(pack);
            return pack;
        }

        private static SoundPackDefinition BuildOrUpdateGeneratedPack(
            string assetFileName,
            string packId,
            string title,
            string moodTag,
            string moodDesc,
            string musicalKey,
            string bpmSummary,
            Color accent,
            bool unlockedByDefault,
            bool availableInShop,
            int gemPrice,
            string linkedThemeId,
            bool overrideScale,
            float[] pentatonic,
            float[] triad,
            float sfxGain = 1f)
        {
            string assetPath = $"{SoundPacksDataDir}/{assetFileName}";
            var pack = GetOrCreatePackAsset(assetPath);
            pack.packId = packId;
            pack.displayNameKey = $"ui.soundpack.{packId}";
            pack.fallbackDisplayName = title;
            pack.moodTag = moodTag;
            pack.moodDescription = moodDesc;
            pack.musicalKey = musicalKey;
            pack.bpmSummary = bpmSummary;
            pack.accentColor = accent;
            pack.unlockedByDefault = unlockedByDefault;
            pack.availableInShop = availableInShop;
            pack.gemPrice = gemPrice;
            pack.linkedThemeId = linkedThemeId;
            pack.overrideScaleRatios = overrideScale;
            if (overrideScale && pentatonic != null) pack.pentatonicScaleRatios = (float[])pentatonic.Clone();
            if (overrideScale && triad != null) pack.majorTriadRatios = (float[])triad.Clone();
            pack.bgmMasterGain = 1f;
            pack.sfxMasterGain = sfxGain;

            string audioDir = $"{PacksAudioRoot}/{packId}";
            AutoWirePackFromFolder(pack, audioDir);
            EditorUtility.SetDirty(pack);
            return pack;
        }

        public static void AutoWirePackFromFolder(SoundPackDefinition pack, string audioDir)
        {
            if (pack == null || string.IsNullOrEmpty(audioDir)) return;

            var menuZen = LoadClip($"{audioDir}/BGM_MENU_ZEN.wav");
            var codex = LoadClip($"{audioDir}/BGM_CODEX_SANCTUARY.wav");
            var gameFlow = LoadClip($"{audioDir}/BGM_GAME_FLOW.wav");
            var climax = LoadClip($"{audioDir}/BGM_STEM_CLIMAX.wav");
            var danger = LoadClip($"{audioDir}/BGM_STEM_DANGER.wav");
            var winLoop = LoadClip($"{audioDir}/BGM_RESULT_WIN_LOOP.wav");
            var loseAmb = LoadClip($"{audioDir}/BGM_RESULT_LOSE_AMBIENCE.wav");

            pack.bgmTracks.Clear();
            for (int i = 0; i < AllBgmStates.Length; i++)
            {
                var st = AllBgmStates[i];
                var tr = new SoundPackDefinition.BgmPackTrack { state = st, volumeOverride = -1f };
                switch (st)
                {
                    case BgmStateId.BGM_MENU_ZEN: tr.mainClip = menuZen; break;
                    case BgmStateId.BGM_CODEX_SANCTUARY: tr.mainClip = codex; break;
                    case BgmStateId.BGM_GAME_FLOW:
                    case BgmStateId.BGM_GAME_CLIMAX:
                    case BgmStateId.BGM_GAME_DANGER:
                    case BgmStateId.BGM_GAME_FOCUS:
                        tr.mainClip = gameFlow;
                        tr.climaxStemClip = climax;
                        tr.dangerStemClip = danger;
                        break;
                    case BgmStateId.BGM_RESULT_WIN: tr.mainClip = winLoop; break;
                    case BgmStateId.BGM_RESULT_LOSE: tr.mainClip = loseAmb; break;
                }
                pack.bgmTracks.Add(tr);
            }

            pack.sfxCues.Clear();
            for (int i = 0; i < AllFeedbackIds.Length; i++)
            {
                var id = AllFeedbackIds[i];
                AudioClip[] clips = null;

                if (id == FeedbackId.SFX_CORE_POND_SPLASH)
                {
                    var list = new List<AudioClip>(3);
                    for (int v = 1; v <= 3; v++)
                    {
                        var c = LoadClip($"{audioDir}/SFX_CORE_POND_SPLASH_{v}.wav");
                        if (c != null) list.Add(c);
                    }
                    if (list.Count == 0)
                    {
                        var single = LoadClip($"{audioDir}/SFX_CORE_POND_SPLASH.wav");
                        if (single != null) list.Add(single);
                    }
                    clips = list.ToArray();
                }
                else
                {
                    var c = LoadClip($"{audioDir}/{id}.wav");
                    if (c != null) clips = new[] { c };
                }

                if (clips != null && clips.Length > 0)
                {
                    pack.sfxCues.Add(new SoundPackDefinition.SfxPackCue
                    {
                        id = id,
                        clips = clips,
                        volumeScale = 1f
                    });
                }
            }

            pack.InvalidateCache();
        }

        private static SoundPackDefinition GetOrCreatePackAsset(string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<SoundPackDefinition>(path);
            if (existing != null) return existing;
            var created = ScriptableObject.CreateInstance<SoundPackDefinition>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static void ConfigurePackAudioImporters()
        {
            if (!AssetDatabase.IsValidFolder(PacksAudioRoot)) return;
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { PacksAudioRoot });
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                    var imp = AssetImporter.GetAtPath(path) as AudioImporter;
                    if (imp == null) continue;

                    string fileName = Path.GetFileName(path);
                    bool isBgm = fileName.StartsWith("BGM_", StringComparison.OrdinalIgnoreCase);
                    bool isSyncedBgmStem =
                        fileName.Equals("BGM_GAME_FLOW.wav", StringComparison.OrdinalIgnoreCase) ||
                        fileName.StartsWith("BGM_STEM_", StringComparison.OrdinalIgnoreCase);

                    bool targetMono = !isBgm;
                    var defaultLoad = isBgm
                        ? (isSyncedBgmStem ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.Streaming)
                        : AudioClipLoadType.DecompressOnLoad;
                    var defaultSettings = imp.defaultSampleSettings;
                    const float defaultQuality = 0.45f;

                    bool dirty = false;
                    if (imp.forceToMono != targetMono ||
                        defaultSettings.loadType != defaultLoad ||
                        defaultSettings.compressionFormat != AudioCompressionFormat.Vorbis ||
                        Mathf.Abs(defaultSettings.quality - defaultQuality) > 0.02f)
                    {
                        imp.forceToMono = targetMono;
                        defaultSettings.loadType = defaultLoad;
                        defaultSettings.compressionFormat = AudioCompressionFormat.Vorbis;
                        defaultSettings.quality = defaultQuality;
                        imp.defaultSampleSettings = defaultSettings;
                        dirty = true;
                    }

                    bool hasAndroidOverride = imp.ContainsSampleSettingsOverride("Android");
                    var androidSettings = hasAndroidOverride
                        ? imp.GetOverrideSampleSettings("Android")
                        : defaultSettings;

                    var targetAndroidLoad = isBgm
                        ? (isSyncedBgmStem ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.Streaming)
                        : AudioClipLoadType.DecompressOnLoad;
                    uint targetSampleRate = isBgm ? 32000u : 22050u;
                    const float targetAndroidQuality = 0.35f;

                    if (!hasAndroidOverride ||
                        androidSettings.loadType != targetAndroidLoad ||
                        androidSettings.compressionFormat != AudioCompressionFormat.Vorbis ||
                        Mathf.Abs(androidSettings.quality - targetAndroidQuality) > 0.02f ||
                        androidSettings.sampleRateSetting != AudioSampleRateSetting.OverrideSampleRate ||
                        androidSettings.sampleRateOverride != targetSampleRate)
                    {
                        androidSettings.loadType = targetAndroidLoad;
                        androidSettings.compressionFormat = AudioCompressionFormat.Vorbis;
                        androidSettings.quality = targetAndroidQuality;
                        androidSettings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                        androidSettings.sampleRateOverride = targetSampleRate;
                        imp.SetOverrideSampleSettings("Android", androidSettings);
                        dirty = true;
                    }

                    if (dirty)
                    {
                        imp.SaveAndReimport();
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        public static void SwitchSoundPackById(string packId, bool saveCatalog = true)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SoundPackCatalog>(CatalogAssetPath);
            if (catalog == null) return;
            var pack = catalog.Get(packId);
            if (pack == null) return;

            catalog.defaultPackId = pack.packId;
            EditorUtility.SetDirty(catalog);
            if (saveCatalog && !Application.isPlaying)
            {
                AssetDatabase.SaveAssets();
            }

            if (Application.isPlaying)
            {
                var fb = Services.Get<FeedbackService>();
                fb?.SwitchSoundPack(pack.packId, persistToSave: false, immediateBgmSwap: false);
            }
        }

        public static bool SwitchSoundPackForTheme(string themeId, bool saveCatalog = true)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SoundPackCatalog>(CatalogAssetPath);
            if (catalog == null) return false;
            var matched = catalog.GetForTheme(themeId);
            if (matched == null) return false;
            SwitchSoundPackById(matched.packId, saveCatalog);
            return true;
        }

        public static void PlayEditorPreviewClip(AudioClip clip, bool loop = false)
        {
            if (clip == null) return;
            StopEditorPreviewClips();
            try
            {
                var audioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
                if (audioUtil == null) return;

                var m = audioUtil.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                    new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
                if (m != null)
                {
                    m.Invoke(null, new object[] { clip, 0, loop });
                    return;
                }

                var mLegacy = audioUtil.GetMethod("PlayClip", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                    new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
                if (mLegacy != null)
                {
                    mLegacy.Invoke(null, new object[] { clip, 0, loop });
                    return;
                }

                var mSingle = audioUtil.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                    new[] { typeof(AudioClip) }, null);
                mSingle?.Invoke(null, new object[] { clip });
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SoundPackBuilder] Editor audio preview unavailable: {ex.Message}");
            }
        }

        public static void StopEditorPreviewClips()
        {
            try
            {
                var audioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
                if (audioUtil == null) return;
                var m = audioUtil.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                        ?? audioUtil.GetMethod("StopAllClips", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                m?.Invoke(null, null);
            }
            catch { }
        }

        private static AudioClip LoadClip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            if (!string.IsNullOrEmpty(parent))
                AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
