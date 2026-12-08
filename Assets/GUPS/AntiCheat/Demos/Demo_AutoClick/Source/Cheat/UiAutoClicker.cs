// Unity
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
#endif

namespace GUPS.AntiCheat.Demo.Demo_AutoClick
{
    /// <summary>
    /// Simulates an auto clicker that hammers the A button of a virtual gamepad at a configurable rate. Player 2's
    /// target listens to <c>&lt;Gamepad&gt;/buttonSouth</c>, so the fake presses reach the game through the same
    /// Input System event queue a real auto clicker (SendInput, a macro pad or a driver) would use.
    /// </summary>
    /// <remarks>
    /// The clicker never calls <c>InputSystem.Update()</c>. It only queues press/release state events with
    /// sub-frame timestamps; the Input System delivers them in the next input update exactly like hardware input.
    /// </remarks>
    public class UiAutoClicker : MonoBehaviour
    {
#if ENABLE_INPUT_SYSTEM
        // UI
        #region UI

        /// <summary>
        /// Toggle that starts and stops the auto clicker.
        /// </summary>
        [SerializeField]
        private Toggle runToggle;

        /// <summary>
        /// Slider selecting the clicks per second.
        /// </summary>
        [SerializeField]
        private Slider rateSlider;

        /// <summary>
        /// Shows the selected clicks per second.
        /// </summary>
        [SerializeField]
        private Text rateText;

        #endregion

        // Clicker
        #region Clicker

        /// <summary>
        /// Clicks per second the auto clicker produces while running (Default: 40).
        /// </summary>
        [SerializeField]
        [Range(1f, 100f)]
        [Tooltip("Clicks per second the auto clicker produces while running.")]
        private float clicksPerSecond = 40f;

        /// <summary>
        /// Gets or sets the clicks per second the auto clicker produces while running.
        /// </summary>
        public float ClicksPerSecond
        {
            get => this.clicksPerSecond;
            set => this.SetClicksPerSecond(value);
        }

        /// <summary>
        /// Gets or sets whether the auto clicker is running.
        /// </summary>
        public bool IsRunning { get; private set; }

        /// <summary>
        /// Gets the virtual gamepad the auto clicker presses on.
        /// </summary>
        public Gamepad VirtualGamepad { get; private set; }

        /// <summary>
        /// Real time of the next simulated click.
        /// </summary>
        private double nextClickTime;

        #endregion

        // Lifecycle
        #region Lifecycle

        private void OnEnable()
        {
            // The virtual gamepad is a full Input System device: Player 2's action binds to it like to a real one.
            this.VirtualGamepad = InputSystem.AddDevice<Gamepad>("Demo Auto Clicker");

            if (this.runToggle != null)
            {
                this.runToggle.SetIsOnWithoutNotify(false);
                this.runToggle.onValueChanged.AddListener(this.SetRunning);
            }

            if (this.rateSlider != null)
            {
                this.rateSlider.SetValueWithoutNotify(this.clicksPerSecond);
                this.rateSlider.onValueChanged.AddListener(this.SetClicksPerSecond);
            }

            this.RefreshRateText();
        }

        private void OnDisable()
        {
            this.SetRunning(false);

            if (this.runToggle != null)
            {
                this.runToggle.onValueChanged.RemoveListener(this.SetRunning);
            }

            if (this.rateSlider != null)
            {
                this.rateSlider.onValueChanged.RemoveListener(this.SetClicksPerSecond);
            }

            if (this.VirtualGamepad != null && this.VirtualGamepad.added)
            {
                InputSystem.RemoveDevice(this.VirtualGamepad);
            }

            this.VirtualGamepad = null;
        }

        private void Update()
        {
            if (!this.IsRunning || this.VirtualGamepad == null)
            {
                return;
            }

            this.ClearUiSelection();

            double var_Now = Time.realtimeSinceStartupAsDouble;
            double var_Interval = 1.0 / Mathf.Max(1f, this.clicksPerSecond);

            // Queue every click that is due since the last frame with its own timestamp, so several clicks per
            // frame stay distinguishable for the monitor (like a real auto clicker at 40/s on a 60 Hz game).
            int var_Safety = 0;

            while (this.nextClickTime <= var_Now && var_Safety++ < 256)
            {
                InputSystem.QueueStateEvent(this.VirtualGamepad, new GamepadState().WithButton(GamepadButton.South), this.nextClickTime);
                InputSystem.QueueStateEvent(this.VirtualGamepad, new GamepadState(), this.nextClickTime + var_Interval * 0.5);

                this.nextClickTime += var_Interval;
            }
        }

        #endregion

        // Control
        #region Control

        /// <summary>
        /// Starts or stops the auto clicker.
        /// </summary>
        /// <param name="_Run"><c>true</c> to start clicking.</param>
        public void SetRunning(bool _Run)
        {
            if (this.IsRunning == _Run)
            {
                return;
            }

            this.IsRunning = _Run;
            this.nextClickTime = Time.realtimeSinceStartupAsDouble;

            if (_Run)
            {
                this.ClearUiSelection();
            }

            if (!_Run && this.VirtualGamepad != null && this.VirtualGamepad.added)
            {
                // Make sure the button is released when stopping.
                InputSystem.QueueStateEvent(this.VirtualGamepad, new GamepadState());
            }

            if (this.runToggle != null && this.runToggle.isOn != _Run)
            {
                this.runToggle.SetIsOnWithoutNotify(_Run);
            }
        }

        /// <summary>
        /// Sets the clicks per second.
        /// </summary>
        /// <param name="_ClicksPerSecond">Clicks per second, clamped to 1-100.</param>
        public void SetClicksPerSecond(float _ClicksPerSecond)
        {
            this.clicksPerSecond = Mathf.Clamp(Mathf.Round(_ClicksPerSecond), 1f, 100f);

            if (this.rateSlider != null && !Mathf.Approximately(this.rateSlider.value, this.clicksPerSecond))
            {
                this.rateSlider.SetValueWithoutNotify(this.clicksPerSecond);
            }

            this.RefreshRateText();
        }

        /// <summary>
        /// Sets the clicks per second and starts the auto clicker (used by the preset buttons).
        /// </summary>
        /// <param name="_ClicksPerSecond">Clicks per second, clamped to 1-100.</param>
        public void StartWithRate(float _ClicksPerSecond)
        {
            this.SetClicksPerSecond(_ClicksPerSecond);
            this.SetRunning(true);
        }

        /// <summary>
        /// Deselects the UI while the clicker runs. The gamepad A button is also the UI's Submit button, so the
        /// simulated presses would otherwise "submit" whatever was clicked last - e.g. flip the run toggle straight
        /// back off. A real auto clicker has the same side effect on menus.
        /// </summary>
        private void ClearUiSelection()
        {
            EventSystem var_EventSystem = EventSystem.current;

            if (var_EventSystem != null && var_EventSystem.currentSelectedGameObject != null)
            {
                var_EventSystem.SetSelectedGameObject(null);
            }
        }

        /// <summary>
        /// Updates the rate label.
        /// </summary>
        private void RefreshRateText()
        {
            if (this.rateText != null)
            {
                this.rateText.text = this.clicksPerSecond.ToString("0") + " clicks / s";
            }
        }

        #endregion
#endif
    }
}
