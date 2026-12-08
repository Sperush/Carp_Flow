using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// UI slot display for an item reward and drop rate in chests.
    /// </summary>
    public class ChestRewardSlot : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text amountLabel;
        [SerializeField] private TMP_Text rateLabel;

        public void Bind(Sprite icon, string amountText, string rateText)
        {
            if (iconImage != null)
            {
                iconImage.sprite = icon;
                iconImage.enabled = icon != null;
            }
            if (amountLabel != null)
            {
                amountLabel.text = amountText;
                Localization.LocalizationManager.Instance?.ApplyFontAndMaterial(amountLabel);
            }
            if (rateLabel != null)
            {
                rateLabel.text = rateText;
                Localization.LocalizationManager.Instance?.ApplyFontAndMaterial(rateLabel);
            }
        }

        private void OnEnable()
        {
            var manager = Localization.LocalizationManager.Instance;
            if (manager != null)
            {
                if (amountLabel != null) manager.ApplyFontAndMaterial(amountLabel);
                if (rateLabel != null) manager.ApplyFontAndMaterial(rateLabel);
            }
        }
    }
}
