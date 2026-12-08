using System;
using CarpFlow.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Popup celebrating a new booster unlocked (gives +3 free uses).
    /// </summary>
    public class BoosterUnlockPopup : UIPopup
    {
        [SerializeField] private Image boosterIcon;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text descriptionLabel;
        [SerializeField] private TMP_Text giftLabel;
        [SerializeField] private Button claimButton;

        [Header("V4 Visual Overrides (Optional)")]
        [SerializeField] private Image iconFrameImage;
        [SerializeField] private TMP_Text headerTitleLabel;
        [SerializeField] private Sprite[] boosterFaceSprites;
        [SerializeField] private Sprite[] boosterArtSprites;
        [SerializeField] private bool useMultiplyGiftPrefix;
        [SerializeField] private bool plainParchmentText;

        private BoosterDefinition _def;
        private Action _onClaimed;

        protected override void Awake()
        {
            base.Awake();
            if (claimButton != null) claimButton.onClick.AddListener(OnClaimClicked);
        }

        public void Setup(BoosterDefinition def, Action onClaimed)
        {
            if (def == null) return;

            _def = def;
            _onClaimed = onClaimed;

            var manager = Localization.LocalizationManager.Instance;
            bool? parchmentOutline = plainParchmentText ? false : (bool?)null;

            if (headerTitleLabel != null && manager != null)
            {
                headerTitleLabel.text = manager.Get("ui.booster_unlock.title", "NEW BOOSTER!");
                manager.ApplyFontAndMaterial(headerTitleLabel, useOutline: true);
            }

            if (nameLabel != null)
            {
                nameLabel.text = manager != null ? manager.Get(def.displayName) : def.displayName;
                manager?.ApplyFontAndMaterial(nameLabel, parchmentOutline);
            }
            if (descriptionLabel != null)
            {
                descriptionLabel.text = manager != null ? manager.Get(def.description) : def.description;
                manager?.ApplyFontAndMaterial(descriptionLabel, parchmentOutline);
            }

            int idx = (int)def.id;
            if (iconFrameImage != null && boosterFaceSprites != null &&
                idx >= 0 && idx < boosterFaceSprites.Length && boosterFaceSprites[idx] != null)
            {
                iconFrameImage.sprite = boosterFaceSprites[idx];
            }

            Sprite artSprite = boosterArtSprites != null &&
                               idx >= 0 && idx < boosterArtSprites.Length && boosterArtSprites[idx] != null
                ? boosterArtSprites[idx]
                : def.icon;
            if (boosterIcon != null && artSprite != null) boosterIcon.sprite = artSprite;

            if (giftLabel != null)
            {
                giftLabel.text = useMultiplyGiftPrefix ? $"\u00D7{def.unlockGift}" : $"+{def.unlockGift}";
                manager?.ApplyFontAndMaterial(giftLabel, useOutline: true);
            }

            if (claimButton != null)
            {
                var lbl = claimButton.GetComponentInChildren<TMP_Text>();
                if (lbl != null && manager != null)
                {
                    lbl.text = manager.Get("ui.common.claim_upper", "CLAIM");
                    manager.ApplyFontAndMaterial(lbl, useOutline: true);
                }
            }
        }

        private void OnClaimClicked()
        {
            if (_def != null)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
            }
            Close();
            _onClaimed?.Invoke();
        }

#if UNITY_EDITOR
        [ContextMenu("Test Show Popup")]
        public void TestShow()
        {
            var def = Core.GameServices.Config != null && Core.GameServices.Config.boosters != null && Core.GameServices.Config.boosters.boosters.Length > 0
                ? Core.GameServices.Config.boosters.boosters[0]
                : null;
            if (def != null)
            {
                Setup(def, null);
                Show();
            }
        }
#endif
    }
}
