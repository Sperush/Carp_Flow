using System;
using CarpFlow.Core;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Inventory-style popup: one slot per possible chest reward with its drop rate.
    /// Layout is built by CarpFlow/Build Feature Popups; afterwards everything can be tweaked by hand.
    /// </summary>
    public class ChestInfoPopup : UIPopup
    {
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text hintLabel;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TMP_Text confirmLabel;
        [SerializeField] private Image confirmIcon;
        [SerializeField] private Sprite adSprite;
        [SerializeField] private Sprite coinSprite;
        [SerializeField] private Button closeButton;
        [Tooltip("Fallback icon for Gems rewards.")]
        [SerializeField] private Sprite gemSprite;

        [Header("Slots")]
        [Tooltip("Prefab for reward item slot.")]
        [SerializeField] private ChestRewardSlot slotPrefab;
        [Tooltip("Container holding instantiated slots (e.g. Panel or a GridLayoutGroup container).")]
        [SerializeField] private Transform slotContainer;
        [Tooltip("Pre-spawned slots in scene (optional / fallback).")]
        [SerializeField] private ChestRewardSlot[] staticSlots;

        private readonly System.Collections.Generic.List<ChestRewardSlot> _spawnedSlots = new();
        private Action _onConfirm;
        private ShopCatalog.Chest _currentChest;
        private string _rawConfirmText;
        private Vector2 _iconSize = new Vector2(64.54f, 64.54f);
        private Coroutine _layoutRoutine;

        protected override void Awake()
        {
            base.Awake();
            if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirm);
            if (closeButton != null) closeButton.onClick.AddListener(Close);

            if (confirmIcon == null && confirmButton != null)
            {
                var iconTrans = confirmButton.transform.Find("icon") ?? confirmButton.transform.Find("Icon");
                if (iconTrans != null) confirmIcon = iconTrans.GetComponent<Image>();
            }
            if (confirmIcon != null)
            {
                var sz = confirmIcon.rectTransform.sizeDelta;
                if (sz.x > 0 && sz.y > 0) _iconSize = sz;
            }
            if (adSprite == null)
            {
                adSprite = Resources.Load<Sprite>("icon_ads");
            }
            if (coinSprite == null)
            {
                coinSprite = Resources.Load<Sprite>("coins");
            }
        }

        private void OnEnable()
        {
            Localization.LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            RefreshTexts();
        }

        private void OnDisable()
        {
            Localization.LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(string code)
        {
            RefreshTexts();
        }

        public void RefreshTexts()
        {
            var manager = Localization.LocalizationManager.Instance;
            if (titleLabel != null)
            {
                if (_currentChest != null && !string.IsNullOrEmpty(_currentChest.title))
                {
                    titleLabel.text = manager != null ? manager.Get(_currentChest.title) : _currentChest.title;
                }
                manager?.ApplyFontAndMaterial(titleLabel);
            }
            if (hintLabel != null)
            {
                hintLabel.text = manager != null ? manager.Get("ui.chest_info.hint", "Open to get 1 of these rewards") : "Open to get 1 of these rewards";
                manager?.ApplyFontAndMaterial(hintLabel);
            }
            if (confirmLabel != null)
            {
                if (!string.IsNullOrEmpty(_rawConfirmText))
                {
                    confirmLabel.text = manager != null ? manager.Get(_rawConfirmText) : _rawConfirmText;
                }
                manager?.ApplyFontAndMaterial(confirmLabel);
            }

            if (gameObject.activeInHierarchy)
            {
                RebuildLayouts();
            }
        }

        public void Setup(ShopCatalog.Chest chest, string confirmText, Action onConfirm, Sprite customIcon = null, bool hideConfirmIcon = false)
        {
            adSprite = CarpFlow.Internal.VaultSpriteRestorer.ResolveSprite(adSprite);
            coinSprite = CarpFlow.Internal.VaultSpriteRestorer.ResolveSprite(coinSprite);
            gemSprite = CarpFlow.Internal.VaultSpriteRestorer.ResolveSprite(gemSprite);
            customIcon = CarpFlow.Internal.VaultSpriteRestorer.ResolveSprite(customIcon);

            _currentChest = chest;
            _rawConfirmText = confirmText;
            _onConfirm = onConfirm;
            RefreshTexts();

            if (confirmIcon == null && confirmButton != null)
            {
                var iconTrans = confirmButton.transform.Find("icon") ?? confirmButton.transform.Find("Icon");
                if (iconTrans != null) confirmIcon = iconTrans.GetComponent<Image>();
            }

            if (confirmIcon != null)
            {
                if (hideConfirmIcon)
                {
                    confirmIcon.gameObject.SetActive(false);
                }
                else
                {
                    Sprite icon = customIcon;
                    if (icon == null)
                    {
                        // Auto-detect based on chest cost: 0 = ad, > 0 = coins/gems
                        bool isAd = chest.gemCost <= 0;
                        if (isAd)
                        {
                            icon = adSprite != null ? adSprite : Resources.Load<Sprite>("icon_ads");
                        }
                        else
                        {
                            icon = coinSprite != null ? coinSprite : (gemSprite != null ? gemSprite : Resources.Load<Sprite>("coins"));
                        }
                    }

                    if (icon != null)
                    {
                        confirmIcon.sprite = icon;
                        confirmIcon.gameObject.SetActive(true);
                    }
                    else
                    {
                        confirmIcon.gameObject.SetActive(false);
                    }
                }
            }

            var boosters = GameServices.Config != null ? GameServices.Config.boosters : null;
            int count = chest.rewards != null ? chest.rewards.Length : 0;

            if (slotPrefab != null)
            {
                var container = slotContainer != null ? slotContainer : (panel != null ? panel : transform);
                
                // Hide static slots if prefab is used
                if (staticSlots != null)
                {
                    foreach (var s in staticSlots)
                        if (s != null) s.gameObject.SetActive(false);
                }

                while (_spawnedSlots.Count < count)
                {
                    var instance = Instantiate(slotPrefab, container);
                    CarpFlow.Internal.VaultSpriteRestorer.RestoreGameObject(instance.gameObject);
                    Services.Get<ThemeService>()?.ApplyToGameObject(instance.gameObject);
                    _spawnedSlots.Add(instance);
                }

                for (int i = 0; i < _spawnedSlots.Count; i++)
                {
                    bool active = i < count;
                    _spawnedSlots[i].gameObject.SetActive(active);
                    if (!active) continue;

                    var r = chest.rewards[i];
                    Sprite icon = gemSprite;
                    if (r.IsBooster && boosters != null)
                    {
                        var def = boosters.Get(r.Booster);
                        if (def != null && def.icon != null) icon = def.icon;
                    }

                    string amount = r.IsBooster ? $"x{r.amount}" : $"{r.amount}";
                    string rate = $"{ShopService.DropChance(chest, i) * 100f:0.#}%";
                    _spawnedSlots[i].Bind(icon, amount, rate);
                }
            }
            else if (staticSlots != null && staticSlots.Length > 0)
            {
                for (int i = 0; i < staticSlots.Length; i++)
                {
                    bool used = i < count;
                    if (staticSlots[i] != null) staticSlots[i].gameObject.SetActive(used);
                    if (!used) continue;

                    var r = chest.rewards[i];
                    Sprite icon = gemSprite;
                    if (r.IsBooster && boosters != null)
                    {
                        var def = boosters.Get(r.Booster);
                        if (def != null && def.icon != null) icon = def.icon;
                    }

                    string amount = r.IsBooster ? $"x{r.amount}" : $"{r.amount}";
                    string rate = $"{ShopService.DropChance(chest, i) * 100f:0.#}%";
                    staticSlots[i].Bind(icon, amount, rate);
                }
            }

            if (gameObject.activeInHierarchy)
            {
                RebuildLayouts();
            }
        }

        protected override void OnShow()
        {
            base.OnShow();
            RebuildLayouts();
            if (_layoutRoutine != null) StopCoroutine(_layoutRoutine);
            _layoutRoutine = StartCoroutine(CoRefreshLayout());
        }

        private System.Collections.IEnumerator CoRefreshLayout()
        {
            // Wait 1 frame so nested LayoutGroups and ContentSizeFitters finish initial pass
            yield return null;
            RebuildLayouts();
            _layoutRoutine = null;
        }

        public void RebuildLayouts()
        {
            if (!gameObject.activeInHierarchy) return;

            if (confirmIcon != null)
            {
                var le = confirmIcon.GetComponent<LayoutElement>();
                if (le == null) le = confirmIcon.gameObject.AddComponent<LayoutElement>();
                float w = _iconSize.x > 0 ? _iconSize.x : (confirmIcon.rectTransform.sizeDelta.x > 0 ? confirmIcon.rectTransform.sizeDelta.x : 64.54f);
                float h = _iconSize.y > 0 ? _iconSize.y : (confirmIcon.rectTransform.sizeDelta.y > 0 ? confirmIcon.rectTransform.sizeDelta.y : 64.54f);
                le.preferredWidth = w;
                le.preferredHeight = h;
                le.minWidth = w;
                le.minHeight = h;
                confirmIcon.rectTransform.sizeDelta = new Vector2(w, h);
                confirmIcon.preserveAspect = true;
            }

            if (confirmLabel != null)
            {
                confirmLabel.ForceMeshUpdate();
                if (confirmLabel.rectTransform != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(confirmLabel.rectTransform);
                }
            }

            if (confirmButton != null)
            {
                var btnRt = confirmButton.GetComponent<RectTransform>();
                if (btnRt != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(btnRt);
                }
            }

            if (slotContainer is RectTransform slotRt)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(slotRt);
            }

            Canvas.ForceUpdateCanvases();
        }

        private void OnConfirm()
        {
            var cb = _onConfirm;
            _onConfirm = null;
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            Close();
            cb?.Invoke();
        }

        protected override void OnHide()
        {
            if (_layoutRoutine != null)
            {
                StopCoroutine(_layoutRoutine);
                _layoutRoutine = null;
            }
            _onConfirm = null;
            base.OnHide();
        }
    }
}
