using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Modal popup for editing player display name and selecting/unlocking Koi &amp; Dragon avatars.
    /// Stores values in <see cref="PlayerProfileStore"/> without touching <see cref="PlayerData"/>.
    /// </summary>
    public class EditProfilePopup : UIPopup
    {
        [Header("Preview Card")]
        [SerializeField] private Image previewAvatarImg;
        [SerializeField] private Image previewFrameImg;
        [SerializeField] private TMP_Text previewNameText;
        [SerializeField] private TMP_Text previewLevelText;
        [SerializeField] private TMP_Text previewLeagueText;
        [SerializeField] private TMP_Text previewIdText;

        [Header("Name Input")]
        [SerializeField] private TMP_InputField nameInput;
        [SerializeField] private TMP_Text charCountText;
        [SerializeField] private Button pencilButton;

        [Header("Tabs (16 / 16b)")]
        [SerializeField] private Button avatarsTabButton;
        [SerializeField] private Button framesTabButton;
        [SerializeField] private Image avatarsTabBg;
        [SerializeField] private Image framesTabBg;
        [SerializeField] private TMP_Text avatarsTabLabel;
        [SerializeField] private TMP_Text framesTabLabel;
        [SerializeField] private Sprite activeTabPillSprite;
        [SerializeField] private TMP_Text sectionHeaderText;
        [SerializeField] private GameObject avatarGridRoot;
        [SerializeField] private GameObject frameGridRoot;

        [Header("Avatar Grid (8 Options)")]
        [SerializeField] private TMP_Text avatarCountText;
        [SerializeField] private Button[] avatarButtons;
        [SerializeField] private Image[] avatarPortraits;
        [SerializeField] private Image[] avatarFrames;
        [SerializeField] private GameObject[] avatarCheckBadges;
        [SerializeField] private Sprite[] avatarSprites;
        [SerializeField] private Sprite selectedFrameSprite;
        [SerializeField] private Sprite idleFrameSprite;

        [Header("Avatar Locked Overlays")]
        [SerializeField] private GameObject[] avatarLockedFrameRoots;
        [SerializeField] private Image[] avatarLockedRimOuters;
        [SerializeField] private Image[] avatarLockedRimInners;
        [SerializeField] private GameObject[] avatarLockOverlays;
        [SerializeField] private Image[] avatarLockVeils;
        [SerializeField] private Image[] avatarLockIcons;
        [SerializeField] private GameObject[] avatarLockPills;
        [SerializeField] private Image[] avatarLockPillBgs;
        [SerializeField] private GameObject[] avatarLockGemIcons;
        [SerializeField] private TMP_Text[] avatarLockLabels;
        [SerializeField] private Sprite lockedGemFrameOuterSprite;
        [SerializeField] private Sprite lockedGemFrameInnerSprite;
        [SerializeField] private Sprite lockedPassFrameOuterSprite;
        [SerializeField] private Sprite lockedPassFrameInnerSprite;
        [SerializeField] private Sprite lockedVeilGemSprite;
        [SerializeField] private Sprite lockedVeilPassSprite;
        [SerializeField] private Sprite lockIconSilverSprite;
        [SerializeField] private Sprite lockIconGoldSprite;
        [SerializeField] private Sprite lockPillGemSprite;
        [SerializeField] private Sprite lockPillPassSprite;

        [Header("Frame Grid (16b — 8 Options)")]
        [SerializeField] private Button[] frameButtons;
        [SerializeField] private Image[] frameSlotBgs;
        [SerializeField] private Image[] frameAvatarPortraits;
        [SerializeField] private Image[] frameArtImages;
        [SerializeField] private GameObject[] frameCheckBadges;
        [SerializeField] private TMP_Text[] frameNameLabels;
        [SerializeField] private GameObject[] frameLockOverlays;
        [SerializeField] private Image[] frameLockVeils;
        [SerializeField] private Image[] frameLockIcons;
        [SerializeField] private GameObject[] frameLockPills;
        [SerializeField] private Image[] frameLockPillBgs;
        [SerializeField] private GameObject[] frameLockGemIcons;
        [SerializeField] private TMP_Text[] frameLockLabels;
        [SerializeField] private Sprite[] frameSprites;
        [SerializeField] private Sprite frameSlotIdleSprite;
        [SerializeField] private Sprite frameSlotSelectedSprite;

        [Header("Actions")]
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button saveButton;
        [SerializeField] private Button closeButton;

        private int _pendingAvatar;
        private int _pendingFrame;
        private bool _showingFramesTab;
        private bool _mandatoryNameSetup;
        private Vector2 _saveBtnDefaultPos;
        private Vector2 _saveBtnDefaultSize;
        private bool _saveBtnLayoutCaptured;

        public override bool CanDismissWithBackButton => !_mandatoryNameSetup;

        public void ConfigureMandatoryInitialSetup(bool mandatory)
        {
            _mandatoryNameSetup = mandatory;
        }

        public override void Close()
        {
            if (_mandatoryNameSetup)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Toast.Show("ui.profile.name_required_toast");
                PunchNameInputInvalid();
                return;
            }
            base.Close();
        }

        private static bool HasDragonPass => Services.Get<ShopService>()?.PassActive == true;
        private static int CurrentPlayerLevel => Services.Get<ProgressService>()?.CurrentLevel ?? 1;

        private static bool IsChapterUnlocked(int chapterNumber)
        {
            var cos = Services.Get<ChapterCosmeticService>();
            if (cos == null) return false;
            string tid = chapterNumber switch
            {
                2 => "halloween",
                3 => "christmas",
                4 => "tet",
                _ => "default"
            };
            return cos.IsThemeUnlocked(tid);
        }

        protected override void Awake()
        {
            base.Awake();
            if (nameInput != null)
            {
                nameInput.characterLimit = PlayerProfileStore.MaxNameLength;
                nameInput.richText = false;
                if (nameInput.textComponent != null) nameInput.textComponent.richText = false;
                nameInput.onValidateInput += ValidateNameInputChar;
                nameInput.onValueChanged.AddListener(OnNameChanged);
            }
            if (previewNameText != null) previewNameText.richText = false;
            if (saveButton != null && saveButton.transform is RectTransform srt)
            {
                _saveBtnDefaultPos = srt.anchoredPosition;
                _saveBtnDefaultSize = srt.sizeDelta;
                _saveBtnLayoutCaptured = true;
            }

            if (avatarButtons != null)
            {
                for (int i = 0; i < avatarButtons.Length; i++)
                {
                    int idx = i;
                    if (avatarButtons[i] != null)
                    {
                        avatarButtons[i].onClick.AddListener(() => SelectAvatar(idx));
                    }
                }
            }

            if (avatarsTabButton != null) avatarsTabButton.onClick.AddListener(() => OnTabClicked(false));
            if (framesTabButton != null) framesTabButton.onClick.AddListener(() => OnTabClicked(true));

            if (frameButtons != null)
            {
                for (int i = 0; i < frameButtons.Length; i++)
                {
                    int idx = i;
                    if (frameButtons[i] != null)
                    {
                        frameButtons[i].onClick.AddListener(() => SelectFrame(idx));
                    }
                }
            }

            if (cancelButton != null) cancelButton.onClick.AddListener(Close);
            if (saveButton != null) saveButton.onClick.AddListener(OnSaveClicked);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (pencilButton != null) pencilButton.onClick.AddListener(OnPencilClicked);
        }

        private void OnEnable()
        {
            EventBus<GemsChangedEvent>.Subscribe(OnGemsChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            if (Application.isPlaying)
            {
                var cloud = Services.Get<FirestoreCloudService>();
                if (cloud != null) cloud.CloudStateChanged += OnCloudStateChanged;
            }
        }

        private void OnDisable()
        {
            EventBus<GemsChangedEvent>.Unsubscribe(OnGemsChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            if (Application.isPlaying)
            {
                var cloud = Services.Get<FirestoreCloudService>();
                if (cloud != null) cloud.CloudStateChanged -= OnCloudStateChanged;
            }
        }

        private void OnThemeChanged(ThemeChangedEvent _)
        {
            ApplyV4Theme(V4ThemePaletteHelper.GetActiveTheme(gameObject.scene));
            if (IsVisible) RefreshPreview();
        }

        private void OnCloudStateChanged()
        {
            if (IsVisible) RefreshLocalizedLabels();
        }

        private void OnLanguageChanged(string _)
        {
            if (IsVisible) RefreshLocalizedLabels();
        }

        private void OnGemsChanged(GemsChangedEvent _)
        {
            if (IsVisible) RefreshPreview();
        }

        protected override void OnShow()
        {
            base.OnShow();
            _pendingAvatar = PlayerProfileStore.AvatarIndex;
            if (!PlayerProfileStore.IsAvatarUnlocked(_pendingAvatar, HasDragonPass))
            {
                _pendingAvatar = 0;
            }
            _pendingFrame = PlayerProfileStore.FrameIndex;
            if (!PlayerProfileStore.IsFrameUnlocked(_pendingFrame, CurrentPlayerLevel, HasDragonPass, IsChapterUnlocked))
            {
                _pendingFrame = 0;
            }
            _showingFramesTab = false;

            if (avatarPortraits != null && avatarSprites != null)
            {
                int n = Mathf.Min(avatarPortraits.Length, avatarSprites.Length);
                for (int i = 0; i < n; i++)
                {
                    if (avatarPortraits[i] != null && avatarSprites[i] != null)
                        avatarPortraits[i].sprite = avatarSprites[i];
                }
            }

            if (frameArtImages != null && frameSprites != null)
            {
                int fn = Mathf.Min(frameArtImages.Length, frameSprites.Length);
                for (int i = 0; i < fn; i++)
                {
                    if (frameArtImages[i] != null && frameSprites[i] != null)
                        frameArtImages[i].sprite = frameSprites[i];
                }
            }

            if (nameInput != null)
            {
                if (nameInput.textComponent != null) nameInput.textComponent.enableAutoSizing = false;
                string initialText = _mandatoryNameSetup ? string.Empty : PlayerProfileStore.PlayerName;
                nameInput.SetTextWithoutNotify(initialText);
            }

            ApplyMandatorySetupModeVisuals();
            ApplyV4Theme(V4ThemePaletteHelper.GetActiveTheme(gameObject.scene));
            SwitchTab(false);
            RefreshLocalizedLabels();

            if (_mandatoryNameSetup && nameInput != null)
            {
                DOVirtual.DelayedCall(0.25f, () =>
                {
                    if (this != null && IsVisible && nameInput != null && _mandatoryNameSetup)
                    {
                        nameInput.Select();
                        nameInput.ActivateInputField();
                    }
                }).SetUpdate(true).SetTarget(this);
            }
        }

        private void ApplyMandatorySetupModeVisuals()
        {
            if (closeButton != null) closeButton.gameObject.SetActive(!_mandatoryNameSetup);
            if (cancelButton != null) cancelButton.gameObject.SetActive(!_mandatoryNameSetup);
            if (saveButton != null && saveButton.transform is RectTransform srt && _saveBtnLayoutCaptured)
            {
                if (_mandatoryNameSetup)
                {
                    srt.anchoredPosition = new Vector2(0f, _saveBtnDefaultPos.y);
                    srt.sizeDelta = new Vector2(Mathf.Max(_saveBtnDefaultSize.x, 460f), _saveBtnDefaultSize.y);
                }
                else
                {
                    srt.anchoredPosition = _saveBtnDefaultPos;
                    srt.sizeDelta = _saveBtnDefaultSize;
                }
            }
        }

        private static char ValidateNameInputChar(string text, int charIndex, char addedChar)
        {
            return PlayerNameValidator.IsAllowedChar(addedChar) ? addedChar : '\0';
        }

        private void PunchNameInputInvalid()
        {
            if (nameInput == null) return;
            var t = nameInput.transform;
            t.DOKill();
            t.localScale = Vector3.one;
            t.DOPunchScale(Vector3.one * 0.06f, 0.28f, 8, 0.7f).SetUpdate(true);
        }

        private void RefreshLocalizedLabels()
        {
            var mgr = LocalizationManager.Instance;
            void SetLoc(TMP_Text t, string key, string fallback, params object[] args)
            {
                if (t == null) return;
                t.text = mgr != null ? mgr.GetWithFallback(key, fallback, args) : (args != null && args.Length > 0 ? string.Format(fallback, args) : fallback);
                mgr?.ApplyFontAndMaterial(t);
            }

            int level = Services.Get<ProgressService>()?.CurrentLevel ?? 1;
            string titleKey = _mandatoryNameSetup ? "ui.profile.setup_title" : "ui.profile.title";
            string titleFallback = _mandatoryNameSetup ? "CREATE PROFILE" : "EDIT PROFILE";
            SetLoc(transform.Find("Panel/Header/Title")?.GetComponent<TMP_Text>(), titleKey, titleFallback);
            SetLoc(transform.Find("Panel/NameHdr")?.GetComponent<TMP_Text>(), "ui.profile.player_name", "PLAYER NAME");
            UpdateSectionHeaderText();
            SetLoc(avatarsTabLabel, "ui.profile.tab_avatars", "AVATARS");
            SetLoc(framesTabLabel, "ui.profile.tab_frames", "FRAMES");
            if (nameInput != null && nameInput.placeholder is TMP_Text ph)
                SetLoc(ph, "ui.profile.enter_name", "Enter name...");
            SetLoc(cancelButton?.transform.Find("Label")?.GetComponent<TMP_Text>(), "ui.common.cancel_upper", "CANCEL");
            SetLoc(saveButton?.transform.Find("Label")?.GetComponent<TMP_Text>(), "ui.common.save_upper", "SAVE");

            SetLoc(previewLevelText, "ui.common.lv_short", $"Lv.{level}", level);
            if (previewLeagueText != null)
            {
                DragonLeagueTabView.GetPlayerLeagueSummary(out string tierShort, out int liveRank, out _, out _, out _);
                previewLeagueText.text = mgr != null
                    ? mgr.GetWithFallback("ui.league.tier_rank_short_fmt", $"{tierShort} - #{liveRank}", tierShort, liveRank)
                    : $"{tierShort} - #{liveRank}";
                mgr?.ApplyFontAndMaterial(previewLeagueText);
            }
            var cloud = Application.isPlaying ? Services.Get<FirestoreCloudService>() : null;
            string displayId = cloud != null && !string.IsNullOrEmpty(cloud.ShortPlayerId)
                ? cloud.ShortPlayerId
                : PlayerProfileStore.SupportId;
            SetLoc(previewIdText, "ui.profile.player_id_fmt", $"Player ID: {displayId}", displayId);
            RefreshPreview();
        }

        private void OnTabClicked(bool showFrames)
        {
            if (_showingFramesTab == showFrames) return;
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            SwitchTab(showFrames);
        }

        public void SwitchTab(bool showFrames)
        {
            _showingFramesTab = showFrames;
            if (avatarGridRoot != null) avatarGridRoot.SetActive(!showFrames);
            if (frameGridRoot != null) frameGridRoot.SetActive(showFrames);

            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            Sprite tabSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_edit_tab_active", activeTabPillSprite);
            if (avatarsTabBg != null)
            {
                if (tabSpr != null) V4ThemePaletteHelper.ApplySlicedFit(avatarsTabBg, tabSpr);
                avatarsTabBg.color = !showFrames ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
            if (framesTabBg != null)
            {
                if (tabSpr != null) V4ThemePaletteHelper.ApplySlicedFit(framesTabBg, tabSpr);
                framesTabBg.color = showFrames ? Color.white : new Color(1f, 1f, 1f, 0f);
            }

            Color inactiveCol = new Color32(125, 96, 64, 255); // #7d6040
            if (avatarsTabLabel != null) avatarsTabLabel.color = !showFrames ? Color.white : inactiveCol;
            if (framesTabLabel != null) framesTabLabel.color = showFrames ? Color.white : inactiveCol;

            UpdateSectionHeaderText();
            RefreshPreview();
        }

        private void UpdateSectionHeaderText()
        {
            var hdr = sectionHeaderText != null ? sectionHeaderText : transform.Find("Panel/AvHdr")?.GetComponent<TMP_Text>();
            if (hdr == null) return;
            var mgr = LocalizationManager.Instance;
            if (_showingFramesTab)
                hdr.text = mgr != null ? mgr.GetWithFallback("ui.profile.choose_frame", "CHOOSE FRAME") : "CHOOSE FRAME";
            else
                hdr.text = mgr != null ? mgr.GetWithFallback("ui.profile.choose_avatar", "CHOOSE AVATAR") : "CHOOSE AVATAR";
            mgr?.ApplyFontAndMaterial(hdr);
        }

        public void ApplyV4Theme(ThemeDefinition theme)
        {
            Sprite tabSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_edit_tab_active", activeTabPillSprite);
            if (avatarsTabBg != null)
            {
                if (tabSpr != null) V4ThemePaletteHelper.ApplySlicedFit(avatarsTabBg, tabSpr);
                avatarsTabBg.color = !_showingFramesTab ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
            if (framesTabBg != null)
            {
                if (tabSpr != null) V4ThemePaletteHelper.ApplySlicedFit(framesTabBg, tabSpr);
                framesTabBg.color = _showingFramesTab ? Color.white : new Color(1f, 1f, 1f, 0f);
            }

            if (nameInput != null)
            {
                string tid = theme != null && !theme.isDefaultTheme ? theme.themeId : "default";
                nameInput.caretColor = tid switch
                {
                    "tet" => new Color32(201, 36, 59, 255),
                    "christmas" => new Color32(40, 155, 189, 255),
                    "halloween" => new Color32(139, 74, 232, 255),
                    _ => new Color32(27, 154, 245, 255),
                };
            }

            Sprite gemVeil = V4ThemePaletteHelper.ResolveSprite(theme, "v4_avatar_locked_veil_gem", lockedVeilGemSprite);
            Sprite passVeil = V4ThemePaletteHelper.ResolveSprite(theme, "v4_avatar_locked_veil_pass", lockedVeilPassSprite);
            Sprite gemPill = V4ThemePaletteHelper.ResolveSprite(theme, "v4_avatar_locked_pill_gem", lockPillGemSprite);
            Sprite passPill = V4ThemePaletteHelper.ResolveSprite(theme, "v4_avatar_locked_pill_pass", lockPillPassSprite);
            Sprite silverLock = V4ThemePaletteHelper.ResolveSprite(theme, "v4_avatar_lock_silver", lockIconSilverSprite);
            Sprite goldLock = V4ThemePaletteHelper.ResolveSprite(theme, "v4_avatar_lock_gold", lockIconGoldSprite);

            if (avatarLockVeils != null)
            {
                for (int i = 0; i < avatarLockVeils.Length; i++)
                {
                    if (avatarLockVeils[i] == null) continue;
                    bool isPass = PlayerProfileStore.GetMeta(i).LockKind == AvatarLockKind.DragonPass;
                    Sprite s = isPass ? passVeil : gemVeil;
                    if (s != null) avatarLockVeils[i].sprite = s;
                }
            }
            if (avatarLockIcons != null)
            {
                for (int i = 0; i < avatarLockIcons.Length; i++)
                {
                    if (avatarLockIcons[i] == null) continue;
                    bool isPass = PlayerProfileStore.GetMeta(i).LockKind == AvatarLockKind.DragonPass;
                    Sprite s = isPass ? goldLock : silverLock;
                    if (s != null) avatarLockIcons[i].sprite = s;
                }
            }
            if (avatarLockPillBgs != null)
            {
                for (int i = 0; i < avatarLockPillBgs.Length; i++)
                {
                    if (avatarLockPillBgs[i] == null) continue;
                    bool isPass = PlayerProfileStore.GetMeta(i).LockKind == AvatarLockKind.DragonPass;
                    Sprite s = isPass ? passPill : gemPill;
                    if (s != null) avatarLockPillBgs[i].sprite = s;
                }
            }

            if (frameLockVeils != null)
            {
                for (int i = 0; i < frameLockVeils.Length; i++)
                {
                    if (frameLockVeils[i] == null) continue;
                    bool isPass = PlayerProfileStore.GetFrameMeta(i).LockKind == FrameLockKind.DragonPass;
                    Sprite s = isPass ? passVeil : gemVeil;
                    if (s != null) frameLockVeils[i].sprite = s;
                }
            }
            if (frameLockIcons != null)
            {
                for (int i = 0; i < frameLockIcons.Length; i++)
                {
                    if (frameLockIcons[i] == null) continue;
                    bool isPass = PlayerProfileStore.GetFrameMeta(i).LockKind == FrameLockKind.DragonPass;
                    Sprite s = isPass ? goldLock : silverLock;
                    if (s != null) frameLockIcons[i].sprite = s;
                }
            }
            if (frameLockPillBgs != null)
            {
                for (int i = 0; i < frameLockPillBgs.Length; i++)
                {
                    if (frameLockPillBgs[i] == null) continue;
                    bool isPass = PlayerProfileStore.GetFrameMeta(i).LockKind == FrameLockKind.DragonPass;
                    Sprite s = isPass ? passPill : gemPill;
                    if (s != null) frameLockPillBgs[i].sprite = s;
                }
            }
        }

        private void OnPencilClicked()
        {
            if (nameInput == null) return;
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            nameInput.Select();
            nameInput.ActivateInputField();
            nameInput.MoveTextEnd(false);
        }

        private void OnNameChanged(string _)
        {
            RefreshPreview();
        }

        private void SelectAvatar(int index)
        {
            int clamped = Mathf.Clamp(index, 0, PlayerProfileStore.AvatarCount - 1);
            bool hasPass = HasDragonPass;
            if (PlayerProfileStore.IsAvatarUnlocked(clamped, hasPass))
            {
                _pendingAvatar = clamped;
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                RefreshPreview();
                return;
            }

            var meta = PlayerProfileStore.GetMeta(clamped);
            if (_mandatoryNameSetup)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                if (avatarButtons != null && clamped < avatarButtons.Length && avatarButtons[clamped] != null)
                {
                    var t = avatarButtons[clamped].transform;
                    t.DOKill();
                    t.localScale = Vector3.one;
                    t.DOPunchScale(Vector3.one * 0.1f, 0.25f, 6, 0.7f).SetUpdate(true);
                }
                Toast.Show("ui.profile.name_required_toast");
                return;
            }
            switch (meta.LockKind)
            {
                case AvatarLockKind.Gems:
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                    var mgr = LocalizationManager.Instance;
                    string locAvatarName = mgr != null
                        ? mgr.GetWithFallback($"ui.profile.avatar.{meta.Index}", meta.DisplayName)
                        : meta.DisplayName;
                    var confirm = Router?.Get<ConfirmPurchasePopup>();
                    if (confirm != null)
                    {
                        Sprite icon = avatarSprites != null && clamped < avatarSprites.Length ? avatarSprites[clamped] : null;
                        confirm.Setup(icon, $"ui.profile.avatar.{meta.Index}", meta.GemCost, () =>
                        {
                            PlayerProfileStore.UnlockAvatar(clamped);
                            EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent
                            {
                                type = "avatar",
                                action = "buy_gem",
                                itemId = $"avatar_{clamped}"
                            });
                            _pendingAvatar = clamped;
                            RefreshPreview();
                            if (avatarButtons != null && clamped < avatarButtons.Length && avatarButtons[clamped] != null)
                            {
                                var t = avatarButtons[clamped].transform;
                                t.DOKill();
                                t.localScale = Vector3.one;
                                t.DOPunchScale(Vector3.one * 0.18f, 0.35f, 6, 0.7f).SetUpdate(true);
                            }
                            string nowName = LocalizationManager.Instance != null
                                ? LocalizationManager.Instance.GetWithFallback($"ui.profile.avatar.{meta.Index}", meta.DisplayName)
                                : meta.DisplayName;
                            Toast.Show("ui.profile.avatar_unlocked_toast", nowName);
                        }, placement: Placements.AvatarUnlock);
                        Router.Show<ConfirmPurchasePopup>();
                    }
                    else
                    {
                        Toast.Show("ui.profile.need_gems_avatar_toast", meta.GemCost, locAvatarName);
                    }
                    break;
                }
                case AvatarLockKind.DragonPass:
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                    if (Router?.Get<DragonPassPopup>() != null)
                    {
                        Router.Show<DragonPassPopup>();
                    }
                    else
                    {
                        Toast.Show("ui.profile.unlock_with_pass_toast");
                    }
                    break;
                }
                default:
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                    if (avatarButtons != null && clamped < avatarButtons.Length && avatarButtons[clamped] != null)
                    {
                        var t = avatarButtons[clamped].transform;
                        t.DOKill();
                        t.localScale = Vector3.one;
                        t.DOPunchScale(Vector3.one * 0.1f, 0.25f, 6, 0.7f).SetUpdate(true);
                    }
                    Toast.Show("ui.common.locked");
                    break;
                }
            }
        }

        private void SelectFrame(int index)
        {
            int clamped = Mathf.Clamp(index, 0, PlayerProfileStore.FrameCount - 1);
            bool hasPass = HasDragonPass;
            int level = CurrentPlayerLevel;
            if (PlayerProfileStore.IsFrameUnlocked(clamped, level, hasPass, IsChapterUnlocked))
            {
                _pendingFrame = clamped;
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                RefreshPreview();
                return;
            }

            var meta = PlayerProfileStore.GetFrameMeta(clamped);
            if (_mandatoryNameSetup)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                if (frameButtons != null && clamped < frameButtons.Length && frameButtons[clamped] != null)
                {
                    var t = frameButtons[clamped].transform;
                    t.DOKill();
                    t.localScale = Vector3.one;
                    t.DOPunchScale(Vector3.one * 0.1f, 0.25f, 6, 0.7f).SetUpdate(true);
                }
                Toast.Show("ui.profile.name_required_toast");
                return;
            }
            var mgr = LocalizationManager.Instance;
            string locFrameName = GetLocalizedFrameName(meta);
            switch (meta.LockKind)
            {
                case FrameLockKind.Gems:
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                    var confirm = Router?.Get<ConfirmPurchasePopup>();
                    if (confirm != null)
                    {
                        Sprite icon = frameSprites != null && clamped < frameSprites.Length ? frameSprites[clamped] : null;
                        string priceStr = meta.UnlockParam.ToString("N0");
                        string question = mgr != null
                            ? mgr.GetWithFallback("ui.profile.frame_confirm_question_fmt", $"Do you want to unlock {locFrameName}\nfor {priceStr} Gems?", locFrameName, priceStr)
                            : $"Do you want to unlock {locFrameName}\nfor {priceStr} Gems?";
                        confirm.Setup(icon, $"ui.profile.frame.{meta.Index}", meta.UnlockParam, () =>
                        {
                            PlayerProfileStore.UnlockFrame(clamped);
                            EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent
                            {
                                type = "frame",
                                action = "buy_gem",
                                itemId = $"frame_{clamped}"
                            });
                            _pendingFrame = clamped;
                            RefreshPreview();
                            if (frameButtons != null && clamped < frameButtons.Length && frameButtons[clamped] != null)
                            {
                                var t = frameButtons[clamped].transform;
                                t.DOKill();
                                t.localScale = Vector3.one;
                                t.DOPunchScale(Vector3.one * 0.18f, 0.35f, 6, 0.7f).SetUpdate(true);
                            }
                            Toast.Show("ui.profile.frame_unlocked_toast", GetLocalizedFrameName(meta));
                        }, customQuestion: question, placement: Placements.FrameUnlock);
                        Router.Show<ConfirmPurchasePopup>();
                    }
                    else
                    {
                        Toast.Show("ui.profile.need_gems_frame_toast", meta.UnlockParam.ToString("N0"), locFrameName);
                    }
                    break;
                }
                case FrameLockKind.DragonPass:
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                    if (Router?.Get<DragonPassPopup>() != null)
                        Router.Show<DragonPassPopup>();
                    else
                        Toast.Show("ui.profile.unlock_with_pass_toast");
                    break;
                }
                case FrameLockKind.Level:
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                    if (frameButtons != null && clamped < frameButtons.Length && frameButtons[clamped] != null)
                    {
                        var t = frameButtons[clamped].transform;
                        t.DOKill();
                        t.localScale = Vector3.one;
                        t.DOPunchScale(Vector3.one * 0.1f, 0.25f, 6, 0.7f).SetUpdate(true);
                    }
                    Toast.Show("ui.profile.reach_lv_unlock_toast", meta.UnlockParam);
                    break;
                }
                default:
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                    if (frameButtons != null && clamped < frameButtons.Length && frameButtons[clamped] != null)
                    {
                        var t = frameButtons[clamped].transform;
                        t.DOKill();
                        t.localScale = Vector3.one;
                        t.DOPunchScale(Vector3.one * 0.1f, 0.25f, 6, 0.7f).SetUpdate(true);
                    }
                    if (meta.LockKind == FrameLockKind.Chapter)
                        Toast.Show("ui.profile.unlock_chapter_toast", meta.UnlockParam);
                    else
                        Toast.Show("ui.common.locked");
                    break;
                }
            }
        }

        private void RefreshPreview()
        {
            bool hasPass = HasDragonPass;
            int level = CurrentPlayerLevel;
            if (!PlayerProfileStore.IsAvatarUnlocked(_pendingAvatar, hasPass))
            {
                _pendingAvatar = 0;
            }
            if (!PlayerProfileStore.IsFrameUnlocked(_pendingFrame, level, hasPass, IsChapterUnlocked))
            {
                _pendingFrame = 0;
            }

            string rawName = nameInput != null ? nameInput.text : PlayerProfileStore.PlayerName;
            string normalizedPreview = PlayerNameValidator.NormalizeUnicode(rawName);
            var locMgr = LocalizationManager.Instance;
            if (previewNameText != null)
            {
                string displayPreview = string.IsNullOrEmpty(normalizedPreview)
                    ? (_mandatoryNameSetup ? "..." : PlayerProfileStore.PlayerName)
                    : normalizedPreview;
                previewNameText.richText = false;
                previewNameText.text = displayPreview;
                locMgr?.ApplyPlayerNameFont(previewNameText, displayPreview);
            }
            if (nameInput != null && nameInput.textComponent != null)
            {
                nameInput.textComponent.richText = false;
                locMgr?.ApplyPlayerNameFont(nameInput.textComponent, rawName);
            }
            if (charCountText != null)
            {
                int len = rawName != null ? rawName.Length : 0;
                charCountText.text = $"{len} / {PlayerProfileStore.MaxNameLength}";
            }
            if (avatarCountText != null)
            {
                int unlocked = _showingFramesTab
                    ? PlayerProfileStore.CountUnlockedFrames(level, hasPass, IsChapterUnlocked)
                    : PlayerProfileStore.CountUnlocked(hasPass);
                int total = _showingFramesTab ? PlayerProfileStore.FrameCount : PlayerProfileStore.AvatarCount;
                var mgr = LocalizationManager.Instance;
                avatarCountText.text = mgr != null
                    ? mgr.GetWithFallback("ui.profile.unlocked_count_fmt", $"{unlocked} / {total} Unlocked", unlocked, total)
                    : $"{unlocked} / {total} Unlocked";
                mgr?.ApplyFontAndMaterial(avatarCountText);
            }

            Sprite pendingAvatarSpr = avatarSprites != null && _pendingAvatar >= 0 && _pendingAvatar < avatarSprites.Length
                ? avatarSprites[_pendingAvatar] : null;
            if (previewAvatarImg != null && pendingAvatarSpr != null)
            {
                previewAvatarImg.sprite = pendingAvatarSpr;
            }
            if (previewFrameImg != null && frameSprites != null && _pendingFrame >= 0 && _pendingFrame < frameSprites.Length && frameSprites[_pendingFrame] != null)
            {
                previewFrameImg.sprite = frameSprites[_pendingFrame];
            }

            int count = avatarFrames != null ? avatarFrames.Length : 0;
            for (int i = 0; i < count; i++)
            {
                bool unlocked = PlayerProfileStore.IsAvatarUnlocked(i, hasPass);
                bool selected = unlocked && i == _pendingAvatar;

                if (avatarFrames[i] != null)
                {
                    avatarFrames[i].gameObject.SetActive(unlocked);
                    if (unlocked)
                    {
                        if (selected && selectedFrameSprite != null) avatarFrames[i].sprite = selectedFrameSprite;
                        else if (!selected && idleFrameSprite != null) avatarFrames[i].sprite = idleFrameSprite;
                    }
                }
                if (avatarCheckBadges != null && i < avatarCheckBadges.Length && avatarCheckBadges[i] != null)
                {
                    avatarCheckBadges[i].SetActive(selected);
                }

                ApplyLockedSlotVisuals(i, !unlocked, PlayerProfileStore.GetMeta(i));
            }

            int fCount = frameSlotBgs != null ? frameSlotBgs.Length : 0;
            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            for (int i = 0; i < fCount; i++)
            {
                var fMeta = PlayerProfileStore.GetFrameMeta(i);
                bool unlocked = PlayerProfileStore.IsFrameUnlocked(i, level, hasPass, IsChapterUnlocked);
                bool selected = unlocked && i == _pendingFrame;

                if (frameSlotBgs[i] != null)
                {
                    Sprite s = selected ? frameSlotSelectedSprite : frameSlotIdleSprite;
                    if (s != null) frameSlotBgs[i].sprite = s;
                    frameSlotBgs[i].color = new Color(1f, 1f, 1f, 0f);
                }
                if (frameAvatarPortraits != null && i < frameAvatarPortraits.Length && frameAvatarPortraits[i] != null)
                {
                    if (pendingAvatarSpr != null) frameAvatarPortraits[i].sprite = pendingAvatarSpr;
                    bool isPass = fMeta.LockKind == FrameLockKind.DragonPass;
                    frameAvatarPortraits[i].color = !unlocked
                        ? (isPass ? new Color32(172, 150, 184, 255) : new Color32(148, 160, 182, 255))
                        : Color.white;
                }
                if (frameArtImages != null && i < frameArtImages.Length && frameArtImages[i] != null)
                {
                    if (frameSprites != null && i < frameSprites.Length && frameSprites[i] != null)
                        frameArtImages[i].sprite = frameSprites[i];
                    frameArtImages[i].color = Color.white;
                }
                if (frameCheckBadges != null && i < frameCheckBadges.Length && frameCheckBadges[i] != null)
                {
                    frameCheckBadges[i].SetActive(selected);
                }
                if (frameNameLabels != null && i < frameNameLabels.Length && frameNameLabels[i] != null)
                {
                    frameNameLabels[i].text = GetLocalizedFrameName(fMeta);
                    frameNameLabels[i].color = selected
                        ? new Color32(20, 152, 66, 255)   // #149842
                        : new Color32(89, 62, 37, 255);   // #593e25
                    LocalizationManager.Instance?.ApplyFontAndMaterial(frameNameLabels[i]);
                }

                ApplyLockedFrameSlotVisuals(i, !unlocked, fMeta, theme);
            }
        }

        private void ApplyLockedFrameSlotVisuals(int index, bool locked, AvatarFrameMeta meta, ThemeDefinition theme)
        {
            if (frameLockOverlays != null && index < frameLockOverlays.Length && frameLockOverlays[index] != null)
            {
                frameLockOverlays[index].SetActive(locked);
            }
            if (!locked) return;

            bool isPass = meta.LockKind == FrameLockKind.DragonPass;
            bool isGems = meta.LockKind == FrameLockKind.Gems;

            if (frameLockVeils != null && index < frameLockVeils.Length && frameLockVeils[index] != null)
            {
                Sprite s = V4ThemePaletteHelper.ResolveSprite(
                    theme,
                    isPass ? "v4_avatar_locked_veil_pass" : "v4_avatar_locked_veil_gem",
                    isPass ? lockedVeilPassSprite : lockedVeilGemSprite);
                if (s != null) frameLockVeils[index].sprite = s;
            }
            if (frameLockIcons != null && index < frameLockIcons.Length && frameLockIcons[index] != null)
            {
                Sprite s = V4ThemePaletteHelper.ResolveSprite(
                    theme,
                    isPass ? "v4_avatar_lock_gold" : "v4_avatar_lock_silver",
                    isPass ? lockIconGoldSprite : lockIconSilverSprite);
                if (s != null) frameLockIcons[index].sprite = s;
            }
            if (frameLockPills != null && index < frameLockPills.Length && frameLockPills[index] != null)
            {
                frameLockPills[index].SetActive(true);
                if (frameLockPills[index].transform is RectTransform fPillRt)
                {
                    fPillRt.sizeDelta = isPass ? new Vector2(124f, 54f) : new Vector2(136f, 56f);
                }
            }
            if (frameLockPillBgs != null && index < frameLockPillBgs.Length && frameLockPillBgs[index] != null)
            {
                Sprite s = V4ThemePaletteHelper.ResolveSprite(
                    theme,
                    isPass ? "v4_avatar_locked_pill_pass" : "v4_avatar_locked_pill_gem",
                    isPass ? lockPillPassSprite : lockPillGemSprite);
                if (s != null)
                {
                    frameLockPillBgs[index].sprite = s;
                    frameLockPillBgs[index].type = Image.Type.Simple;
                }
            }
            if (frameLockGemIcons != null && index < frameLockGemIcons.Length && frameLockGemIcons[index] != null)
            {
                frameLockGemIcons[index].SetActive(isGems);
            }
            if (frameLockLabels != null && index < frameLockLabels.Length && frameLockLabels[index] != null)
            {
                var mgr = LocalizationManager.Instance;
                frameLockLabels[index].enableAutoSizing = true;
                frameLockLabels[index].fontSizeMin = 18f;
                frameLockLabels[index].fontSizeMax = isPass ? 25f : 26f;
                frameLockLabels[index].text = meta.LockKind switch
                {
                    FrameLockKind.Level => mgr != null ? mgr.GetWithFallback("ui.common.lv_short", $"Lv.{meta.UnlockParam}", meta.UnlockParam) : $"Lv.{meta.UnlockParam}",
                    FrameLockKind.Gems => meta.UnlockParam.ToString(),
                    FrameLockKind.Chapter => mgr != null ? mgr.GetWithFallback("ui.profile.chapter_lock_fmt", $"CHAPTER.{meta.UnlockParam}", meta.UnlockParam) : $"CHAPTER.{meta.UnlockParam}",
                    FrameLockKind.DragonPass => mgr != null ? mgr.GetWithFallback("ui.profile.pass_tag", "PASS") : "PASS",
                    _ => mgr != null ? mgr.GetWithFallback("ui.common.locked", "LOCKED") : "LOCKED",
                };
                frameLockLabels[index].color = isPass
                    ? new Color32(255, 241, 181, 255)
                    : new Color32(255, 246, 199, 255);
                mgr?.ApplyFontAndMaterial(frameLockLabels[index]);
            }
        }

        private void ApplyLockedSlotVisuals(int index, bool locked, AvatarMeta meta)
        {
            bool isPass = meta.LockKind == AvatarLockKind.DragonPass;
            bool isGems = meta.LockKind == AvatarLockKind.Gems;

            if (avatarPortraits != null && index < avatarPortraits.Length && avatarPortraits[index] != null)
            {
                avatarPortraits[index].color = locked
                    ? (isPass ? new Color32(172, 150, 184, 255) : new Color32(148, 160, 182, 255))
                    : Color.white;
            }
            if (avatarLockedFrameRoots != null && index < avatarLockedFrameRoots.Length && avatarLockedFrameRoots[index] != null)
            {
                avatarLockedFrameRoots[index].SetActive(locked);
            }
            if (avatarLockOverlays != null && index < avatarLockOverlays.Length && avatarLockOverlays[index] != null)
            {
                avatarLockOverlays[index].SetActive(locked);
            }
            if (!locked) return;

            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            if (avatarLockedRimOuters != null && index < avatarLockedRimOuters.Length && avatarLockedRimOuters[index] != null)
            {
                Sprite s = isPass ? lockedPassFrameOuterSprite : lockedGemFrameOuterSprite;
                if (s != null) avatarLockedRimOuters[index].sprite = s;
            }
            if (avatarLockedRimInners != null && index < avatarLockedRimInners.Length && avatarLockedRimInners[index] != null)
            {
                Sprite s = isPass ? lockedPassFrameInnerSprite : lockedGemFrameInnerSprite;
                if (s != null) avatarLockedRimInners[index].sprite = s;
            }
            if (avatarLockVeils != null && index < avatarLockVeils.Length && avatarLockVeils[index] != null)
            {
                Sprite s = V4ThemePaletteHelper.ResolveSprite(
                    theme,
                    isPass ? "v4_avatar_locked_veil_pass" : "v4_avatar_locked_veil_gem",
                    isPass ? lockedVeilPassSprite : lockedVeilGemSprite);
                if (s != null) avatarLockVeils[index].sprite = s;
            }
            if (avatarLockIcons != null && index < avatarLockIcons.Length && avatarLockIcons[index] != null)
            {
                Sprite s = V4ThemePaletteHelper.ResolveSprite(
                    theme,
                    isPass ? "v4_avatar_lock_gold" : "v4_avatar_lock_silver",
                    isPass ? lockIconGoldSprite : lockIconSilverSprite);
                if (s != null) avatarLockIcons[index].sprite = s;
            }
            if (avatarLockPills != null && index < avatarLockPills.Length && avatarLockPills[index] != null)
            {
                avatarLockPills[index].SetActive(isGems || isPass || meta.LockKind == AvatarLockKind.Mystery);
                if (avatarLockPills[index].transform is RectTransform pillRt)
                {
                    pillRt.sizeDelta = isPass ? new Vector2(124f, 54f) : new Vector2(136f, 56f);
                }
            }
            if (avatarLockPillBgs != null && index < avatarLockPillBgs.Length && avatarLockPillBgs[index] != null)
            {
                Sprite s = V4ThemePaletteHelper.ResolveSprite(
                    theme,
                    isPass ? "v4_avatar_locked_pill_pass" : "v4_avatar_locked_pill_gem",
                    isPass ? lockPillPassSprite : lockPillGemSprite);
                if (s != null)
                {
                    avatarLockPillBgs[index].sprite = s;
                    avatarLockPillBgs[index].type = Image.Type.Simple;
                }
            }
            if (avatarLockGemIcons != null && index < avatarLockGemIcons.Length && avatarLockGemIcons[index] != null)
            {
                avatarLockGemIcons[index].SetActive(isGems);
            }
            if (avatarLockLabels != null && index < avatarLockLabels.Length && avatarLockLabels[index] != null)
            {
                var mgr = LocalizationManager.Instance;
                avatarLockLabels[index].text = isGems
                    ? meta.GemCost.ToString()
                    : (isPass
                        ? (mgr != null ? mgr.GetWithFallback("ui.profile.pass_tag", "PASS") : "PASS")
                        : (mgr != null ? mgr.GetWithFallback("ui.common.locked", "LOCKED") : "LOCKED"));
                avatarLockLabels[index].color = isPass
                    ? new Color32(255, 241, 181, 255)
                    : (isGems ? new Color32(255, 246, 199, 255) : new Color32(220, 235, 255, 255));
                mgr?.ApplyFontAndMaterial(avatarLockLabels[index]);
            }
        }

        private static string GetLocalizedFrameName(AvatarFrameMeta meta)
        {
            var mgr = LocalizationManager.Instance;
            return mgr != null
                ? mgr.GetWithFallback($"ui.profile.frame.{meta.Index}", meta.DisplayName)
                : meta.DisplayName;
        }

        private void OnSaveClicked()
        {
            bool hasPass = HasDragonPass;
            int prevAvatar = PlayerProfileStore.AvatarIndex;
            int prevFrame = PlayerProfileStore.FrameIndex;
            int saveAvatar = PlayerProfileStore.IsAvatarUnlocked(_pendingAvatar, hasPass)
                ? _pendingAvatar
                : (PlayerProfileStore.IsAvatarUnlocked(prevAvatar, hasPass) ? prevAvatar : 0);

            int level = CurrentPlayerLevel;
            int saveFrame = PlayerProfileStore.IsFrameUnlocked(_pendingFrame, level, hasPass, IsChapterUnlocked)
                ? _pendingFrame
                : (PlayerProfileStore.IsFrameUnlocked(prevFrame, level, hasPass, IsChapterUnlocked) ? prevFrame : 0);

            string rawInput = nameInput != null ? nameInput.text : string.Empty;
            if (!PlayerNameValidator.TryValidate(rawInput, PlayerProfileStore.MaxNameLength, out string cleanName, out PlayerNameValidationError error))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                PunchNameInputInvalid();
                switch (error)
                {
                    case PlayerNameValidationError.Empty:
                        Toast.Show(_mandatoryNameSetup ? "ui.profile.name_required_toast" : "ui.profile.name_too_short");
                        break;
                    case PlayerNameValidationError.TooShort:
                        Toast.Show("ui.profile.name_too_short");
                        break;
                    case PlayerNameValidationError.TooLong:
                        Toast.Show("ui.profile.name_too_long", PlayerProfileStore.MaxNameLength);
                        break;
                    default:
                        Toast.Show("ui.profile.name_invalid");
                        break;
                }
                return;
            }

            PlayerProfileStore.Save(cleanName, saveAvatar, saveFrame);
            if (saveAvatar != prevAvatar)
            {
                EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent
                {
                    type = "avatar",
                    action = "equip",
                    itemId = $"avatar_{saveAvatar}"
                });
            }
            if (saveFrame != prevFrame)
            {
                EventBus<CosmeticTrackedEvent>.Raise(new CosmeticTrackedEvent
                {
                    type = "frame",
                    action = "equip",
                    itemId = $"frame_{saveFrame}"
                });
            }

            if (_mandatoryNameSetup)
            {
                var save = Services.Get<SaveService>();
                if (save?.Data != null)
                {
                    save.Data.hasCompletedInitialNameSetup = true;
                    save.Save();
                }
                _mandatoryNameSetup = false;
            }

            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            Toast.Show("ui.profile.updated_toast");
            base.Close();
        }
    }
}
