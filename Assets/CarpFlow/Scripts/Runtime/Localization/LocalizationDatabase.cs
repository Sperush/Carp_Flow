using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Localization
{
    /// <summary>
    /// ScriptableObject lưu trữ toàn bộ từ điển ngôn ngữ và font chữ cho game.
    /// Giúp Designer/Dev thêm/sửa/xóa ngôn ngữ hoặc từ khóa trực tiếp trên Unity Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "LocalizationDatabase", menuName = "CarpFlow/Localization/Database")]
    public class LocalizationDatabase : ScriptableObject
    {
        [Header("Default Language")]
        [Tooltip("Mã ngôn ngữ mặc định nếu người dùng chưa chọn hoặc máy không thuộc danh sách")]
        [SerializeField] private string defaultLanguage = "en";

        [Header("Supported Languages")]
        [Tooltip("Danh sách các ngôn ngữ có trong game (tự động hiển thị trên dropdown)")]
        [SerializeField] private List<LanguageDefinition> languages = new()
        {
            new LanguageDefinition("en", "English"),
            new LanguageDefinition("vi", "Vietnamese"),
            new LanguageDefinition("ko", "Korean"),
            new LanguageDefinition("ja", "Japanese"),
            new LanguageDefinition("zh", "Chinese (CN)"),
            new LanguageDefinition("zh-TW", "Chinese (TW/HK)")
        };

        [Header("Translations")]
        [SerializeField] private List<LocalizedStringEntry> entries = new();

        // Dictionary cache runtime để tăng tốc độ lookup O(1)
        [NonSerialized] private Dictionary<string, LocalizedStringEntry> _entryLookup;
        [NonSerialized] private Dictionary<string, LocalizedStringEntry> _textLookup;
        [NonSerialized] private bool _textLookupDirty = true;

        public string DefaultLanguage => defaultLanguage;
        public IReadOnlyList<LanguageDefinition> Languages => languages;
        public IReadOnlyList<LocalizedStringEntry> Entries => entries;

        private void OnEnable()
        {
            RebuildLookup();
        }

        public void RebuildLookup()
        {
            int count = entries != null ? entries.Count : 0;
            if (_entryLookup == null)
                _entryLookup = new Dictionary<string, LocalizedStringEntry>(Math.Max(16, count), StringComparer.OrdinalIgnoreCase);
            else
                _entryLookup.Clear();

            _textLookup?.Clear();
            _textLookupDirty = true;

            if (entries == null) return;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry != null && !string.IsNullOrEmpty(entry.key))
                {
                    _entryLookup[entry.key] = entry;
                }
            }
        }

        private void EnsureTextLookup()
        {
            if (!_textLookupDirty && _textLookup != null) return;

            int count = entries != null ? entries.Count : 0;
            if (_textLookup == null)
                _textLookup = new Dictionary<string, LocalizedStringEntry>(Math.Max(64, count * 5), StringComparer.OrdinalIgnoreCase);
            else
                _textLookup.Clear();

            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (entry != null && !string.IsNullOrEmpty(entry.key) && entry.translations != null)
                    {
                        for (int v = 0; v < entry.translations.Count; v++)
                        {
                            var val = entry.translations[v];
                            if (!string.IsNullOrEmpty(val.text))
                            {
                                _textLookup.TryAdd(val.text, entry);
                            }
                        }
                    }
                }
            }

            _textLookupDirty = false;
        }

        public bool TryGetLanguage(string code, out LanguageDefinition definition)
        {
            for (int i = 0; i < languages.Count; i++)
            {
                if (languages[i].code.Equals(code, StringComparison.OrdinalIgnoreCase))
                {
                    definition = languages[i];
                    return true;
                }
            }
            definition = null;
            return false;
        }

        public LanguageDefinition GetLanguage(string code)
        {
            if (TryGetLanguage(code, out var def)) return def;
            if (TryGetLanguage(defaultLanguage, out var defaultDef)) return defaultDef;
            return languages.Count > 0 ? languages[0] : null;
        }

        public string GetTranslation(string key, string langCode, string fallback = null)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;

            if (_entryLookup == null || _entryLookup.Count != entries.Count)
            {
                RebuildLookup();
            }

            LocalizedStringEntry entry = null;
            if (!_entryLookup.TryGetValue(key, out entry))
            {
                EnsureTextLookup();
                _textLookup.TryGetValue(key, out entry);
            }
            if (entry != null)
            {
                string text = entry.GetText(langCode);
                if (!string.IsNullOrEmpty(text)) return text;

                // Fallback zh-TW -> zh trước khi về defaultLanguage
                if (langCode.Equals("zh-TW", StringComparison.OrdinalIgnoreCase))
                {
                    text = entry.GetText("zh");
                    if (!string.IsNullOrEmpty(text)) return text;
                }

                // Fallback về defaultLanguage
                if (!langCode.Equals(defaultLanguage, StringComparison.OrdinalIgnoreCase))
                {
                    text = entry.GetText(defaultLanguage);
                    if (!string.IsNullOrEmpty(text)) return text;
                }
            }

            return fallback ?? key;
        }

        public void SetTranslation(string key, string langCode, string text)
        {
            if (string.IsNullOrEmpty(key)) return;

            if (_entryLookup == null) RebuildLookup();

            if (_entryLookup.TryGetValue(key, out var entry))
            {
                entry.SetText(langCode, text);
            }
            else
            {
                var newEntry = new LocalizedStringEntry { key = key };
                newEntry.SetText(langCode, text);
                entries.Add(newEntry);
                _entryLookup[key] = newEntry;
            }
            _textLookupDirty = true;
        }

        internal void ReplaceEntriesForVault(List<LocalizedStringEntry> hydrated, string defaultLangCode = null)
        {
            if (hydrated != null)
            {
                entries = hydrated;
            }
            if (!string.IsNullOrEmpty(defaultLangCode))
            {
                defaultLanguage = defaultLangCode;
            }
            RebuildLookup();
            EnsureThemeTerms();
        }

        /// <summary>Ensures theme and live-ops localization terms exist at runtime even if an older vault hydrated the database.</summary>
        public void EnsureThemeTerms()
        {
            if (_entryLookup == null) RebuildLookup();
            AddMissingTerm("ui.settings.theme", "Theme", "Giao diện", "테마", "テーマ", "主题");
            AddMissingTerm("ui.theme.default", "Classic Zen", "Thiền Cổ Điển", "클래식 젠", "クラシック禅", "经典禅意");
            AddMissingTerm("ui.theme.tet", "Lunar New Year", "Tết Nguyên Đán", "설날", "旧正月", "新春佳节");
            AddMissingTerm("ui.theme.christmas", "Christmas", "Giáng Sinh", "크리스마스", "クリスマス", "圣诞节");
            AddMissingTerm("ui.theme.halloween", "Halloween", "Halloween", "할로윈", "ハロウィン", "万圣节");
            AddMissingTerm("ui.theme.switched", "Theme: {0}", "Giao diện: {0}", "테마: {0}", "テーマ: {0}", "主题：{0}");

            // Online requirement toasts
            AddMissingTerm("ui.common.internet_required_league", "Internet connection required for Leaderboard!", "Cần kết nối mạng để xem Bảng Xếp Hạng!", "리더보드를 보려면 인터넷 연결이 필요합니다!", "ランキングを見るにはインターネット接続が必要です！", "查看排行榜需要网络连接！");
            AddMissingTerm("ui.common.internet_required_challenge", "Internet connection required for Challenge!", "Cần kết nối mạng để tham gia Thử Thách!", "도전 모드를 이용하려면 인터넷 연결이 필요합니다!", "チャレンジにはインターネット接続が必要です！", "参与挑战模式需要网络连接！");
            AddMissingTerm("ui.common.duration_m_fmt", "{0}m", "{0}p", "{0}분", "{0}分", "{0}分");

            // Hearts & quit warning
            AddMissingTerm("ui.currency.no_hearts_fmt", "Out of hearts! Next in {0}", "Hết tim rồi! Hồi sau {0}", "하트가 부족합니다! 다음 하트 {0}", "ハート不足！次の回復まで {0}", "爱心不足！{0} 后恢复");
            AddMissingTerm("ui.currency.refill_title", "REFILL HEARTS", "NẠP ĐẦY TIM", "하트 충전", "ハート全回復", "补充爱心");
            AddMissingTerm("ui.currency.refill_name", "Full Hearts ({0})", "Đầy Tim ({0})", "하트 완충 ({0})", "ハート満タン ({0})", "回满爱心 ({0})");
            AddMissingTerm("ui.currency.refill_question", "Refill all {0} Hearts for {1} Gems?\nNext free heart in {2}", "Nạp đầy {0} Tim với {1} Ngọc?\nTim miễn phí tiếp theo sau {2}", "{1} 보석으로 하트 {0}개를 모두 채울까요?\n다음 무료 하트까지 {2}", "{1}ジェムでハート{0}個を全回復しますか？\n次の無料ハートまで {2}", "花费 {1} 宝石将爱心补满至 {0} 颗？\n下颗免费爱心：{2}");
            AddMissingTerm("ui.currency.hearts_refilled", "Hearts refilled!", "Đã nạp đầy tim!", "하트가 모두 충전되었습니다!", "ハートが全回復しました！", "爱心已补满！");
            AddMissingTerm("ui.quit_heart.title_leave", "LEAVE LEVEL?", "THOÁT MÀN?", "레벨 나가기?", "ステージを離脱?", "退出关卡?");
            AddMissingTerm("ui.quit_heart.title_restart", "RESTART LEVEL?", "CHƠI LẠI MÀN?", "다시 시작?", "やり直しますか?", "重新开始?");
            AddMissingTerm("ui.quit_heart.badge", "-1 HEART", "-1 TIM", "-1 하트", "-1 ハート", "-1 爱心");
            AddMissingTerm("ui.quit_heart.body_leave", "If you leave now, you will lose 1 Heart!", "Nếu thoát bây giờ, bạn sẽ mất 1 Tim!", "지금 나가면 하트 1개를 잃습니다!", "今離脱するとハートを1つ失います！", "现在退出将会损失 1 颗爱心！");
            AddMissingTerm("ui.quit_heart.body_leave_streak", "If you leave now, you will lose 1 Heart\nand reset your {0} Win Streak!", "Nếu thoát bây giờ, bạn sẽ mất 1 Tim\nvà mất chuỗi {0} trận thắng!", "지금 나가면 하트 1개와\n{0}연승이 초기화됩니다!", "今離脱するとハート1つと\n{0}連勝が失われます！", "现在退出将会损失 1 颗爱心\n并重置你的 {0} 连胜！");
            AddMissingTerm("ui.quit_heart.body_restart", "If you restart now, you will lose 1 Heart!", "Nếu chơi lại bây giờ, bạn sẽ mất 1 Tim!", "지금 다시 시작하면 하트 1개를 잃습니다!", "今やり直すとハートを1つ失います！", "现在重新开始将会损失 1 颗爱心！");
            AddMissingTerm("ui.quit_heart.body_restart_streak", "If you restart now, you will lose 1 Heart\nand reset your {0} Win Streak!", "Nếu chơi lại bây giờ, bạn sẽ mất 1 Tim\nvà mất chuỗi {0} trận thắng!", "지금 다시 시작하면 하트 1개와\n{0}연승이 초기화됩니다!", "今やり直すとハート1つと\n{0}連勝が失われます！", "现在重新开始将会损失 1 颗爱心\n并重置你的 {0} 连胜！");
            AddMissingTerm("ui.quit_heart.stay_btn", "KEEP PLAYING", "CHƠI TIẾP", "계속하기", "続ける", "继续游戏");
            AddMissingTerm("ui.quit_heart.leave_btn", "LEAVE", "THOÁT", "나가기", "離脱", "退出");
            AddMissingTerm("ui.quit_heart.restart_btn", "RESTART", "CHƠI LẠI", "재시작", "やり直す", "重玩");

            // Challenge & Leaderboard
            AddMissingTerm("ui.map.stage_cleared_fmt", "Stage {0} cleared ({1} ★) — cannot replay!", "Ải {0} đã xong ({1} ★) — không thể chơi lại!", "스테이지 {0} 완료({1} ★) — 다시 플레이 불가!", "ステージ{0}クリア済({1} ★) — 再挑戦不可！", "第 {0} 关已通关({1} ★) — 无法重复挑战！");
            AddMissingTerm("ui.map.season_all_cleared_fmt", "All Challenge stages cleared! New season in {0}", "Đã xong hết Thử Thách tuần này! Mùa mới sau {0}", "모든 도전 완료! 다음 시즌까지 {0}", "今週のチャレンジ完了！次シーズンまで {0}", "本周挑战已全部通关！新赛季倒计时 {0}");
            AddMissingTerm("ui.hud.challenge_stage_fmt", "CHALLENGE {0}", "THỬ THÁCH {0}", "도전 {0}", "チャレンジ {0}", "挑战 {0}");
            AddMissingTerm("ui.league.tier_bronze", "BRONZE", "ĐỒNG", "브론즈", "ブロンズ", "青铜");
            AddMissingTerm("ui.league.tier_bronze_short", "Bronze", "Đồng", "브론즈", "ブロンズ", "青铜");
            AddMissingTerm("ui.league.tier_silver", "SILVER", "BẠC", "실버", "シルバー", "白银");
            AddMissingTerm("ui.league.tier_silver_short", "Silver", "Bạc", "실버", "シルバー", "白银");
            AddMissingTerm("ui.league.tier_gold", "GOLD", "VÀNG", "골드", "ゴールド", "黄金");
            AddMissingTerm("ui.league.tier_gold_short", "Gold", "Vàng", "골드", "ゴールド", "黄金");
            AddMissingTerm("ui.league.tier_diamond", "DIAMOND", "KIM CƯƠNG", "다이아", "ダイヤ", "钻石");
            AddMissingTerm("ui.league.tier_diamond_short", "Diamond", "Kim Cương", "다이아", "ダイヤ", "钻石");
            AddMissingTerm("ui.league.tier_legend", "LEGEND", "HUYỀN THOẠI", "전설", "レジェンド", "传奇");
            AddMissingTerm("ui.league.tier_legend_short", "Legend", "Huyền Thoại", "전설", "レジェンド", "传奇");
            AddMissingTerm("ui.league.tier_progress_fmt", "NEXT: {0} ({1}/{2} ★)", "TIẾP: {0} ({1}/{2} ★)", "다음: {0} ({1}/{2} ★)", "次: {0} ({1}/{2} ★)", "下一段位: {0} ({1}/{2} ★)");
            AddMissingTerm("ui.league.season_reward_claimed_fmt", "Season {0} Reward (Rank #{1}): +{2} Gems!", "Thưởng Mùa {0} (Hạng #{1}): +{2} Ngọc!", "시즌 {0} 보상 (순위 #{1}): +{2} 보석!", "シーズン{0}報酬 (順位 #{1}): +{2} ジェム！", "第 {0} 赛季奖励 (第 {1} 名): +{2} 宝石！");
            AddMissingTerm("ui.league.global_reward_claimed_fmt", "Global {0} Reward (Rank #{1}): +{2} Gems!", "Thưởng Global {0} (Hạng #{1}): +{2} Gem!", "글로벌 {0} 보상 (#{1}위): +{2} 젬!", "グローバル {0} 報酬 ({1}位): +{2} ジェム!", "全球榜 {0} 奖励 (第{1}名): +{2} 宝石！");
            AddMissingTerm("ui.league.to_rank_fmt", "to #{0}", "lên #{0}", "#{0}위까지", "#{0}位まで", "距第 {0} 名");
            AddMissingTerm("ui.league.rank_leader", "TOP #1", "HẠNG #1", "1위", "1位", "第 1 名");

            SetAllLanguages("ui.league.info_global",
                "Monthly Challenge stars (1 ★ = 1 pt). Resets 1st monthly!",
                "Tính sao Thử Thách tháng (1 ★ = 1 điểm). Reset ngày 1!",
                "월간 도전 별 집계 (1 ★ = 1점). 매월 1일 초기화!",
                "月間チャレンジの星を集計（1★ = 1pt）。毎月1日リセット！",
                "统计本月挑战星数（1 ★ = 1分），每月1日重置！",
                "統計本月挑戰星數（1 ★ = 1分），每月1日重置！");
            SetAllLanguages("ui.league.info_league",
                "Weekly Challenge stars (1 ★ = 1 pt). Top ranks win Gems!",
                "Tính sao Thử Thách tuần (1 ★ = 1 điểm). Top cao nhận Ngọc!",
                "주간 도전 별 집계 (1 ★ = 1점). 상위권 보석 보상!",
                "週間チャレンジの星を集計（1★ = 1pt）。上位にジェム報酬！",
                "统计本周挑战星数（1 ★ = 1分），高排名赢宝石！",
                "統計本週挑戰星數（1 ★ = 1分），高排名贏寶石！");
            SetAllLanguages("ui.map.level_cleared",
                "Complete this chapter to replay!",
                "Hoàn thành chương để có thể chơi lại!",
                "이 챕터를 완료하면 다시 플레이할 수 있어요!",
                "この章をクリアすると再挑戦できます！",
                "通关本章节后即可重玩！",
                "通關本章節後即可重玩！");

            SetAllLanguages("ui.profile.setup_title",
                "CREATE PROFILE",
                "ĐẶT TÊN NGƯỜI CHƠI",
                "프로필 설정",
                "プロフィール作成",
                "创建角色名",
                "建立角色名");
            SetAllLanguages("ui.profile.name_too_short",
                "Name must be at least 2 characters!",
                "Tên phải có ít nhất 2 ký tự!",
                "이름은 최소 2자 이상이어야 합니다!",
                "名前は2文字以上入力してください！",
                "名称至少需要 2 个字符！",
                "名稱至少需要 2 個字元！");
            SetAllLanguages("ui.profile.name_too_long",
                "Name can be at most {0} characters!",
                "Tên tối đa {0} ký tự!",
                "이름은 최대 {0}자까지 가능합니다!",
                "名前は最大{0}文字までです！",
                "名称最多 {0} 个字符！",
                "名稱最多 {0} 個字元！");
            SetAllLanguages("ui.profile.name_invalid",
                "Invalid name! Only letters, numbers, spaces, and _ - . are allowed.",
                "Tên không hợp lệ! Chỉ dùng chữ, số, khoảng trắng và _ - .",
                "사용할 수 없는 이름입니다! 문자, 숫자, 공백, _ - . 만 허용됩니다.",
                "無効な名前です！文字・数字・スペース・_ - . のみ使用できます。",
                "名称无效！仅支持字母、数字、汉字、空格及 _ - .",
                "名稱無效！僅支援字母、數字、漢字、空格及 _ - .");
            SetAllLanguages("ui.profile.name_required_toast",
                "Please enter and save your name first!",
                "Hãy nhập và lưu tên người chơi trước!",
                "먼저 이름을 입력하고 저장해 주세요!",
                "先に名前を入力して保存してください！",
                "请先输入并保存您的名称！",
                "請先輸入並儲存您的名稱！");

            SetAllLanguages("ui.tab.koidex", "Collection", "Bộ sưu tập", "컬렉션", "コレクション", "收藏", "收藏");
            SetAllLanguages("ui.ftue.name.koidex", "Collection", "Bộ sưu tập", "컬렉션", "コレクション", "收藏", "收藏");
            SetAllLanguages("ui.feed.toast_bless_first",
                "Bless a Koi (3/3) in Collection first!",
                "Hãy Chúc Phúc một cá Koi (3/3) trong Bộ sưu tập trước!",
                "먼저 컬렉션에서 코이를 3/3 축복하세요!",
                "先にコレクションで3/3祝福してください！",
                "请先在收藏中将一条锦鲤祝福至 3/3！",
                "請先在收藏中將一條錦鯉祝福至 3/3！");
            SetAllLanguages("ui.feed.toast_summon_first",
                "Summon a Koi in Collection to feed!",
                "Hãy triệu hồi cá Koi từ Bộ sưu tập để cho ăn!",
                "먹이를 주려면 컬렉션에서 코이를 소환하세요!",
                "エサをあげるにはコレクションからコイを召喚してね！",
                "请先在收藏中召唤锦鲤入池！");
            SetAllLanguages("ui.sanctuary.toast_summon_before_feed",
                "Summon this Koi first to feed!",
                "Hãy triệu hồi cá Koi này trước khi cho ăn!",
                "먹이를 주려면 먼저 이 코이를 소환하세요!",
                "エサをあげるには先にこのコイを召喚してください！",
                "请先召唤这条锦鲤再喂食！");

            SetAllLanguages("ui.challenge.evt_reverse", "REVERSE GATE", "NGHỊCH LƯU", "역류 관문", "逆流の門", "逆流龙门");
            SetAllLanguages("ui.challenge.evt_frost", "FROST CURRENT", "HÀN BĂNG", "빙결 한류", "寒氷流", "寒冰流");
            SetAllLanguages("ui.challenge.evt_whirlpool", "LANE SEAL", "PHONG ẤN", "레인 봉인", "レーン封印", "泳道封印");
            SetAllLanguages("ui.challenge.evt_storm", "WIND STORM", "MẮT BÃO", "태풍의 눈", "嵐の目", "风暴之眼");

            SetAllLanguages("tut.challenge.evt_reverse",
                "Dragon Gate reversed! Swipe the pond in the opposite direction to break the seal and boost speed!",
                "Cổng Rồng đảo chiều! Vuốt mặt hồ ngược chiều bơi để phá phong ấn và tăng tốc!",
                "용문이 역류했습니다! 연못을 반대 방향으로 스와이프해 봉인을 깨고 속도를 높이세요!",
                "龍門が逆流しています！水面を逆向きにスワイプして封印を破り、加速しましょう！",
                "龙门逆流了！反向滑动水面打破封印并加速！");
            SetAllLanguages("tut.challenge.evt_frost",
                "The pond is frozen! Swipe 360° around the water to shatter the ice!",
                "Hồ đã đóng băng! Vuốt vòng quanh mặt nước 360° để đập tan băng!",
                "연못이 얼어붙었습니다! 수면을 360° 둥글게 스와이프해 얼음을 깨뜨리세요!",
                "池が凍りつきました！水面を360°ぐるっとスワイプして氷を砕きましょう！",
                "池塘结冰了！围绕水面滑动360°击碎冰层！");
            SetAllLanguages("tut.challenge.evt_whirlpool",
                "A lane is sealed by a whirlpool! Tap the whirlpool 3 times to break it!",
                "Làn cá bị xoáy nước phong ấn! Chạm 3 lần vào xoáy nước để phá vỡ!",
                "소용돌이가 레인을 봉인했습니다! 소용돌이를 3번 터치해 깨뜨리세요!",
                "渦巻きがレーンを封印しました！渦巻きを3回タップして破壊しましょう！",
                "泳道被漩涡封印了！点击漩涡3次即可击破！");
            SetAllLanguages("tut.challenge.evt_storm",
                "Wind Storm slows fish way down! Swipe 3 times along the arrow to speed up and earn +2 Dragon Pearls!",
                "Mắt Bão làm cá bơi rất chậm! Vuốt 3 lần theo chiều mũi tên để tăng tốc và nhận +2 Ngọc Rồng!",
                "태풍의 눈이 물고기를 매우 느리게 만듭니다! 화살표 방향으로 3번 스와이프해 속도를 높이고 용주 +2개를 받으세요!",
                "嵐の目で魚がとても遅くなります！矢印の向きに3回スワイプして加速し、龍珠+2を獲得しましょう！",
                "风暴之眼使锦鲤变得很慢！沿箭头方向滑动3次即可加速并获得+2龙珠！");

            SetAllLanguages("Cá cùng màu với nhiệm vụ sẽ tự bơi vào cổng Rồng.",
                "Fish matching the task will automatically swim into the Dragon Gate.",
                "Cá cùng màu với nhiệm vụ sẽ tự bơi vào cổng Rồng.",
                "과제와 같은 색의 물고기는 자동으로 용문으로 헤엄쳐 들어갑니다.",
                "任務と同じ色の魚は自動的に龍門をくぐっていきます。",
                "与任务同色的锦鲤会自动游入龙门。");
            SetAllLanguages("Fish matching the task will swim through the Dragon Gate.",
                "Fish matching the task will automatically swim into the Dragon Gate.",
                "Cá cùng màu với nhiệm vụ sẽ tự bơi vào cổng Rồng.",
                "과제와 같은 색의 물고기는 자동으로 용문으로 헤엄쳐 들어갑니다.",
                "任務と同じ色の魚は自動的に龍門をくぐっていきます。",
                "与任务同色的锦鲤会自动游入龙门。");

            SetAllLanguages("Cá trong mây sẽ lộ màu khi lên đầu hàng.",
                "Fish hidden in clouds reveal their color at the front.",
                "Cá trong mây sẽ lộ màu khi lên đầu hàng.",
                "구름 속 물고기는 줄의 맨 앞에 오면 색깔이 드러납니다.",
                "雲に隠れた魚は先頭に来ると色が現れます。",
                "云雾中的锦鲤游到最前排时会显露颜色。");
            SetAllLanguages("Fish hidden in mist reveal their color at the front.",
                "Fish hidden in clouds reveal their color at the front.",
                "Cá trong mây sẽ lộ màu khi lên đầu hàng.",
                "구름 속 물고기는 줄의 맨 앞에 오면 색깔이 드러납니다.",
                "雲に隠れた魚は先頭に来ると色が現れます。",
                "云雾中的锦鲤游到最前排时会显露颜色。");

            SetAllLanguages("Hang nước ngầm: mỗi khi con cá phía trước rời đi, hang sẽ đẩy ra một con mới cho đến khi hết.",
                "Underground cave: spawns a new fish each time the fish in front leaves, until empty.",
                "Hang nước ngầm: mỗi khi con cá phía trước rời đi, hang sẽ đẩy ra một con mới cho đến khi hết.",
                "지하 수로 동굴: 앞의 물고기가 떠날 때마다 빌 때까지 새 물고기를 내보냅니다.",
                "地下水洞：前の魚が離れるたび、空になるまで新しい魚を送り出します。",
                "地下暗洞：每当前面的鱼离开，洞口就会送出一条新鱼，直到清空为止。");
            SetAllLanguages("Underground cave: spawns a new fish each time one leaves until empty.",
                "Underground cave: spawns a new fish each time the fish in front leaves, until empty.",
                "Hang nước ngầm: mỗi khi con cá phía trước rời đi, hang sẽ đẩy ra một con mới cho đến khi hết.",
                "지하 수로 동굴: 앞의 물고기가 떠날 때마다 빌 때까지 새 물고기를 내보냅니다.",
                "地下水洞：前の魚が離れるたび、空になるまで新しい魚を送り出します。",
                "地下暗洞：每当前面的鱼离开，洞口就会送出一条新鱼，直到清空为止。");

            RegisterExtendedUiTerms((k, en, vi, ko, ja, zh) => AddMissingTerm(k, en, vi, ko, ja, zh));
        }

        private void RegisterExtendedUiTerms(Action<string, string, string, string, string, string> add)
        {
            // --- Shared Cosmetic / Tab Labels ---
            add("ui.cosmetic.equipped", "EQUIPPED", "ĐANG DÙNG", "장착 중", "装備中", "已装备");
            add("ui.cosmetic.equip", "EQUIP", "TRANG BỊ", "장착", "装備", "装备");
            add("ui.cosmetic.owned", "OWNED", "ĐÃ SỞ HỮU", "보유 중", "所持済", "已拥有");
            add("ui.cosmetic.used", "USED", "ĐANG DÙNG", "사용 중", "使用中", "使用中");
            add("ui.cosmetic.trial", "TRIAL", "DÙNG THỬ", "체험 중", "体験中", "试用中");
            add("ui.cosmetic.in_shop", "IN SHOP", "BÁN Ở CHỢ", "상점 판매", "ショップ", "商店出售");
            add("ui.cosmetic.missed", "Missed", "Đã lỡ", "놓침", "終了", "已错过");
            add("ui.cosmetic.active_chapter_fmt", "ACTIVE CHAPTER {0}", "ĐANG DÙNG CHƯƠNG {0}", "챕터 {0} 적용 중", "第{0}章 適用中", "第{0}章生效中");
            add("ui.cosmetic.use_chapter_fmt", "USE CHAPTER {0}", "DÙNG CHƯƠNG {0}", "챕터 {0} 사용", "第{0}章 を使う", "使用第{0}章");
            add("ui.cosmetic.active_ch_short_fmt", "ACTIVE CH. {0}", "DÙNG CH.{0}", "CH.{0} 적용", "第{0}章 適用", "第{0}章中");
            add("ui.cosmetic.use_ch_short_fmt", "USE CH. {0}", "DÙNG CH.{0}", "CH.{0} 사용", "第{0}章 使用", "用第{0}章");
            add("ui.cosmetic.unlocks_lv_fmt", "UNLOCKS LV. {0}", "MỞ Ở MÀN {0}", "Lv.{0} 해금", "Lv.{0}で解放", "第{0}关解锁");
            add("ui.cosmetic.or_price_fmt", "or {0}", "hoặc {0}", "또는 {0}", "または {0}", "或 {0}");
            add("ui.cosmetic.scope_home", "Home", "Trang chủ", "홈", "ホーム", "主页");
            add("ui.cosmetic.scope_map", "Map", "Bản đồ", "맵", "マップ", "地图");
            add("ui.cosmetic.scope_gameplay", "Gameplay", "Trong màn", "플레이", "プレイ", "关卡内");
            add("ui.cosmetic.unlocked_fmt", "Unlocked {0}!", "Đã mở khóa {0}!", "{0} 해금 완료!", "{0}を解放しました！", "已解锁 {0}！");
            add("ui.cosmetic.unlocked_bundle_fmt", "Unlocked {0} Bundle!", "Đã mở gói {0}!", "{0} 번들 해금!", "{0}バンドルを解放！", "已解锁 {0} 礼包！");
            add("ui.cosmetic.equipped_fmt", "Equipped {0}!", "Đã trang bị {0}!", "{0} 장착 완료!", "{0}を装備しました！", "已装备 {0}！");

            // --- Theme Names & Descriptions ---
            add("ui.theme.full.default", "Classic Zen", "Thiền Cổ Điển", "클래식 젠", "クラシック禅", "经典禅意");
            add("ui.theme.full.halloween", "Halloween Harvest", "Đêm Hội Halloween", "할로윈 수확제", "ハロウィン収穫祭", "万圣节丰收夜");
            add("ui.theme.full.christmas", "Christmas Frost", "Giáng Sinh Băng Tuyết", "크리스마스 프로스트", "クリスマスフロスト", "圣诞冰雪季");
            add("ui.theme.full.tet", "Lunar New Year", "Tết Nguyên Đán", "설날 축제", "旧正月のお祝い", "新春佳节");
            add("ui.theme.short.default", "Classic Zen", "Thiền Cổ Điển", "클래식 젠", "クラシック禅", "经典禅意");
            add("ui.theme.short.halloween", "Halloween", "Halloween", "할로윈", "ハロウィン", "万圣节");
            add("ui.theme.short.christmas", "Christmas", "Giáng Sinh", "크리스마스", "クリスマス", "圣诞节");
            add("ui.theme.short.tet", "Lunar New Year", "Tết Nguyên Đán", "설날", "旧正月", "新春佳节");
            add("ui.theme.desc.default", "Peaceful stone pond & cherry blossoms", "Hồ đá yên bình & hoa anh đào rơi", "평화로운 돌 연못과 벚꽃", "穏やかな石の池と桜の花びら", "宁静石池与漫天樱花");
            add("ui.theme.desc.halloween", "Spooky pond, lanterns & mist", "Hồ ma mị, đèn bí ngô & sương đêm", "으스스한 연못, 등불과 안개", "幻想的な池、ランタンと霧", "幽秘池塘、南瓜灯与夜雾");
            add("ui.theme.desc.christmas", "Snowy pines, frost & glacier pond", "Rừng thông tuyết, sương giá & hồ băng", "눈 덮인 소나무, 서리와 빙하 연못", "雪の松林、霜と氷河の池", "雪松、寒霜与冰川之池");
            add("ui.theme.desc.tet", "Blossoms, lanterns & golden pond", "Hoa đào, đèn lồng & hồ nước ánh kim", "꽃잎, 등불과 황금 연못", "花々、提灯と黄金の池", "繁花、灯笼与金色锦池");

            // --- Chapter Clear Offer Popup ---
            add("ui.chapter_clear.title_fmt", "CHAPTER {0} CLEAR!", "HOÀN THÀNH CHƯƠNG {0}!", "챕터 {0} 클리어!", "チャプター{0} クリア！", "第 {0} 章通关！");
            add("ui.chapter_clear.keep_forever", "Keep Forever!", "Sở hữu vĩnh viễn!", "영구 소장!", "永久所持！", "永久拥有！");
            add("ui.chapter_clear.subtitle_ch3", "Cloud Summit (Lv.45) - Keep Forever!", "Đỉnh Mây (Màn 45) - Sở hữu vĩnh viễn!", "구름 정상 (Lv.45) - 영구 소장!", "雲の頂 (Lv.45) - 永久所持！", "云巅仙境 (Lv.45) - 永久拥有！");
            add("ui.chapter_clear.subtitle_ch4", "Golden Gate (Lv.60) - Keep Forever!", "Cổng Hoàng Kim (Màn 60) - Sở hữu vĩnh viễn!", "황금 관문 (Lv.60) - 영구 소장!", "黄金の門 (Lv.60) - 永久所持！", "黄金龙门 (Lv.60) - 永久拥有！");
            add("ui.chapter_clear.offer_24h", "24H OFFER", "ƯU ĐÃI 24H", "24시간 한정", "24時間限定", "24小时特惠");
            add("ui.chapter_clear.tier_basic", "BASIC", "CƠ BẢN", "베이직", "ベーシック", "基础版");
            add("ui.chapter_clear.tier_bundle", "BUNDLE", "TRỌN GÓI", "번들", "バンドル", "超值礼包");
            add("ui.chapter_clear.perk_theme_fx", "Theme Effect", "Hiệu ứng giao diện", "테마 이펙트", "テーマエフェクト", "主题特效");
            add("ui.chapter_clear.perk_permanent", "Permanent Unlock", "Mở khóa vĩnh viễn", "영구 해금", "永久解放", "永久解锁");
            add("ui.chapter_clear.perk_all_modes", "All Game Modes", "Mọi chế độ chơi", "모든 게임 모드", "全モード対応", "全模式通用");
            add("ui.chapter_clear.boosters_fmt", "×{0} Boosters", "×{0} Bổ trợ", "부스터 ×{0}", "ブースター ×{0}", "×{0} 道具");
            add("ui.chapter_clear.or_gems_fmt", "or {0} Gems", "hoặc {0} Ngọc", "또는 {0} 보석", "または {0} ジェム", "或 {0} 宝石");
            add("ui.chapter_clear.save_pct_fmt", "SAVE {0}%", "TIẾT KIỆM {0}%", "{0}% 할인", "{0}% OFF", "立省 {0}%");
            add("ui.chapter_clear.footer_fmt",
                "Later in Shop: Theme {0} ({1} Gems)\nSound Pack 24h Only",
                "Sau này ở Cửa hàng: Giao diện {0} ({1} Ngọc)\nGói âm thanh chỉ bán trong 24h",
                "추후 상점가: 테마 {0} ({1} 보석)\n사운드 팩은 24시간 한정",
                "後日ショップ価格: テーマ {0} ({1} ジェム)\nサウンドパックは24時間限定",
                "后续商店价：主题 {0}（{1} 宝石）\n音效包仅限24小时");

            // --- Theme Unlocked Popup ---
            add("ui.theme_unlock.title", "THEME UNLOCKED!", "MỞ KHÓA GIAO DIỆN!", "테마 해금!", "テーマ解放！", "解锁新主题！");
            add("ui.theme_unlock.permanent", "PERMANENT", "VĨNH VIỄN", "영구 소장", "永久所持", "永久拥有");
            add("ui.theme_unlock.go_collection", "<u>Go to COLLECTION</u>", "<u>Đến BỘ SƯU TẬP</u>", "<u>컬렉션으로 이동</u>", "<u>コレクションへ</u>", "<u>前往收藏馆</u>");
            add("ui.theme_unlock.applied_toast", "Theme applied: {0}!", "Đã áp dụng giao diện: {0}!", "테마 적용됨: {0}!", "テーマを適用: {0}！", "已应用主题：{0}！");

            // --- Chapter Roadmap Popup ---
            add("ui.roadmap.title", "CHAPTER JOURNEY", "HÀNH TRÌNH CHƯƠNG", "챕터 여정", "チャプターの旅", "章节旅程");
            add("ui.roadmap.chapters_fmt", "{0} / {1} Chapters", "{0} / {1} Chương", "{0} / {1} 챕터", "{0} / {1} チャプター", "{0} / {1} 章节");
            add("ui.roadmap.now", "NOW", "HIỆN TẠI", "진행 중", "現在", "当前");
            add("ui.roadmap.lv_range_fmt", "Lv. {0}–{1}", "Màn {0}–{1}", "Lv. {0}–{1}", "Lv. {0}–{1}", "第{0}–{1}关");
            add("ui.roadmap.play", "Play", "Chơi", "플레이", "プレイ", "开始");
            add("ui.roadmap.view", "View", "Xem", "보기", "見る", "查看");
            add("ui.roadmap.reward_theme_fmt", "{0} Theme", "Giao diện {0}", "{0} 테마", "{0} テーマ", "{0}主题");
            add("ui.roadmap.locked_toast_fmt", "Reach Lv. {0} to unlock {1}!", "Đạt Màn {0} để mở khóa {1}!", "Lv.{0} 달성 시 {1} 해금!", "Lv.{0}到達で{1}を解放！", "达到第{0}关解锁{1}！");
            add("ui.roadmap.soon", "SOON", "SẮP MỞ", "곧 공개", "近日公開", "敬请期待");
            add("ui.roadmap.teaser_title", "New Chapter Coming Soon", "Chương mới sắp ra mắt", "새 챕터 출시 예정", "新チャプター近日公開", "新章节敬请期待");
            add("ui.roadmap.chapter_stars_fmt", "{0} Stars", "{0} Sao", "{0}별", "{0}スター", "{0} 颗星");

            // --- Daily Task, Settings, Difficulty Legend & Edit Profile Frame/Tab Extensions ---
            add("ui.daily.streak_chest_info_fmt",
                "Reach {0} Win Streak\n+{1} Gems",
                "Đạt chuỗi {0} thắng\n+{1} Ngọc",
                "{0}연승 달성 시\n+{1} 보석",
                "{0}連勝達成で\n+{1} ジェム",
                "达成 {0} 连胜\n+{1} 宝石");
            add("ui.difficulty.normal_short", "Normal", "Thường", "보통", "ノーマル", "普通");
            add("ui.settings.support_id_fmt",
                "Support ID: {0}  -  {1}",
                "Mã hỗ trợ: {0}  -  {1}",
                "지원 ID: {0}  -  {1}",
                "サポートID: {0}  -  {1}",
                "客服 ID：{0}  -  {1}");
            add("ui.profile.tab_avatars", "AVATARS", "ẢNH ĐẠI DIỆN", "아바타", "アバター", "头像");
            add("ui.profile.tab_frames", "FRAMES", "KHUNG VIỀN", "프레임", "フレーム", "头像框");
            add("ui.profile.choose_frame", "CHOOSE FRAME", "CHỌN KHUNG VIỀN", "프레임 선택", "フレーム選択", "选择头像框");
            add("ui.profile.chapter_lock_fmt", "CH.{0}", "CHƯƠNG {0}", "챕터 {0}", "第{0}章", "第{0}章");
            add("ui.profile.frame_confirm_question_fmt",
                "Do you want to unlock {0}\nfor {1} Gems?",
                "Bạn muốn mở khóa khung {0}\nvới {1} Ngọc?",
                "{1} 보석으로 {0} 프레임을\n잠금 해제할까요?",
                "{1}ジェムで{0}フレームを\n解放しますか？",
                "花费 {1} 宝石解锁\n{0} 头像框吗？");
            add("ui.profile.frame_unlocked_toast",
                "Unlocked {0}!",
                "Đã mở khóa khung {0}!",
                "{0} 프레임 잠금 해제!",
                "{0}を解放しました！",
                "已解锁 {0}！");
            add("ui.profile.need_gems_frame_toast",
                "Need {0} Gems for {1}!",
                "Cần {0} Ngọc để mở {1}!",
                "{1} 해금에 {0} 보석 필요!",
                "{1}の解放に{0}ジェム必要！",
                "需要 {0} 宝石才能解锁 {1}！");
            add("ui.profile.reach_lv_unlock_toast",
                "Reach Lv.{0} to unlock!",
                "Đạt Màn {0} để mở khóa!",
                "Lv.{0} 달성 시 잠금 해제!",
                "Lv.{0}到達で解放！",
                "达到第 {0} 关解锁！");
            add("ui.profile.unlock_chapter_toast",
                "Unlock Chapter {0}!",
                "Mở khóa Chương {0} để nhận!",
                "챕터 {0} 해금 시 획득!",
                "チャプター{0}解放で獲得！",
                "解锁第 {0} 章即可获得！");
            add("ui.profile.frame.0", "Classic Gold", "Vàng Cổ Điển", "클래식 골드", "クラシックゴールド", "经典流金");
            add("ui.profile.frame.1", "Jade Lotus", "Sen Ngọc Bích", "비취 연꽃", "翡翠の蓮", "碧玉青莲");
            add("ui.profile.frame.2", "Sakura Breeze", "Gió Anh Đào", "벚꽃 바람", "桜のそよ風", "樱花微风");
            add("ui.profile.frame.3", "Azure Wave", "Sóng Xanh Biếc", "푸른 물결", "蒼の波紋", "碧海潮生");
            add("ui.profile.frame.4", "Spooky Harvest", "Mùa Halloween", "할로윈 수확", "ハロウィン収穫", "万圣夜魅");
            add("ui.profile.frame.5", "Winter Frost", "Băng Tuyết", "겨울 서리", "冬の霜", "冬日凝霜");
            add("ui.profile.frame.6", "Lunar Fortune", "Phúc Lộc Tết", "설날 행운", "新春招福", "新春鸿运");
            add("ui.profile.frame.7", "Dragon Sovereign", "Long Vương", "드래곤 군주", "龍帝の威光", "真龙御玺");

            // --- Shop Sub-tabs, Food, Theme, SFX Shop ---
            add("ui.shop.tab_market", "Market", "Cửa hàng", "마켓", "ショップ", "商城");
            add("ui.shop.tab_food", "Food", "Thức ăn", "먹이", "エサ", "鱼食");
            add("ui.shop.tab_theme", "Theme", "Giao diện", "테마", "テーマ", "主题");
            add("ui.shop.tab_sfx", "SFX", "Âm thanh", "사운드", "サウンド", "音效");
            add("ui.food.daily_free_header", "DAILY FREE", "MIỄN PHÍ HẰNG NGÀY", "일일 무료", "毎日無料", "每日免费");
            add("ui.food.shop_header", "FOOD SHOP", "TIỆM THỨC ĂN KOI", "먹이 상점", "エサショップ", "鱼食商店");
            add("ui.food.your_bag_fmt", "YOUR BAG: {0}", "TÚI CỦA BẠN: {0}", "보유 먹이: {0}", "所持エサ: {0}", "我的鱼食：{0}");
            add("ui.food.bag_sub", "Feed Blessed (3/3) Koi for EXP", "Cho Koi Chúc Phúc (3/3) ăn để tăng EXP", "축복(3/3) 코이에게 먹여 EXP 획득", "祝福(3/3)コイに与えてEXP獲得", "投喂满祝福(3/3)锦鲤获取经验");
            add("ui.food.feed_btn", "Feed", "Cho ăn", "먹이주기", "エサやり", "喂鱼");
            add("ui.food.watch_to_claim", "Watch to claim", "Xem QC để nhận", "광고 보고 받기", "広告視聴で獲得", "看广告领取");
            add("ui.food.exp_per_feed_fmt", "+{0} EXP / feed", "+{0} EXP / lần ăn", "+{0} EXP / 회", "+{0} EXP / 回", "+{0} 经验/次");
            add("ui.food.pellets", "Koi Pellets", "Cám Cá Koi", "코이 사료", "コイの粒エサ", "锦鲤颗粒");
            add("ui.food.short.pellets", "Pellets", "Cám Koi", "사료", "粒エサ", "颗粒");
            add("ui.food.spirulina", "Spirulina", "Tảo Xoắn", "스피룰리나", "スピルリナ", "螺旋藻");
            add("ui.food.short.spirulina", "Spirulina", "Tảo Xoắn", "스피룰리나", "スピルリナ", "螺旋藻");
            add("ui.food.shrimp", "Dried Shrimp", "Tôm Khô", "건새우", "干しエビ", "干虾仁");
            add("ui.food.short.shrimp", "Shrimp", "Tôm Khô", "건새우", "干しエビ", "虾仁");
            add("ui.food.silkworm", "Silkworm", "Nhộng Tằm", "누에번데기", "カイコ", "蚕蛹");
            add("ui.food.short.silkworm", "Silkworm", "Nhộng Tằm", "누에번데기", "カイコ", "蚕蛹");
            add("ui.food.tag_common", "COMMON", "PHỔ BIẾN", "일반", "ノーマル", "普通");
            add("ui.food.bought_fmt", "Bought {0}!", "Đã mua {0}!", "{0} 구매 완료!", "{0}を購入しました！", "已购买 {0}！");
            add("ui.food.no_free_ads", "No free food ads left today!", "Hết lượt nhận thức ăn miễn phí hôm nay!", "오늘 무료 먹이 광고를 모두 사용했습니다!", "本日の無料エサ広告は終了しました！", "今日免费鱼食广告次数已用完！");
            add("ui.food.claimed_fmt", "+{0} {1}!", "+{0} {1}!", "+{0} {1}!", "+{0} {1}！", "+{0} {1}！");
            add("ui.shop_theme.header", "CHAPTER THEMES", "GIAO DIỆN CHƯƠNG", "챕터 테마", "チャプターテーマ", "章节主题");
            add("ui.shop_theme.footer_hint", "Clear Chapter 2 to 4 for -43% Bundle + Exclusive Sound", "Qua Chương 2–4 để nhận gói ưu đãi -43% + Âm thanh độc quyền", "챕터 2~4 클리어 시 43% 할인 번들 + 전용 사운드", "第2〜4章クリアで43%OFFバンドル＋限定サウンド", "通关第2~4章享43%折扣礼包＋专属音效");
            add("ui.shop_theme.iap_theme_only_fmt", "{0} - Theme Only", "{0} - Chỉ giao diện", "{0} - 테마 단독", "{0} - テーマのみ", "{0} - 仅含主题");
            add("ui.shop_theme.clear_lv_fmt", "Clear Lv. {0}", "Qua Màn {0}", "Lv.{0} 클리어", "Lv.{0}クリア", "通关第{0}关");
            add("ui.shop_sfx.daily_trial_header", "DAILY TRIAL", "DÙNG THỬ HẰNG NGÀY", "일일 체험", "毎日トライアル", "每日试用");
            add("ui.shop_sfx.packs_header", "BGM + SFX PACKS", "GÓI NHẠC & ÂM THANH", "BGM + SFX 팩", "BGM＋SFXパック", "音乐与音效包");
            add("ui.shop_sfx.footer_hint", "3 Festive Packs in Chapter Bundles", "3 Gói lễ hội độc quyền trong Gói Chương", "챕터 번들 전용 축제 팩 3종", "チャプターバンドル限定の祝祭パック3種", "章节礼包专属3款节日音效包");
            add("ui.shop_sfx.trial_sub_fmt", "Free for 1 Level - {0}/{1} Ads", "Miễn phí 1 màn - {0}/{1} QC", "1레벨 무료 - 광고 {0}/{1}", "1ステージ無料 - 広告 {0}/{1}", "免费试用1关 - 广告 {0}/{1}");
            add("ui.shop_sfx.no_trials", "No sound trials left today!", "Hết lượt dùng thử âm thanh hôm nay!", "오늘 사운드 체험 횟수를 모두 사용했습니다!", "本日のサウンド体験は終了しました！", "今日音效试用次数已用完！");
            add("ui.shop_sfx.trial_active_fmt", "Trial active: {0} (1 Level)", "Đang dùng thử: {0} (1 màn)", "체험 적용: {0} (1레벨)", "体験中: {0} (1ステージ)", "试用生效：{0}（1关）");

            // --- Collection Sub-tabs & Collection SFX ---
            add("ui.collection.header_collection", "COLLECTION", "BỘ SƯU TẬP", "컬렉션", "コレクション", "收藏馆");
            add("ui.collection.tab_koi", "Koi", "Cá Koi", "코이", "錦鯉", "锦鲤");
            add("ui.collection.tab_themes", "Themes", "Giao diện", "테마", "テーマ", "主题");
            add("ui.collection.tab_sfx", "SFX", "Âm thanh", "사운드", "サウンド", "音效");
            add("ui.col_sfx.core_header_fmt", "CORE PACKS ({0} / {1})", "GÓI CƠ BẢN ({0} / {1})", "기본 팩 ({0} / {1})", "基本パック ({0} / {1})", "基础音效包 ({0} / {1})");
            add("ui.col_sfx.excl_header_fmt", "CHAPTER EXCLUSIVE ({0} / {1})", "ĐỘC QUYỀN CHƯƠNG ({0} / {1})", "챕터 한정 ({0} / {1})", "チャプター限定 ({0} / {1})", "章节限定 ({0} / {1})");
            add("ui.col_sfx.shop_link", "Shop →", "Cửa hàng →", "상점 →", "ショップ →", "商店 →");
            add("ui.col_sfx.badge_24h", "24H BUNDLE", "GÓI 24H", "24시간 번들", "24時間限定", "24小时礼包");
            add("ui.col_sfx.footer_note", "EXCLUSIVE SFX - Never sold in Shop", "ÂM THANH ĐỘC QUYỀN - Không bán ở Cửa hàng", "전용 SFX - 상점 미판매", "限定SFX - ショップ非売品", "专属音效 - 商店永不出售");
            add("ui.col_sfx.ch_lv_fmt", "Chapter {0} - Lv.{1}", "Chương {0} - Màn {1}", "챕터 {0} - Lv.{1}", "第{0}章 - Lv.{1}", "第{0}章 - 第{1}关");

            // --- Sound Pack Tags & 18 Sound Packs ---
            add("ui.sfx.tag.hot", "HOT", "HOT", "인기", "人気", "热门");
            add("ui.sfx.tag.new", "NEW", "MỚI", "신규", "新着", "新品");
            add("ui.sfx.tag.zen", "ZEN", "THIỀN", "힐링", "禅", "禅意");
            add("ui.sfx.tag.fun", "FUN", "VUI", "유쾌", "楽しい", "趣味");
            add("ui.sfx.tag.epic", "EPIC", "HÀO HÙNG", "웅장", "壮大", "史诗");
            add("ui.sfx.tag.chill", "CHILL", "THƯ GIÃN", "칠", "チル", "舒缓");
            add("ui.sfx.tag.retro", "RETRO", "CỔ ĐIỂN", "레트로", "レトロ", "复古");
            add("ui.sfx.tag.dreamy", "DREAMY", "MỘNG MƠ", "몽환", "夢幻", "梦幻");

            var sfxPacks = new (string id,
                string enFull, string viFull, string koFull, string jaFull, string zhFull,
                string enShort, string viShort, string koShort, string jaShort, string zhShort,
                string enCol, string viCol, string koCol, string jaCol, string zhCol,
                string enSub, string viSub, string koSub, string jaSub, string zhSub)[]
            {
                ("zen_classic",
                    "Classic Zen", "Thiền Cổ Điển", "클래식 젠", "クラシック禅", "经典禅意",
                    "Classic Zen", "Thiền Cổ Điển", "클래식 젠", "クラシック禅", "经典禅意",
                    "Zen", "Thiền", "젠", "禅", "禅",
                    "Water & Guzheng", "Nước & Đàn Tranh", "물결과 고쟁", "水音と古箏", "水韵古筝"),
                ("cartoon_boing_comedy",
                    "Boing! Cartoon Comedy", "Hoạt Hình Vui Nhộn", "코믹 카툰 보잉", "カートゥーン・コメディ", "趣萌卡通喜剧",
                    "Cartoon Boing!", "Hoạt Hình Vui", "카툰 보잉!", "カートゥーン", "卡通趣音",
                    "Boing!", "Vui Nhộn", "보잉!", "コメディ", "趣音",
                    "Playful Springs", "Âm Lò Xo Tinh Nghịch", "통통 튀는 효과음", "弾むコミカル音", "欢脱弹簧音效"),
                ("cheeky_pizzicato_prank",
                    "Cheeky Tiptoe Mischief", "Rón Rén Tinh Nghịch", "장난꾸러기 피치카토", "お茶目なピチカート", "俏皮拨弦恶作剧",
                    "Mischief", "Tinh Nghịch", "장난꾸러기", "いたずら", "顽皮",
                    "Prank", "Nghịch", "장난", "おちゃめ", "顽皮",
                    "Pizzicato Caper", "Nhịp Đàn Tinh Quái", "경쾌한 현악 연주", "軽快なピチカート", "轻快拨弦乐章"),
                ("crystal_aurora",
                    "Crystal Aurora", "Cực Quang Pha Lê", "크리스탈 오로라", "クリスタル・オーロラ", "水晶极光",
                    "Crystal Aurora", "Pha Lê Cực Quang", "크리스탈 오로라", "オーロラ", "水晶极光",
                    "Aurora", "Cực Quang", "오로라", "オーロラ", "极光",
                    "Glass Harp", "Đàn Pha Lê", "유리 하프", "グラスハープ", "玻璃竖琴"),
                ("samurai_taiko_epic",
                    "Dragon Emperor Epic", "Hoàng Đế Long Trống", "용황 타이코 서사", "龍帝タイコ・エピック", "龙皇太鼓史诗",
                    "Dragon Epic", "Long Trống", "드래곤 에픽", "龍帝太鼓", "龙皇史诗",
                    "Dragon", "Hào Hùng", "드래곤", "龍太鼓", "龙鼓",
                    "Taiko War Drums", "Trống Trận Hào Hùng", "웅장한 북소리", "勇壮な和太鼓", "震撼太鼓战鼓"),
                ("funky_disco_groove",
                    "Funky Disco Bounce", "Disco Sôi Động", "펑키 디스코 바운스", "ファンキー・ディスコ", "炫酷迪斯科",
                    "Funky Disco", "Disco Sôi Động", "펑키 디스코", "ディスコ", "迪斯科",
                    "Disco", "Disco", "디스코", "ディスコ", "迪斯科",
                    "Slap Bass Groove", "Nhịp Bass Sôi Nổi", "신나는 슬랩 베이스", "軽快なベース", "动感贝斯律动"),
                ("lofi_rain_garden",
                    "Lo-Fi Rain Garden", "Vườn Mưa Lo-Fi", "로파이 빗소리 정원", "Lo-Fi 雨の庭園", "Lo-Fi 雨庭",
                    "Lo-Fi Rain", "Vườn Mưa Lo-Fi", "로파이 빗소리", "Lo-Fi 雨", "雨庭Lo-Fi",
                    "Lo-Fi", "Mưa Chill", "로파이", "Lo-Fi", "Lo-Fi",
                    "Cozy Rain & Piano", "Mưa Êm & Piano", "포근한 빗소리와 피아노", "優しい雨とピアノ", "微雨与轻柔钢琴"),
                ("lunar_festival",
                    "Lunar Lantern Festival", "Lễ Hội Đèn Lồng", "달빛 등불 축제", "月夜のランタン祭り", "花灯佳节",
                    "Lunar Lantern", "Đèn Lồng", "달빛 등불", "ランタン祭", "花灯节",
                    "Lantern", "Đèn Lồng", "등불", "提灯", "花灯",
                    "Bamboo Flute", "Sáo Trúc Lễ Hội", "대나무 피리 선율", "竹笛の音色", "悠扬竹笛声"),
                ("deep_heal_singing_bowl",
                    "Midnight Healing", "Thiền Chuông Nửa Đêm", "자정의 치유 싱잉볼", "深夜のヒーリング", "午夜钵音疗愈",
                    "Midnight Healing", "Chuông Chữa Lành", "미드나잇 힐링", "癒しの鐘", "午夜疗愈",
                    "Healing", "Chữa Lành", "힐링", "癒し", "疗愈",
                    "Singing Bowls", "Chuông Xoay Tĩnh Tâm", "싱잉볼 공명음", "シンギングボウル", "颂钵余韵"),
                ("moonlit_halloween",
                    "Moonlit Spook", "Trăng Ma Mị", "달빛 유령의 밤", "月夜のゴースト", "月夜魅影",
                    "Moonlit Spook", "Trăng Ma Mị", "달빛 유령", "月夜ホラー", "月夜魅影",
                    "Spook", "Ma Mị", "유령", "ホラー", "魅影",
                    "Celesta & Chimes", "Đàn Chuông Huyền Bí", "신비로운 첼레스타", "神秘のチェレスタ", "奇幻钢片琴"),
                ("neon_arcade_8bit",
                    "8-Bit Retro Arcade", "Arcade 8-Bit Cổ Điển", "8비트 레트로 아케이드", "8ビット・レトロ", "8位复古街机",
                    "8-Bit Arcade", "Arcade 8-Bit", "8비트 아케이드", "8ビット", "8位街机",
                    "8-Bit", "8-Bit", "8비트", "8-Bit", "8位",
                    "Retro Chiptune", "Nhạc Chiptune Cổ", "레트로 칩튠", "チップチューン", "复古电子芯片音"),
                ("sakura_musicbox_dream",
                    "Sakura Studio Piano", "Piano Anh Đào Mộng Mơ", "사쿠라 스튜디오 피아노", "桜スタジオピアノ", "樱花琴房梦境",
                    "Sakura Piano", "Piano Anh Đào", "사쿠라 피아노", "桜ピアノ", "樱花钢琴",
                    "Sakura", "Anh Đào", "사쿠라", "桜", "樱花",
                    "Anime Grand Piano", "Dương Cầm Anime", "감성 그랜드 피아노", "アニメ調ピアノ", "治愈系三角钢琴"),
                ("street_hiphop_koi",
                    "Street Koi Hip-Hop", "Hip-Hop Đường Phố", "스트리트 코이 힙합", "ストリート・ヒップホップ", "街头锦鲤嘻哈",
                    "Hip-Hop", "Hip-Hop", "힙합", "ヒップホップ", "嘻哈",
                    "Hip-Hop", "Hip-Hop", "힙합", "HIPHOP", "嘻哈",
                    "808 & Vinyl", "Nhịp 808 & Đĩa Than", "808 비트와 바이닐", "808ビート＆レコード", "808鼓点与黑胶"),
                ("tropical_kalimba_breeze",
                    "Sunny Kalimba Breeze", "Kalimba Nắng Gió", "햇살 칼림바 브리즈", "陽気なカリンバ", "晴风卡林巴",
                    "Sunny Kalimba", "Kalimba Nắng Gió", "써니 칼림바", "カリンバ", "晴风木琴",
                    "Kalimba", "Kalimba", "칼림바", "カリンバ", "卡林巴",
                    "Wooden Marimba", "Đàn Gỗ Nhiệt Đới", "따스한 우든 마림바", "温もり木琴", "清脆木琴节奏"),
                ("theme_christmas_noel",
                    "Christmas Jingle", "Giáng Sinh An Lành", "크리스마스 징글", "クリスマス・ジングル", "平安圣诞颂",
                    "Christmas Jingle", "Giáng Sinh An Lành", "크리스마스 징글", "聖夜ジングル", "圣诞欢歌",
                    "Christmas", "Giáng Sinh", "크리스마스", "聖夜", "圣诞",
                    "Sleigh bells & chimes", "Chuông xe tuần lộc & chuông ngân", "썰매 방울과 차임벨", "そりの鈴とチャイム", "雪橇铃与圣咏钟声"),
                ("theme_halloween_party",
                    "Spooky Sound Pack", "Đêm Hội Ma Quái", "으스스한 사운드 팩", "ハロウィン・スプーキー", "鬼魅狂欢音效",
                    "Halloween Spooky", "Đêm Hội Ma Quái", "할로윈 스푸키", "ハロウィン", "万圣魅音",
                    "Halloween", "Halloween", "할로윈", "ハロウィン", "万圣节",
                    "Theremin & cauldron", "Đàn ma & vạc phép", "테레민과 마법 가마솥", "テルミンと魔法の大釜", "特雷门琴与魔法坩埚"),
                ("theme_tet_xuan",
                    "Lunar Fireworks", "Tết Sum Vầy", "설날 불꽃놀이", "旧正月の花火", "新春烟火庆",
                    "Lunar Fireworks", "Tết Sum Vầy", "설날 불꽃놀이", "春節花火", "新春烟火",
                    "Lunar", "Tết", "설날", "春節", "新春",
                    "Guzheng, lion drums & fireworks", "Đàn Tranh, trống múa lân & pháo hoa", "전통 현악기, 사자춤 북과 폭죽", "伝統琴・獅子舞太鼓・花火", "古筝、醒狮锣鼓与烟花"),
                ("velvet_jazz_lounge",
                    "Velvet Midnight Jazz", "Jazz Nhung Nửa Đêm", "벨벳 미드나잇 재즈", "ベルベット・ジャズ", "丝绒午夜爵士",
                    "Velvet Jazz", "Jazz Nhung Êm", "벨벳 재즈", "ジャズ", "丝绒爵士",
                    "Jazz", "Jazz", "재즈", "ジャズ", "爵士",
                    "Lounge Vibes", "Không Gian Lounge Êm Ái", "부드러운 라운지 선율", "大人のラウンジ", "慵懒酒廊氛围"),
            };
            foreach (var sp in sfxPacks)
            {
                add($"ui.sfx.full.{sp.id}", sp.enFull, sp.viFull, sp.koFull, sp.jaFull, sp.zhFull);
                add($"ui.sfx.short.{sp.id}", sp.enShort, sp.viShort, sp.koShort, sp.jaShort, sp.zhShort);
                add($"ui.sfx.col.{sp.id}", sp.enCol, sp.viCol, sp.koCol, sp.jaCol, sp.zhCol);
                add($"ui.sfx.sub.{sp.id}", sp.enSub, sp.viSub, sp.koSub, sp.jaSub, sp.zhSub);
            }
            add("ui.sfx.exclusive_pack_short", "Exclusive Pack", "Gói Độc Quyền", "전용 팩", "限定パック", "专属包");

            // --- Home Limited Pack & Feed Mode ---
            add("ui.home.limited_pack", "LIMITED PACK", "GÓI GIỚI HẠN", "한정 패키지", "限定パック", "限时礼包");
            add("ui.feed.tab_play", "Play", "Chơi", "플레이", "プレイ", "游玩");
            add("ui.feed.tab_feed", "Feed", "Cho ăn", "먹이주기", "エサやり", "喂鱼");
            add("ui.feed.bag_title_fmt", "FEED BAG ({0})", "TÚI THỨC ĂN ({0})", "먹이 가방 ({0})", "エサ袋 ({0})", "鱼食袋 ({0})");
            add("ui.feed.tap_pond", "Tap pond to feed", "Chạm mặt hồ để thả thức ăn", "연못을 탭해 먹이 주기", "池をタップしてエサやり", "点击池塘投喂鱼食");
            add("ui.feed.bless_first_banner", "Bless Koi 3/3 first!", "Chúc Phúc Koi 3/3 trước!", "먼저 코이를 3/3 축복하세요!", "まずコイを3/3祝福しよう！", "请先将锦鲤祝福至 3/3！");
            add("ui.feed.selected", "SELECTED", "ĐANG CHỌN", "선택됨", "選択中", "已选择");
            add("ui.feed.toast_bless_first", "Bless a Koi (3/3) in Collection first!", "Hãy Chúc Phúc một cá Koi (3/3) trong Bộ sưu tập trước!", "먼저 컬렉션에서 코이를 3/3 축복하세요!", "先にコレクションで3/3祝福してください！", "请先在收藏中将一条锦鲤祝福至 3/3！");
            add("ui.feed.toast_summon_first", "Summon a Koi in Collection to feed!", "Hãy triệu hồi cá Koi từ Bộ sưu tập để cho ăn!", "먹이를 주려면 컬렉션에서 코이를 소환하세요!", "エサをあげるにはコレクションからコイを召喚してね！", "请先在收藏中召唤锦鲤入池！");
            add("ui.feed.toast_wait_eat", "Wait for Koi to eat!", "Chờ cá Koi ăn xong đã nhé!", "코이가 먹을 때까지 잠시 기다려주세요!", "コイが食べ終わるまで待ってね！", "请等锦鲤吃完再喂哦！");
            add("ui.feed.toast_empty_bag", "Food bag empty! Opening Food Shop...", "Hết thức ăn rồi! Đang mở Tiệm Thức Ăn...", "먹이가 비었어요! 먹이 상점으로 이동합니다...", "エサがありません！エサショップを開きます...", "鱼食已用完！正在打开鱼食商店...");

            // --- Koi Sanctuary EXP / Upgrade & Tiers ---
            add("ui.sanctuary.lv_max_fmt", "LV.{0} MAX", "CẤP {0} TỐI ĐA", "LV.{0} 최대", "LV.{0} MAX", "LV.{0} 满级");
            add("ui.sanctuary.awakened_spirit", "Blessed 3/3 - Awakened Spirit", "Chúc Phúc 3/3 - Linh Hồn Thức Tỉnh", "축복 3/3 - 깨어난 영혼", "祝福 3/3 - 目覚めし霊魂", "祝福 3/3 - 灵韵苏醒");
            add("ui.sanctuary.exp_maxed_fmt", "Mastery Maxed (Lv.{0})! Enjoy maximum passive Win Gems bonus.", "Đã đạt cấp tối đa (Cấp {0})! Nhận tối đa thưởng Ngọc khi thắng.", "최대 레벨(Lv.{0}) 달성! 최대 승리 보석 보너스를 누리세요.", "最大レベル(Lv.{0})到達！勝利ジェムボーナス最大発動中。", "已达满级(Lv.{0})！享受最高通关宝石加成。");
            add("ui.sanctuary.exp_ready_fmt", "EXP bar is full! Upgrade now to boost Lv.{0} aura & win Gem bonus.", "Đã đầy EXP! Nâng cấp ngay để mở hào quang Cấp {0} & tăng thưởng Ngọc.", "EXP가 가득 찼습니다! 지금 업그레이드해 Lv.{0} 오라와 보석 보너스를 높이세요.", "EXP満タン！今すぐ強化してLv.{0}オーラとジェム報酬を強化しよう。", "经验已满！立即升级解锁 Lv.{0} 光环与更高宝石加成。");
            add("ui.sanctuary.exp_feed_fmt", "Feed in Home pond to fill EXP ({0}/{1}) and unlock Lv.{2}.", "Cho ăn ở hồ Trang chủ để tích EXP ({0}/{1}) và lên Cấp {2}.", "홈 연못에서 먹이를 주어 EXP({0}/{1})를 채우고 Lv.{2}를 해금하세요.", "ホームの池でエサをあげてEXP({0}/{1})を貯め、Lv.{2}を解放しよう。", "在主页池塘投喂积累经验({0}/{1})，解锁 Lv.{2}。");
            add("ui.sanctuary.max_lv_header_fmt", "MAX LEVEL (LV.{0})", "CẤP TỐI ĐA (CẤP {0})", "최대 레벨 (LV.{0})", "最大レベル (LV.{0})", "满级 (LV.{0})");
            add("ui.sanctuary.upgrade_header_fmt", "UPGRADE BONUS (LV.{0} → LV.{1})", "THƯỞNG NÂNG CẤP (CẤP {0} → {1})", "업그레이드 보너스 (LV.{0} → LV.{1})", "強化ボーナス (LV.{0} → LV.{1})", "升级加成 (LV.{0} → LV.{1})");
            add("ui.sanctuary.aura_max_fmt", "Lv.{0} MAX", "Cấp {0} TỐI ĐA", "Lv.{0} 최대", "Lv.{0} MAX", "Lv.{0} 满级");
            add("ui.sanctuary.aura_lv_fmt", "Lv.{0} Aura", "Hào quang Cấp {0}", "Lv.{0} 오라", "Lv.{0} オーラ", "Lv.{0} 光环");
            add("ui.sanctuary.visual_glow", "Visual Glow", "Hiệu ứng hào quang", "빛나는 효과", "光の演出", "光效外观");
            add("ui.sanctuary.bonus_delta_fmt", "+{0}% → +{1}% Gems", "+{0}% → +{1}% Ngọc", "+{0}% → +{1}% 보석", "+{0}% → +{1}% ジェム", "+{0}% → +{1}% 宝石");
            add("ui.sanctuary.upgrade_upper", "UPGRADE", "NÂNG CẤP", "업그레이드", "強化", "升级");
            add("ui.sanctuary.max_level_upper", "MAX LEVEL", "CẤP TỐI ĐA", "최대 레벨", "最大レベル", "已满级");
            add("ui.sanctuary.maxed_upper", "MAXED", "TỐI ĐA", "최대", "MAX", "满级");
            add("ui.sanctuary.feed_upper", "FEED", "CHO ĂN", "먹이주기", "エサやり", "喂食");
            add("ui.sanctuary.toast_summon_before_feed",
                "Summon this Koi first to feed!",
                "Hãy triệu hồi cá Koi này trước khi cho ăn!",
                "먹이를 주려면 먼저 이 코이를 소환하세요!",
                "エサをあげるには先にこのコイを召喚してください！",
                "请先召唤这条锦鲤再喂食！");
            add("ui.sanctuary.lvup_max_fmt", "★ LV.{0} MAX! ★", "★ CẤP {0} TỐI ĐA! ★", "★ LV.{0} 최대! ★", "★ LV.{0} MAX！ ★", "★ LV.{0} 满级！ ★");
            add("ui.sanctuary.lvup_bonus_fmt", "+{0}% GEMS ON WIN", "+{0}% NGỌC KHI THẮNG", "승리 시 보석 +{0}%", "勝利時ジェム +{0}%", "通关宝石 +{0}%");
            add("ui.koi_tier.1", "AWAKENED", "KHAI LINH", "각성", "覚醒", "觉醒");
            add("ui.koi_tier.2", "JADE SPIRIT", "NGỌC LINH", "비취 영혼", "翡翠の霊", "翡翠灵韵");
            add("ui.koi_tier.3", "IMPERIAL GOLD", "HOÀNG KIM", "황실 황금", "黄金の威光", "皇室鎏金");
            add("ui.koi_tier.4", "SOLAR PHOENIX", "PHƯỢNG HOÀNG", "태양 불사조", "太陽の不死鳥", "烈阳凤凰");
            add("ui.koi_tier.5", "CELESTIAL MAX", "THIÊN LONG", "천상의 극치", "天界の極み", "九天至尊");

            // --- HUD Booster Unlock Toast Fallback ---
            add("ui.hud.booster_unlock_lv_fmt", "Unlocks at Level {0}!", "Mở khóa ở Màn {0}!", "레벨 {0}에 해금!", "レベル{0}で解放！", "第 {0} 关解锁！");

            // --- Challenge Events HUD & Tutorials ---
            add("ui.challenge.evt_reverse", "REVERSE GATE", "NGHỊCH LƯU", "역류 관문", "逆流の門", "逆流龙门");
            add("ui.challenge.evt_frost", "FROST CURRENT", "HÀN BĂNG", "빙결 한류", "寒氷流", "寒冰流");
            add("ui.challenge.evt_whirlpool", "LANE SEAL", "PHONG ẤN", "레인 봉인", "レーン封印", "泳道封印");
            add("ui.challenge.evt_storm", "WIND STORM", "MẮT BÃO", "태풍의 눈", "嵐の目", "风暴之眼");

            add("tut.challenge.evt_reverse",
                "Dragon Gate reversed! Swipe the pond in the opposite direction to break the seal and boost speed!",
                "Cổng Rồng đảo chiều! Vuốt mặt hồ ngược chiều bơi để phá phong ấn và tăng tốc!",
                "용문이 역류했습니다! 연못을 반대 방향으로 스와이프해 봉인을 깨고 속도를 높이세요!",
                "龍門が逆流しています！水面を逆向きにスワイプして封印を破り、加速しましょう！",
                "龙门逆流了！反向滑动水面打破封印并加速！");
            add("tut.challenge.evt_frost",
                "The pond is frozen! Swipe 360° around the water to shatter the ice!",
                "Hồ đã đóng băng! Vuốt vòng quanh mặt nước 360° để đập tan băng!",
                "연못이 얼어붙었습니다! 수면을 360° 둥글게 스와이프해 얼음을 깨뜨리세요!",
                "池が凍りつきました！水面を360°ぐるっとスワイプして氷を砕きましょう！",
                "池塘结冰了！围绕水面滑动360°击碎冰层！");
            add("tut.challenge.evt_whirlpool",
                "A lane is sealed by a whirlpool! Tap the whirlpool 3 times to break it!",
                "Làn cá bị xoáy nước phong ấn! Chạm 3 lần vào xoáy nước để phá vỡ!",
                "소용돌이가 레인을 봉인했습니다! 소용돌이를 3번 터치해 깨뜨리세요!",
                "渦巻きがレーンを封印しました！渦巻きを3回タップして破壊しましょう！",
                "泳道被漩涡封印了！点击漩涡3次即可击破！");
            add("tut.challenge.evt_storm",
                "Wind Storm slows fish way down! Swipe 3 times along the arrow to speed up and earn +2 Dragon Pearls!",
                "Mắt Bão làm cá bơi rất chậm! Vuốt 3 lần theo chiều mũi tên để tăng tốc và nhận +2 Ngọc Rồng!",
                "태풍의 눈이 물고기를 매우 느리게 만듭니다! 화살표 방향으로 3번 스와이프해 속도를 높이고 용주 +2개를 받으세요!",
                "嵐の目で魚がとても遅くなります！矢印の向きに3回スワイプして加速し、龍珠+2を獲得しましょう！",
                "风暴之眼使锦鲤变得很慢！沿箭头方向滑动3次即可加速并获得+2龙珠！");
        }

        private void AddMissingTerm(string key, string enText, string viText, string koText, string jaText, string zhText, string zhTwText = null)
        {
            if (_entryLookup != null && _entryLookup.ContainsKey(key)) return;
            SetAllLanguages(key, enText, viText, koText, jaText, zhText, zhTwText);
        }

        private void SetAllLanguages(string key, string enText, string viText, string koText, string jaText, string zhText, string zhTwText = null)
        {
            SetTranslation(key, "en", enText);
            SetTranslation(key, "vi", viText);
            SetTranslation(key, "ko", koText);
            SetTranslation(key, "ja", jaText);
            SetTranslation(key, "zh", zhText);
            if (!string.IsNullOrEmpty(zhTwText)) SetTranslation(key, "zh-TW", zhTwText);
        }

#if UNITY_EDITOR
        [ContextMenu("Populate Standard Game Terms")]
        public void PopulateStandardGameTerms()
        {
            EnsureLanguage("en", "English");
            EnsureLanguage("vi", "Vietnamese");
            EnsureLanguage("ko", "Korean");
            EnsureLanguage("ja", "Japanese");
            EnsureLanguage("zh", "Chinese (CN)");
            EnsureLanguage("zh-TW", "Chinese (TW/HK)");

            // --- Settings Popup ---
            AddTerm("ui.settings.title", "SETTING", "CÀI ĐẶT", "설정", "設定", "设置");
            AddTerm("ui.settings.language", "Language", "Ngôn ngữ", "언어", "言語", "语言");
            AddTerm("ui.settings.music", "Music", "Âm nhạc", "배경음", "BGM", "音乐");
            AddTerm("ui.settings.sound", "Sound", "Âm thanh", "효과음", "効果音", "音效");
            AddTerm("ui.settings.sound_effects", "Sound Effects", "Hiệu ứng âm thanh", "효과음", "効果音", "音效");
            AddTerm("ui.settings.haptic", "Haptic", "Rung", "진동", "振動", "震动");
            AddTerm("ui.settings.vibration", "Vibration", "Rung", "진동", "振動", "震动");
            AddTerm("ui.settings.rate_us", "Rate Us", "Đánh giá", "평가하기", "評価する", "评价我们");
            AddTerm("ui.settings.support", "Support", "Hỗ trợ", "고객지원", "サポート", "客服支持");
            AddTerm("ui.settings.privacy", "Privacy", "Quyền riêng tư", "개인정보 처리방침", "プライバシー", "隐私政策");
            AddTerm("ui.settings.home", "Home", "Trang chủ", "홈으로", "ホーム", "主页");
            AddTerm("ui.settings.restart", "Restart", "Chơi lại", "다시 시작", "リスタート", "重新开始");
            AddTerm("ui.settings.resume", "RESUME", "TIẾP TỤC", "계속하기", "再開", "继续");
            AddTerm("ui.settings.close", "Close", "Đóng", "닫기", "閉じる", "关闭");
            AddTerm("ui.settings.theme", "Theme", "Giao diện", "테마", "テーマ", "主题");
            AddTerm("ui.theme.default", "Classic Zen", "Thiền Cổ Điển", "클래식 젠", "クラシック禅", "经典禅意");
            AddTerm("ui.theme.tet", "Lunar New Year", "Tết Nguyên Đán", "설날", "旧正月", "新春佳节");
            AddTerm("ui.theme.christmas", "Christmas", "Giáng Sinh", "크리스마스", "クリスマス", "圣诞节");
            AddTerm("ui.theme.halloween", "Halloween", "Halloween", "할로윈", "ハロウィン", "万圣节");
            AddTerm("ui.theme.switched", "Theme: {0}", "Giao diện: {0}", "테마: {0}", "テーマ: {0}", "主题：{0}");

            // --- Common ---
            AddTerm("ui.common.claim", "Claim", "Nhận", "받기", "受取", "领取");
            AddTerm("ui.common.claim_upper", "CLAIM", "NHẬN", "받기", "受取", "领取");
            AddTerm("ui.common.claimed", "CLAIMED", "ĐÃ NHẬN", "획득 완료", "受取済", "已领取");
            AddTerm("ui.common.go", "Go", "Đi", "이동", "移動", "前往");
            AddTerm("ui.common.free", "Free", "Miễn phí", "무료", "無料", "免费");
            AddTerm("ui.common.free_upper", "FREE", "MIỄN PHÍ", "무료", "無料", "免费");
            AddTerm("ui.common.ok", "OK", "Đồng ý", "확인", "OK", "确定");
            AddTerm("OK", "OK", "Đồng ý", "확인", "OK", "确定");
            AddTerm("ui.common.cancel", "Cancel", "Hủy", "취소", "キャンセル", "取消");
            AddTerm("ui.common.cancel_upper", "CANCEL", "HỦY", "취소", "キャンセル", "取消");
            AddTerm("ui.common.save_upper", "SAVE", "LƯU", "저장", "保存", "保存");
            AddTerm("ui.common.buy_upper", "BUY", "MUA", "구매", "購入", "购买");
            AddTerm("ui.common.locked", "LOCKED", "ĐÃ KHÓA", "잠김", "未解放", "未解锁");
            AddTerm("ui.common.active", "ACTIVE", "HIỆU LỰC", "활성", "有効", "已激活");
            AddTerm("ui.common.max", "MAX", "TỐI ĐA", "최대", "最大", "已满");
            AddTerm("ui.common.duration_dh_fmt", "{0}d {1}h", "{0}n {1}g", "{0}일 {1}시간", "{0}日 {1}時間", "{0}天{1}时");
            AddTerm("ui.common.duration_hm_fmt", "{0}h {1}m", "{0}g {1}p", "{0}시간 {1}분", "{0}時間 {1}分", "{0}时{1}分");
            AddTerm("ui.common.duration_m_fmt", "{0}m", "{0}p", "{0}분", "{0}分", "{0}分");
            AddTerm("ui.common.duration_ms_fmt", "{0}m {1}s", "{0}p {1}s", "{0}분 {1}초", "{0}分 {1}秒", "{0}分{1}秒");
            AddTerm("ui.common.lv_short", "Lv.{0}", "Cấp {0}", "Lv.{0}", "Lv.{0}", "Lv.{0}");
            AddTerm("ui.common.item", "Item", "Vật phẩm", "아이템", "アイテム", "物品");
            AddTerm("ui.common.player", "Player", "Người chơi", "플레이어", "プレイヤー", "玩家");
            AddTerm("ui.common.booster", "Booster", "Bổ trợ", "부스터", "ブースター", "道具");
            AddTerm("ui.common.congratulations", "CONGRATULATIONS!", "CHÚC MỪNG!", "축하합니다!", "おめでとう！", "恭喜！");
            AddTerm("CONGRATULATIONS!", "CONGRATULATIONS!", "CHÚC MỪNG!", "축하합니다!", "おめでとう！", "恭喜！");
            AddTerm("ui.common.coming_soon", "Coming Soon!", "Sắp ra mắt!", "커밍 순!", "近日公開！", "敬请期待！");
            AddTerm("Coming Soon!", "Coming Soon!", "Sắp ra mắt!", "커밍 순!", "近日公開！", "敬请期待！");

            // --- Loading ---
            AddTerm("ui.loading.loading", "Loading...", "Đang tải...", "로딩 중...", "読み込み中...", "加载中...");
            AddTerm("ui.loading.status_fmt", "Loading pond & dragon gate ... {0}%", "Đang tải hồ cá & cổng Rồng... {0}%", "연못과 용문 불러오는 중... {0}%", "池と龍門を読み込み中... {0}%", "正在加载池塘与龙门... {0}%");
            AddTerm("ui.loading.base", "Loading", "Đang tải", "로딩 중", "読み込み中", "加载中");

            // --- Home & Tabs ---
            AddTerm("ui.home.play", "PLAY", "CHƠI", "플레이", "プレイ", "开始");
            AddTerm("ui.home.starter", "Starter", "Tân thủ", "스타터", "スターター", "新手礼包");
            AddTerm("ui.home.pass", "Pass", "Thẻ Rồng", "패스", "パス", "通行证");
            AddTerm("ui.home.noads", "No Ads", "Bỏ QC", "광고 제거", "広告なし", "去广告");
            AddTerm("ui.home.daily", "Daily", "Hằng ngày", "일일", "デイリー", "每日");
            AddTerm("ui.home.spin", "Spin", "Vòng quay", "룰렛", "ルーレット", "转盘");
            AddTerm("ui.home.streak_count", "Streak {0}", "Chuỗi {0}", "연승 {0}", "連勝 {0}", "连胜 {0}");
            AddTerm("ui.home.lv_diff_fmt", "Lv.{0} - {1}", "Màn {0} - {1}", "Lv.{0} - {1}", "Lv.{0} - {1}", "第{0}关 - {1}");
            AddTerm("ui.home.sale_off_fmt", "-{0}% OFF", "GIẢM {0}%", "-{0}% 할인", "{0}% OFF", "省{0}%");
            AddTerm("ui.home.sale_80_off", "-75% OFF", "GIẢM 75%", "-75% 할인", "75% OFF", "省75%");
            AddTerm("ui.streak.claimed_toast", "+{0} Gems! Next chest: +{1} Gems", "+{0} Ngọc! Rương tiếp: +{1} Ngọc", "+{0} 보석! 다음 상자: +{1} 보석", "+{0} ジェム！次の宝箱: +{1} ジェム", "+{0} 宝石！下个宝箱：+{1} 宝石");
            AddTerm("ui.streak.progress_toast", "Win {0} more in a row to claim +{1} Gems!", "Thắng thêm {0} màn liên tiếp để nhận +{1} Ngọc!", "연승 {0}회 추가 달성 시 +{1} 보석 획득!", "あと{0}連勝で +{1} ジェム獲得！", "再连胜 {0} 关即可领取 +{1} 宝石！");
            AddTerm("ui.currency.full", "FULL", "ĐẦY", "가득 참", "満タン", "已满");
            AddTerm("ui.currency.infinite_hearts_active", "Infinite Hearts active!", "Đang bật Tim Vô Hạn!", "무한 하트 활성화 중!", "無限ハート発動中！", "无限爱心生效中！");
            AddTerm("ui.currency.hearts_full", "Hearts are full!", "Tim đã đầy rồi!", "하트가 이미 가득 찼습니다!", "ハートは満タンです！", "爱心已满！");
            AddTerm("ui.currency.no_hearts_fmt", "Out of hearts! Next in {0}", "Hết tim rồi! Hồi sau {0}", "하트가 부족합니다! 다음 하트 {0}", "ハート不足！次の回復まで {0}", "爱心不足！{0} 后恢复");
            AddTerm("ui.currency.refill_title", "REFILL HEARTS", "NẠP ĐẦY TIM", "하트 충전", "ハート全回復", "补充爱心");
            AddTerm("ui.currency.refill_name", "Full Hearts ({0})", "Đầy Tim ({0})", "하트 완충 ({0})", "ハート満タン ({0})", "回满爱心 ({0})");
            AddTerm("ui.currency.refill_question", "Refill all {0} Hearts for {1} Gems?\nNext free heart in {2}", "Nạp đầy {0} Tim với {1} Ngọc?\nTim miễn phí tiếp theo sau {2}", "{1} 보석으로 하트 {0}개를 모두 채울까요?\n다음 무료 하트까지 {2}", "{1}ジェムでハート{0}個を全回復しますか？\n次の無料ハートまで {2}", "花费 {1} 宝石将爱心补满至 {0} 颗？\n下颗免费爱心：{2}");
            AddTerm("ui.currency.hearts_refilled", "Hearts refilled!", "Đã nạp đầy tim!", "하트가 모두 충전되었습니다!", "ハートが全回復しました！", "爱心已补满！");
            AddTerm("ui.quit_heart.title_leave", "LEAVE LEVEL?", "THOÁT MÀN?", "레벨 나가기?", "ステージを離脱?", "退出关卡?");
            AddTerm("ui.quit_heart.title_restart", "RESTART LEVEL?", "CHƠI LẠI MÀN?", "다시 시작?", "やり直しますか?", "重新开始?");
            AddTerm("ui.quit_heart.badge", "-1 HEART", "-1 TIM", "-1 하트", "-1 ハート", "-1 爱心");
            AddTerm("ui.quit_heart.body_leave", "If you leave now, you will lose 1 Heart!", "Nếu thoát bây giờ, bạn sẽ mất 1 Tim!", "지금 나가면 하트 1개를 잃습니다!", "今離脱するとハートを1つ失います！", "现在退出将会损失 1 颗爱心！");
            AddTerm("ui.quit_heart.body_leave_streak", "If you leave now, you will lose 1 Heart\nand reset your {0} Win Streak!", "Nếu thoát bây giờ, bạn sẽ mất 1 Tim\nvà mất chuỗi {0} trận thắng!", "지금 나가면 하트 1개와\n{0}연승이 초기화됩니다!", "今離脱するとハート1つと\n{0}連勝が失われます！", "现在退出将会损失 1 颗爱心\n并重置你的 {0} 连胜！");
            AddTerm("ui.quit_heart.body_restart", "If you restart now, you will lose 1 Heart!", "Nếu chơi lại bây giờ, bạn sẽ mất 1 Tim!", "지금 다시 시작하면 하트 1개를 잃습니다!", "今やり直すとハートを1つ失います！", "现在重新开始将会损失 1 颗爱心！");
            AddTerm("ui.quit_heart.body_restart_streak", "If you restart now, you will lose 1 Heart\nand reset your {0} Win Streak!", "Nếu chơi lại bây giờ, bạn sẽ mất 1 Tim\nvà mất chuỗi {0} trận thắng!", "지금 다시 시작하면 하트 1개와\n{0}연승이 초기화됩니다!", "今やり直すとハート1つと\n{0}連勝が失われます！", "现在重新开始将会损失 1 颗爱心\n并重置你的 {0} 连胜！");
            AddTerm("ui.quit_heart.stay_btn", "KEEP PLAYING", "CHƠI TIẾP", "계속하기", "続ける", "继续游戏");
            AddTerm("ui.quit_heart.leave_btn", "LEAVE", "THOÁT", "나가기", "離脱", "退出");
            AddTerm("ui.quit_heart.restart_btn", "RESTART", "CHƠI LẠI", "재시작", "やり直す", "重玩");
            AddTerm("ui.tab.home", "Home", "Trang chủ", "홈", "ホーム", "主页");
            AddTerm("ui.tab.shop", "Shop", "Cửa hàng", "상점", "ショップ", "商店");
            AddTerm("ui.tab.map", "Map", "Bản đồ", "지도", "マップ", "地图");
            AddTerm("ui.tab.koidex", "Collection", "Bộ sưu tập", "컬렉션", "コレクション", "收藏");
            AddTerm("ui.tab.league", "League", "Giải đấu", "리그", "リーグ", "联赛");
            AddTerm("ui.tab.challenge", "Challenge", "Thử thách", "도전", "チャレンジ", "挑战");

            // --- HUD & Gameplay ---
            AddTerm("ui.hud.level", "Level {0}", "Màn {0}", "레벨 {0}", "レベル {0}", "第 {0} 关");
            AddTerm("ui.hud.challenge_stage_fmt", "CHALLENGE {0}", "THỬ THÁCH {0}", "도전 {0}", "チャレンジ {0}", "挑战 {0}");
            AddTerm("ui.hud.target", "Target", "Mục tiêu", "목표", "目標", "目标");
            AddTerm("ui.hud.capacity", "Capacity", "Sức chứa", "수용량", "容量", "容量");
            AddTerm("ui.hud.unlocked_at", "Unlocked at Level {0}!", "Mở khóa ở Màn {0}!", "레벨 {0}에서 잠금 해제!", "レベル{0}で解放！", "第 {0} 关解锁！");
            AddTerm("ui.hud.not_enough_gems", "Not enough gems!", "Không đủ Ngọc!", "보석이 부족합니다!", "ジェムが足りません！", "宝石不足！");
            AddTerm("Mở khóa ở Level {0}!", "Unlocked at Level {0}!", "Mở khóa ở Màn {0}!", "레벨 {0}에서 잠금 해제!", "レベル{0}で解放！", "第 {0} 关解锁！");
            AddTerm("Không đủ Kim Cương!", "Not enough gems!", "Không đủ Ngọc!", "보석이 부족합니다!", "ジェムが足りません！", "宝石不足！");
            AddTerm("Not enough gems!", "Not enough gems!", "Không đủ Ngọc!", "보석이 부족합니다!", "ジェムが足りません！", "宝石不足！");

            // --- Dragon Combo Chain Callouts ---
            AddTerm("ui.combo.good", "GOOD!", "TUYỆT VỜI!", "좋아!", "いいね！", "太棒了！");
            AddTerm("ui.combo.great", "GREAT!", "QUÁ ĐỈNH!", "멋져!", "すごい！", "真厉害！");
            AddTerm("ui.combo.amazing", "AMAZING!", "XUẤT SẮC!", "놀라워!", "素晴らしい！", "太惊艳了！");
            AddTerm("ui.combo.excellent", "EXCELLENT!", "SIÊU PHÀM!", "완벽해!", "エクセレント！", "出类拔萃！");
            AddTerm("ui.combo.unbelievable", "UNBELIEVABLE!", "THẦN SẦU!", "경이로워!", "アンビリーバブル！", "难以置信！");
            AddTerm("ui.combo.legendary", "DRAGON LEGEND!", "HÓA LONG TUYỆT ĐỈNH!", "진룡 각성!", "神龍覚醒！", "真龙觉醒！");
            AddTerm("ui.combo.fever", "FEVER OVERDRIVE!", "LONG CHÂU BÙNG NỔ!", "여의주 폭주!", "龍珠フィーバー！", "龙珠狂热！");

            // --- Victory & Defeat Popups ---
            AddTerm("ui.victory.title", "VICTORY", "CHIẾN THẮNG", "승리", "勝利", "胜利");
            AddTerm("ui.victory.continue", "Continue", "Tiếp tục", "계속하기", "続ける", "继续");
            AddTerm("Continue", "Continue", "Tiếp tục", "계속하기", "続ける", "继续");
            AddTerm("ui.failed.title", "DEFEAT", "THẤT BẠI", "실패", "失敗", "失败");
            AddTerm("ui.failed.revive", "Revive", "Hồi sinh", "부활", "復活", "复活");
            AddTerm("ui.failed.play_on", "Play On", "Chơi tiếp", "이어하기", "コンティニュー", "继续挑战");
            AddTerm("Play On", "Play On", "Chơi tiếp", "이어하기", "コンティニュー", "继续挑战");
            AddTerm("Ad not ready, try Restart!", "Ad not ready, try Restart!", "Quảng cáo chưa sẵn sàng, hãy thử chơi lại!", "광고가 아직 준비되지 않았습니다. 다시 시작해 보세요!", "広告の準備ができていません。リスタートをお試しください！", "广告尚未就绪，请尝试重新开始！");
            AddTerm("Ad not ready", "Ad not ready", "Quảng cáo chưa sẵn sàng", "광고가 준비되지 않았습니다", "広告の準備ができていません", "广告尚未就绪");
            AddTerm("Store unavailable", "Store unavailable", "Cửa hàng chưa sẵn sàng", "상점을 이용할 수 없습니다", "ストアを利用できません", "商店暂不可用");

            // --- Chest Info Popup ---
            AddTerm("ui.chest_info.title", "CHEST", "RƯƠNG", "보물상자", "宝箱", "宝箱");
            AddTerm("ui.chest_info.hint", "Open to get 1 of these rewards", "Mở để nhận 1 trong các phần thưởng", "상자를 열어 다음 보상 중 1개를 획득하세요", "開けると以下の報酬から1つ獲得できます", "开启即可获得以下奖励之一");
            AddTerm("ui.chest_info.open", "OPEN", "MỞ", "열기", "開ける", "开启");
            AddTerm("CHEST", "CHEST", "RƯƠNG", "보물상자", "宝箱", "宝箱");
            AddTerm("OPEN", "OPEN", "MỞ", "열기", "開ける", "开启");
            AddTerm("Open to get 1 of these rewards", "Open to get 1 of these rewards", "Mở để nhận 1 trong các phần thưởng", "상자를 열어 다음 보상 중 1개를 획득하세요", "開けると以下の報酬から1つ獲得できます", "开启即可获得以下奖励之一");
            AddTerm("BRONZE CHEST", "BRONZE CHEST", "RƯƠNG ĐỒNG", "청동 상자", "ブロンズの宝箱", "青铜宝箱");
            AddTerm("SILVER CHEST", "SILVER CHEST", "RƯƠNG BẠC", "은 상자", "シルバーの宝箱", "白银宝箱");
            AddTerm("WATCH", "WATCH", "XEM", "시청", "視聴", "观看");
            AddTerm("CLAIM", "CLAIM", "NHẬN", "받기", "受取", "领取");
            AddTerm("Gems", "Gems", "Ngọc", "보석", "ジェム", "宝石");

            // --- Difficulty Banner ---
            AddTerm("ui.difficulty.normal", "NORMAL", "THƯỜNG", "보통", "ノーマル", "普通");
            AddTerm("ui.difficulty.hard_short", "Hard", "Khó", "어려움", "ハード", "困难");
            AddTerm("ui.difficulty.super_hard_short", "Super Hard", "Siêu khó", "매우 어려움", "激ムズ", "超难");
            AddTerm("ui.difficulty.hard", "HARD LEVEL", "MÀN KHÓ", "어려운 스테이지", "高難度ステージ", "困难关卡");
            AddTerm("ui.difficulty.super_hard", "SUPER HARD", "SIÊU KHÓ", "매우 어려움", "スーパーハード", "极难关卡");
            AddTerm("HARD LEVEL", "HARD LEVEL", "MÀN KHÓ", "어려운 스테이지", "高難度ステージ", "困难关卡");
            AddTerm("HARD", "HARD", "KHÓ", "어려움", "ハード", "困难");
            AddTerm("SUPER HARD", "SUPER HARD", "SIÊU KHÓ", "매우 어려움", "スーパーハード", "极难关卡");

            // --- Failed / NoAds / AdBreaker / Confirm / EditProfile V4 ---
            AddTerm("ui.failed.pond_full", "POND FULL!", "HỒ ĐÃ ĐẦY!", "연못이 가득 참!", "池がいっぱい！", "池塘已满！");
            AddTerm("ui.failed.pond_full_msg", "The pond is full! Revive to continue.", "Hồ đã đầy! Hồi sinh để tiếp tục.", "연못이 가득 찼습니다! 부활하여 계속하세요.", "池がいっぱいです！復活して続けましょう。", "池塘已满！复活以继续挑战。");
            AddTerm("ui.failed.free_revive", "FREE REVIVE", "HỒI SINH MIỄN PHÍ", "무료 부활", "無料復活", "免费复活");
            AddTerm("ui.ad.break", "AD BREAK...", "NGHỈ QUẢNG CÁO...", "광고 시간...", "広告休憩...", "广告时间...");
            AddTerm("ui.reward.header_title", "REWARD!", "PHẦN THƯỞNG!", "보상!", "報酬！", "奖励！");
            AddTerm("ui.hud.booster_unlocks_at", "{0} unlocks at Level {1}!", "{0} mở khóa ở Màn {1}!", "{0}은(는) 레벨 {1}에 잠금 해제됩니다!", "{0}はレベル{1}で解放されます！", "{0}将在第{1}关解锁！");
            AddTerm("ui.hud.buy_and_use_booster", "Buy & use 1× {0}\nfor {1} Gems?", "Mua & dùng 1× {0}\nvới {1} Ngọc?", "{1} 보석으로 {0} 1개를\n구매 후 사용할까요?", "{1}ジェムで {0} ×1 を\n購入して使いますか？", "花费 {1} 宝石购买并使用\n1× {0}？");
            AddTerm("ui.confirm.title", "CONFIRM PURCHASE", "XÁC NHẬN MUA", "구매 확인", "購入確認", "确认购买");
            AddTerm("ui.confirm.buy_booster_title", "BUY BOOSTER", "MUA BỔ TRỢ", "부스터 구매", "ブースター購入", "购买道具");
            AddTerm("ui.confirm.avatar_question", "Do you want to unlock this avatar\nfor {0} Gems?", "Bạn có muốn mở khóa avatar này\nvới {0} Ngọc không?", "{0} 보석으로 이 아바타를\n잠금 해제할까요?", "{0}ジェムでこのアバターを\n解放しますか？", "是否花费 {0} 宝石\n解锁此头像？");
            AddTerm("ui.booster.short.ascend", "Ascend", "Hóa Rồng", "승천", "昇龍", "化龙");
            AddTerm("ui.booster.short.rainbow", "Rainbow", "Cầu Vồng", "무지개", "虹", "彩虹");
            AddTerm("ui.booster.short.shuffle", "Shuffle", "Xáo Trộn", "섞기", "シャッフル", "洗牌");

            AddTerm("ui.profile.title", "EDIT PROFILE", "CHỈNH SỬA HỒ SƠ", "프로필 편집", "プロフィール編集", "编辑资料");
            AddTerm("ui.profile.player_name", "PLAYER NAME", "TÊN NGƯỜI CHƠI", "플레이어 이름", "プレイヤー名", "玩家名称");
            AddTerm("ui.profile.enter_name", "Enter name...", "Nhập tên...", "이름 입력...", "名前を入力...", "输入名字...");
            AddTerm("ui.profile.choose_avatar", "CHOOSE AVATAR", "CHỌN AVATAR", "아바타 선택", "アバター選択", "选择头像");
            AddTerm("ui.profile.player_id_fmt", "Player ID: {0}", "ID người chơi: {0}", "플레이어 ID: {0}", "プレイヤーID: {0}", "玩家ID: {0}");
            AddTerm("ui.profile.unlocked_count_fmt", "{0} / {1} Unlocked", "Đã mở {0} / {1}", "{0} / {1} 잠금 해제", "{0} / {1} 解放済", "已解锁 {0} / {1}");
            AddTerm("ui.profile.pass_tag", "PASS", "THẺ", "패스", "パス", "通行证");
            AddTerm("ui.profile.updated_toast", "Profile updated!", "Đã cập nhật hồ sơ!", "프로필이 업데이트되었습니다!", "プロフィールを更新しました！", "个人资料已更新！");
            AddTerm("ui.profile.avatar_unlocked_toast", "{0} unlocked!", "Đã mở khóa {0}!", "{0} 잠금 해제 완료!", "{0} を解放しました！", "已解锁 {0}！");
            AddTerm("ui.profile.need_gems_avatar_toast", "Need {0} Gems to unlock {1}.", "Cần {0} Ngọc để mở khóa {1}.", "{1} 잠금 해제에 {0} 보석이 필요합니다.", "{1}の解放に{0}ジェム必要です。", "需要 {0} 宝石才能解锁 {1}。");
            AddTerm("ui.profile.unlock_with_pass_toast", "Unlock with Dragon's Pass!", "Mở khóa bằng Thẻ Rồng!", "드래곤 패스로 잠금 해제!", "ドラゴンパスで解放！", "开通神龙通行证即可解锁！");
            AddTerm("ui.profile.avatar.0", "Koi Girl", "Thiếu Nữ Koi", "잉어 소녀", "鯉の少女", "锦鲤少女");
            AddTerm("ui.profile.avatar.1", "Dragon Prince", "Hoàng Tử Rồng", "드래곤 왕자", "龍の王子", "神龙王子");
            AddTerm("ui.profile.avatar.2", "Aqua Spirit", "Thủy Linh", "물의 정령", "水の精霊", "水之精灵");
            AddTerm("ui.profile.avatar.3", "Jade Monk", "Thiền Sư Ngọc Bích", "옥빛 수도사", "翡翠の僧侶", "翡翠武僧");
            AddTerm("ui.profile.avatar.4", "Lavender Maiden", "Thiếu Nữ Oải Hương", "라벤더 소녀", "ラベンダーの乙女", "薰衣草仙子");
            AddTerm("ui.profile.avatar.5", "Koi Samurai", "Võ Sĩ Koi", "잉어 사무라이", "鯉侍", "锦鲤武士");
            AddTerm("ui.profile.avatar.6", "Ocean Mage", "Pháp Sư Đại Dương", "바다 마법사", "海の魔導士", "海洋法师");
            AddTerm("ui.profile.avatar.7", "Celestial Dragon", "Thần Long Ngọc", "천룡 정령", "天龍スピリット", "苍穹圣龙");

            // --- Rate Us Popup ---
            AddTerm("ui.rate.title", "RATE US", "ĐÁNH GIÁ", "평가하기", "評価する", "评价我们");
            AddTerm("ui.rate.message", "Take a moment\nto rate the game!", "Hãy dành chút thời gian\nđánh giá trò chơi nhé!", "잠시 시간을 내어\n게임을 평가해 주세요!", "少しお時間をいただいて\nゲームを評価してください！", "请花一点时间\n为游戏评分吧！");
            AddTerm("ui.rate.submit", "Submit", "Gửi", "제출", "送信", "提交");
            AddTerm("ui.rate.enjoy_title", "Enjoying Koi Flow?", "Bạn thích Koi Flow chứ?", "Koi Flow가 즐거우신가요?", "Koi Flowを楽しんでいますか？", "喜欢《Koi Flow》吗？");
            AddTerm("ui.rate.subtitle", "Tap a star to rate your pond puzzle adventure!", "Chạm vào sao để đánh giá chuyến phiêu lưu hồ Koi!", "별을 눌러 연못 퍼즐 모험을 평가해 주세요!", "星をタップして冒険を評価してください！", "点击星星为你的锦鲤解谜之旅评分！");
            AddTerm("ui.rate.submit_rating", "SUBMIT RATING", "GỬI ĐÁNH GIÁ", "평가 제출", "評価を送信", "提交评分");
            AddTerm("ui.rate.maybe_later", "Maybe Later", "Để sau", "나중에", "あとで", "以后再说");
            AddTerm("RATE US", "RATE US", "ĐÁNH GIÁ", "평가하기", "評価する", "评价我们");
            AddTerm("Take a moment\nto rate the game!", "Take a moment\nto rate the game!", "Hãy dành chút thời gian\nđánh giá trò chơi nhé!", "잠시 시간을 내어\n게임을 평가해 주세요!", "少しお時間をいただいて\nゲームを評価してください！", "请花一点时间\n为游戏评分吧！");
            AddTerm("Submit", "Submit", "Gửi", "제출", "送信", "提交");

            // --- No Ads Popup ---
            AddTerm("ui.noads.title", "NO ADS", "BỎ QUẢNG CÁO", "광고 제거", "広告なし", "去除广告");
            AddTerm("ui.noads.line1", "Remove obligatory ads.", "Xóa bỏ quảng cáo bắt buộc.", "강제 광고를 제거합니다.", "強制広告を削除します。", "移除所有强制广告。");
            AddTerm("ui.noads.line2", "Keep optional ads for rewards.", "Giữ lại quảng cáo tùy chọn để nhận thưởng.", "보상을 위한 선택형 광고는 유지됩니다.", "報酬用の任意広告は残ります。", "保留可自愿观看领奖的激励广告。");
            AddTerm("ui.noads.v4_line1", "- Remove all forced interstitial ads.", "- Xóa toàn bộ quảng cáo xen giữa bắt buộc.", "- 모든 강제 전면 광고 제거.", "- 強制インタースティシャル広告をすべて削除。", "- 移除所有强制插屏广告。");
            AddTerm("ui.noads.v4_line2", "- Keep optional rewarded ads.", "- Giữ lại quảng cáo thưởng tùy chọn.", "- 선택형 보상 광고는 유지됩니다.", "- 任意のリワード広告は引き続き利用可能。", "- 保留可选激励视频广告。");
            AddTerm("ui.noads.not_now", "<u>Not now</u>", "<u>Để sau</u>", "<u>나중에 하기</u>", "<u>後で</u>", "<u>暂不购买</u>");
            AddTerm("ui.noads.restore", "Restore Purchases", "Khôi phục giao dịch", "구매 복원", "購入を復元", "恢复购买");
            AddTerm("Remove obligatory ads.", "Remove obligatory ads.", "Xóa bỏ quảng cáo bắt buộc.", "강제 광고를 제거합니다.", "強制広告を削除します。", "移除所有强制广告。");
            AddTerm("Keep optional ads for rewards.", "Keep optional ads for rewards.", "Giữ lại quảng cáo tùy chọn để nhận thưởng.", "보상을 위한 선택형 광고는 유지됩니다.", "報酬用の任意広告は残ります。", "保留可自愿观看领奖的激励广告。");
            AddTerm("<u>Not now</u>", "<u>Not now</u>", "<u>Để sau</u>", "<u>나중에 하기</u>", "<u>後で</u>", "<u>暂不购买</u>");
            AddTerm("Restore Purchases", "Restore Purchases", "Khôi phục giao dịch", "구매 복원", "購入を復元", "恢复购买");

            // --- Booster Unlock Popup ---
            AddTerm("ui.booster_unlock.title", "NEW BOOSTER!", "BỔ TRỢ MỚI!", "신규 부스터!", "新ブースター！", "全新道具！");
            AddTerm("NEW BOOSTER!", "NEW BOOSTER!", "BỔ TRỢ MỚI!", "신규 부스터!", "新ブースター！", "全新道具！");
            AddTerm("Booster 1", "NEW BOOSTER!", "BỔ TRỢ MỚI!", "신규 부스터!", "新ブースター！", "全新道具！");

            // --- Daily Task Popup & Service ---
            AddTerm("ui.daily.title", "DAILY TASK", "NHIỆM VỤ NGÀY", "일일 과제", "デイリー任務", "每日任务");
            AddTerm("ui.daily.title_v4", "Daily", "Nhiệm vụ ngày", "일일 과제", "デイリー", "每日任务");
            AddTerm("ui.daily.tab_signin", "Sign in", "Điểm danh", "출석", "ログイン", "签到");
            AddTerm("ui.daily.tab_daily", "Daily", "Hằng ngày", "일일", "デイリー", "每日");
            AddTerm("ui.daily.tab_weekly", "Weekly", "Hằng tuần", "주간", "ウィークリー", "每周");
            AddTerm("ui.daily.tab_achieve", "Achieve", "Thành tựu", "업적", "実績", "成就");
            AddTerm("ui.daily.refresh_timer_fmt", "Refresh Timer: {0}", "Làm mới sau: {0}", "초기화까지: {0}", "更新まで: {0}", "刷新倒计时: {0}");
            AddTerm("ui.daily.milestone_toast_fmt", "{0} Stars: {1}", "{0} Sao: {1}", "{0}별: {1}", "{0}スター: {1}", "{0} 星：{1}");
            AddTerm("ui.daily.streak_sub_claim", "Chest ready! Claim +{0} Gems now!", "Rương đã sẵn sàng! Nhận +{0} Ngọc ngay!", "상자 준비 완료! 지금 +{0} 보석을 받으세요!", "宝箱の準備完了！今すぐ +{0} ジェムを受け取ろう！", "宝箱已就绪！立即领取 +{0} 宝石！");
            AddTerm("ui.daily.streak_sub_cyclic", "Win {0} more for +{1} Gems! Rewards grow +5 Gems each chest.", "Thắng thêm {0} màn để nhận +{1} Ngọc! Thưởng tăng +5 Ngọc mỗi rương.", "{0}회 더 승리하면 +{1} 보석! 상자마다 보석 +5 증가.", "あと{0}勝で +{1} ジェム！宝箱ごとにジェム+5増加。", "再胜 {0} 关即得 +{1} 宝石！每个宝箱递增 5 宝石。");
            AddTerm("Play {0} levels", "Play {0} levels", "Chơi {0} màn", "{0}개 레벨 플레이", "{0}ステージプレイ", "游玩 {0} 关");
            AddTerm("Win {0} levels", "Win {0} levels", "Chiến thắng {0} màn", "{0}개 레벨 클리어", "{0}ステージクリア", "通关 {0} 关");
            AddTerm("Release {0} Koi", "Release {0} Koi", "Thả {0} cá Koi", "비단잉어 {0}마리 방류", "錦鯉を{0}匹放流", "放流 {0} 条锦鲤");
            AddTerm("Release {0} Koi into pond", "Release {0} Koi into pond", "Thả {0} cá Koi vào hồ", "연못에 비단잉어 {0}마리 방류", "池に錦鯉を{0}匹放流", "向池塘放流 {0} 条锦鲤");
            AddTerm("Ascend {0} Dragons", "Ascend {0} Dragons", "Hóa Rồng {0} lần", "용으로 {0}회 승천", "龍へ{0}回昇天", "化龙 {0} 次");
            AddTerm("Use {0} boosters", "Use {0} boosters", "Dùng {0} bổ trợ", "부스터 {0}회 사용", "ブースターを{0}回使用", "使用 {0} 次道具");
            AddTerm("Use {0} Boosters", "Use {0} Boosters", "Dùng {0} Bổ trợ", "부스터 {0}회 사용", "ブースターを{0}回使用", "使用 {0} 次道具");
            AddTerm("Watch {0} videos", "Watch {0} videos", "Xem {0} video", "동영상 {0}회 시청", "動画を{0}回視聴", "观看 {0} 个视频");
            AddTerm("Watch {0} Ads", "Watch {0} Ads", "Xem {0} quảng cáo", "광고 {0}회 시청", "広告を{0}回視聴", "观看 {0} 次广告");
            AddTerm("Spin wheel {0} time", "Spin wheel {0} time", "Quay vòng quay {0} lần", "행운의 룰렛 {0}회 돌리기", "ルーレットを{0}回回す", "转动幸运转盘 {0} 次");
            AddTerm("Spin wheel {0} times", "Spin wheel {0} times", "Quay vòng quay {0} lần", "행운의 룰렛 {0}회 돌리기", "ルーレットを{0}回回す", "转动幸运转盘 {0} 次");
            AddTerm("TASK REWARD!", "TASK REWARD!", "PHẦN THƯỞNG NHIỆM VỤ!", "과제 보상!", "任務報酬！", "任务奖励！");
            AddTerm("ALL TASKS COMPLETED!", "ALL TASKS COMPLETED!", "HOÀN THÀNH TẤT CẢ NHIỆM VỤ!", "모든 과제 완료!", "全任務達成！", "已完成全部任务！");
            AddTerm("ui.daily.streak_title", "WIN STREAK", "CHUỖI THẮNG", "연승", "連勝", "连胜");
            AddTerm("ui.daily.streak_sub_0", "Win {0} levels in a row to activate: +{1}% Win Gems!", "Thắng {0} màn liên tiếp để kích hoạt: +{1}% Ngọc thắng màn!", "{0}연승 달성 시 활성화: 승리 보석 +{1}%!", "{0}連勝達成で発動: 勝利ジェム+{1}%！", "连胜 {0} 关即可激活：通关宝石 +{1}%！");
            AddTerm("ui.daily.streak_sub_1", "Active: +{0}% Gems", "Đang kích hoạt: +{0}% Ngọc", "현재 보석 +{0}%", "現在ジェム+{0}%", "已激活：宝石 +{0}%");
            AddTerm("ui.daily.streak_sub_max", "MAX STREAK BONUS: +{0}% Win Gems!", "ĐẠT MỐC TỐI ĐA: +{0}% Ngọc mỗi màn!", "최대 연승 보너스 발동: 보석 +{0}%!", "最大連勝ボーナス発動中: ジェム+{0}%！", "已达最高连胜加成：通关宝石 +{0}%！");
            AddTerm("ui.daily.streak_reward_title", "STREAK REWARD!", "THƯỞNG CHUỖI THẮNG!", "연승 보상!", "連勝報酬！", "连胜奖励！");
            AddTerm("ui.daily.streak_gift_info_fmt", "+{0}% Win Gems\n+{1} Gems", "+{0}% Ngọc thắng màn\n+{1} Ngọc", "+{0}% 승리 보석\n+{1} 보석", "+{0}% 勝利ジェム\n+{1} ジェム", "+{0}% 通关宝石\n+{1} 宝石");
            AddTerm("ui.daily.streak_gift_claimed_fmt", "+{0}% Win Gems\n(Gems: claimed today)", "+{0}% Ngọc thắng màn\n(Ngọc: đã nhận hôm nay)", "+{0}% 승리 보석\n(보석: 오늘 수령 완료)", "+{0}% 勝利ジェム\n(ジェム: 本日受取済)", "+{0}% 通关宝石\n(宝石: 今日已领取)");

            // --- Lucky Spin Popup ---
            AddTerm("ui.spin.title", "LUCKY SPIN", "VÒNG QUAY MAY MẮN", "행운의 룰렛", "ラッキースピン", "幸运转盘");
            AddTerm("ui.spin.spin", "Spin", "Quay", "돌리기", "回す", "转动");
            AddTerm("ui.spin.spin_upper", "SPIN", "QUAY", "돌리기", "回す", "转动");
            AddTerm("Spin", "Spin", "Quay", "돌리기", "回す", "转动");
            AddTerm("ui.spin.free_spin", "FREE SPIN!", "QUAY MIỄN PHÍ!", "무료 회전!", "無料スピン！", "免费抽奖！");
            AddTerm("ui.spin.free_reset_fmt", "Free Reset - {0}", "Làm mới miễn phí - {0}", "무료 초기화 - {0}", "無料リセット - {0}", "免费重置 - {0}");
            AddTerm("ui.spin.daily_limit", "DAILY LIMIT", "GIỚI HẠN NGÀY", "일일 한도", "本日の上限", "今日上限");
            AddTerm("ui.spin.bonus_chest", "BONUS CHEST", "RƯƠNG THƯỞNG", "보너스 상자", "ボーナス宝箱", "奖励宝箱");
            AddTerm("ui.spin.bonus_chest_title", "LUCKY BONUS CHEST", "RƯƠNG THƯỞNG MAY MẮN", "행운 보너스 상자", "ラッキーボーナス宝箱", "幸运奖励宝箱");
            AddTerm("LUCKY BONUS CHEST", "LUCKY BONUS CHEST", "RƯƠNG THƯỞNG MAY MẮN", "행운 보너스 상자", "ラッキーボーナス宝箱", "幸运奖励宝箱");
            AddTerm("ui.spin.bonus_claimed_today", "Bonus Chest already claimed today!", "Đã nhận rương thưởng hôm nay!", "오늘의 보너스 상자를 이미 받았습니다!", "本日のボーナス宝箱は受取済です！", "今日奖励宝箱已领取！");
            AddTerm("ui.spin.spin_to_unlock_chest", "Spin {0} times to unlock Bonus Chest!", "Quay {0} lần để mở Rương Thưởng!", "보너스 상자를 열려면 {0}회 돌리세요!", "ボーナス宝箱には{0}回スピンが必要！", "转动 {0} 次即可解锁奖励宝箱！");
            AddTerm("ui.spin.minutes_short", "{0}m", "{0}p", "{0}분", "{0}分", "{0}分钟");
            AddTerm("ui.spin.gem_price", "{0} Gems", "{0} Ngọc", "{0} 보석", "{0} ジェム", "{0} 宝石");
            AddTerm("ui.spin.rare_fish", "Rare Rainbow Fish", "Cá Cầu Vồng Hiếm", "희귀 무지개 잉어", "希少な虹鯉", "稀有彩虹锦鲤");
            AddTerm("ui.spin.rare_fish_desc_fmt", "+{0} Pond Capacity ({1}d)", "+{0} Sức chứa hồ ({1} ngày)", "+{0} 연못 용량 ({1}일)", "+{0} 池容量 ({1}日)", "+{0} 池塘容量 ({1}天)");
            AddTerm("ui.spin.infinite_hearts", "Infinite Hearts", "Tim Vô Hạn", "무제한 하트", "無限ハート", "无限爱心");
            AddTerm("LUCKY SPIN REWARD!", "LUCKY SPIN REWARD!", "PHẦN THƯỞNG VÒNG QUAY!", "행운의 룰렛 보상!", "ラッキースピン報酬！", "幸运转盘奖励！");
            AddTerm("Won {0} {1}!", "Won {0} {1}!", "Đã trúng {0} {1}!", "{0} {1} 획득!", "{0} {1} を獲得！", "获得 {0} {1}！");

            // --- Shop View ---
            AddTerm("ui.shop.title", "SHOP", "CỬA HÀNG", "상점", "ショップ", "商店");
            AddTerm("ui.shop.market_title", "DRAGON MARKET", "CHỢ RỒNG", "드래곤 마켓", "ドラゴン市場", "神龙集市");
            AddTerm("ui.shop.gems", "Gems", "Ngọc", "보석", "ジェム", "宝石");
            AddTerm("ui.shop.gem_treasures", "GEM TREASURES", "KHO BÁU NGỌC", "보석 보물함", "ジェム秘宝", "宝石珍藏");
            AddTerm("ui.shop.boosters", "Boosters", "Bổ Trợ", "부스터", "ブースター", "道具");
            AddTerm("ui.shop.boosters_upper", "BOOSTERS", "BỔ TRỢ", "부스터", "ブースター", "道具");
            AddTerm("ui.shop.chests", "Chests", "Rương Báu", "보물상자", "宝箱", "宝箱");
            AddTerm("ui.shop.chests_upper", "CHESTS", "RƯƠNG BÁU", "보물상자", "宝箱", "宝箱");
            AddTerm("ui.shop.specials", "Specials", "Đặc Biệt", "특별 상품", "スペシャル", "特惠礼包");
            AddTerm("ui.shop.specials_upper", "SPECIALS", "ĐẶC BIỆT", "특별 상품", "スペシャル", "特惠礼包");
            AddTerm("ui.shop.buy", "BUY", "MUA", "구매", "購入", "购买");
            AddTerm("ui.shop.watch", "WATCH", "XEM", "시청", "視聴", "观看");
            AddTerm("ui.shop.watch_ad", "WATCH AD", "XEM QC", "광고 보기", "広告視聴", "看广告");
            AddTerm("ui.shop.free", "FREE", "MIỄN PHÍ", "무료", "無料", "免费");
            AddTerm("ui.shop.subscribe", "SUBSCRIBE", "ĐĂNG KÝ", "구독", "登録", "订阅");
            AddTerm("ui.shop.bronze_chest", "BRONZE CHEST", "RƯƠNG ĐỒNG", "청동 상자", "ブロンズの宝箱", "青铜宝箱");
            AddTerm("ui.shop.silver_chest", "SILVER CHEST", "RƯƠNG BẠC", "은 상자", "シルバーの宝箱", "白银宝箱");
            AddTerm("ui.shop.gems_and_boosters", "Gems & Boosters", "Ngọc & Bổ trợ", "보석 및 부스터", "ジェム＆ブースター", "宝石与道具");
            AddTerm("ui.shop.rare", "RARE", "HIẾM", "희귀", "レア", "稀有");
            AddTerm("ui.shop.popular", "POPULAR", "PHỔ BIẾN", "인기", "人気", "热门");
            AddTerm("ui.shop.best_value", "BEST VALUE", "GIÁ TRỊ NHẤT", "최고 가성비", "一番お得", "超值推荐");
            AddTerm("ui.shop.remove_ads", "Remove Ads", "Xóa Quảng Cáo", "광고 제거", "広告を削除", "去除广告");
            AddTerm("ui.shop.daily_gift", "DAILY GIFT", "QUÀ HẰNG NGÀY", "일일 선물", "デイリーギフト", "每日礼包");
            AddTerm("ui.shop.daily_free_gift", "Daily Free Gift", "Quà Ngày Miễn Phí", "일일 무료 선물", "毎日無料ギフト", "每日免费礼");
            AddTerm("ui.shop.free_n_per_day", "Free {0} per day", "Miễn phí {0} lần/ngày", "매일 {0}회 무료", "毎日{0}回無料", "每日免费 {0} 次");
            AddTerm("ui.shop.free_3_per_day", "Free 3 per day", "Miễn phí 3 lần/ngày", "하루 3회 무료", "1日3回無料", "每日免费 3 次");
            AddTerm("ui.shop.owned_upper", "OWNED", "ĐÃ SỞ HỮU", "보유 중", "所有済", "已拥有");
            AddTerm("ui.shop.gems_amount_fmt", "{0} Gems", "{0} Ngọc", "{0} 보석", "{0} ジェム", "{0} 宝石");
            AddTerm("ui.shop.booster_title_fmt", "{0} ×{1}", "{0} ×{1}", "{0} ×{1}", "{0} ×{1}", "{0} ×{1}");
            AddTerm("ui.shop.dragon_pass", "DRAGON'S PASS", "THẺ RỒNG", "드래곤 패스", "ドラゴンパス", "神龙通行证");

            // --- Dragon's Pass & Starter Pack ---
            AddTerm("ui.pass.days_badge", "{0} DAYS", "{0} NGÀY", "{0}일", "{0}日間", "{0}天");
            AddTerm("ui.pass.days_left_badge", "{0}D LEFT", "CÒN {0} NGÀY", "{0}일 남음", "残り{0}日", "剩{0}天");
            AddTerm("ui.pass.instant_title", "+{0} Gems Bonus", "Thưởng +{0} Ngọc", "+{0} 보석 보너스", "+{0} ジェムボーナス", "立得 +{0} 宝石");
            AddTerm("ui.pass.instant_sub", "Claimed immediately on join", "Nhận ngay khi tham gia", "가입 즉시 지급", "加入時に即時付与", "开通立即领取");
            AddTerm("ui.pass.instant_sub_active", "Bonus unlocked! VIP Pass active", "Đã mở thưởng! Thẻ VIP đang hiệu lực", "보너스 잠금 해제! 패스 활성 중", "特典解放！VIPパス有効中", "奖励已解锁！通行证生效中");
            AddTerm("ui.pass.instant_pill", "INSTANT", "TỨC THÌ", "즉시", "即時", "立得");
            AddTerm("ui.pass.done_pill", "DONE", "XONG", "완료", "済", "完成");
            AddTerm("ui.pass.included_days", "INCLUDED FOR {0} DAYS", "QUYỀN LỢI TRONG {0} NGÀY", "{0}일간 포함 혜택", "{0}日間の特典", "{0}天专属特权");
            AddTerm("ui.pass.daily_gems_title", "{0} Gems / Day", "{0} Ngọc / Ngày", "매일 {0} 보석", "毎日 {0} ジェム", "每日 {0} 宝石");
            AddTerm("ui.pass.daily_gems_sub", "{0} Gems total in {1} days", "Tổng {0} Ngọc trong {1} ngày", "{1}일간 총 {0} 보석", "{1}日間で合計{0}ジェム", "{1}天共得 {0} 宝石");
            AddTerm("ui.pass.daily_gems_sub_active", "Claimed {0}/{1} days - {2} Gems/day", "Đã nhận {0}/{1} ngày - {2} Ngọc/ngày", "{0}/{1}일 수령 - 매일 {2} 보석", "{0}/{1}日受取済 - 毎日{2}ジェム", "已领 {0}/{1} 天 - 每日 {2} 宝石");
            AddTerm("ui.pass.badge_days", "×{0} DAYS", "×{0} NGÀY", "×{0}일", "×{0}日", "×{0}天");
            AddTerm("ui.pass.free_ads_title", "No Forced Ads + {0} Skips", "Không QC bắt buộc + {0} Lượt bỏ qua", "강제 광고 제거 + 스킵 {0}장", "強制広告なし + スキップ{0}回", "免插屏广告 + {0}次跳过");
            AddTerm("ui.pass.free_ads_title_active", "No Forced Ads - {0}/{1} Skips", "Không QC bắt buộc - {0}/{1} Lượt bỏ qua", "광고 제거 - 스킵 {0}/{1}장", "広告なし - スキップ {0}/{1}", "免广告 - 跳过 {0}/{1}");
            AddTerm("ui.pass.free_ads_sub", "Skip ads for chests & spins", "Bỏ qua QC khi mở rương & quay", "상자 및 룰렛 광고 스킵", "宝箱・ルーレットの広告スキップ", "宝箱与转盘免看广告");
            AddTerm("ui.pass.badge_noads", "NO ADS", "BỎ QC", "광고없음", "広告なし", "免广告");
            AddTerm("ui.pass.max_hearts_title", "Max Hearts {0} → {1}", "Tim tối đa từ {0} lên {1}", "최대 하트 {0}에서 {1}로 증가", "最大ハート {0}から{1}へ", "最大爱心 {0} 升至 {1}");
            AddTerm("ui.pass.max_hearts_sub", "2× faster heart regeneration", "Hồi phục tim nhanh gấp 2×", "하트 회복 속도 2배", "ハート回復速度 2倍", "爱心恢复速度提升2倍");
            AddTerm("ui.pass.badge_max_hearts", "+{0} MAX", "+{0} TỐI ĐA", "+{0} 최대", "+{0} 最大", "+{0} 上限");
            AddTerm("ui.pass.avatar_title", "Pass Avatar & Frame", "Avatar & Khung Thẻ Rồng", "패스 아바타 & 프레임", "パス限定アバター＆フレーム", "通行证头像与头像框");
            AddTerm("ui.pass.avatar_sub", "Celestial Dragon + Dragon Sovereign", "Thần Long Ngọc + Long Vương", "천룡 정령 + 드래곤 소버린", "天龍スピリット＋龍帝フレーム", "苍穹圣龙 + 龙皇头像框");
            AddTerm("ui.pass.badge_pass", "PASS", "THẺ", "패스", "パス", "通行证");
            AddTerm("ui.pass.total_value", "{0} Gems Total Value", "Tổng giá trị {0} Ngọc", "총 {0} 보석 가치", "合計 {0} ジェム相当", "总价值 {0} 宝石");
            AddTerm("ui.pass.claim_daily_btn", "CLAIM +{0} GEMS", "NHẬN +{0} NGỌC", "+{0} 보석 받기", "+{0} ジェム受取", "领取 +{0} 宝石");
            AddTerm("ui.pass.claimed_today_btn", "CLAIMED TODAY", "ĐÃ NHẬN HÔM NAY", "오늘 수령 완료", "本日受取済", "今日已领");
            AddTerm("ui.pass.claimed_toast", "Claimed +{0} Gems!", "Đã nhận +{0} Ngọc!", "+{0} 보석 획득!", "+{0} ジェムを獲得！", "已领取 +{0} 宝石！");
            AddTerm("Claimed +{0} Gems!", "Claimed +{0} Gems!", "Đã nhận +{0} Ngọc!", "+{0} 보석 획득!", "+{0} ジェムを獲得！", "已领取 +{0} 宝石！");

            AddTerm("ui.starter.header", "STARTER PACK", "GÓI TÂN THỦ", "스타터 팩", "スターターパック", "新手礼包");
            AddTerm("ui.starter.title", "STARTER DRAGON PACK", "GÓI RỒNG KHỞI ĐẦU", "스타터 드래곤 팩", "スタータードラゴンパック", "神龙新手礼包");
            AddTerm("ui.starter.pack_includes", "PACK INCLUDES", "GÓI BAO GỒM", "팩 구성품", "パック内容", "礼包包含");
            AddTerm("ui.starter.purchased", "PURCHASED", "ĐÃ MUA", "구매 완료", "購入済", "已购买");
            AddTerm("ui.starter.boosters_all", "×{0} All", "×{0} Mỗi loại", "전체 ×{0}", "全種 ×{0}", "全道具 ×{0}");
            AddTerm("ui.starter.free_skips_title", "Free {0}", "Miễn phí {0}", "무료 {0}", "無料 {0}", "免费 {0}");
            AddTerm("ui.starter.ad_skips_sub", "Ad Skips", "Lượt bỏ QC", "광고 스킵", "広告スキップ", "免广告券");
            AddTerm("ui.starter.permanent_sub", "Permanent", "Vĩnh viễn", "영구", "永久", "永久");
            AddTerm("ui.starter.off_badge", "{0}% OFF", "GIẢM {0}%", "{0}% 할인", "{0}% OFF", "省 {0}%");
            AddTerm("ui.starter.save_chip", "SAVE {0}%", "TIẾT KIỆM {0}%", "{0}% 절약", "{0}% お得", "立省 {0}%");
            AddTerm("ui.starter.timer_fmt", "Limited Offer - {0}", "Ưu đãi có hạn - {0}", "한정 특가 - {0}", "期間限定 - {0}", "限时特惠 - {0}");
            AddTerm("ui.starter.footer_note", "One-time offer - Instant unlock", "Ưu đãi 1 lần - Mở khóa ngay", "1회 한정 특가 - 즉시 해제", "1回限定 - 即時解放", "限购一次 - 立即解锁");
            AddTerm("ui.starter.unlocked_toast", "Starter Dragon Pack Unlocked!", "Đã mở khóa Gói Rồng Khởi Đầu!", "스타터 드래곤 팩 잠금 해제!", "スタータードラゴンパックを解放！", "神龙新手礼包已解锁！");

            // --- Map & Dragon League ---
            AddTerm("ui.map.adventure", "Adventure", "Phiêu lưu", "모험", "冒険", "冒险");
            AddTerm("ui.map.challenge", "Challenge", "Thử thách", "도전", "チャレンジ", "挑战");
            AddTerm("ui.map.rank_tag", "RANK", "HẠNG", "랭킹", "順位", "排行");
            AddTerm("ui.map.weekly_challenge", "WEEKLY CHALLENGE", "THỬ THÁCH TUẦN", "주간 도전", "週間チャレンジ", "每周挑战");
            AddTerm("ui.map.chapter_fmt", "CHAPTER {0}", "CHƯƠNG {0}", "챕터 {0}", "チャプター {0}", "第 {0} 章");
            AddTerm("ui.map.season_fmt", "Season {0}  ({1})", "Mùa {0}  ({1})", "시즌 {0}  ({1})", "シーズン {0}  ({1})", "第 {0} 赛季  ({1})");
            AddTerm("ui.map.chapter_name.0", "Jade Waterfall", "Thác Ngọc Bích", "비취 폭포", "翡翠の滝", "翡翠瀑布");
            AddTerm("ui.map.chapter_name.1", "Lotus Valley", "Thung Lũng Sen", "연꽃 계곡", "蓮の渓谷", "莲花幽谷");
            AddTerm("ui.map.chapter_name.2", "Cloud Summit", "Đỉnh Mây", "구름 정상", "雲の頂", "云巅仙境");
            AddTerm("ui.map.chapter_name.3", "Golden Gate", "Cổng Hoàng Kim", "황금 관문", "黄金の門", "黄金龙门");
            AddTerm("ui.map.chapter_name.4", "Celestial Pond", "Thiên Trì", "천상의 연못", "天上の池", "天池圣水");
            AddTerm("ui.map.chapter_name.5", "Dragon Spire", "Đỉnh Long Môn", "용의 첨탑", "龍の尖塔", "龙门之巅");
            AddTerm("ui.map.chapter_name.6", "Starlight Reef", "Rạn San Hô Sao", "별빛 산호초", "星明りの珊瑚礁", "星光珊瑚礁");
            AddTerm("ui.map.chapter_name.7", "Eternal Sanctuary", "Thánh Địa Vĩnh Hằng", "영원의 성역", "永遠の聖域", "永恒圣域");
            AddTerm("ui.map.complete_stage_first", "Complete Stage {0} first!", "Hãy hoàn thành Ải {0} trước!", "스테이지 {0}을(를) 먼저 완료하세요!", "先にステージ{0}をクリアしよう！", "请先通关第 {0} 关挑战！");
            AddTerm("ui.map.level_cleared", "Complete this chapter to replay!", "Hoàn thành chương để có thể chơi lại!", "이 챕터를 완료하면 다시 플레이할 수 있어요!", "この章をクリアすると再挑戦できます！", "通关本章节后即可重玩！");
            AddTerm("ui.map.complete_level_first", "Complete Level {0} first!", "Hãy hoàn thành Màn {0} trước!", "레벨 {0}을(를) 먼저 완료하세요!", "先にレベル{0}をクリアしよう！", "请先通关第 {0} 关！");
            AddTerm("ui.map.win_more_chapter_chest", "Win {0} more levels to open Chapter Chest!", "Thắng thêm {0} màn để mở Rương Chương!", "챕터 상자를 열려면 {0}회 더 승리하세요!", "章の宝箱まであと{0}勝！", "再赢 {0} 关即可开启章节宝箱！");
            AddTerm("ui.map.claimed_challenge_chest", "Claimed +{0} Gems from Challenge Chest!", "Đã nhận +{0} Ngọc từ Rương Thử Thách!", "도전 상자에서 +{0} 보석 획득!", "チャレンジ宝箱から +{0} ジェム獲得！", "从挑战宝箱领取了 +{0} 宝石！");
            AddTerm("ui.map.win_more_challenge_chest", "Win {0} more Challenge stages to open Chest!", "Thắng thêm {0} ải Thử Thách để mở Rương!", "상자를 열려면 도전 {0}스테이지를 더 승리하세요!", "宝箱までチャレンジあと{0}勝！", "再赢 {0} 个挑战关即可开启宝箱！");
            AddTerm("ui.map.challenge_chest_claimed", "Challenge Chest already claimed!", "Đã nhận Rương Thử Thách rồi!", "도전 상자를 이미 받았습니다!", "チャレンジ宝箱は受取済です！", "挑战宝箱已领取！");
            AddTerm("ui.map.stage_cleared_fmt", "Stage {0} cleared ({1} ★) — cannot replay!", "Ải {0} đã xong ({1} ★) — không thể chơi lại!", "스테이지 {0} 완료({1} ★) — 다시 플레이 불가!", "ステージ{0}クリア済({1} ★) — 再挑戦不可！", "第 {0} 关已通关({1} ★) — 无法重复挑战！");
            AddTerm("ui.map.season_all_cleared_fmt", "All Challenge stages cleared! New season in {0}", "Đã xong hết Thử Thách tuần này! Mùa mới sau {0}", "모든 도전 완료! 다음 시즌까지 {0}", "今週のチャレンジ完了！次シーズンまで {0}", "本周挑战已全部通关！新赛季倒计时 {0}");

            AddTerm("ui.league.tab_league", "League", "Giải đấu", "리그", "リーグ", "联赛");
            AddTerm("ui.league.tab_global", "Global", "Thế giới", "글로벌", "世界", "全球");
            AddTerm("ui.league.max_tier", "MAX TIER", "HẠNG TỐI ĐA", "최고 등급", "最高ランク", "最高段位");
            AddTerm("ui.league.you", "YOU", "BẠN", "나", "あなた", "我");
            AddTerm("ui.league.top_global_title", "TOP 100 GLOBAL", "TOP 100 THẾ GIỚI", "글로벌 TOP 100", "世界トップ100", "全球前100");
            AddTerm("ui.league.world_subtitle", "World Dragon Ranking", "Bảng Xếp Hạng Rồng Thế Giới", "세계 드래곤 랭킹", "世界ドラゴンランキング", "全球神龙榜");
            AddTerm("ui.league.ascent_subtitle", "Dragon Ascent League", "Giải Đấu Thăng Long", "드래곤 승천 리그", "昇龍リーグ", "升龙联赛");
            AddTerm("ui.league.tier_bronze", "BRONZE", "ĐỒNG", "브론즈", "ブロンズ", "青铜");
            AddTerm("ui.league.tier_bronze_short", "Bronze", "Đồng", "브론즈", "ブロンズ", "青铜");
            AddTerm("ui.league.tier_silver", "SILVER", "BẠC", "실버", "シルバー", "白银");
            AddTerm("ui.league.tier_silver_short", "Silver", "Bạc", "실버", "シルバー", "白银");
            AddTerm("ui.league.tier_gold", "GOLD", "VÀNG", "골드", "ゴールド", "黄金");
            AddTerm("ui.league.tier_gold_short", "Gold", "Vàng", "골드", "ゴールド", "黄金");
            AddTerm("ui.league.tier_diamond", "DIAMOND", "KIM CƯƠNG", "다이아", "ダイヤ", "钻石");
            AddTerm("ui.league.tier_diamond_short", "Diamond", "Kim Cương", "다이아", "ダイヤ", "钻石");
            AddTerm("ui.league.tier_legend", "LEGEND", "HUYỀN THOẠI", "전설", "レジェンド", "传奇");
            AddTerm("ui.league.tier_legend_short", "Legend", "Huyền Thoại", "전설", "レジェンド", "传奇");
            AddTerm("ui.league.tier_legend_i", "LEGEND I", "HUYỀN THOẠI I", "전설 I", "レジェンド I", "传奇 I");
            AddTerm("ui.league.tier_legend_i_short", "Legend I", "Huyền Thoại I", "전설 I", "レジェンド I", "传奇 I");
            AddTerm("ui.league.tier_progress_fmt", "NEXT: {0} ({1}/{2} ★)", "TIẾP: {0} ({1}/{2} ★)", "다음: {0} ({1}/{2} ★)", "次: {0} ({1}/{2} ★)", "下一段位: {0} ({1}/{2} ★)");
            AddTerm("ui.league.season_reward_claimed_fmt", "Season {0} Reward (Rank #{1}): +{2} Gems!", "Thưởng Mùa {0} (Hạng #{1}): +{2} Ngọc!", "시즌 {0} 보상 (순위 #{1}): +{2} 보석!", "シーズン{0}報酬 (順位 #{1}): +{2} ジェム！", "第 {0} 赛季奖励 (第 {1} 名): +{2} 宝石！");
            AddTerm("ui.league.rank_status_fmt", "{0}  -  Rank #{1}", "{0}  -  Hạng #{1}", "{0}  -  순위 #{1}", "{0}  -  順位 #{1}", "{0}  -  第 {1} 名");
            AddTerm("ui.league.tier_rank_short_fmt", "{0} - #{1}", "{0} - #{1}", "{0} - #{1}", "{0} - #{1}", "{0} - #{1}");
            AddTerm("ui.league.top_global_header", "TOP {0} GLOBAL", "TOP {0} THẾ GIỚI", "글로벌 TOP {0}", "世界トップ {0}", "全球前 {0}");
            AddTerm("ui.league.top_players_header", "TOP {0} PLAYERS", "TOP {0} NGƯỜI CHƠI", "상위 {0}명", "上位 {0}人", "前 {0} 名玩家");
            AddTerm("ui.league.to_top_fmt", "to Top {0}", "vào Top {0}", "TOP {0}까지", "Top {0}まで", "距前 {0}");
            AddTerm("ui.league.to_rank_fmt", "to #{0}", "lên #{0}", "#{0}위까지", "#{0}位まで", "距第 {0} 名");
            AddTerm("ui.league.rank_leader", "TOP #1", "HẠNG #1", "1위", "1位", "第 1 名");
            AddTerm("ui.league.challenge_btn", "CHALLENGE", "THỬ THÁCH", "도전", "チャレンジ", "挑战");
            AddTerm("ui.ftue.feature_unlocks_at", "{0} unlocks at Level {1}!", "{0} mở khóa ở Màn {1}!", "{0}은(는) 레벨 {1}에 잠금 해제됩니다!", "{0}はレベル{1}で解放されます！", "{0}将在第{1}关解锁！");
            AddTerm("ui.ftue.feature_unlocked", "{0} Unlocked!", "Đã mở khóa {0}!", "{0} 잠금 해제!", "{0} 解放！", "{0}已解锁！");
            AddTerm("ui.ftue.name.map", "Map", "Bản đồ", "지도", "マップ", "地图");
            AddTerm("ui.ftue.name.daily", "Daily", "Nhiệm vụ ngày", "일일 과제", "デイリー", "每日任务");
            AddTerm("ui.ftue.name.spin", "Spin", "Vòng quay", "룰렛", "ルーレット", "幸运转盘");
            AddTerm("ui.ftue.name.koidex", "Collection", "Bộ sưu tập", "컬렉션", "コレクション", "收藏");
            AddTerm("ui.ftue.name.league", "League", "Giải đấu", "리그", "リーグ", "联赛");
            AddTerm("ui.ftue.name.challenge", "Challenge", "Thử thách", "도전", "チャレンジ", "挑战");
            AddTerm("ui.league.info_global", "Monthly Challenge stars (1 ★ = 1 pt). Resets 1st monthly!", "Tính sao Thử Thách tháng (1 ★ = 1 điểm). Reset ngày 1!", "월간 도전 별 집계 (1 ★ = 1점). 매월 1일 초기화!", "月間チャレンジの星を集計（1★ = 1pt）。毎月1日リセット！", "统计本月挑战星数（1 ★ = 1分），每月1日重置！");
            AddTerm("ui.league.global_reward_claimed_fmt", "Global {0} Reward (Rank #{1}): +{2} Gems!", "Thưởng Global {0} (Hạng #{1}): +{2} Gem!", "글로벌 {0} 보상 (#{1}위): +{2} 젬!", "グローバル {0} 報酬 ({1}位): +{2} ジェム!", "全球榜 {0} 奖励 (第{1}名): +{2} 宝石！");
            AddTerm("ui.league.info_league", "Weekly Challenge stars (1 ★ = 1 pt). Top ranks win Gems!", "Tính sao Thử Thách tuần (1 ★ = 1 điểm). Top cao nhận Ngọc!", "주간 도전 별 집계 (1 ★ = 1점). 상위권 보석 보상!", "週間チャレンジの星を集計（1★ = 1pt）。上位にジェム報酬！", "统计本周挑战星数（1 ★ = 1分），高排名赢宝石！");
            AddTerm("ui.common.internet_required_league", "Internet connection required for Leaderboard!", "Cần kết nối mạng để xem Bảng Xếp Hạng!", "리더보드를 보려면 인터넷 연결이 필요합니다!", "ランキングを見るにはインターネット接続が必要です！", "查看排行榜需要网络连接！");
            AddTerm("ui.common.internet_required_challenge", "Internet connection required for Challenge!", "Cần kết nối mạng để tham gia Thử Thách!", "도전 모드를 이용하려면 인터넷 연결이 필요합니다!", "チャレンジにはインターネット接続が必要です！", "参与挑战模式需要网络连接！");
            AddTerm("DRAGON'S PASS!", "DRAGON'S PASS!", "THẺ RỒNG!", "드래곤 패스!", "ドラゴンパス！", "神龙通行证！");
            AddTerm("ui.shop.dragon_pass_desc",
                "Monthly Package\nBenefits: {0} Gems per day,  Free {1} ADS",
                "Gói tháng\nQuyền lợi: {0} Ngọc mỗi ngày, Miễn {1} quảng cáo",
                "월간 패키지\n혜택: 매일 {0} 보석 지급, 광고 {1}회 면제",
                "月額パッケージ\n特典: 毎日{0}ジェム獲得、広告{1}回免除",
                "月度特权卡\n专属福利：每日领 {0} 宝石，免 {1} 次广告");
            AddTerm("ui.shop.owned", "Owned: {0}", "Hiện có: {0}", "보유: {0}", "所持: {0}", "当前拥有：{0}");
            AddTerm("ui.shop.count", "Count: {0}", "Số lượng: {0}", "남은 횟수: {0}", "回数: {0}", "剩余次数：{0}");
            AddTerm("ui.shop.package_1", "Package 1", "Gói 1", "패키지 1", "パック 1", "礼包 1");
            AddTerm("ui.shop.package_2", "Package 2", "Gói 2", "패키지 2", "パック 2", "礼包 2");
            AddTerm("ui.shop.package_3", "Package 3", "Gói 3", "패키지 3", "パック 3", "礼包 3");
            AddTerm("ui.shop.sell", "SELL", "GIẢM GIÁ", "할인", "セール", "特惠");
            AddTerm("ui.shop.sale", "SALE", "GIẢM GIÁ", "할인", "セール", "特惠");
            AddTerm("SELL", "SELL", "GIẢM GIÁ", "할인", "セール", "特惠");
            AddTerm("SALE", "SALE", "GIẢM GIÁ", "할인", "セール", "特惠");
            AddTerm("DAILY GIFT!", "DAILY GIFT!", "QUÀ HÀNG NGÀY!", "일일 선물!", "デイリーギフト！", "每日礼包！");

            // --- Boosters Names & Descs ---
            AddTerm("Dragon Storm", "Dragon Storm", "Bão Rồng", "용의 폭풍", "龍の嵐", "神龙风暴");
            AddTerm("Rainbow Fish", "Rainbow Fish", "Cá Cầu Vồng", "무지개 잉어", "虹色の鯉", "彩虹锦鲤");
            AddTerm("Vortex", "Vortex", "Xoáy Nước", "소용돌이", "渦潮", "漩涡");
            AddTerm("DragonStorm", "Dragon Storm", "Bão Rồng", "용의 폭풍", "龍の嵐", "神龙风暴");
            AddTerm("RainbowFish", "Rainbow Fish", "Cá Cầu Vồng", "무지개 잉어", "虹色の鯉", "彩虹锦鲤");
            AddTerm("ui.booster.dragon_storm", "Dragon Storm", "Bão Rồng", "용의 폭풍", "龍の嵐", "神龙风暴");
            AddTerm("ui.booster.rainbow_fish", "Rainbow Fish", "Cá Cầu Vồng", "무지개 잉어", "虹色の鯉", "彩虹锦鲤");
            AddTerm("ui.booster.vortex", "Vortex", "Xoáy Nước", "소용돌이", "渦潮", "漩涡");
            AddTerm("Clears all fish in front of all lanes!",
                "Clears all fish in front of all lanes!",
                "Quét sạch hàng đầu của tất cả các làn cá!",
                "모든 레인 맨 앞줄의 물고기를 한 번에 쓸어버립니다!",
                "全レーンの最前列にいる魚を一掃します！",
                "清除所有泳道最前排的鱼！");
            AddTerm("Pick a task slot to instantly summon matching Koi from the board!",
                "Pick a task slot to instantly summon matching Koi from the board!",
                "Chọn một ô nhiệm vụ để triệu hồi ngay cá Koi cùng màu trên bàn!",
                "과제 슬롯을 선택하면 보드에서 같은 색 비단잉어를 즉시 소환합니다!",
                "任務枠を1つ選ぶと、盤面から同じ色の錦鯉を即座に召喚します！",
                "选择一个任务格，立即从场上召唤同色锦鲤！");
            AddTerm("Converts up to 3 pond fish into Wild Rainbow Koi!",
                "Converts up to 3 pond fish into Wild Rainbow Koi!",
                "Chạm lần lượt tối đa 3 cá trong hồ để hoá phép thành Cá Cầu Vồng đa năng!",
                "연못의 비단잉어를 최대 3마리까지 차례로 터치해 만능 무지개 비단잉어로 축복하세요!",
                "池の錦鯉を最大3匹まで順番にタップして、万能な虹色の錦鯉に変身させます！",
                "依次点击池塘中最多 3 条锦鲤，将其祝福为百搭彩虹锦鲤！");
            AddTerm("Tap a pond fish to bless up to 3 pond Koi into Wild Rainbow Koi!",
                "Tap up to 3 pond Koi one by one to bless them into Wild Rainbow Koi!",
                "Chạm lần lượt tối đa 3 cá trong hồ để hoá phép thành Cá Cầu Vồng đa năng!",
                "연못의 비단잉어를 최대 3마리까지 차례로 터치해 만능 무지개 비단잉어로 축복하세요!",
                "池の錦鯉を最大3匹まで順番にタップして、万能な虹色の錦鯉に変身させます！",
                "依次点击池塘中最多 3 条锦鲤，将其祝福为百搭彩虹锦鲤！");
            AddTerm("Tap up to 3 pond Koi one by one to bless them into Wild Rainbow Koi!",
                "Tap up to 3 pond Koi one by one to bless them into Wild Rainbow Koi!",
                "Chạm lần lượt tối đa 3 cá trong hồ để hoá phép thành Cá Cầu Vồng đa năng!",
                "연못의 비단잉어를 최대 3마리까지 차례로 터치해 만능 무지개 비단잉어로 축복하세요!",
                "池の錦鯉を最大3匹まで順番にタップして、万能な虹色の錦鯉に変身させます！",
                "依次点击池塘中最多 3 条锦鲤，将其祝福为百搭彩虹锦鲤！");
            AddTerm("Recalls fish from pond back to lanes!",
                "Recalls fish from pond back to lanes!",
                "Xáo trộn lại toàn bộ cá và giải phóng mây mù!",
                "모든 물고기를 섞고 안개를 걷어냅니다!",
                "すべての魚をシャッフルし、霧を晴らします！",
                "重新洗牌所有锦鲤并驱散迷雾！");
            AddTerm("Dispels all clouds and smartly reshuffles lane Koi to match tasks!",
                "Dispels all clouds and smartly reshuffles lane Koi to match tasks!",
                "Xua tan mọi đám mây và xáo trộn thông minh cá trên làn để hợp nhiệm vụ!",
                "모든 구름을 걷어내고 과제에 맞게 레인의 비단잉어를 똑똑하게 재배치합니다!",
                "すべての雲を払い、任務に合うようレーンの錦鯉を賢くシャッフルします！",
                "驱散所有云雾，并智能重排泳道中的锦鲤以匹配任务！");

            // --- Boosters In-Game Toast / Reasons ---
            AddTerm("Không còn mục tiêu để chọn!",
                "No valid target to select!",
                "Không còn mục tiêu để chọn!",
                "선택할 수 있는 대상이 없습니다!",
                "選択できる対象がありません！",
                "没有可选择的目标！");
            AddTerm("No valid target to select!",
                "No valid target to select!",
                "Không còn mục tiêu để chọn!",
                "선택할 수 있는 대상이 없습니다!",
                "選択できる対象がありません！",
                "没有可选择的目标！");
            AddTerm("Không có ô nhiệm vụ nào để giải cứu!",
                "No task slots to clear!",
                "Không có ô nhiệm vụ nào để giải cứu!",
                "완료할 수 있는 과제 슬롯이 없습니다!",
                "達成できる任務スロットがありません！",
                "没有可完成的任务槽位！");
            AddTerm("No task slots to clear!",
                "No task slots to clear!",
                "Không có ô nhiệm vụ nào để giải cứu!",
                "완료할 수 있는 과제 슬롯이 없습니다!",
                "達成できる任務スロットがありません！",
                "没有可完成的任务槽位！");
            AddTerm("Hồ cá đang trống! Hãy cho cá vào hồ trước khi dùng.",
                "Pond is empty! Release fish first.",
                "Hồ cá đang trống! Hãy cho cá vào hồ trước khi dùng.",
                "연못이 비어 있습니다! 먼저 물고기를 연못으로 보내세요.",
                "池が空です！先に魚を池へ放流してください。",
                "池塘为空！请先将鱼放入池塘。");
            AddTerm("Pond is empty! Release fish first.",
                "Pond is empty! Release fish first.",
                "Hồ cá đang trống! Hãy cho cá vào hồ trước khi dùng.",
                "연못이 비어 있습니다! 먼저 물고기를 연못으로 보내세요.",
                "池が空です！先に魚を池へ放流してください。",
                "池塘为空！请先将鱼放入池塘。");
            AddTerm("Không có đủ cá để xáo trộn!",
                "Not enough fish to shuffle!",
                "Không có đủ cá để xáo trộn!",
                "섞을 수 있는 물고기가 충분하지 않습니다!",
                "シャッフルできる魚が足りません！",
                "鱼的数量不足，无法洗牌！");
            AddTerm("Not enough fish to shuffle!",
                "Not enough fish to shuffle!",
                "Không có đủ cá để xáo trộn!",
                "섞을 수 있는 물고기가 충분하지 않습니다!",
                "シャッフルできる魚が足りません！",
                "鱼的数量不足，无法洗牌！");

            // --- Toast Messages ---
            AddTerm("Dragon's Pass Activated!", "Dragon's Pass Activated!", "Thẻ Rồng đã được kích hoạt!", "드래곤 패스가 활성화되었습니다!", "ドラゴンパスが有効になりました！", "神龙通行证已激活！");
            AddTerm("Dragon's Pass Activated! (Test Mode)", "Dragon's Pass Activated! (Test Mode)", "Thẻ Rồng đã kích hoạt! (Thử nghiệm)", "드래곤 패스가 활성화되었습니다! (테스트 모드)", "ドラゴンパスが有効になりました！（テストモード）", "神龙通行证已激活！（测试模式）");
            AddTerm("No more free chests today!", "No more free chests today!", "Đã hết rương miễn phí hôm nay!", "오늘의 무료 상자를 모두 받았습니다!", "本日の無料宝箱はもうありません！", "今日免费宝箱已领完！");
            AddTerm("Thank you for your love!", "Thank you for your love!", "Cảm ơn bạn đã yêu thích trò chơi!", "게임을 사랑해 주셔서 감사합니다!", "ご愛顧ありがとうございます！", "感谢您对游戏的喜爱！");
            AddTerm("Thank you for your feedback!", "Thank you for your feedback!", "Cảm ơn phản hồi của bạn!", "소중한 의견 감사합니다!", "貴重なご意見ありがとうございます！", "感谢您的宝贵反馈！");
            AddTerm("Ads Removed! Thank you!", "Ads Removed! Thank you!", "Đã xóa quảng cáo! Cảm ơn bạn!", "광고가 제거되었습니다! 감사합니다!", "広告を削除しました！ありがとうございます！", "已移除广告！感谢支持！");
            AddTerm("Purchase cancelled.", "Purchase cancelled.", "Đã hủy giao dịch.", "구매가 취소되었습니다.", "購入がキャンセルされました。", "购买已取消。");
            AddTerm("Ads Removed! (Test Mode)", "Ads Removed! (Test Mode)", "Đã xóa quảng cáo! (Thử nghiệm)", "광고가 제거되었습니다! (테스트 모드)", "広告を削除しました！（テストモード）", "已移除广告！（测试模式）");
            AddTerm("Restoring purchases...", "Restoring purchases...", "Đang khôi phục giao dịch...", "구매 내역을 복원하는 중...", "購入履歴を復元中...", "正在恢复购买记录...");
            AddTerm("Purchased {0}x {1}!", "Purchased {0}x {1}!", "Đã mua {0}x {1}!", "{1} {0}개 구매 완료!", "{1} ×{0} を購入しました！", "已购买 {0} 个 {1}！");
            AddTerm("Added {0} Gems!", "Added {0} Gems!", "Đã nhận {0} Ngọc!", "보석 {0}개를 획득했습니다!", "ジェム {0}個を獲得しました！", "已获得 {0} 宝石！");
            AddTerm("Added {0} Gems! (Test Mode)", "Added {0} Gems! (Test Mode)", "Đã nhận {0} Ngọc! (Thử nghiệm)", "보석 {0}개를 획득했습니다! (테스트 모드)", "ジェム {0}個を獲得しました！（テストモード）", "已获得 {0} 宝石！（测试模式）");
            AddTerm("Chest Opened! {0}", "Chest Opened! {0}", "Đã mở rương! {0}", "상자 개봉! {0}", "宝箱を開封！ {0}", "已开启宝箱！{0}");
            AddTerm("Claimed {0} {1}!", "Claimed {0} {1}!", "Đã nhận {0} {1}!", "{0} {1} 수령 완료!", "{0} {1} を受け取りました！", "已领取 {0} {1}！");

            // --- Tutorial Texts ---
            AddTerm("Chạm để tiếp tục", "Tap to continue", "Chạm để tiếp tục", "화면을 터치해 계속하기", "タップして続ける", "点击屏幕继续");
            AddTerm("Tap to continue", "Tap to continue", "Chạm để tiếp tục", "화면을 터치해 계속하기", "タップして続ける", "点击屏幕继续");
            AddTerm("Bỏ qua", "Skip", "Bỏ qua", "건너뛰기", "スキップ", "跳过");
            AddTerm("Skip", "Skip", "Bỏ qua", "건너뛰기", "スキップ", "跳过");

            AddTerm("Đưa cá Koi về đúng ô nhiệm vụ để giúp chúng hoá Rồng!",
                "Match Koi fish with their tasks to help them ascend into Dragons!",
                "Đưa cá Koi về đúng ô nhiệm vụ để giúp chúng hoá Rồng!",
                "비단잉어를 알맞은 과제 칸에 맞춰 용으로 승천시키세요!",
                "錦鯉を同じ色の任務枠に合わせて龍へと昇天させましょう！",
                "将锦鲤引导至对应颜色的任务格，助其化为神龙！");
            AddTerm("Match Koi fish with their tasks to help them ascend into Dragons!",
                "Match Koi fish with their tasks to help them ascend into Dragons!",
                "Đưa cá Koi về đúng ô nhiệm vụ để giúp chúng hoá Rồng!",
                "비단잉어를 알맞은 과제 칸에 맞춰 용으로 승천시키세요!",
                "錦鯉を同じ色の任務枠に合わせて龍へと昇天させましょう！",
                "将锦鲤引导至对应颜色的任务格，助其化为神龙！");

            AddTerm("Chạm vào làn để thả con cá đầu tiên xuống hồ.",
                "Tap a lane to send the first fish into the pond.",
                "Chạm vào làn để thả con cá đầu tiên xuống hồ.",
                "레인을 터치하여 첫 번째 물고기를 연못으로 보내세요.",
                "レーンをタップして最初の魚を池へ放流しましょう。",
                "点击一条泳道，将第一条锦鲤放入池塘。");
            AddTerm("Tap a lane to send the first fish into the pond.",
                "Tap a lane to send the first fish into the pond.",
                "Chạm vào làn để thả con cá đầu tiên xuống hồ.",
                "레인을 터치하여 첫 번째 물고기를 연못으로 보내세요.",
                "レーンをタップして最初の魚を池へ放流しましょう。",
                "点击一条泳道，将第一条锦鲤放入池塘。");

            AddTerm("Thả thêm một con nữa nào!",
                "Let's release another one!",
                "Thả thêm một con nữa nào!",
                "한 마리 더 방류해 보세요!",
                "もう一匹放流してみましょう！",
                "再来放流一条吧！");
            AddTerm("Let's release another one!",
                "Let's release another one!",
                "Thả thêm một con nữa nào!",
                "한 마리 더 방류해 보세요!",
                "もう一匹放流してみましょう！",
                "再来放流一条吧！");

            AddTerm("Cá cùng màu với nhiệm vụ sẽ tự bơi vào cổng Rồng.",
                "Fish matching the task will automatically swim into the Dragon Gate.",
                "Cá cùng màu với nhiệm vụ sẽ tự bơi vào cổng Rồng.",
                "과제와 같은 색의 물고기는 자동으로 용문으로 헤엄쳐 들어갑니다.",
                "任務と同じ色の魚は自動的に龍門をくぐっていきます。",
                "与任务同色的锦鲤会自动游入龙门。");
            AddTerm("Fish matching the task will swim through the Dragon Gate.",
                "Fish matching the task will automatically swim into the Dragon Gate.",
                "Cá cùng màu với nhiệm vụ sẽ tự bơi vào cổng Rồng.",
                "과제와 같은 색의 물고기는 자동으로 용문으로 헤엄쳐 들어갑니다.",
                "任務と同じ色の魚は自動的に龍門をくぐっていきます。",
                "与任务同色的锦鲤会自动游入龙门。");

            AddTerm("Hồ có sức chứa giới hạn – đừng để hồ bị đầy nhé!",
                "The pond has limited capacity – don't let it overflow!",
                "Hồ có sức chứa giới hạn – đừng để hồ bị đầy nhé!",
                "연못의 수용량은 한정되어 있습니다 – 가득 차지 않게 조심하세요!",
                "池の容量には限りがあります――あふれないよう注意しましょう！",
                "池塘容量有限——小心别让池塘装满溢出了！");
            AddTerm("The pond has limited capacity – don't let it overflow!",
                "The pond has limited capacity – don't let it overflow!",
                "Hồ có sức chứa giới hạn – đừng để hồ bị đầy nhé!",
                "연못의 수용량은 한정되어 있습니다 – 가득 차지 않게 조심하세요!",
                "池の容量には限りがあります――あふれないよう注意しましょう！",
                "池塘容量有限——小心别让池塘装满溢出了！");

            AddTerm("Cá trong mây sẽ lộ màu khi lên đầu hàng.",
                "Fish hidden in clouds reveal their color at the front.",
                "Cá trong mây sẽ lộ màu khi lên đầu hàng.",
                "구름 속 물고기는 줄의 맨 앞에 오면 색깔이 드러납니다.",
                "雲に隠れた魚は先頭に来ると色が現れます。",
                "云雾中的锦鲤游到最前排时会显露颜色。");
            AddTerm("Fish hidden in mist reveal their color at the front.",
                "Fish hidden in clouds reveal their color at the front.",
                "Cá trong mây sẽ lộ màu khi lên đầu hàng.",
                "구름 속 물고기는 줄의 맨 앞에 오면 색깔이 드러납니다.",
                "雲に隠れた魚は先頭に来ると色が現れます。",
                "云雾中的锦鲤游到最前排时会显露颜色。");

            AddTerm("Hang nước ngầm: mỗi khi con cá phía trước rời đi, hang sẽ đẩy ra một con mới cho đến khi hết.",
                "Underground cave: spawns a new fish each time the fish in front leaves, until empty.",
                "Hang nước ngầm: mỗi khi con cá phía trước rời đi, hang sẽ đẩy ra một con mới cho đến khi hết.",
                "지하 수로 동굴: 앞의 물고기가 떠날 때마다 빌 때까지 새 물고기를 내보냅니다.",
                "地下水洞：前の魚が離れるたび、空になるまで新しい魚を送り出します。",
                "地下暗洞：每当前面的鱼离开，洞口就会送出一条新鱼，直到清空为止。");
            AddTerm("Underground cave: spawns a new fish each time one leaves until empty.",
                "Underground cave: spawns a new fish each time the fish in front leaves, until empty.",
                "Hang nước ngầm: mỗi khi con cá phía trước rời đi, hang sẽ đẩy ra một con mới cho đến khi hết.",
                "지하 수로 동굴: 앞의 물고기가 떠날 때마다 빌 때까지 새 물고기를 내보냅니다.",
                "地下水洞：前の魚が離れるたび、空になるまで新しい魚を送り出します。",
                "地下暗洞：每当前面的鱼离开，洞口就会送出一条新鱼，直到清空为止。");

            AddTerm("Cọc trúc phong thuỷ chặn làn này. Hoàn thành ô nhiệm vụ được nối dây để mở khoá!",
                "Bamboo fence blocks this lane. Complete the linked task to unlock!",
                "Cọc trúc phong thuỷ chặn làn này. Hoàn thành ô nhiệm vụ được nối dây để mở khoá!",
                "풍수 대나무 말뚝이 이 레인을 막고 있습니다. 연결된 과제를 완료해 잠금을 해제하세요!",
                "風水の竹柵がこのレーンを塞いでいます。繋がれた任務を達成して解放しましょう！",
                "风水竹栅拦住了此泳道，完成相连的任务格即可解锁！");
            AddTerm("Bamboo fence blocks this lane. Complete the linked task to unlock!",
                "Bamboo fence blocks this lane. Complete the linked task to unlock!",
                "Cọc trúc phong thuỷ chặn làn này. Hoàn thành ô nhiệm vụ được nối dây để mở khoá!",
                "풍수 대나무 말뚝이 이 레인을 막고 있습니다. 연결된 과제를 완료해 잠금을 해제하세요!",
                "風水の竹柵がこのレーンを塞いでいます。繋がれた任務を達成して解放しましょう！",
                "风水竹栅拦住了此泳道，完成相连的任务格即可解锁！");

            AddTerm("Chọn một ô nhiệm vụ – Rồng sẽ hoàn thành nó ngay lập tức!",
                "Select a task slot – the Dragon will finish it immediately!",
                "Chọn một ô nhiệm vụ – Rồng sẽ hoàn thành nó ngay lập tức!",
                "과제 칸을 하나 선택하세요 – 용이 즉시 완료해 줍니다!",
                "任務枠を1つ選んでください――龍が即座に達成してくれます！",
                "选择一个任务格——神龙将立即帮你完成它！");
            AddTerm("Select a task slot – the Dragon will finish it immediately!",
                "Select a task slot – the Dragon will finish it immediately!",
                "Chọn một ô nhiệm vụ – Rồng sẽ hoàn thành nó ngay lập tức!",
                "과제 칸을 하나 선택하세요 – 용이 즉시 완료해 줍니다!",
                "任務枠を1つ選んでください――龍が即座に達成してくれます！",
                "选择一个任务格——神龙将立即帮你完成它！");

            AddTerm("Chọn cá trong hồ để biến chúng thành cá Cầu Vồng – hợp với mọi nhiệm vụ!",
                "Select fish in the pond to make them Rainbow Koi – matching any task!",
                "Chọn cá trong hồ để biến chúng thành cá Cầu Vồng – hợp với mọi nhiệm vụ!",
                "연못의 물고기를 선택해 무지개 잉어로 바꾸세요 – 모든 과제와 일치합니다!",
                "池の魚を選んで虹色の鯉に変えましょう――どの任務にも合致するようになります！",
                "选择池塘中的锦鲤变为彩虹锦鲤——可匹配任意颜色的任务！");
            AddTerm("Select fish in the pond to make them Rainbow Koi – matching any task!",
                "Select fish in the pond to make them Rainbow Koi – matching any task!",
                "Chọn cá trong hồ để biến chúng thành cá Cầu Vồng – hợp với mọi nhiệm vụ!",
                "연못의 물고기를 선택해 무지개 잉어로 바꾸세요 – 모든 과제와 일치합니다!",
                "池の魚を選んで虹色の鯉に変えましょう――どの任務にも合致するようになります！",
                "选择池塘中的锦鲤变为彩虹锦鲤——可匹配任意颜色的任务！");

            AddTerm("Chạm lần lượt tối đa 3 cá trong hồ để biến chúng thành cá Cầu Vồng – hợp với mọi nhiệm vụ!",
                "Tap up to 3 fish in the pond one by one to turn them into Rainbow Koi – matching any task!",
                "Chạm lần lượt tối đa 3 cá trong hồ để biến chúng thành cá Cầu Vồng – hợp với mọi nhiệm vụ!",
                "연못의 물고기를 최대 3마리까지 차례로 터치해 무지개 잉어로 바꾸세요 – 모든 과제와 일치합니다!",
                "池の魚を最大3匹まで順番にタップして虹色の鯉に変えましょう――どの任務にも合致します！",
                "依次点击池塘中最多 3 条锦鲤，将其变为可匹配任意任务的彩虹锦鲤！");
            AddTerm("Tap up to 3 fish in the pond one by one to turn them into Rainbow Koi – matching any task!",
                "Tap up to 3 fish in the pond one by one to turn them into Rainbow Koi – matching any task!",
                "Chạm lần lượt tối đa 3 cá trong hồ để biến chúng thành cá Cầu Vồng – hợp với mọi nhiệm vụ!",
                "연못의 물고기를 최대 3마리까지 차례로 터치해 무지개 잉어로 바꾸세요 – 모든 과제와 일치합니다!",
                "池の魚を最大3匹まで順番にタップして虹色の鯉に変えましょう――どの任務にも合致します！",
                "依次点击池塘中最多 3 条锦鲤，将其变为可匹配任意任务的彩虹锦鲤！");

            AddTerm("Vuốt mặt nước theo chiều bơi để giúp cá Koi bơi nhanh hơn!",
                "Swipe the water along the swimming direction to speed up the Koi!",
                "Vuốt mặt nước theo chiều bơi để giúp cá Koi bơi nhanh hơn!",
                "헤엄치는 방향으로 수면을 스와이프하면 비단잉어가 더 빨리 헤엄칩니다!",
                "泳ぐ方向に水面をスワイプすると、錦鯉の泳ぐ速度が上がります！",
                "顺着游动方向滑动水面，可让锦鲤加速游动！");
            AddTerm("Swipe the water along the swimming direction to speed up the Koi!",
                "Swipe the water along the swimming direction to speed up the Koi!",
                "Vuốt mặt nước theo chiều bơi để giúp cá Koi bơi nhanh hơn!",
                "헤엄치는 방향으로 수면을 스와이프하면 비단잉어가 더 빨리 헤엄칩니다!",
                "泳ぐ方向に水面をスワイプすると、錦鯉の泳ぐ速度が上がります！",
                "顺着游动方向滑动水面，可让锦鲤加速游动！");

            AddTerm("Vuốt ngược chiều bơi để đàn cá quay đầu đổi hướng!",
                "Swipe against the swimming direction to make the fish turn around!",
                "Vuốt ngược chiều bơi để đàn cá quay đầu đổi hướng!",
                "반대 방향으로 수면을 스와이프하면 물고기 무리가 방향을 바꿉니다!",
                "逆方向に水面をスワイプすると、錦鯉たちが向きを変えて反対へ泳ぎます！",
                "逆着游动方向滑动水面，即可让鱼群调头转向！");
            AddTerm("Swipe against the swimming direction to make the fish turn around!",
                "Swipe against the swimming direction to make the fish turn around!",
                "Vuốt ngược chiều bơi để đàn cá quay đầu đổi hướng!",
                "반대 방향으로 수면을 스와이프하면 물고기 무리가 방향을 바꿉니다!",
                "逆方向に水面をスワイプすると、錦鯉たちが向きを変えて反対へ泳ぎます！",
                "逆着游动方向滑动水面，即可让鱼群调头转向！");

            AddTerm("Đàn cá đồng tâm được nối dây linh khí sẽ cùng nhau phóng xuống hồ! Hãy chừa đủ chỗ trống trong hồ cho cả đàn nhé.",
                "Linked Spirit School fish leap into the pond together! Make sure the pond has enough free space for the whole school.",
                "Đàn cá đồng tâm được nối dây linh khí sẽ cùng nhau phóng xuống hồ! Hãy chừa đủ chỗ trống trong hồ cho cả đàn nhé.",
                "영기 줄로 이어진 한마음 물고기 무리는 함께 연못으로 뛰어듭니다! 무리 전체가 들어갈 수 있도록 연못에 빈자리를 남겨 두세요.",
                "霊気の糸で繋がれた魚群は一緒に池へ飛び込みます！群れ全体が入るよう、池の空き容量に注意しましょう。",
                "灵气相连的同心鱼群会一同跃入池塘！请确保池塘预留足够的空位容纳整群锦鲤。");
            AddTerm("Linked Spirit School fish leap into the pond together! Make sure the pond has enough free space for the whole school.",
                "Linked Spirit School fish leap into the pond together! Make sure the pond has enough free space for the whole school.",
                "Đàn cá đồng tâm được nối dây linh khí sẽ cùng nhau phóng xuống hồ! Hãy chừa đủ chỗ trống trong hồ cho cả đàn nhé.",
                "영기 줄로 이어진 한마음 물고기 무리는 함께 연못으로 뛰어듭니다! 무리 전체가 들어갈 수 있도록 연못에 빈자리를 남겨 두세요.",
                "霊気の糸で繋がれた魚群は一緒に池へ飛び込みます！群れ全体が入るよう、池の空き容量に注意しましょう。",
                "灵气相连的同心鱼群会一同跃入池塘！请确保池塘预留足够的空位容纳整群锦鲤。");

            AddTerm("Mở khoá {boosterName}! Chạm để dùng thử miễn phí.",
                "Unlocked {boosterName}! Tap to try for free.",
                "Mở khoá {boosterName}! Chạm để dùng thử miễn phí.",
                "{boosterName} 잠금 해제! 터치해서 무료로 사용해 보세요.",
                "{boosterName} を解放しました！タップして無料でお試しください。",
                "已解锁 {boosterName}！点击即可免费试用。");
            AddTerm("Unlocked {boosterName}! Tap to try for free.",
                "Unlocked {boosterName}! Tap to try for free.",
                "Mở khoá {boosterName}! Chạm để dùng thử miễn phí.",
                "{boosterName} 잠금 해제! 터치해서 무료로 사용해 보세요.",
                "{boosterName} を解放しました！タップして無料でお試しください。",
                "已解锁 {boosterName}！点击即可免费试用。");

            PopulateFishCollectionTerms();
            RegisterExtendedUiTerms((k, en, vi, ko, ja, zh) => AddTerm(k, en, vi, ko, ja, zh));

            RebuildLookup();
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
            Debug.Log($"[LocalizationDatabase] Populated standard terms. Total entries: {entries.Count}");
        }

        private void PopulateFishCollectionTerms()
        {
            AddTerm("ui.fish_collection.title", "COLLECTION", "BỘ SƯU TẬP", "컬렉션", "コレクション", "收藏馆");
            AddTerm("ui.fish_unlock.title", "NEW KOI!", "CÁ KOI MỚI!", "새로운 잉어!", "新しい鯉！", "新锦鲤！");
            AddTerm("ui.fish_unlock.desc", "Unlocked Koi!", "Đã mở khóa cá Koi!", "잉어를 잠금 해제했습니다!", "鯉を解放しました！", "已解锁锦鲤！");
            AddTerm("ui.fish_unlock.title_new", "NEW FISH UNLOCKED!", "MỞ KHÓA CÁ MỚI!", "새 비단잉어 잠금 해제!", "新しい錦鯉を解放！", "解锁新锦鲤！");
            AddTerm("ui.fish_unlock.title_info", "KOI FISH INFO", "THÔNG TIN CÁ KOI", "비단잉어 정보", "錦鯉の情報", "锦鲤详情");
            AddTerm("ui.fish_unlock.claim_gems", "CLAIM +{0} GEMS", "NHẬN +{0} NGỌC", "보석 +{0} 받기", "ジェム +{0} 受取", "领取 +{0} 宝石");
            AddTerm("ui.fish_unlock.close", "CLOSE", "ĐÓNG", "닫기", "閉じる", "关闭");
            AddTerm("ui.sanctuary.title", "KOI SANCTUARY", "THÁNH ĐỊA KOI", "잉어 성소", "鯉の聖域", "锦鲤圣地");
            AddTerm("ui.sanctuary.mythic", "MYTHIC", "THẦN THOẠI", "신화", "神話", "神话");
            AddTerm("ui.sanctuary.tab_single", "Single ({0})", "Đơn sắc ({0})", "단색 ({0})", "単色 ({0})", "单色 ({0})");
            AddTerm("ui.sanctuary.tab_bicolor", "Bi-Color ({0})", "Nhị sắc ({0})", "이색 ({0})", "二色 ({0})", "双色 ({0})");
            AddTerm("ui.sanctuary.summoned_fmt", "SUMMONED ({0}/{1})", "ĐÃ TRIỆU HỒI ({0}/{1})", "소환됨 ({0}/{1})", "召喚中 ({0}/{1})", "已召唤 ({0}/{1})");
            AddTerm("ui.sanctuary.total_bonus_fmt", "Total +{0}% Gems", "Tổng +{0}% Ngọc", "총 +{0}% 보석", "合計 +{0}% ジェム", "总计 +{0}% 宝石");
            AddTerm("ui.sanctuary.rewards", "REWARDS", "PHẦN THƯỞNG", "보상", "報酬", "奖励");
            AddTerm("ui.sanctuary.reward_gems_fmt", "+{0} Gems", "+{0} Ngọc", "+{0} 보석", "+{0} ジェム", "+{0} 宝石");
            AddTerm("ui.sanctuary.card_gems_fmt", "+{0}% Gems", "+{0}% Ngọc", "+{0}% 보석", "+{0}% ジェム", "+{0}% 宝石");
            AddTerm("ui.sanctuary.status_claimed", "Claimed", "Đã nhận", "수령 완료", "受取済", "已领取");
            AddTerm("ui.sanctuary.status_unlock", "Unlock", "Mở khóa", "잠금 해제", "解放", "解锁");
            AddTerm("ui.sanctuary.pond_plus1_time", "Pond +1 ({0})", "Hồ +1 ({0})", "연못 +1 ({0})", "池+1 ({0})", "池位+1 ({0})");
            AddTerm("ui.sanctuary.pond_plus1_spin", "Pond +1 Slot (Lucky Spin)", "+1 Ô Hồ (Vòng quay)", "연못 +1 슬롯 (룰렛)", "池枠+1 (スピン)", "池位+1（幸运转盘）");
            AddTerm("ui.sanctuary.gems_on_win_fmt", "+{0}% Gems on Win", "+{0}% Ngọc khi thắng", "승리 시 보석 +{0}%", "勝利時ジェム +{0}%", "胜利宝石 +{0}%");
            AddTerm("ui.sanctuary.bless", "BLESS", "CHÚC PHÚC", "축복", "祝福", "祝福");
            AddTerm("ui.sanctuary.blessed", "BLESSED", "ĐÃ CHÚC PHÚC", "축복 완료", "祝福済", "已祝福");
            AddTerm("ui.sanctuary.summon_upper", "SUMMON", "TRIỆU HỒI", "소환", "召喚", "召唤");
            AddTerm("ui.sanctuary.recall_upper", "RECALL", "THU HỒI", "소환 해제", "戻す", "召回");
            AddTerm("ui.sanctuary.rainbow_short", "Rainbow", "Cầu Vồng", "무지개", "虹色", "彩虹");
            AddTerm("ui.fish_collection.level_lock", "Lv. {0}", "Màn {0}", "Lv. {0}", "Lv. {0}", "第{0}关");
            AddTerm("ui.fish_collection.grafting_rate", "Success rate: {0}%", "Tỉ lệ thành công: {0}%", "성공 확률: {0}%", "成功率: {0}%", "成功率：{0}%");
            AddTerm("ui.fish_collection.blessing", "BLESSING", "CHÚC PHÚC", "축복", "祝福", "祝福");
            AddTerm("ui.fish_collection.grafting_success", "Blessing successful!", "Chúc phúc thành công!", "축복 성공!", "祝福に成功しました！", "祝福成功！");
            AddTerm("ui.fish_collection.grafting_failed", "Blessing failed, please try again!", "Chúc phúc thất bại, hãy thử lại!", "축복에 실패했습니다. 다시 시도해 주세요!", "祝福に失敗しました。もう一度お試しください！", "祝福失败，请再试一次！");
            AddTerm("ui.fish_collection.recall", "Recall", "Thu hồi", "회수", "回収", "收回");
            AddTerm("ui.fish_collection.summon_fmt", "Summon\n({0}/{1})", "Triệu hồi\n({0}/{1})", "소환\n({0}/{1})", "召喚\n({0}/{1})", "召唤\n({0}/{1})");
            AddTerm("ui.fish_collection.pond_full_fmt", "Pond is full ({0}/{1})!", "Hồ đã đầy ({0}/{1})!", "연못이 가득 찼습니다 ({0}/{1})!", "池がいっぱいです（{0}/{1}）！", "池塘已满（{0}/{1}）！");
            AddTerm("ui.fish_collection.blessing_step_fmt", "Energy gathered ({0}/{1})!", "Tụ khí thành công ({0}/{1})!", "영기 축적 성공 ({0}/{1})!", "霊気蓄積成功（{0}/{1}）！", "聚灵成功（{0}/{1}）！");
            AddTerm("ui.fish_collection.energy_step_fmt", "SPIRIT  {0}/{1}", "LINH KHÍ  {0}/{1}", "영기  {0}/{1}", "霊気  {0}/{1}", "灵气  {0}/{1}");
            AddTerm("ui.fish_collection.energy_full_fmt", "MAXED  {0}/{1}", "VIÊN MÃN  {0}/{1}", "원만  {0}/{1}", "円満  {0}/{1}", "圆满  {0}/{1}");
            AddTerm("ui.fish_collection.rainbow_free", "GOLDEN KOI - FREE", "KIM NGƯ - MIỄN PHÍ", "금어 - 무료", "金魚 - 無料", "金鱼 - 免费");
            AddTerm("ui.fish_collection.gem_bonus_fmt", "+{0}% Gems", "+{0}% Ngọc", "+{0}% 보석", "+{0}% ジェム", "+{0}% 宝石");
            AddTerm("ui.fish_collection.rainbow_buff_fmt", "+{0} Pond ({1})", "+{0} Sức chứa ({1})", "+{0} 연못 용량 ({1})", "+{0} 池容量 ({1})", "+{0} 池塘容量 ({1})");
            AddTerm("ui.fish_collection.combo_buff_fmt", "+{0}% Gems - +{1} Pond ({2})", "+{0}% Ngọc - +{1} Hồ ({2})", "+{0}% 보석 - +{1} 연못 ({2})", "+{0}% ジェム - +{1} 池 ({2})", "+{0}% 宝石 - +{1} 池塘 ({2})");
            AddTerm("ui.fish_collection.rainbow_expiry_fmt", "+{0} Pond  -  Expires: {1}", "+{0} Sức chứa hồ  -  HSD: {1}", "+{0} 연못 용량  -  만료: {1}", "+{0} 池容量  -  期限: {1}", "+{0} 池塘容量  -  有效期: {1}");
            AddTerm("ui.fish_collection.rainbow_hsd_fmt", "EXPIRES: {0}", "HSD: {0}", "만료: {0}", "期限: {0}", "有效期: {0}");
            AddTerm("ui.fish_collection.rainbow_reward_pill_fmt", "+{0} Pond Capacity", "+{0} Sức chứa hồ", "+{0} 연못 용량", "+{0} 池容量", "+{0} 池塘容量");
            AddTerm("ui.fish_collection.total_bonus_fmt", "Total Blessing: +{0}% Gems", "Tổng chúc phúc: +{0}% Ngọc", "총 축복: +{0}% 보석", "祝福合計: +{0}% ジェム", "祝福总计: +{0}% 宝石");

            var fishData = new (int id, string viTitle, string enTitle, string koTitle, string jaTitle, string zhTitle, string viDesc, string enDesc, string koDesc, string jaDesc, string zhDesc)[]
            {
                (0, "Hỷ Khánh Cát Tường", "Auspicious Fortune", "희경길상", "喜慶吉祥", "喜庆吉祥",
                    "Biểu tượng của may mắn, hỷ sự, xua đuổi tà ma; mang năng lượng tích cực tối cao, lòng dũng cảm và sự chính trực.",
                    "Symbol of good fortune and joyous occasions, warding off misfortune; brings supreme positive energy, courage, and integrity.",
                    "행운과 경사의 상징으로 액운을 물리치며, 지고한 긍정 에너지와 용기, 곧은 성정을 가져다줍니다.",
                    "幸運と慶事の象徴として厄を払い、至高の正の気と勇気、そして誠実さをもたらします。",
                    "象征幸运与喜事，驱邪避凶；带来至高正能量、勇气与正直之心。"),
                (1, "Hoàng Kim Quyền Uy", "Golden Majesty", "황금의 권위", "黄金の権威", "黄金权威",
                    "Mang năng lượng của sự bề thế, quyền uy, vinh hoa phú quý và nền móng gia tộc vững chãi.",
                    "Carries the energy of prestige, authority, prosperous wealth, and an unshakable family foundation.",
                    "위엄과 권위, 부귀영화, 그리고 흔들리지 않는 가문의 기틀이 되는 기운을 품고 있습니다.",
                    "威厳と権威、富貴栄華、そして揺るぎない一族の礎となる気を宿しています。",
                    "蕴含威望、权威、荣华富贵与稳固家业基石的能量。"),
                (2, "Đại Cát Đại Lợi", "Great Prosperity", "대길대리", "大吉大利", "大吉大利",
                    "Tượng trưng cho sự sinh sôi nảy nở, gia đình êm ấm và vạn sự hanh thông.",
                    "Represents fruitful abundance, family harmony, and boundless smooth fortune.",
                    "풍요로운 번영과 화목한 가정, 만사가 순조롭게 풀리는 복된 기운을 상징합니다.",
                    "豊かな繁栄と穏やかな家庭、万事が滞りなく進む福徳を象徴します。",
                    "象征生生不息、家庭和睦与万事顺遂。"),
                (3, "Thanh Xuân Trường Thọ", "Everlasting Vitality", "청춘장수", "青春長寿", "青春长寿",
                    "Biểu tượng của sự đâm chồi nảy lộc, sức khỏe dồi dào, tinh thần kiên trì và phát triển không ngừng.",
                    "Symbol of flourishing growth, abundant health, perseverance, and continuous renewal.",
                    "새싹이 돋아나는 생명력과 넘치는 건강, 굴하지 않는 끈기와 끊임없는 성장을 상징합니다.",
                    "芽吹く生命力と満ち溢れる健康、不屈の粘り強さと絶え間ない成長の象徴です。",
                    "象征欣欣向荣、身体健康、坚韧精神与不断成长。"),
                (4, "Thiên Thanh Chí Lớn", "Boundless Ambition", "푸른 하늘의 큰 뜻", "蒼天の大志", "青天大志",
                    "Tượng trưng cho chí hướng tự do, lòng trung thành, phẩm chất kiên định và tâm trí sáng suốt.",
                    "Represents high aspirations, unwavering loyalty, steadfast character, and a clear mind.",
                    "자유로운 대의와 변치 않는 충성심, 굳건한 의지와 맑고 명철한 정신을 상징합니다.",
                    "自由な志と揺るぎない忠誠心、堅固な意志と澄み渡る明晰な心を象徴します。",
                    "象征自由志向、忠诚品格、坚定意志与澄澈心境。"),
                (5, "Tử Khí Đông Lai", "Noble Auspice", "자기동래", "紫気東来", "紫气东来",
                    "Biểu thị cho phúc khí cao quý, địa vị tôn quý, sự thông tuệ và nét thanh lịch ẩn mình.",
                    "Reflects royal grace, esteemed prestige, profound wisdom, and subtle elegance.",
                    "고귀한 복덕과 존귀한 지위, 깊은 지혜와 은은하게 빛나는 품격을 나타냅니다.",
                    "高貴な福気と尊い地位、深い知恵と内に秘めた優雅さを表します。",
                    "寓意高贵福气、尊崇地位、深厚智慧与内敛优雅。"),
                (6, "Duyên Lành Khởi Sắc", "Blossoming Serendipity", "피어나는 좋은 인연", "良縁開花", "良缘初绽",
                    "Tượng trưng cho nhân duyên tốt đẹp, sự hòa hợp trong các mối quan hệ, mang lại sinh khí nhẹ nhàng và khởi đầu đầy hy vọng.",
                    "Symbol of sweet serendipity, harmonious bonds, gentle vitality, and hopeful new beginnings.",
                    "아름다운 인연과 관계의 조화를 상징하며, 온화한 생기와 희망찬 새 출발을 가져다줍니다.",
                    "素晴らしいご縁と人間関係の調和を象徴し、穏やかな生気と希望に満ちた新たな門出をもたらします。",
                    "象征美好姻缘与人际和谐，带来温柔生机与充满希望的新开端。"),
                (7, "Cá Chép Hóa Rồng", "Ascending Dragon", "어변성룡", "鯉の滝登り", "鱼跃龙门",
                    "Biểu tượng vượt Vũ Môn; đại diện cho học hành đỗ đạt, bứt phá giới hạn và thăng tiến danh vọng tột bậc.",
                    "Symbol of leaping the Dragon Gate; embodies academic brilliance, breaking boundaries, and triumphant ascent.",
                    "용문을 뛰어넘는 상징으로, 학업 성취와 한계를 돌파하는 도약, 드높은 명예의 상승을 뜻합니다.",
                    "龍門を越える象徴であり、学業成就、限界の突破、そして輝かしい立身出世をもたらします。",
                    "象征跃过禹门；寓意金榜题名、突破极限与名望巅峰。"),
                (8, "Hậu Vận Viên Mãn", "Golden Horizon", "원만한 노후의 복", "円満な晩年", "晚年圆满",
                    "Mang lại sự an nhàn, ấm êm khi về già, con cháu sum vầy và của cải tích lũy bền vững.",
                    "Brings tranquil peace in mature years, loving family gatherings, and enduring accumulated wealth.",
                    "노년의 평안함과 따스한 여유, 자손의 단란한 화합과 오랫동안 이어지는 재물을 안겨줍니다.",
                    "老後の安寧と穏やかな暮らし、子孫との団欒、そして末永く続く財の蓄積をもたらします。",
                    "带来晚年安逸闲适、儿孙满堂与长久稳固的财富积累。"),
                (9, "Mộc Sinh Hỏa Lộc", "Flourishing Fire", "목생화록", "木生火禄", "木生火禄",
                    "Tượng trưng cho cơ thể dẻo dai, sức sống mãnh liệt, không bệnh tật và nguồn năng lượng sáng tạo vô hạn.",
                    "Represents a resilient body, boundless vitality, robust health, and infinite creative energy.",
                    "강인하고 유연한 신체와 왕성한 생명력, 무병장수와 무한한 창조 에너지를 상징합니다.",
                    "しなやかで強靭な体と旺盛な生命力、無病息災と無限の創造エネルギーを象徴します。",
                    "象征强健体魄、旺盛生命力、无病无灾与无限创造力。"),
                (10, "Âm Dương Điều Hòa", "Cosmic Equilibrium", "음양조화", "陰陽調和", "阴阳调和",
                    "Tạo sự cân bằng hoàn hảo giữa những thái cực đối lập; đại diện cho bản lĩnh hóa giải xung đột, biến nguy thành an.",
                    "Creates perfect balance between opposing forces; embodies the resilience to resolve conflicts and turn peril into peace.",
                    "대립하는 양극 사이의 완벽한 균형을 이루며, 갈등을 풀고 위기를 평안으로 바꾸는 지혜를 상징합니다.",
                    "対立する両極の完全な調和を生み出し、葛藤を解きほぐして危機を安泰へと転じる器量を表します。",
                    "在两极对立间达到完美平衡；象征化解冲突、转危为安的魄力。"),
                (11, "Vinh Hoa Khải Hoàn", "Triumphant Glory", "영화로운 개선", "栄華凱旋", "荣华凯旋",
                    "Biểu thị cho quyền lực tối thượng, địa vị xã hội đỉnh cao, tiếng tăm vang dội và sự kính trọng của người đời.",
                    "Represents supreme power, apex social prestige, renowned honor, and enduring respect.",
                    "최고의 권력과 드높은 사회적 지위, 널리 울려 퍼지는 명성과 세상 사람들의 존경을 뜻합니다.",
                    "至高の権力と頂点の社会的地位、轟く名声、そして世の人々からの深い敬意を表します。",
                    "寓意至高权力、巅峰社会地位、名扬四海与世人敬重。"),
                (12, "Xuân Phong Đắc Ý", "Joyful Spring Breeze", "춘풍득의", "春風得意", "春风得意",
                    "Mang lại điềm lành, tinh thần vui vẻ, hân hoan và gia đạo luôn tràn ngập tiếng cười.",
                    "Brings good omens, joyful high spirits, cheerfulness, and a home filled with warmth and laughter.",
                    "길한 징조와 기쁘고 활기찬 마음가짐, 언제나 웃음꽃이 피어나는 화목한 가정을 가져다줍니다.",
                    "吉兆と喜びに満ちた晴れやかな心をもたらし、家庭に絶え間ない笑顔を運びます。",
                    "带来吉祥征兆与愉悦欢畅的心境，令家门常满欢声笑语。"),
                (13, "Hổ Phách Chiêu Tài", "Amber Treasure", "호박초재", "琥珀招財", "琥珀招财",
                    "Xua đuổi năng lượng xấu, chiêu nạp tài lộc và giữ gìn tài sản bền vững không bị thất thoát.",
                    "Dispels negative energy, attracts wealth and prosperity, and preserves lasting financial stability.",
                    "나쁜 기운을 몰아내고 재물과 복록을 불러들이며, 모은 자산을 손실 없이 탄탄히 지켜줍니다.",
                    "邪気を払い、財運と福禄を招き入れ、築いた資産を損なうことなく堅固に守ります。",
                    "驱散负面气场，广纳财禄，稳固守财不流失。"),
                (14, "Tùng Trúc Kiên Cường", "Resilient Bamboo", "송죽의 절개", "松竹の気骨", "松竹坚贞",
                    "Đại diện cho khí chất quân tử ngay thẳng, dẻo dai, bất khuất và sự nghiệp vững chãi trước mọi sóng gió.",
                    "Exemplifies noble integrity, flexible strength, unyielding endurance, and a steadfast career through every storm.",
                    "고결하고 곧은 군자의 기개와 유연한 강인함, 어떠한 풍파에도 흔들리지 않는 탄탄한 업적을 상징합니다.",
                    "潔白で真っ直ぐな君子の気概としなやかな強さ、いかなる荒波にも揺るがない盤石な歩みを体現します。",
                    "代表君子刚直不阿、能屈能伸的气节与风雨不倒的稳固事业。"),
                (15, "Tài Nguyên Quảng Tiến", "Flowing Abundance", "재원광진", "財源広進", "财源广进",
                    "Tiền tài tuôn chảy dồi dào như nước, kinh doanh hanh thông và dòng vốn lưu động thuận lợi.",
                    "Wealth flows abundantly like running water, bringing thriving commerce and smooth financial circulation.",
                    "재물이 물 흐르듯 풍족하게 흘러들며, 사업의 번창과 막힘없는 자금 순환을 가져다줍니다.",
                    "財が川の流れのように豊かに巡り、商売繁盛と滞りのない資金循環をもたらします。",
                    "财如流水滚滚而来，生意兴隆，资金周转顺畅无阻。"),
                (16, "Quý Nhân Phù Trợ", "Benefactor's Grace", "귀인의 보살핌", "貴人の加護", "贵人相助",
                    "Gia tăng trực giác nhạy bén, tâm trí sáng suốt và thu hút quý nhân đồng hành giúp đỡ trong sự nghiệp.",
                    "Enhances sharp intuition, clarity of thought, and attracts helpful benefactors along your path.",
                    "예리한 직관력과 명석한 판단력을 높여주며, 인생과 일에서 도움을 주는 귀한 인연을 끌어당깁니다.",
                    "鋭い直感力と澄んだ思考力を高め、人生や仕事で支えとなる貴人との出会いを引き寄せます。",
                    "增强敏锐直觉与清醒思维，吸引事业途中贵人同行相助。"),
                (17, "Kim Ngọc Mãn Đường", "Hall of Jade & Gold", "금옥만당", "金玉満堂", "金玉满堂",
                    "Giàu sang phú quý đi đôi với hạnh phúc lứa đôi, con cái hiếu thảo, vẹn tròn cả tình lẫn tiền.",
                    "Wealth and nobility intertwined with enduring love, devoted family, and complete fulfillment in heart and fortune.",
                    "부귀영화가 부부의 백년해로와 효도하는 자녀의 복과 어우러져, 사랑과 재물을 모두 온전히 이룹니다.",
                    "富貴栄華と夫婦の幸せ、孝行な子どもたちの恵みが調和し、愛と財の双方を円満に満たします。",
                    "富贵荣华伴随良缘美满、子女孝顺，情与财皆得圆满。"),
                (18, "Cát Tường Bảo Ngọc", "Precious Jade", "길상보옥", "吉祥宝玉", "吉祥宝玉",
                    "Bảo hộ bình an, trấn trạch vững vàng và thu hút những vận may bất ngờ.",
                    "Guards serene peace, stabilizes domestic harmony, and invites miraculous serendipity.",
                    "평안을 수호하고 집안의 터전을 굳건히 다지며, 뜻밖의 기분 좋은 행운을 불러옵니다.",
                    "平安を守護し、家庭の調和を盤石に保ちながら、思いがけない吉運を呼び込みます。",
                    "护佑平安顺遂，稳固镇宅安家，并招来意想不到的好运。"),
                (19, "Hồng Hạc Bay Cao", "Soaring Crane", "비상하는 홍학", "天翔ける丹頂", "红鹤高飞",
                    "Tượng trưng cho chí hướng cao cả, tư duy phóng khoáng và khát vọng vươn tới những giá trị vĩ đại.",
                    "Embodies lofty aspirations, expansive visionary thinking, and the passion to reach great heights.",
                    "드높은 포부와 거침없이 트인 안목, 위대한 가치를 향해 날아오르는 열망을 상징합니다.",
                    "崇高な志と広い視野、そして大いなる理想へと羽ばたく向上心を象徴します。",
                    "象征远大志向、开阔胸襟与追求卓越价值的豪情。"),
                (20, "Tĩnh Tâm An Nhiên", "Serene Twilight", "정심안연", "静心安然", "静心安然",
                    "Giúp rũ bỏ muộn phiền, tìm lại sự thư thái tĩnh tại trong tâm hồn và cân bằng nhịp sống.",
                    "Helps release burdens, restores peaceful serenity to the soul, and harmonizes the rhythm of life.",
                    "근심과 걱정을 내려놓고 마음의 고요한 평온과 삶의 조화로운 균형을 되찾도록 돕습니다.",
                    "憂いや悩みを解き放ち、心の奥底にある静かな安らぎと日々の調和を取り戻してくれます。",
                    "助人放下忧愁烦恼，重拾内心宁静舒泰与生活平衡。"),
                (21, "Phúc Thọ An Khang", "Coral Longevity", "복수안강", "福寿安康", "福寿安康",
                    "Biểu tượng của sức mạnh nội tại và sự trường thọ, chúc phúc sức khỏe bách niên giai lão.",
                    "Symbol of inner endurance and enduring longevity, blessing a life of abundant health and vitality.",
                    "강인한 내면의 힘과 무병장수의 상징으로, 백년해로하는 건강한 삶을 축복합니다.",
                    "内なる力強さと長寿の象徴として、健やかで満ち足りた末永い人生を祝福します。",
                    "象征内在力量与长寿安康，祝福百年偕老、身心健泰。"),
                (22, "Sơn Thủy Hữu Tình", "Verdant Waters", "산수유정", "山水有情", "山水有情",
                    "Đại diện cho cuộc sống tự do tự tại, giao hòa với thiên nhiên cùng tâm tính hiền hòa, nho nhã.",
                    "Represents a carefree life in harmonious unity with nature, paired with a gentle, graceful spirit.",
                    "자연과 어우러져 유유자적 살아가는 자유로운 삶과 온화하고 우아한 성품을 나타냅니다.",
                    "自然と調和して自由気ままに生きる姿と、穏やかで気品あふれる心を象徴します。",
                    "代表自在逍遥的生活，与自然和谐相融，性情温和儒雅。"),
                (23, "Lan Bản Quân Tử", "Noble Orchid", "난초 군자", "蘭の君子", "兰本君子",
                    "Tôn vinh phẩm giá thanh cao, học vấn uyên bác và phong cách sống tinh tế, thoát tục.",
                    "Honors elevated dignity, scholarly erudition, and a refined, transcendent way of living.",
                    "고결한 품격과 깊은 학식, 속세를 초월한 세련되고 우아한 삶의 태도를 기립니다.",
                    "気高い品格と深い学識、俗世を離れた洗練された雅な生き方を称えます。",
                    "彰显高洁品格、渊博学识与超然脱俗的精致人生格调。"),
                (24, "Cư Trần Bất Nhiễm", "Pure Lotus", "거진불염", "清浄の蓮", "居尘不染",
                    "Thanh lọc năng lượng xấu, giữ tâm thanh tịnh, hướng thiện, giác ngộ và giàu lòng vị tha.",
                    "Cleanses negative aura, preserves a pure unblemished heart, inspiring compassion, and gentle enlightenment.",
                    "나쁜 기운을 정화하고 티 없이 맑은 마음을 지켜주며, 선한 뜻과 깨달음, 너그러운 자비심을 일깨웁니다.",
                    "邪気を浄化し、曇りのない清らかな心を保ち、慈悲と悟りへの優しさを育みます。",
                    "净化负能量，守护澄明心境，激发向善、觉悟与宽厚慈悲之心。"),
                (25, "Thâm Tàng Bất Lộ", "Deep Sea Wisdom", "심장불로", "深蔵不露", "深藏不露",
                    "Biểu trưng cho trí tuệ sâu rộng nhưng khiêm nhường, kín đáo; giúp gia tăng sự tập trung cao độ trong học thuật và nghiên cứu.",
                    "Represents profound wisdom held with humble discretion; fosters deep focus in intellect and study.",
                    "깊고 넓지만 겸손하게 감춘 지혜를 상징하며, 학문과 탐구에서 높은 집중력을 이끌어 줍니다.",
                    "深遠でありながら謙虚に秘めた知恵を象徴し、学びや探究における深い集中力を高めます。",
                    "象征渊博而谦逊内敛的智慧；助你在学问与钻研中高度专注。"),
                (26, "Thanh Vân Đắc Lộ", "Soaring Clouds", "청운득로", "青雲の志", "青云得路",
                    "Tượng trưng cho thi cử đỗ đầu, công danh rộng mở và thăng quan tiến chức suôn sẻ, hiển hách.",
                    "Symbolizes academic triumph, flourishing prestige, and a smooth, illustrious career ascent.",
                    "시험의 장원 급제와 넓게 트이는 출세길, 막힘없이 빛나는 승진과 영달을 상징합니다.",
                    "試験の合格や栄達の道が開けることを象徴し、輝かしく順調な昇進と成功をもたらします。",
                    "象征科考夺魁、功名顺达与步步高升、前程辉煌。"),
                (27, "Gia Hòa Vạn Sự Hưng", "Harmonious Unity", "가화만사성", "家和万事興", "家和万事兴",
                    "Đỉnh cao của hạnh phúc viên mãn: vợ chồng sắt son, gia đình hòa thuận giúp mọi việc hưng thịnh, phát đạt.",
                    "The pinnacle of fulfillment: devotion in marriage, family harmony, fostering boundless prosperity in all endeavors.",
                    "원만한 행복의 절정으로, 부부의 깊은 신의와 화목한 가정이 모든 일의 번영과 번창으로 이어집니다.",
                    "満ち足りた幸福の極みであり、固く結ばれた夫婦の絆と家族の和が、万事の繁栄をもたらします。",
                    "幸福圆满的至高境界：夫妻同心、家庭和睦，助万事兴旺发达。"),
                (28, "Thất Sắc Cát Tường", "Rainbow Blessing", "칠색길상", "七色吉祥", "七彩吉祥",
                    "Vạn sự viên mãn, phúc lộc song toàn, tâm nguyện sở cầu ắt thành hiện thực.",
                    "Boundless fulfillment, dual fortune and prosperity, may every cherished wish come true.",
                    "만사가 원만하고 복과 녹이 함께하며, 마음속 소원이 반드시 이루어지기를 바랍니다.",
                    "万事円満、福禄双全。心に願うことが必ず叶いますように。",
                    "万事圆满，福禄双全，心中所愿皆成现实。")
            };

            foreach (var f in fishData)
            {
                AddTerm($"fish.title.{f.id}", f.enTitle, f.viTitle, f.koTitle, f.jaTitle, f.zhTitle);
                AddTerm($"fish.desc.{f.id}", f.enDesc, f.viDesc, f.koDesc, f.jaDesc, f.zhDesc);
                AddTerm(f.viTitle, f.enTitle, f.viTitle, f.koTitle, f.jaTitle, f.zhTitle);
                AddTerm(f.viDesc, f.enDesc, f.viDesc, f.koDesc, f.jaDesc, f.zhDesc);
            }

            var fishNames = new (int id, string enName, string viName, string koName, string jaName, string zhName, string enShort, string viShort, string koShort, string jaShort, string zhShort)[]
            {
                (0, "Kohaku Red", "Koi Đỏ Kohaku", "코하쿠 레드", "紅白レッド", "红白赤锦鲤", "Red", "Đỏ", "레드", "赤", "赤红"),
                (1, "Yamabuki Gold", "Koi Vàng Yamabuki", "야마부키 골드", "山吹ゴールド", "山吹金锦鲤", "Gold", "Vàng", "골드", "金", "灿金"),
                (2, "Mikan Orange", "Koi Cam Mikan", "미칸 오렌지", "蜜柑オレンジ", "蜜柑橙锦鲤", "Orange", "Cam", "오렌지", "橙", "蜜橙"),
                (3, "Midori Green", "Koi Lục Midori", "미도리 그린", "ミドリグリーン", "翠绿锦鲤", "Green", "Lục", "그린", "緑", "翠绿"),
                (4, "Asagi Blue", "Koi Lam Asagi", "아사기 블루", "浅葱ブルー", "浅葱蓝锦鲤", "Blue", "Lam", "블루", "青", "湛蓝"),
                (5, "Murasaki Purple", "Koi Tím Murasaki", "무라사키 퍼플", "ムラサキパープル", "紫罗兰锦鲤", "Purple", "Tím", "퍼플", "紫", "尊紫"),
                (6, "Sakura Pink", "Koi Hồng Sakura", "사쿠라 핑크", "桜ピンク", "樱粉锦鲤", "Pink", "Hồng", "핑크", "桃", "樱粉"),
                (7, "Kohaku Flame", "Koi Hỏa Diễm", "코하쿠 플레임", "紅白フレイム", "炽焰红金", "Flame", "Hỏa Diễm", "플레임", "炎", "炽焰"),
                (8, "Kohaku Forest", "Koi Rừng Xanh", "코하쿠 포레스트", "紅白フォレスト", "森翠红鳞", "Forest", "Rừng Xanh", "포레스트", "森", "森翠"),
                (9, "Yamabuki Stream", "Koi Lưu Thủy", "야마부키 스트림", "山吹ストリーム", "金流碧波", "Stream", "Lưu Thủy", "스트림", "渓流", "碧流"),
                (10, "Mikan Twilight", "Koi Hoàng Hôn", "미칸 트와일라잇", "蜜柑トワイライト", "暮光橙紫", "Twilight", "Hoàng Hôn", "황혼", "黄昏", "暮光"),
                (11, "Midori Lotus", "Koi Liên Hoa", "미도리 로터스", "緑ロータス", "翠莲锦鲤", "Lotus", "Liên Hoa", "연꽃", "蓮", "翠莲"),
                (12, "Kohaku Ocean", "Koi Đại Dương", "코하쿠 오션", "紅白オーシャン", "沧海红蓝", "Ocean", "Đại Dương", "오션", "海", "沧海"),
                (13, "Yamabuki Amethyst", "Koi Tử Tinh", "야마부키 아메시스트", "山吹アメジスト", "金紫晶鲤", "Amethyst", "Tử Tinh", "자수정", "紫晶", "紫晶"),
                (14, "Mikan Coral", "Koi San Hô", "미칸 코랄", "蜜柑コーラル", "珊瑚橘粉", "Coral", "San Hô", "산호", "珊瑚", "珊瑚"),
                (15, "Midori Cyan", "Koi Thanh Lam", "미도리 시안", "緑シアン", "碧青锦鲤", "Cyan", "Thanh Lam", "시안", "碧", "碧青"),
                (16, "Kohaku Royal", "Koi Hoàng Gia", "코하쿠 로얄", "紅白ロイヤル", "皇室绯紫", "Royal", "Hoàng Gia", "로얄", "王家", "皇室"),
                (17, "Yamabuki Blossom", "Koi Phồn Hoa", "야마부키 블라썸", "山吹ブロッサム", "金樱绽放", "Blossom", "Phồn Hoa", "블라썸", "花", "繁花"),
                (18, "Mikan Jade", "Koi Phỉ Thúy", "미칸 제이드", "蜜柑ジェイド", "翡翠橙绿", "Jade", "Phỉ Thúy", "비취", "翡翠", "翡翠"),
                (19, "Asagi Cloud", "Koi Mây Trời", "아사기 클라우드", "浅葱クラウド", "青云锦鲤", "Cloud", "Mây Trời", "구름", "雲", "青云"),
                (20, "Kohaku Sunset", "Koi Chiều Tà", "코하쿠 선셋", "紅白サンセット", "落日绯橙", "Sunset", "Chiều Tà", "선셋", "夕日", "落日"),
                (21, "Yamabuki Bamboo", "Koi Trúc Vàng", "야마부키 밤부", "山吹バンブー", "金竹翠影", "Bamboo", "Trúc Vàng", "대나무", "竹", "金竹"),
                (22, "Mikan Sky", "Koi Bầu Trời", "미칸 스카이", "蜜柑スカイ", "晴空橙蓝", "Sky", "Bầu Trời", "하늘", "空", "晴空"),
                (23, "Midori Orchid", "Koi Phong Lan", "미도리 오키드", "緑オーキッド", "幽兰翠紫", "Orchid", "Phong Lan", "난초", "蘭", "幽兰"),
                (24, "Asagi Deep Sea", "Koi Biển Sâu", "아사기 딥씨", "浅葱ディープシー", "深海幽蓝", "Deep Sea", "Biển Sâu", "심해", "深海", "深海"),
                (25, "Murasaki Velvet", "Koi Nhung Tím", "무라사키 벨벳", "紫ベルベット", "紫绒绮罗", "Velvet", "Nhung Tím", "벨벳", "ベルベット", "紫绒"),
                (26, "Kohaku Sakura", "Koi Anh Đào", "코하쿠 사쿠라", "紅白さくら", "红樱绚烂", "Sakura", "Anh Đào", "사쿠라", "桜", "绯樱"),
                (27, "Yamabuki Amber", "Koi Hổ Phách", "야마부키 앰버", "山吹アンバー", "琥珀鎏金", "Amber", "Hổ Phách", "호박", "琥珀", "琥珀"),
                (28, "Niji Rainbow", "Koi Cầu Vồng", "니지 레인보우", "ニジレインボー", "七彩虹鲤", "Rainbow", "Cầu Vồng", "무지개", "虹色", "彩虹")
            };

            foreach (var fn in fishNames)
            {
                AddTerm($"fish.name.{fn.id}", fn.enName, fn.viName, fn.koName, fn.jaName, fn.zhName);
                AddTerm($"fish.short.{fn.id}", fn.enShort, fn.viShort, fn.koShort, fn.jaShort, fn.zhShort);
            }
        }

        private void EnsureLanguage(string code, string name)
        {
            for (int i = 0; i < languages.Count; i++)
            {
                if (languages[i].code.Equals(code, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(name)) languages[i].displayName = name;
                    return;
                }
            }
            languages.Add(new LanguageDefinition(code, name));
        }

        private void AddTerm(string key, string enText, string viText, string koText = null, string jaText = null, string zhText = null, string zhTwText = null)
        {
            SetTranslation(key, "en", enText);
            SetTranslation(key, "vi", viText);
            if (!string.IsNullOrEmpty(koText)) SetTranslation(key, "ko", koText);
            if (!string.IsNullOrEmpty(jaText)) SetTranslation(key, "ja", jaText);
            if (!string.IsNullOrEmpty(zhText)) SetTranslation(key, "zh", zhText);
            if (!string.IsNullOrEmpty(zhTwText)) SetTranslation(key, "zh-TW", zhTwText);
        }
#endif

        [ContextMenu("Sort Entries Alphabetically")]
        public void SortEntries()
        {
            entries.Sort((a, b) => string.Compare(a.key, b.key, StringComparison.OrdinalIgnoreCase));
            RebuildLookup();
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }
    }
}

