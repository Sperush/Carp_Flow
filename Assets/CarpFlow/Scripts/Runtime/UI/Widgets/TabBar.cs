using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Reusable controller for a collection of <see cref="TabBarItem"/> components.
    /// Handles tab selection, switching, state updates, and dynamic addition/removal of tabs.
    /// </summary>
    public class TabBar : MonoBehaviour
    {
        [Tooltip("List of tab items managed by this tab bar.")]
        [SerializeField] private List<TabBarItem> tabs = new List<TabBarItem>();

        [Tooltip("ID of the default tab to select on start.")]
        [SerializeField] private string defaultTabId = "Home";

        [Tooltip("If true, automatically populates tabs from child TabBarItem components if tabs list is empty.")]
        [SerializeField] private bool autoFindTabs = true;

        [Header("Vertical Tab Dividers")]
        [SerializeField] private Image[] tabDividers = Array.Empty<Image>();

        public event Action<TabBarItem> OnTabChanged;
        public Func<TabBarItem, bool> CanSelectTab;
        public TabBarItem CurrentTab { get; private set; }
        public IReadOnlyList<TabBarItem> Tabs => tabs;
        public IReadOnlyList<Image> Dividers => tabDividers;
        public string DefaultTabId { get => defaultTabId; set => defaultTabId = value; }

        public bool CanSelect(TabBarItem tab)
        {
            if (tab == null || tab.IsLocked) return false;
            return CanSelectTab == null || CanSelectTab(tab);
        }

        private void Awake()
        {
            RefreshTabs();
            SyncDividersForActiveTab();
        }

        private void Start()
        {
            if (CurrentTab == null && !string.IsNullOrEmpty(defaultTabId))
            {
                SelectTab(defaultTabId, instant: true);
            }
            SyncDividersForActiveTab();
        }

        public void RefreshTabs()
        {
            if (autoFindTabs && (tabs == null || tabs.Count == 0))
            {
                tabs = new List<TabBarItem>(GetComponentsInChildren<TabBarItem>(true));
            }

            if (tabs != null)
            {
                foreach (var tab in tabs)
                {
                    if (tab != null)
                    {
                        tab.BindTabBar(this);
                    }
                }
            }
        }

        public bool SelectTab(TabBarItem tab, bool instant = false)
        {
            if (tab == null) return false;

            if (tab.IsLocked)
            {
                return false;
            }

            if (CurrentTab == tab) return true;

            if (!instant && CanSelectTab != null && !CanSelectTab(tab))
            {
                return false;
            }

            CurrentTab = tab;

            int activeIdx = -1;
            if (tabs != null)
            {
                for (int i = 0; i < tabs.Count; i++)
                {
                    var t = tabs[i];
                    if (t == null) continue;
                    bool isSel = t == tab;
                    if (isSel) activeIdx = i;
                    t.SetSelected(isSel, instant);
                }
            }

            SyncDividersForActiveTab(activeIdx);
            OnTabChanged?.Invoke(tab);
            return true;
        }

        public void SyncDividersForActiveTab(int activeIndex = -1)
        {
            if (tabDividers == null || tabDividers.Length == 0)
            {
                var divContainer = transform.Find("Dividers");
                if (divContainer != null && divContainer.childCount > 0)
                {
                    var found = new List<Image>(divContainer.childCount);
                    for (int i = 0; i < divContainer.childCount; i++)
                    {
                        if (divContainer.GetChild(i).TryGetComponent<Image>(out var img))
                            found.Add(img);
                    }
                    tabDividers = found.ToArray();
                }
            }

            if (tabDividers == null || tabDividers.Length == 0) return;

            if (activeIndex < 0 && tabs != null)
            {
                for (int i = 0; i < tabs.Count; i++)
                {
                    if (tabs[i] != null && (tabs[i] == CurrentTab || tabs[i].IsSelected))
                    {
                        activeIndex = i;
                        break;
                    }
                }
            }

            for (int d = 0; d < tabDividers.Length; d++)
            {
                var img = tabDividers[d];
                if (img == null) continue;
                bool visible = activeIndex < 0 || (d != activeIndex && d != activeIndex - 1);
                if (img.gameObject.activeSelf != visible)
                    img.gameObject.SetActive(visible);
            }
        }

        public void ApplyDividerColor(Color color)
        {
            SyncDividersForActiveTab();
            if (tabDividers == null) return;
            for (int d = 0; d < tabDividers.Length; d++)
            {
                if (tabDividers[d] != null)
                    tabDividers[d].color = color;
            }
        }

        public bool SelectTab(string id, bool instant = false)
        {
            var tab = GetTab(id);
            if (tab != null)
            {
                return SelectTab(tab, instant);
            }
            return false;
        }

        public bool SelectTab(int index, bool instant = false)
        {
            var tab = GetTab(index);
            if (tab != null)
            {
                return SelectTab(tab, instant);
            }
            return false;
        }

        public TabBarItem GetTab(string id)
        {
            if (tabs == null) return null;
            return tabs.Find(t => t != null && string.Equals(t.TabId, id, StringComparison.OrdinalIgnoreCase));
        }

        public TabBarItem GetTab(int index)
        {
            if (tabs == null || index < 0 || index >= tabs.Count) return null;
            return tabs[index];
        }

        public void SetTabLocked(string id, bool locked, string message = null)
        {
            var tab = GetTab(id);
            if (tab != null)
            {
                tab.SetLocked(locked, message);
            }
        }

        public void AddTab(TabBarItem tab)
        {
            if (tab == null || tabs.Contains(tab)) return;
            tabs.Add(tab);
            tab.BindTabBar(this);
        }

        public void RemoveTab(TabBarItem tab)
        {
            if (tab == null) return;
            tabs.Remove(tab);
        }
    }
}
