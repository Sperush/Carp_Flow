using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound Level Picker modal, Confirm dialog, and top-center Toast notification.
    /// </summary>
    public sealed class ModalAndToastView : MonoBehaviour
    {
        [Header("Toast")]
        [SerializeField] private Image toastBg;
        [SerializeField] private TMP_Text toastText;

        [Header("Level Picker Modal")]
        [SerializeField] private GameObject pickerModal;
        [SerializeField] private Button pickerCloseBtn;
        [SerializeField] private TMP_InputField searchInput;
        [SerializeField] private RectTransform pickerContent;
        [SerializeField] private LevelPickerRowView pickerRowTemplate;

        [Header("Confirm Modal")]
        [SerializeField] private GameObject confirmModal;
        [SerializeField] private TMP_Text confirmTitle;
        [SerializeField] private TMP_Text confirmBody;
        [SerializeField] private Button confirmCancelBtn;
        [SerializeField] private Button confirmOkBtn;

        private bool _initialized;
        private float _toastTimer;
        private readonly List<LevelPickerRowView> _pickerRows = new();
        private List<LevelEntryInfo> _allEntries = new();
        private int _currentLevelNumber;
        private Action<LevelEntryInfo> _onPickEntry;
        private Action _onConfirmAction;

        public bool IsAnyModalOpen =>
            (pickerModal != null && pickerModal.activeSelf) ||
            (confirmModal != null && confirmModal.activeSelf);

        public void Wire(
            Image tBg, TMP_Text tText,
            GameObject pModal, Button pCloseBtn, TMP_InputField pSearchIn, RectTransform pContent, LevelPickerRowView pRowTemplate,
            GameObject cModal, TMP_Text cTitle, TMP_Text cBody, Button cCancelBtn, Button cOkBtn)
        {
            toastBg = tBg;
            toastText = tText;
            pickerModal = pModal;
            pickerCloseBtn = pCloseBtn;
            searchInput = pSearchIn;
            pickerContent = pContent;
            pickerRowTemplate = pRowTemplate;
            confirmModal = cModal;
            confirmTitle = cTitle;
            confirmBody = cBody;
            confirmCancelBtn = cCancelBtn;
            confirmOkBtn = cOkBtn;
        }

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            pickerCloseBtn.onClick.AddListener(() => pickerModal.SetActive(false));
            searchInput.onValueChanged.AddListener(_ => RebuildPickerList());
            confirmCancelBtn.onClick.AddListener(() => confirmModal.SetActive(false));
            confirmOkBtn.onClick.AddListener(() =>
            {
                confirmModal.SetActive(false);
                _onConfirmAction?.Invoke();
            });

            if (toastBg != null) toastBg.gameObject.SetActive(false);
            if (pickerModal != null) pickerModal.SetActive(false);
            if (confirmModal != null) confirmModal.SetActive(false);
            if (pickerRowTemplate != null) pickerRowTemplate.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && toastBg != null)
                    toastBg.gameObject.SetActive(false);
            }
        }

        public void HideToast()
        {
            _toastTimer = 0f;
            if (toastBg != null) toastBg.gameObject.SetActive(false);
        }

        public void ShowToast(string message, bool isError = false, float duration = 2.6f)
        {
            if (string.IsNullOrEmpty(message) || toastBg == null) return;
            toastBg.color = isError ? ToolTheme.Danger : ToolTheme.SurfaceCard;
            toastText.color = isError ? ToolTheme.AccentPrimaryDark : ToolTheme.AccentPrimary;
            toastText.text = message;
            toastBg.gameObject.SetActive(true);
            _toastTimer = duration;
        }

        public void ShowLevelPicker(List<LevelEntryInfo> entries, int currentLevelNumber, Action<LevelEntryInfo> onPick)
        {
            _allEntries = entries ?? new List<LevelEntryInfo>();
            _currentLevelNumber = currentLevelNumber;
            _onPickEntry = onPick;
            searchInput.text = string.Empty;
            RebuildPickerList();
            pickerModal.SetActive(true);
        }

        public void ShowConfirm(string title, string message, Action onConfirm)
        {
            confirmTitle.text = title;
            confirmBody.text = message;
            _onConfirmAction = onConfirm;
            confirmModal.SetActive(true);
        }

        public void CloseModals()
        {
            if (pickerModal != null) pickerModal.SetActive(false);
            if (confirmModal != null) confirmModal.SetActive(false);
        }

        private void RebuildPickerList()
        {
            if (pickerRowTemplate == null) return;
            string filter = (searchInput.text ?? string.Empty).Trim().ToLowerInvariant();
            var filtered = new List<LevelEntryInfo>();

            for (int i = 0; i < _allEntries.Count; i++)
            {
                var e = _allEntries[i];
                if (string.IsNullOrEmpty(filter) ||
                    e.Name.ToLowerInvariant().Contains(filter) ||
                    e.LevelNumber.ToString().Contains(filter) ||
                    e.Difficulty.ToString().ToLowerInvariant().Contains(filter))
                {
                    filtered.Add(e);
                }
            }

            while (_pickerRows.Count < filtered.Count)
            {
                var inst = Instantiate(pickerRowTemplate, pickerContent);
                inst.name = $"LevelRow_{_pickerRows.Count}";
                _pickerRows.Add(inst);
            }

            for (int i = 0; i < _pickerRows.Count; i++)
            {
                bool active = i < filtered.Count;
                _pickerRows[i].gameObject.SetActive(active);
                if (!active) continue;

                var entry = filtered[i];
                _pickerRows[i].Bind(entry, entry.LevelNumber == _currentLevelNumber, picked =>
                {
                    pickerModal.SetActive(false);
                    _onPickEntry?.Invoke(picked);
                });
            }
        }
    }
}
