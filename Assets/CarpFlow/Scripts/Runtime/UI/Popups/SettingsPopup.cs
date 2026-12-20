using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.Localization;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Settings popup: audio/haptic toggles, language dropdown, links, version, and ingame actions (Home/Restart).
    /// </summary>
    public class SettingsPopup : UIPopup
    {
        [Header("Toggles")]
        [SerializeField] private Button musicButton;
        [SerializeField] private Image musicIcon;
        [SerializeField] private Button soundButton;
        [SerializeField] private Image soundIcon;
        [SerializeField] private Button hapticButton;
        [SerializeField] private Image hapticIcon;

        [SerializeField] private Sprite[] musicSprite;
        [SerializeField] private Sprite[] soundSprite;
        [SerializeField] private Sprite[] hapticSprite;

        [Header("Language")]
        [SerializeField] private TMP_Dropdown languageDropdown;
        [SerializeField] private TMP_Text languageLabel;

        [Header("Theme")]
        [SerializeField] private bool enableThemeDropdown = true;
        [SerializeField] private TMP_Dropdown themeDropdown;
        [SerializeField] private TMP_Text themeLabel;

        private readonly List<string> _themeIds = new();

        [Header("Links")]
        [SerializeField] private Button rateUsButton;
        [SerializeField] private Button supportButton;
        [SerializeField] private Button privacyButton;
        [SerializeField] private TMP_Text versionLabel;
        [SerializeField] private bool showSupportIdPrefix = false;

        [Header("In-Game Actions (GameUI_Setting)")]
        [SerializeField] private GameObject ingameButtonsGroup;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button ingameRateUsButton;
        [SerializeField] private Button ingameSupportButton;
        [SerializeField] private Button ingamePrivacyButton;
        [SerializeField] private TMP_Text ingameVersionLabel;

        [Header("Close")]
        [SerializeField] private Button closeButton;

        private int _versionTapCount;
        private float _lastVersionTapRealtime;

        protected override void Awake()
        {
            base.Awake();
            if (musicButton != null) musicButton.onClick.AddListener(OnToggleMusic);
            if (soundButton != null) soundButton.onClick.AddListener(OnToggleSound);
            if (hapticButton != null) hapticButton.onClick.AddListener(OnToggleHaptic);

            InitLanguageDropdown();
            InitThemeDropdown();

            if (rateUsButton != null) rateUsButton.onClick.AddListener(OnRateUs);
            if (supportButton != null) supportButton.onClick.AddListener(OnSupport);
            if (privacyButton != null) privacyButton.onClick.AddListener(OnPrivacy);

            if (ingameButtonsGroup != null)
            {
                if (ingameRateUsButton == null) ingameRateUsButton = ingameButtonsGroup.transform.Find("Panel/RateUsBtn")?.GetComponent<Button>() ?? ingameButtonsGroup.transform.Find("RateUsBtn")?.GetComponent<Button>();
                if (ingameSupportButton == null) ingameSupportButton = ingameButtonsGroup.transform.Find("Panel/SupportBtn")?.GetComponent<Button>() ?? ingameButtonsGroup.transform.Find("SupportBtn")?.GetComponent<Button>();
                if (ingamePrivacyButton == null) ingamePrivacyButton = ingameButtonsGroup.transform.Find("Panel/PrivacyBtn")?.GetComponent<Button>() ?? ingameButtonsGroup.transform.Find("PrivacyBtn")?.GetComponent<Button>();
                if (ingameVersionLabel == null) ingameVersionLabel = ingameButtonsGroup.transform.Find("Panel/Version")?.GetComponent<TMP_Text>() ?? ingameButtonsGroup.transform.Find("Version")?.GetComponent<TMP_Text>();
            }

            if (ingameRateUsButton != null) ingameRateUsButton.onClick.AddListener(OnRateUs);
            if (ingameSupportButton != null) ingameSupportButton.onClick.AddListener(OnSupport);
            if (ingamePrivacyButton != null) ingamePrivacyButton.onClick.AddListener(OnPrivacy);

            if (resumeButton != null) resumeButton.onClick.AddListener(Close);
            if (homeButton != null) homeButton.onClick.AddListener(OnHomeClicked);
            if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
            if (closeButton != null) closeButton.onClick.AddListener(Close);

            BindVersionDebugTap(versionLabel);
            BindVersionDebugTap(ingameVersionLabel);
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += OnLanguageChangedFromManager;
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChangedFromService);
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= OnLanguageChangedFromManager;
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChangedFromService);
        }

        private void OnLanguageChangedFromManager(string newLanguageCode)
        {
            RefreshLanguageDropdown();
            RefreshThemeDropdown();
            UpdateLocalizedTexts();
        }

        private void OnThemeChangedFromService(ThemeChangedEvent e)
        {
            RefreshThemeDropdown();
        }

        protected override void OnShow()
        {
            base.OnShow();
            var ctrl = Services.Get<GameController>();
            var home = Router?.Get<HomeScreen>();
            bool isAtHome = home != null && home.IsVisible;
            bool isIngame = !isAtHome && ctrl != null && ctrl.State != GameState.Idle;
            if (ingameButtonsGroup != null) ingameButtonsGroup.SetActive(isIngame);

            RefreshVersionLabel();

            RefreshToggles();
            RefreshLanguageDropdown();
            RefreshThemeDropdown();
            UpdateLocalizedTexts();
        }

        private void InitLanguageDropdown()
        {
            if (languageDropdown == null)
            {
                languageDropdown = GetComponentInChildren<TMP_Dropdown>(true);
            }

            if (languageDropdown != null)
            {
                languageDropdown.onValueChanged.RemoveListener(OnLanguageDropdownChanged);
                languageDropdown.onValueChanged.AddListener(OnLanguageDropdownChanged);
            }
        }

        private void InitThemeDropdown()
        {
            if (!enableThemeDropdown)
            {
                if (themeDropdown != null) themeDropdown.gameObject.SetActive(false);
                return;
            }
            if (themeDropdown == null)
            {
                var panelT = transform.Find("Panel");
                if (panelT != null)
                {
                    themeDropdown = panelT.Find("Theme")?.GetComponent<TMP_Dropdown>();
                }
            }

            if (themeDropdown == null && languageDropdown != null)
            {
                if (languageDropdown.transform is RectTransform langRt)
                {
                    langRt.anchoredPosition = new Vector2(-142f, 76f);
                    langRt.sizeDelta = new Vector2(264f, 68f);
                    ConfigureDropdownTextAutoSize(languageDropdown);
                }

                var cloneGo = Instantiate(languageDropdown.gameObject, languageDropdown.transform.parent);
                cloneGo.name = "Theme";
                if (cloneGo.transform is RectTransform themeRt)
                {
                    themeRt.anchoredPosition = new Vector2(142f, 76f);
                    themeRt.sizeDelta = new Vector2(264f, 68f);
                    themeRt.localScale = Vector3.one;
                }
                themeDropdown = cloneGo.GetComponent<TMP_Dropdown>();
                Services.Get<ThemeService>()?.ApplyToGameObject(cloneGo);
            }

            if (themeDropdown != null)
            {
                ConfigureDropdownTextAutoSize(themeDropdown);
                themeDropdown.onValueChanged.RemoveListener(OnThemeDropdownChanged);
                themeDropdown.onValueChanged.AddListener(OnThemeDropdownChanged);
            }

            ApplyDropdownThemeColors();
        }

        private static void ConfigureDropdownTextAutoSize(TMP_Dropdown dropdown)
        {
            if (dropdown == null) return;
            if (dropdown.captionText != null)
            {
                dropdown.captionText.enableAutoSizing = true;
                dropdown.captionText.fontSizeMin = 20f;
                dropdown.captionText.fontSizeMax = 34f;
            }
            if (dropdown.itemText != null)
            {
                dropdown.itemText.enableAutoSizing = true;
                dropdown.itemText.fontSizeMin = 20f;
                dropdown.itemText.fontSizeMax = 32f;
            }
        }

        public void RefreshThemeDropdown()
        {
            if (!enableThemeDropdown)
            {
                if (themeDropdown != null) themeDropdown.gameObject.SetActive(false);
                return;
            }
            if (themeDropdown == null) InitThemeDropdown();
            if (themeDropdown == null) return;

            var themeSvc = Services.Get<ThemeService>();
            var themes = themeSvc != null ? themeSvc.AvailableThemes : null;
            if (themes == null || themes.Count == 0)
            {
                themeDropdown.gameObject.SetActive(false);
                return;
            }

            themeDropdown.gameObject.SetActive(true);
            themeDropdown.ClearOptions();
            _themeIds.Clear();

            var options = new List<TMP_Dropdown.OptionData>(themes.Count);
            int selectedIndex = 0;
            string currentId = themeSvc.CurrentThemeId;

            for (int i = 0; i < themes.Count; i++)
            {
                var t = themes[i];
                if (t == null) continue;
                int optIdx = _themeIds.Count;
                _themeIds.Add(t.themeId);
                options.Add(new TMP_Dropdown.OptionData(themeSvc.GetDisplayName(t)));
                if (string.Equals(t.themeId, currentId, System.StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = optIdx;
                }
            }

            themeDropdown.AddOptions(options);
            themeDropdown.SetValueWithoutNotify(selectedIndex);
            ApplyDropdownFont(LocalizationManager.Instance?.CurrentFont);
            ApplyDropdownThemeColors();
        }

        private void ApplyDropdownThemeColors()
        {
            var curTheme = Services.Get<ThemeService>()?.CurrentTheme;
            if (curTheme == null) return;

            ApplySingleDropdownColors(languageDropdown, curTheme);
            ApplySingleDropdownColors(themeDropdown, curTheme);
        }

        private static void ApplySingleDropdownColors(TMP_Dropdown dropdown, ThemeDefinition theme)
        {
            if (dropdown == null || theme == null) return;
            if (dropdown.image != null) dropdown.image.color = theme.dropdownBoxTint;
            if (dropdown.captionText != null) dropdown.captionText.color = theme.dropdownTextColor;
            if (dropdown.itemText != null) dropdown.itemText.color = theme.dropdownTextColor;
            var chevImg = dropdown.transform.Find("DropdownChevron")?.GetComponent<Image>();
            if (chevImg != null) chevImg.color = theme.dropdownTextColor;
        }

        private void OnThemeDropdownChanged(int index)
        {
            if (index < 0 || index >= _themeIds.Count) return;
            var themeSvc = Services.Get<ThemeService>();
            if (themeSvc == null) return;

            string nextId = _themeIds[index];
            if (themeSvc.SetTheme(nextId, save: true))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TOGGLE_SWITCH, FeedbackContext.WithToggle(true));
                EventBus<SettingsChangedEvent>.Raise(default);
            }
        }

        [ContextMenu("Refresh Language Dropdown")]
        public void RefreshLanguageDropdown()
        {
            if (languageDropdown == null)
            {
                languageDropdown = GetComponentInChildren<TMP_Dropdown>(true);
            }
            if (languageDropdown == null) return;

            var manager = LocalizationManager.Instance;
            if (manager == null) return;

            var supported = manager.SupportedLanguages;
            languageDropdown.ClearOptions();

            var options = new List<TMP_Dropdown.OptionData>();
            int selectedIndex = 0;
            string currentCode = manager.CurrentLanguageCode;

            for (int i = 0; i < supported.Count; i++)
            {
                var lang = supported[i];
                options.Add(new TMP_Dropdown.OptionData(lang.displayName));
                if (lang.code.Equals(currentCode, System.StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = i;
                }
            }

            languageDropdown.AddOptions(options);
            languageDropdown.SetValueWithoutNotify(selectedIndex);

            ApplyDropdownFont(manager.CurrentFont);
        }

        private void OnLanguageDropdownChanged(int index)
        {
            var manager = LocalizationManager.Instance;
            if (manager == null) return;

            var supported = manager.SupportedLanguages;
            if (index >= 0 && index < supported.Count)
            {
                string newCode = supported[index].code;
                manager.SetLanguage(newCode);

                var save = Services.Get<SaveService>();
                if (save != null && save.Data != null)
                {
                    save.Data.languageCode = newCode;
                    save.Save();
                }

                ApplyDropdownFont(manager.CurrentFont);
                UpdateLocalizedTexts();
                RebuildLayout();
                EventBus<SettingsChangedEvent>.Raise(default);
            }
        }

        /// <summary>
        /// Cập nhật ngay lập tức toàn bộ text và font của SettingsPopup theo ngôn ngữ đang chọn.
        /// </summary>
        [ContextMenu("Update Localized Texts Now")]
        public void UpdateLocalizedTexts()
        {
            var manager = LocalizationManager.Instance;
            if (manager == null) return;

            void Apply(TMP_Text text, string key, bool? forceOutline = null)
            {
                if (text == null) return;
                if (!string.IsNullOrEmpty(key)) text.text = manager.Get(key);
                manager.ApplyFontAndMaterial(text, forceOutline);
            }

            // Title
            var title = transform.Find("Panel/Header/Title")?.GetComponent<TMP_Text>();
            Apply(title, "ui.settings.title");

            // Toggle row titles (V4 & Legacy)
            Apply(transform.Find("Panel/MusicRow/Title")?.GetComponent<TMP_Text>(), "ui.settings.music");
            Apply(transform.Find("Panel/SoundRow/Title")?.GetComponent<TMP_Text>(), "ui.settings.sound_effects");
            Apply(transform.Find("Panel/HapticRow/Title")?.GetComponent<TMP_Text>(), "ui.settings.vibration");

            // Buttons
            Apply(rateUsButton?.GetComponentInChildren<TMP_Text>(), "ui.settings.rate_us");
            Apply(supportButton?.GetComponentInChildren<TMP_Text>(), "ui.settings.support");
            Apply(privacyButton?.GetComponentInChildren<TMP_Text>(), "ui.settings.privacy");

            Apply(ingameRateUsButton?.GetComponentInChildren<TMP_Text>(), "ui.settings.rate_us");
            Apply(ingameSupportButton?.GetComponentInChildren<TMP_Text>(), "ui.settings.support");
            Apply(ingamePrivacyButton?.GetComponentInChildren<TMP_Text>(), "ui.settings.privacy");

            Apply(resumeButton?.GetComponentInChildren<TMP_Text>(), "ui.settings.resume");
            Apply(homeButton?.GetComponentInChildren<TMP_Text>(), "ui.settings.home");
            Apply(restartButton?.GetComponentInChildren<TMP_Text>(), "ui.settings.restart");

            // Language & Theme labels
            if (languageLabel != null) Apply(languageLabel, "ui.settings.language");
            else
            {
                var labelInRow = transform.Find("Panel/Language/Title")?.GetComponent<TMP_Text>()
                              ?? transform.Find("Panel/LanguageRow/Label")?.GetComponent<TMP_Text>();
                Apply(labelInRow, "ui.settings.language");
            }

            if (themeLabel != null) Apply(themeLabel, "ui.settings.theme");
            else
            {
                var themeInRow = transform.Find("Panel/ThemeRow/Label")?.GetComponent<TMP_Text>();
                Apply(themeInRow, "ui.settings.theme");
            }

            // Dropdown font & material
            ApplyDropdownFont(manager.CurrentFont);
            RefreshVersionLabel();
        }

        private void RefreshVersionLabel()
        {
            var cfg = GameServices.Config;
            if (cfg == null) return;
            var mgr = LocalizationManager.Instance;
            if (versionLabel != null)
            {
                if (showSupportIdPrefix)
                {
                    versionLabel.text = mgr != null
                        ? mgr.GetWithFallback(
                            "ui.settings.support_id_fmt",
                            $"Support ID: {PlayerProfileStore.SupportId}  -  {cfg.appVersion}",
                            PlayerProfileStore.SupportId,
                            cfg.appVersion)
                        : $"Support ID: {PlayerProfileStore.SupportId}  -  {cfg.appVersion}";
                }
                else
                {
                    versionLabel.text = cfg.appVersion;
                }
                mgr?.ApplyFontAndMaterial(versionLabel, false);
            }
            if (ingameVersionLabel != null) ingameVersionLabel.text = cfg.appVersion;
        }

        private void BindVersionDebugTap(TMP_Text label)
        {
            if (label == null) return;
            label.raycastTarget = true;
            var btn = label.GetComponent<Button>();
            if (btn == null)
            {
                btn = label.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
            }
            btn.onClick.RemoveListener(OnVersionLabelTapped);
            btn.onClick.AddListener(OnVersionLabelTapped);
        }

        private void OnVersionLabelTapped()
        {
            if (Time.realtimeSinceStartup - _lastVersionTapRealtime > 2.5f)
                _versionTapCount = 0;
            _lastVersionTapRealtime = Time.realtimeSinceStartup;
            _versionTapCount++;
            if (_versionTapCount >= 7)
            {
                _versionTapCount = 0;
                Services.Get<AdService>()?.OpenMediationDebugger();
            }
        }

        private void ApplyDropdownFont(TMP_FontAsset font)
        {
            ApplySingleDropdownFont(languageDropdown, font);
            ApplySingleDropdownFont(themeDropdown, font);
        }

        private static void ApplySingleDropdownFont(TMP_Dropdown dropdown, TMP_FontAsset font)
        {
            if (dropdown == null) return;
            var mgr = LocalizationManager.Instance;
            if (mgr != null)
            {
                if (dropdown.captionText != null) mgr.ApplyFontAndMaterial(dropdown.captionText, false);
                if (dropdown.itemText != null) mgr.ApplyFontAndMaterial(dropdown.itemText, false);
                return;
            }
            if (font == null) return;
            if (dropdown.captionText != null) dropdown.captionText.font = font;
            if (dropdown.itemText != null) dropdown.itemText.font = font;
        }

        private void RefreshToggles()
        {
            var save = Services.Get<SaveService>();
            if (save == null) return;
            var d = save.Data;

            if (musicIcon != null) musicIcon.sprite = musicSprite[d.music ? 1 : 0];
            if (soundIcon != null) soundIcon.sprite = soundSprite[d.sound ? 1 : 0];
            if (hapticIcon != null) hapticIcon.sprite = hapticSprite[d.haptic ? 1 : 0];
        }

        private void OnToggleMusic()
        {
            var fb = Services.Get<FeedbackService>();
            var save = Services.Get<SaveService>();
            if (save == null) return;
            bool next = !save.Data.music;
            if (fb != null) fb.SetBgmEnabled(next);
            else
            {
                save.Data.music = next;
                save.Save();
                EventBus<SettingsChangedEvent>.Raise(default);
            }
            RefreshToggles();
            Services.Get<IFeedbackService>()?.Play(
                FeedbackId.UI_TOGGLE_SWITCH,
                FeedbackContext.WithToggle(next));
        }

        private void OnToggleSound()
        {
            var fb = Services.Get<IFeedbackService>();
            var save = Services.Get<SaveService>();
            if (save == null) return;
            bool next = !save.Data.sound;
            if (fb != null) fb.SetSfxEnabled(next);
            else
            {
                save.Data.sound = next;
                save.Save();
                EventBus<SettingsChangedEvent>.Raise(default);
            }
            RefreshToggles();
            fb?.Play(
                FeedbackId.UI_TOGGLE_SWITCH,
                FeedbackContext.WithToggle(next));
        }

        private void OnToggleHaptic()
        {
            var fb = Services.Get<IFeedbackService>();
            var save = Services.Get<SaveService>();
            if (save == null) return;
            bool next = !save.Data.haptic;
            if (fb != null) fb.SetHapticsEnabled(next);
            else
            {
                save.Data.haptic = next;
                save.Save();
                EventBus<SettingsChangedEvent>.Raise(default);
            }
            RefreshToggles();
            var ctx = FeedbackContext.WithToggle(next);
            ctx.SuppressHaptic = true; // SetHapticsEnabled(true) already fires immediate confirmation pulse
            fb?.Play(FeedbackId.UI_TOGGLE_SWITCH, ctx);
        }

        private void OnRateUs()
        {
            Close();
            Router.Show<RateUsPopup>();
        }

        private void OnSupport()
        {
            var email = GameServices.Config?.economy?.supportEmail ?? "support@example.com";
            Application.OpenURL($"mailto:{email}");
        }

        private void OnPrivacy()
        {
            var url = GameServices.Config?.economy?.privacyUrl ?? "https://example.com/privacy";
            Application.OpenURL(url);
        }

        private static bool WillLoseHeartOnAbandon(GameController ctrl)
        {
            if (ctrl == null || !ctrl.HasReleasedAnyFishInAttempt) return false;
            if (ctrl.State == GameState.Idle || ctrl.State == GameState.Won) return false;
            var eco = Services.Get<EconomyService>();
            return eco == null || !eco.HasInfiniteHearts;
        }

        private void OnHomeClicked()
        {
            Close();
            var ctrl = Services.Get<GameController>();
            if (WillLoseHeartOnAbandon(ctrl))
            {
                var warn = Router?.Get<QuitHeartWarningPopup>();
                if (warn != null)
                {
                    int streak = Services.Get<DailyTaskService>()?.WinStreak ?? 0;
                    warn.Setup(isRestart: false, activeWinStreak: streak, onConfirmLeave: () => ExecuteAbandonToHome(ctrl));
                    Router.Show<QuitHeartWarningPopup>();
                    return;
                }
            }
            ExecuteAbandonToHome(ctrl);
        }

        private void ExecuteAbandonToHome(GameController ctrl)
        {
            if (ctrl != null && ctrl.HasReleasedAnyFishInAttempt && ctrl.State != GameState.Idle && ctrl.State != GameState.Won)
            {
                ctrl.TryDeductHeartForAttempt("level_quit");
                Services.Get<DailyTaskService>()?.ResetWinStreak();
            }
            ctrl?.ClearBoard();
            Router.Hide<GameHUD>();
            Router.Show<HomeScreen>();
        }

        private void OnRestartClicked()
        {
            Close();
            var ctrl = Services.Get<GameController>();
            if (WillLoseHeartOnAbandon(ctrl))
            {
                var warn = Router?.Get<QuitHeartWarningPopup>();
                if (warn != null)
                {
                    int streak = Services.Get<DailyTaskService>()?.WinStreak ?? 0;
                    warn.Setup(isRestart: true, activeWinStreak: streak, onConfirmLeave: () => ExecuteRestartLevel(ctrl));
                    Router.Show<QuitHeartWarningPopup>();
                    return;
                }
            }
            ExecuteRestartLevel(ctrl);
        }

        private void ExecuteRestartLevel(GameController ctrl)
        {
            if (ctrl != null && ctrl.HasReleasedAnyFishInAttempt && ctrl.State != GameState.Idle && ctrl.State != GameState.Won)
            {
                ctrl.TryDeductHeartForAttempt("level_restart");
                Services.Get<DailyTaskService>()?.ResetWinStreak();
            }

            var eco = Services.Get<EconomyService>();
            if (eco != null && !eco.HasPlayableHeart)
            {
                ctrl?.ClearBoard();
                Router.Hide<GameHUD>();
                Router.Show<HomeScreen>();
                CurrencyView.TryShowHeartRefillOrToast(Router, isOutOfHearts: true);
                return;
            }

            ctrl?.Restart();
        }
    }
}
