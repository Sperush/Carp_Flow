#if ENABLE_INPUT_SYSTEM

// System
using System;
using System.Collections;
using System.Collections.Generic;

// Test
using NUnit.Framework;

// Unity
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Detector;
using GUPS.AntiCheat.Core.Input;

// GUPS - AntiCheat
using GUPS.AntiCheat.Detector.Input;
using GUPS.AntiCheat.Monitor.Input;
using GUPS.AntiCheat.Protected.Input;

namespace GUPS.AntiCheat.Tests
{
    /// <summary>
    /// Base fixture for the in-game input tests. Builds a real 'AntiCheat-Monitor' with an 'Input Cheating Detector'
    /// child (InputMonitor + InputCheatingDetector, default settings: 10 / 30) before every test, adds virtual
    /// gamepads to the Input System and feeds them press events with exact timestamps, exactly like an auto clicker
    /// or a second player would.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Gamepads are used for all physical input because the Input System routes them to the game regardless of
    /// whether the game view has focus; keyboard and pointer events are held back for the editor otherwise.
    /// </para>
    /// <para>
    /// Two editor specifics shape the helpers. Queued events are processed by the frame's own input update, a manual
    /// <c>InputSystem.Update()</c> does not deliver them reliably with the native runtime, so every helper that
    /// queues events yields one frame and the tests assert afterwards. And the editor silently discards state events
    /// timestamped between leaving edit mode and having entered play mode, so backdated bursts never reach behind
    /// <see cref="Epoch"/> (the first set up of the run) - <see cref="Burst"/> waits until enough real time has
    /// passed instead.
    /// </para>
    /// </remarks>
    public abstract class InputPlayModeFixture
    {
        // Constants
        #region Constants

        /// <summary>
        /// The button the tests hammer.
        /// </summary>
        protected const GamepadButton Button = GamepadButton.South;

        #endregion

        // Epoch
        #region Epoch

        /// <summary>
        /// The real time of the first set up in this play mode session; no event is ever timestamped before it.
        /// </summary>
        protected static double Epoch { get; private set; }

        /// <summary>
        /// Starts a new epoch with every play mode session, also when domain reload is disabled.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEpoch()
        {
            Epoch = 0.0;
        }

        /// <summary>
        /// The foreign actions (project wide actions, URP's rendering debugger, ...) disabled for the test and
        /// re-enabled on tear down.
        /// </summary>
        private readonly List<InputAction> disabledActions = new List<InputAction>();

        #endregion

        // Scene
        #region Scene

        /// <summary>
        /// The root GameObject carrying the <see cref="AntiCheatMonitor"/>.
        /// </summary>
        protected GameObject Root { get; private set; }

        /// <summary>
        /// The anti cheat monitor of the test.
        /// </summary>
        protected AntiCheatMonitor AntiCheat { get; private set; }

        /// <summary>
        /// The input monitor of the test.
        /// </summary>
        protected InputMonitor Monitor { get; private set; }

        /// <summary>
        /// The input cheating detector of the test.
        /// </summary>
        protected InputCheatingDetector Detector { get; private set; }

        /// <summary>
        /// The devices added by the test, removed on tear down.
        /// </summary>
        private readonly List<InputDevice> devices = new List<InputDevice>();

        /// <summary>
        /// Disposables (actions, subscriptions) created by the test, disposed on tear down.
        /// </summary>
        private readonly List<IDisposable> disposables = new List<IDisposable>();

        [SetUp]
        public virtual void SetUp()
        {
            if (Epoch <= 0.0)
            {
                Epoch = InputPressTracker.Now();
            }

            ProtectedInput.Reset();

            DestroyStrayMonitors();

            // Foreign actions (the project wide 'Jump' and 'Submit', URP's 'Debug Validate', ...) are bound to the
            // gamepad buttons as well and would show up as further monitored inputs; only the actions created by the
            // tests should perform.
            InputSystem.ListEnabledActions(this.disabledActions);

            for (int i = 0; i < this.disabledActions.Count; i++)
            {
                this.disabledActions[i].Disable();
            }

            // Same layout as the 'Anti Cheat Monitor' prefab: the detector prefab is a child of the monitor. Built
            // inactive so Awake runs once the hierarchy is complete.
            this.Root = new GameObject("AntiCheat-Monitor (Test)");
            this.Root.SetActive(false);

            GameObject var_Child = new GameObject("Input Cheating Detector");
            var_Child.transform.SetParent(this.Root.transform);

            this.Monitor = var_Child.AddComponent<InputMonitor>();
            this.Detector = var_Child.AddComponent<InputCheatingDetector>();

            this.AntiCheat = this.Root.AddComponent<AntiCheatMonitor>();

            this.Root.SetActive(true);
        }

        [TearDown]
        public virtual void TearDown()
        {
            for (int i = 0; i < this.disposables.Count; i++)
            {
                this.disposables[i].Dispose();
            }

            this.disposables.Clear();

            for (int i = 0; i < this.devices.Count; i++)
            {
                if (this.devices[i].added)
                {
                    InputSystem.RemoveDevice(this.devices[i]);
                }
            }

            this.devices.Clear();

            this.DestroyAntiCheat();

            DestroyStrayMonitors();

            ProtectedInput.Reset();

            for (int i = 0; i < this.disabledActions.Count; i++)
            {
                this.disabledActions[i].Enable();
            }

            this.disabledActions.Clear();
        }

        /// <summary>
        /// Destroys the anti cheat hierarchy of the test (e.g. to test the behaviour without a detector).
        /// </summary>
        protected void DestroyAntiCheat()
        {
            if (this.Root != null)
            {
                UnityEngine.Object.DestroyImmediate(this.Root);
            }

            this.Root = null;
            this.AntiCheat = null;
            this.Monitor = null;
            this.Detector = null;
        }

        /// <summary>
        /// Destroys every <see cref="AntiCheatMonitor"/> in the scene, including the persistent singleton the
        /// <see cref="AntiCheatMonitor.Instance"/> getter creates on demand, so the next test starts clean.
        /// </summary>
        private static void DestroyStrayMonitors()
        {
            AntiCheatMonitor[] var_Monitors = UnityEngine.Object.FindObjectsByType<AntiCheatMonitor>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < var_Monitors.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(var_Monitors[i].gameObject);
            }
        }

        /// <summary>
        /// Registers a disposable to be disposed on tear down.
        /// </summary>
        /// <typeparam name="T">The disposable type.</typeparam>
        /// <param name="_Disposable">The disposable.</param>
        /// <returns>The disposable.</returns>
        protected T Track<T>(T _Disposable) where T : IDisposable
        {
            this.disposables.Add(_Disposable);

            return _Disposable;
        }

        #endregion

        // Devices
        #region Devices

        /// <summary>
        /// Adds a virtual gamepad (a further player's controller) to the Input System.
        /// </summary>
        /// <returns>The gamepad.</returns>
        protected Gamepad AddGamepad()
        {
            Gamepad var_Gamepad = InputSystem.AddDevice<Gamepad>();

            this.devices.Add(var_Gamepad);

            return var_Gamepad;
        }

        /// <summary>
        /// Returns the id of <see cref="Button"/> on the gamepad.
        /// </summary>
        /// <param name="_Gamepad">The gamepad.</param>
        /// <returns>The input id.</returns>
        protected static InputId ButtonOf(Gamepad _Gamepad)
        {
            return InputId.GamepadButton(Button, _Gamepad);
        }

        /// <summary>
        /// Queues one press and release of a button. The events are processed by the next frame's input update.
        /// </summary>
        /// <param name="_Gamepad">The gamepad.</param>
        /// <param name="_Button">The button.</param>
        /// <param name="_Time">The event time (same timeline as <c>Time.realtimeSinceStartup</c>), <c>-1</c> for now.</param>
        protected static void QueuePress(Gamepad _Gamepad, GamepadButton _Button = Button, double _Time = -1.0)
        {
            InputSystem.QueueStateEvent(_Gamepad, new GamepadState().WithButton(_Button), _Time);
            InputSystem.QueueStateEvent(_Gamepad, new GamepadState(), _Time);
        }

        /// <summary>
        /// Presses and releases a button and waits for the frame that processes it. Afterwards the press is
        /// recorded and "down" for the current frame.
        /// </summary>
        /// <param name="_Gamepad">The gamepad.</param>
        /// <param name="_Button">The button.</param>
        /// <returns>The instruction.</returns>
        protected static IEnumerator Press(Gamepad _Gamepad, GamepadButton _Button = Button)
        {
            QueuePress(_Gamepad, _Button);

            yield return null;
        }

        /// <summary>
        /// Simulates an auto clicker: <paramref name="_Count"/> presses spread evenly over the last
        /// <paramref name="_SpanSeconds"/> seconds (oldest first, the last one now), processed by one input update. The
        /// event timestamps carry the spacing, so the monitor sees the burst exactly as a real one. Waits for the
        /// frame that processes the burst.
        /// </summary>
        /// <param name="_Gamepad">The gamepad.</param>
        /// <param name="_Count">The number of presses.</param>
        /// <param name="_SpanSeconds">The seconds the presses are spread over.</param>
        /// <param name="_Button">The button.</param>
        /// <returns>The instruction.</returns>
        protected static IEnumerator Burst(Gamepad _Gamepad, int _Count, double _SpanSeconds, GamepadButton _Button = Button)
        {
            yield return WaitForHistory(_SpanSeconds);

            QueueBurst(_Gamepad, _Count, _SpanSeconds, _Button);

            yield return null;
        }

        /// <summary>
        /// Waits until <paramref name="_Seconds"/> of real time have passed since <see cref="Epoch"/>, so a burst
        /// backdated that far stays within the play mode session (see <see cref="QueueBurst"/>).
        /// </summary>
        /// <param name="_Seconds">The history a following burst needs.</param>
        /// <returns>The instruction.</returns>
        protected static IEnumerator WaitForHistory(double _Seconds)
        {
            return WaitRealSeconds(Epoch + _Seconds - InputPressTracker.Now());
        }

        /// <summary>
        /// Queues a burst without waiting (to interleave several devices in one input update); yield one frame
        /// afterwards. Call <see cref="WaitForHistory"/> first if the burst must keep its full span.
        /// </summary>
        /// <remarks>
        /// A burst never reaches back behind <see cref="Epoch"/> (the editor discards events timestamped before play
        /// mode was entered) or behind the device's last update (the Input System discards events older than that),
        /// so a burst right after an earlier one is compressed into the time since.
        /// </remarks>
        /// <param name="_Gamepad">The gamepad.</param>
        /// <param name="_Count">The number of presses.</param>
        /// <param name="_SpanSeconds">The seconds the presses are spread over.</param>
        /// <param name="_Button">The button.</param>
        protected static void QueueBurst(Gamepad _Gamepad, int _Count, double _SpanSeconds, GamepadButton _Button = Button)
        {
            double var_Floor = Math.Max(Epoch, _Gamepad.lastUpdateTime);
            double var_End = Math.Max(InputPressTracker.Now(), var_Floor);
            double var_Start = Math.Max(var_End - _SpanSeconds, var_Floor);
            double var_Step = (var_End - var_Start) / _Count;

            for (int i = 0; i < _Count; i++)
            {
                QueuePress(_Gamepad, _Button, var_Start + (i + 1) * var_Step);
            }
        }

        #endregion

        // Actions
        #region Actions

        /// <summary>
        /// Creates and enables an action map with one button action 'Attack' bound to <see cref="Button"/>, restricted
        /// to the given gamepad - the setup of one player in local multiplayer.
        /// </summary>
        /// <param name="_Gamepad">The player's gamepad.</param>
        /// <returns>The enabled attack action.</returns>
        protected InputAction CreateAttackAction(Gamepad _Gamepad)
        {
            InputActionMap var_Map = new InputActionMap("Player");

            InputAction var_Attack = var_Map.AddAction("Attack", InputActionType.Button, "<Gamepad>/buttonSouth");

            var_Map.devices = new InputDevice[] { _Gamepad };
            var_Map.Enable();

            this.Track(var_Map);

            return var_Attack;
        }

        #endregion

        // Observer
        #region Observer

        /// <summary>
        /// Collects the detections of the <see cref="InputCheatingDetector"/>.
        /// </summary>
        protected sealed class DetectionCollector : IObserver<IDetectorStatus>
        {
            public readonly List<IInputCheatingDetectionStatus> Detections = new List<IInputCheatingDetectionStatus>();

            public int Count => this.Detections.Count;

            public IInputCheatingDetectionStatus Last => this.Detections[this.Detections.Count - 1];

            public void OnNext(IDetectorStatus _Status)
            {
                if (_Status is IInputCheatingDetectionStatus var_Input)
                {
                    this.Detections.Add(var_Input);
                }
            }

            public void OnError(Exception _Error) { }

            public void OnCompleted() { }
        }

        /// <summary>
        /// Subscribes a collector to the detector.
        /// </summary>
        /// <returns>The collector.</returns>
        protected DetectionCollector Observe()
        {
            DetectionCollector var_Collector = new DetectionCollector();

            this.Track(this.Detector.Subscribe(var_Collector));

            return var_Collector;
        }

        #endregion

        // Time
        #region Time

        /// <summary>
        /// Waits real seconds, independent of <c>Time.timeScale</c>. Zero or less returns without yielding.
        /// </summary>
        /// <param name="_Seconds">The seconds to wait.</param>
        /// <returns>The instruction.</returns>
        protected static IEnumerator WaitRealSeconds(double _Seconds)
        {
            double var_Until = InputPressTracker.Now() + _Seconds;

            while (InputPressTracker.Now() < var_Until)
            {
                yield return null;
            }
        }

        #endregion
    }
}

#endif
