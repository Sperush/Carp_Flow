using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.UI
{
    /// <summary>Registry of all views under this canvas. Screens/popups are looked up by type.</summary>
    public class UIRouter : MonoBehaviour
    {
        private readonly Dictionary<Type, UIView> _views = new();
        private readonly List<UIPopup> _openPopups = new();

        /// <summary>True when this router owns at least one view (the main UI canvas).</summary>
        public bool IsMain => _views.Count > 0;

        private void Awake()
        {
            Core.GameServices.EnsureInit();
            foreach (var v in GetComponentsInChildren<UIView>(true))
            {
                _views[v.GetType()] = v;
                if (v is Core.IAdBreaker adBreaker) Core.Services.Register<Core.IAdBreaker>(adBreaker);
                v.HideImmediate();
            }

            // Secondary canvases (overlays without views) must not override the main router.
            if (IsMain)
            {
                Core.Services.Register(this);
                OpenChestPopup.SetShopChestCamerasActive(false);
            }
        }

        private void Start()
        {
            if (!IsMain) return;
            var home = Get<HomeScreen>();
            if (home == null) return;

            var save = Core.Services.Get<Core.SaveService>();
            bool isFreshFirstLaunch = save?.Data != null
                && !save.Data.hasLaunchedFirstLevel
                && save.Data.level <= 1
                && save.Data.levelsWon <= 0;

            if (isFreshFirstLaunch)
            {
                save.Data.hasLaunchedFirstLevel = true;
                save.Save();
                if (home.StartFirstLaunchLevel1Direct())
                    return;
            }

            Show<HomeScreen>();
        }

        private void OnDestroy()
        {
            if (Core.Services.Get<UIRouter>() == this) Core.Services.Unregister<UIRouter>();
        }

        public T Get<T>() where T : UIView => _views.TryGetValue(typeof(T), out var v) ? (T)v : null;

        public T Show<T>() where T : UIView
        {
            var v = Get<T>();
            if (v == null)
            {
                Debug.LogWarning($"[UI] view {typeof(T).Name} not found");
                return null;
            }
            if (v is UIPopup p && !_openPopups.Contains(p)) _openPopups.Add(p);
            v.Show();
            return v;
        }

        public void Hide<T>() where T : UIView => Get<T>()?.Hide();

        public bool AnyPausingPopupOpen(UIPopup except)
        {
            _openPopups.RemoveAll(p => p == null || !p.IsVisible || p == except);
            foreach (var p in _openPopups)
                if (p.PausesGame) return true;
            return false;
        }

        public bool AnyPopupOpen()
        {
            _openPopups.RemoveAll(p => p == null || !p.IsVisible);
            return _openPopups.Count > 0;
        }

        private void Update()
        {
            // Android back button closes the top-most dismissible popup.
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            _openPopups.RemoveAll(p => p == null || !p.IsVisible);
            if (_openPopups.Count > 0 && _openPopups[^1].CanDismissWithBackButton)
                _openPopups[^1].Close();
        }
    }
}
