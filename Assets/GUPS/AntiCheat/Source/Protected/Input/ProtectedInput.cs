#if ENABLE_INPUT_SYSTEM

// System
using System;
using System.Collections.Generic;

// Unity
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Input;

// GUPS - AntiCheat
using GUPS.AntiCheat.Detector.Input;

namespace GUPS.AntiCheat.Protected.Input
{
    /// <summary>
    /// Rate limited replacement for the "pressed this frame" queries and <c>performed</c> callbacks of the Input
    /// System. Every input (key, mouse button, gamepad button, touch, action) is guarded separately per device and
    /// fires at most <see cref="MaxPressesPerSecond"/> times per second.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A press arriving before the interval has passed is kept pending and fires in the first update after it; further
    /// presses merge into the pending one. An auto clicker at 100 clicks per second thus yields exactly 10 guarded
    /// clicks per second, a human below the limit loses nothing. Set <see cref="KeepEarlyPresses"/> to <c>false</c>
    /// to drop early presses instead.
    /// </para>
    /// <para>
    /// All <c>...Down</c> queries work from <c>Update</c>, <c>LateUpdate</c> and <c>FixedUpdate</c>: a guarded press is
    /// <c>true</c> for the frame it fired in, and for exactly one fixed step. Actions are polled with
    /// <see cref="WasPressedThisFrame(InputAction)"/> or subscribed with
    /// <see cref="OnPerformed(InputAction, Action{InputAction})"/>. Hold queries are pass-throughs.
    /// </para>
    /// <para>
    /// Inputs are tracked per device: the queries without a device parameter use the current device of the type
    /// (<c>Keyboard.current</c>, <c>Gamepad.current</c>, ...), the overloads with a device parameter address one
    /// specific device, so in local multiplayer each controller has its own rate limit. Actions are guarded per
    /// instance, which separates the players of <c>PlayerInput</c>.
    /// </para>
    /// <para>
    /// The allowed rate and press history come from the <c>InputCheatingDetector</c> / <c>InputMonitor</c> at the
    /// <see cref="AntiCheatMonitor"/>; without them <see cref="DefaultMaxPressesPerSecond"/> and an internal tracker
    /// are used and no cheating is reported.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// // Update or FixedUpdate: fires at most 10 times per second.
    /// if (ProtectedInput.GetMouseButtonDown(MouseButton.Left)) this.Shoot();
    /// if (ProtectedInput.GetKeyDown(Key.Space)) this.Jump();
    ///
    /// // Local multiplayer: one rate limit per controller.
    /// if (ProtectedInput.GetGamepadButtonDown(GamepadButton.South, playerTwoGamepad)) playerTwo.Jump();
    ///
    /// // Instead of: attackAction.performed += _ => this.Attack();
    /// IDisposable subscription = ProtectedInput.OnPerformed(attackAction, _ => this.Attack());
    /// </code>
    /// </example>
    /// <seealso cref="InputCheatingDetector"/>
    /// <seealso cref="GUPS.AntiCheat.Monitor.Input.InputMonitor"/>
    public static class ProtectedInput
    {
        // Constants
        #region Constants

        /// <summary>
        /// The presses per second allowed when no <see cref="InputCheatingDetector"/> is registered.
        /// </summary>
        public const uint DefaultMaxPressesPerSecond = 10;

        /// <summary>
        /// What happens to a press that arrives before <see cref="MinPressInterval"/> has passed since the last
        /// guarded press of the same input.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>true</c> (Default): the press is kept and fires as soon as the interval has passed; further presses
        /// merge into it. A player who clicks slightly too fast loses nothing, an auto clicker at 100 clicks per second
        /// yields exactly <see cref="MaxPressesPerSecond"/> presses per second.
        /// </para>
        /// <para>
        /// <c>false</c>: the press is dropped; only a press arriving after the interval fires. A player who clicks
        /// too fast loses the early presses, an auto clicker yields at most <see cref="MaxPressesPerSecond"/> presses
        /// per second. Set this if a delayed press is not acceptable for your game (e.g. rhythm games).
        /// </para>
        /// </remarks>
        public const bool KeepEarlyPresses = true;

        #endregion

        // Resolution
        #region Resolution

        /// <summary>
        /// The detector, resolved lazily from the <see cref="AntiCheatMonitor"/>.
        /// </summary>
        private static InputCheatingDetector detector;

        /// <summary>
        /// The tracker used without a detector / monitor.
        /// </summary>
        private static InputPressTracker fallbackTracker;

        /// <summary>
        /// The tracker driving the guards; guards reset when it changes.
        /// </summary>
        private static InputPressTracker activeTracker;

        /// <summary>
        /// Whether the missing detector warning was logged.
        /// </summary>
        private static bool warnedMissingDetector;

        /// <summary>
        /// Gets the <see cref="InputCheatingDetector"/> at the <see cref="AntiCheatMonitor"/>, <c>null</c> if none.
        /// </summary>
        public static InputCheatingDetector Detector
        {
            get
            {
                ResolveDetector();

                return detector;
            }
        }

        /// <summary>
        /// Gets whether a detector with monitor drives the guards. If <c>false</c>, the fallback tracker and
        /// <see cref="DefaultMaxPressesPerSecond"/> are used and no cheating is reported.
        /// </summary>
        public static bool IsMonitored
        {
            get
            {
                ResolveDetector();

                return detector != null && detector.Monitor != null;
            }
        }

        /// <summary>
        /// Gets the presses per second allowed per input (detector setting or <see cref="DefaultMaxPressesPerSecond"/>).
        /// </summary>
        public static uint MaxPressesPerSecond
        {
            get
            {
                ResolveDetector();

                return detector != null ? detector.MaxPressesPerSecond : DefaultMaxPressesPerSecond;
            }
        }

        /// <summary>
        /// Gets the minimum interval between two guarded presses in seconds (<c>1 / MaxPressesPerSecond</c>).
        /// </summary>
        public static double MinPressInterval => 1.0 / Math.Max(1u, MaxPressesPerSecond);

        /// <summary>
        /// Resolves the detector if not cached or destroyed.
        /// </summary>
        private static void ResolveDetector()
        {
            if (detector != null)
            {
                return;
            }

            AntiCheatMonitor var_Monitor = AntiCheatMonitor.Instance;

            if (var_Monitor != null)
            {
                detector = var_Monitor.GetDetector<InputCheatingDetector>();
            }

            if (detector == null && !warnedMissingDetector && Application.isPlaying)
            {
                warnedMissingDetector = true;

                UnityEngine.Debug.LogWarning("[GUPS][AntiCheat] ProtectedInput: No InputCheatingDetector is registered at the AntiCheatMonitor. Input is guarded with the default of " + DefaultMaxPressesPerSecond + " presses per second, but no cheating is reported. Add the 'Input Cheating Detector' prefab (InputMonitor + InputCheatingDetector) as a child of the AntiCheat-Monitor.");
            }
        }

        /// <summary>
        /// Returns the monitor's tracker if available, otherwise the fallback.
        /// </summary>
        /// <returns>The active tracker.</returns>
        private static InputPressTracker ResolveTracker()
        {
            ResolveDetector();

            InputPressTracker var_Tracker;

            if (detector != null && detector.Monitor != null)
            {
                var_Tracker = detector.Monitor.Tracker;

                // The monitor took over.
                if (fallbackTracker != null)
                {
                    fallbackTracker.Dispose();
                    fallbackTracker = null;
                }
            }
            else
            {
                if (fallbackTracker == null)
                {
                    fallbackTracker = new InputPressTracker();
                }

                var_Tracker = fallbackTracker;
            }

            // Press counters are tracker specific.
            if (!ReferenceEquals(var_Tracker, activeTracker))
            {
                activeTracker = var_Tracker;

                guards.Clear();
                rawRecordKeys.Clear();
            }

            return var_Tracker;
        }

        /// <summary>
        /// Resets the static state on runtime start (domain reload may be disabled).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Reset();

            detector = null;
            activeTracker = null;
            warnedMissingDetector = false;

            if (fallbackTracker != null)
            {
                fallbackTracker.Dispose();
                fallbackTracker = null;
            }

            for (int i = 0; i < subscriptions.Count; i++)
            {
                subscriptions[i].Dispose();
            }

            subscriptions.Clear();

            if (flushHooked)
            {
                InputSystem.onAfterUpdate -= FlushSubscriptions;
                flushHooked = false;
            }
        }

        #endregion

        // Guards
        #region Guards

        /// <summary>
        /// One rate limiter per queried input.
        /// </summary>
        private static readonly Dictionary<InputId, InputPressGuard> guards = new Dictionary<InputId, InputPressGuard>();

        /// <summary>
        /// De-duplication keys of presses recorded through polled APIs.
        /// </summary>
        private static readonly Dictionary<InputId, long> rawRecordKeys = new Dictionary<InputId, long>();

        /// <summary>
        /// Returns the guard of an input, created on first use.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The guard.</returns>
        private static InputPressGuard GetGuard(InputId _Input)
        {
            if (!guards.TryGetValue(_Input, out InputPressGuard var_Guard))
            {
                var_Guard = new InputPressGuard(_Input) { KeepEarlyPresses = KeepEarlyPresses };

                guards.Add(_Input, var_Guard);
            }

            return var_Guard;
        }

        /// <summary>
        /// Records a press observed through a polled API, at most once per key.
        /// </summary>
        /// <param name="_Tracker">The active tracker.</param>
        /// <param name="_Input">The input.</param>
        /// <param name="_Key">A key changing whenever the polled state may change (frame or input update).</param>
        /// <param name="_Pressed">Whether the polled API reports a press.</param>
        private static void RecordPolledPress(InputPressTracker _Tracker, InputId _Input, long _Key, bool _Pressed)
        {
            if (rawRecordKeys.TryGetValue(_Input, out long var_LastKey) && var_LastKey == _Key)
            {
                return;
            }

            rawRecordKeys[_Input] = _Key;

            if (_Pressed)
            {
                _Tracker.RecordPress(_Input);
            }
        }

        /// <summary>
        /// Forgets all guards and pending presses.
        /// </summary>
        public static void Reset()
        {
            guards.Clear();
            rawRecordKeys.Clear();
        }

        #endregion

        // Guarded Presses
        #region Guarded Presses

        /// <summary>
        /// Returns whether a guarded press of the input fires in the current frame (update loop) or fixed step
        /// (fixed loop).
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns><c>true</c> if a guarded press fires now.</returns>
        public static bool GetDown(InputId _Input)
        {
            if (!_Input.IsValid)
            {
                return false;
            }

            InputPressTracker var_Tracker = ResolveTracker();

            // Idempotent per frame; works from FixedUpdate too.
            var_Tracker.Poll();

            InputPressGuard var_Guard = GetGuard(_Input);

            int var_Frame = UnityEngine.Time.frameCount;

            var_Guard.Update(var_Tracker.GetHistory(_Input), var_Tracker.FrameTime, var_Frame, MinPressInterval);

            if (UnityEngine.Time.inFixedTimeStep)
            {
                return var_Guard.IsDownFixed(UnityEngine.Time.fixedTimeAsDouble);
            }

            return var_Guard.IsDown(var_Frame);
        }

        /// <summary>
        /// Guarded replacement for <c>keyboard[key].wasPressedThisFrame</c>.
        /// </summary>
        /// <param name="_Key">The key.</param>
        /// <param name="_Keyboard">The keyboard, <c>null</c> for <c>Keyboard.current</c>.</param>
        /// <returns><c>true</c> if a guarded press fires now; <c>false</c> without a keyboard.</returns>
        public static bool GetKeyDown(Key _Key, Keyboard _Keyboard = null)
        {
            return GetDown(KeyId(_Key, _Keyboard));
        }

        /// <summary>
        /// Guarded replacement for <c>mouse.[button].wasPressedThisFrame</c>.
        /// </summary>
        /// <param name="_Button">The mouse button.</param>
        /// <param name="_Mouse">The mouse, <c>null</c> for <c>Mouse.current</c>.</param>
        /// <returns><c>true</c> if a guarded press fires now; <c>false</c> without a mouse.</returns>
        public static bool GetMouseButtonDown(MouseButton _Button, Mouse _Mouse = null)
        {
            return GetDown(MouseButtonId(_Button, _Mouse));
        }

        /// <summary>
        /// Guarded replacement for <c>mouse.[button].wasPressedThisFrame</c> by button index, following
        /// <see cref="MouseButton"/> (0 = left, 1 = right, 2 = middle, 3 = forward, 4 = back).
        /// </summary>
        /// <param name="_Button">The mouse button index.</param>
        /// <param name="_Mouse">The mouse, <c>null</c> for <c>Mouse.current</c>.</param>
        /// <returns><c>true</c> if a guarded press fires now; <c>false</c> without a mouse.</returns>
        public static bool GetMouseButtonDown(int _Button, Mouse _Mouse = null)
        {
            return GetDown(MouseButtonId((MouseButton)_Button, _Mouse));
        }

        /// <summary>
        /// Guarded replacement for <c>gamepad[button].wasPressedThisFrame</c>. Pass the player's gamepad in local
        /// multiplayer; every gamepad has its own rate limit.
        /// </summary>
        /// <param name="_Button">The gamepad button.</param>
        /// <param name="_Gamepad">The gamepad, <c>null</c> for <c>Gamepad.current</c>.</param>
        /// <returns><c>true</c> if a guarded press fires now; <c>false</c> without a gamepad.</returns>
        public static bool GetGamepadButtonDown(GamepadButton _Button, Gamepad _Gamepad = null)
        {
            return GetDown(GamepadButtonId(_Button, _Gamepad));
        }

        /// <summary>
        /// Guarded replacement for <c>touchscreen.touches[index].press.wasPressedThisFrame</c>.
        /// </summary>
        /// <param name="_TouchIndex">The touch slot (0 = first finger).</param>
        /// <param name="_Touchscreen">The touchscreen, <c>null</c> for <c>Touchscreen.current</c>.</param>
        /// <returns><c>true</c> if a guarded touch begins now; <c>false</c> without a touchscreen.</returns>
        public static bool GetTouchDown(int _TouchIndex = 0, Touchscreen _Touchscreen = null)
        {
            return GetDown(TouchId(_TouchIndex, _Touchscreen));
        }

        /// <summary>
        /// Guarded replacement for <c>InputAction.WasPressedThisFrame()</c>. Safe from <c>FixedUpdate</c>; an input
        /// update is never counted twice.
        /// </summary>
        /// <param name="_Action">The action.</param>
        /// <returns><c>true</c> if a guarded press fires now.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="_Action"/> is <c>null</c>.</exception>
        public static bool WasPressedThisFrame(InputAction _Action)
        {
            if (_Action == null)
            {
                throw new ArgumentNullException(nameof(_Action));
            }

            InputId var_Input = InputId.Action(_Action);

            InputPressTracker var_Tracker = ResolveTracker();

            // Button actions are recorded by the source when they perform; other types are sampled here, de-duplicated
            // on the input update counter.
            if (_Action.type != InputActionType.Button)
            {
                RecordPolledPress(var_Tracker, var_Input, InputState.updateCount, _Action.WasPressedThisFrame());
            }

            return GetDown(var_Input);
        }

        /// <summary>
        /// Rate limited replacement for <c>action.performed += callback</c>. A perform arriving too early is delivered
        /// once the interval has passed (after the next input update); further performs merge into it.
        /// </summary>
        /// <param name="_Action">The action.</param>
        /// <param name="_Callback">The callback receiving guarded performs.</param>
        /// <returns>A handle; dispose to unsubscribe.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="_Action"/> or <paramref name="_Callback"/> is <c>null</c>.</exception>
        public static IDisposable OnPerformed(InputAction _Action, Action<InputAction> _Callback)
        {
            if (_Action == null)
            {
                throw new ArgumentNullException(nameof(_Action));
            }

            if (_Callback == null)
            {
                throw new ArgumentNullException(nameof(_Callback));
            }

            // Attach the source before the first perform.
            ResolveTracker();

            PerformedSubscription var_Subscription = new PerformedSubscription(_Action, _Callback);

            subscriptions.Add(var_Subscription);

            if (!flushHooked)
            {
                flushHooked = true;

                InputSystem.onAfterUpdate += FlushSubscriptions;
            }

            return var_Subscription;
        }

        /// <summary>
        /// Pass-through for <c>InputAction.IsPressed()</c>. Not rate limited.
        /// </summary>
        /// <param name="_Action">The action.</param>
        /// <returns><c>true</c> while the action is pressed.</returns>
        public static bool IsPressed(InputAction _Action)
        {
            return _Action != null && _Action.IsPressed();
        }

        #endregion

        // Subscriptions
        #region Subscriptions

        /// <summary>
        /// The performed subscriptions, flushed after every input update.
        /// </summary>
        private static readonly List<PerformedSubscription> subscriptions = new List<PerformedSubscription>();

        /// <summary>
        /// Whether <see cref="FlushSubscriptions"/> is registered at <see cref="InputSystem.onAfterUpdate"/>.
        /// </summary>
        private static bool flushHooked;

        /// <summary>
        /// Delivers waiting performs after every game input update, where the Input System raises its own callbacks.
        /// </summary>
        private static void FlushSubscriptions()
        {
            InputUpdateType var_UpdateType = InputState.currentUpdateType;

            if (var_UpdateType != InputUpdateType.Dynamic && var_UpdateType != InputUpdateType.Fixed && var_UpdateType != InputUpdateType.Manual)
            {
                return;
            }

            if (subscriptions.Count == 0)
            {
                return;
            }

            InputPressTracker var_Tracker = ResolveTracker();

            var_Tracker.Poll();

            // Backwards, so callbacks may dispose or add subscriptions.
            for (int i = subscriptions.Count - 1; i >= 0; i--)
            {
                PerformedSubscription var_Subscription = subscriptions[i];

                if (var_Subscription.IsDisposed)
                {
                    subscriptions.RemoveAt(i);

                    continue;
                }

                var_Subscription.Flush(var_Tracker);
            }
        }

        /// <summary>
        /// A guarded <c>performed</c> subscription. Shares the action's <see cref="InputPressGuard"/> with the polled
        /// queries, so both honour one rate limit.
        /// </summary>
        private sealed class PerformedSubscription : IDisposable
        {
            /// <summary>
            /// The subscribed action.
            /// </summary>
            private readonly InputAction action;

            /// <summary>
            /// The user callback.
            /// </summary>
            private readonly Action<InputAction> callback;

            /// <summary>
            /// The id of the action.
            /// </summary>
            private readonly InputId input;

            /// <summary>
            /// The registered performed handler.
            /// </summary>
            private readonly Action<InputAction.CallbackContext> onPerformed;

            /// <summary>
            /// The fire count up to which performs were delivered.
            /// </summary>
            private long deliveredFireCount;

            /// <summary>
            /// Gets whether the subscription was disposed.
            /// </summary>
            public bool IsDisposed { get; private set; }

            /// <summary>
            /// Subscribes to the action.
            /// </summary>
            /// <param name="_Action">The action.</param>
            /// <param name="_Callback">The user callback.</param>
            public PerformedSubscription(InputAction _Action, Action<InputAction> _Callback)
            {
                this.action = _Action;
                this.callback = _Callback;
                this.input = InputId.Action(_Action);
                this.onPerformed = this.OnPerformed;

                // Presses fired before subscribing are not delivered.
                this.deliveredFireCount = guards.TryGetValue(this.input, out InputPressGuard var_Guard) ? var_Guard.FireCount : 0;

                _Action.performed += this.onPerformed;
            }

            /// <summary>
            /// Records the perform (unless the source did) and delivers it if the interval allows.
            /// </summary>
            /// <param name="_Context">The callback context.</param>
            private void OnPerformed(InputAction.CallbackContext _Context)
            {
                if (this.IsDisposed)
                {
                    return;
                }

                InputPressTracker var_Tracker = ResolveTracker();

                var_Tracker.Poll();

                // Button actions were recorded by the source right before this callback.
                if (this.action.type != InputActionType.Button)
                {
                    var_Tracker.RecordPress(this.input);
                }

                this.Advance(var_Tracker);
            }

            /// <summary>
            /// Delivers a waiting perform once the interval has passed, or one fired by the polled queries.
            /// </summary>
            /// <param name="_Tracker">The active tracker.</param>
            public void Flush(InputPressTracker _Tracker)
            {
                if (this.IsDisposed || !guards.TryGetValue(this.input, out InputPressGuard var_Guard))
                {
                    return;
                }

                if (!var_Guard.IsPending && var_Guard.FireCount == this.deliveredFireCount)
                {
                    return;
                }

                this.Advance(_Tracker);
            }

            /// <summary>
            /// Updates the guard and invokes the callback if it fired since the last delivery.
            /// </summary>
            /// <param name="_Tracker">The active tracker.</param>
            private void Advance(InputPressTracker _Tracker)
            {
                InputPressGuard var_Guard = GetGuard(this.input);

                var_Guard.Update(_Tracker.GetHistory(this.input), InputPressTracker.Now(), UnityEngine.Time.frameCount, MinPressInterval);

                // The guards may have been reset in between.
                if (var_Guard.FireCount < this.deliveredFireCount)
                {
                    this.deliveredFireCount = var_Guard.FireCount;
                }

                if (var_Guard.FireCount > this.deliveredFireCount)
                {
                    this.deliveredFireCount = var_Guard.FireCount;

                    this.callback(this.action);
                }
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                if (this.IsDisposed)
                {
                    return;
                }

                this.IsDisposed = true;

                this.action.performed -= this.onPerformed;
            }
        }

        #endregion

        // Hold Queries
        #region Hold Queries

        /// <summary>
        /// Returns whether the input is currently held down. Not rate limited.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns><c>true</c> while held.</returns>
        public static bool IsPressed(InputId _Input)
        {
            return _Input.IsValid && ResolveTracker().IsPressed(_Input);
        }

        /// <summary>
        /// Pass-through for <c>keyboard[key].isPressed</c>. Not rate limited.
        /// </summary>
        /// <param name="_Key">The key.</param>
        /// <param name="_Keyboard">The keyboard, <c>null</c> for <c>Keyboard.current</c>.</param>
        /// <returns><c>true</c> while held.</returns>
        public static bool GetKey(Key _Key, Keyboard _Keyboard = null)
        {
            return IsPressed(KeyId(_Key, _Keyboard));
        }

        /// <summary>
        /// Pass-through for <c>mouse.[button].isPressed</c>. Not rate limited.
        /// </summary>
        /// <param name="_Button">The mouse button.</param>
        /// <param name="_Mouse">The mouse, <c>null</c> for <c>Mouse.current</c>.</param>
        /// <returns><c>true</c> while held.</returns>
        public static bool GetMouseButton(MouseButton _Button, Mouse _Mouse = null)
        {
            return IsPressed(MouseButtonId(_Button, _Mouse));
        }

        /// <summary>
        /// Pass-through for <c>mouse.[button].isPressed</c> by button index (see <see cref="MouseButton"/>). Not rate limited.
        /// </summary>
        /// <param name="_Button">The mouse button index.</param>
        /// <param name="_Mouse">The mouse, <c>null</c> for <c>Mouse.current</c>.</param>
        /// <returns><c>true</c> while held.</returns>
        public static bool GetMouseButton(int _Button, Mouse _Mouse = null)
        {
            return IsPressed(MouseButtonId((MouseButton)_Button, _Mouse));
        }

        /// <summary>
        /// Pass-through for <c>gamepad[button].isPressed</c>. Not rate limited.
        /// </summary>
        /// <param name="_Button">The gamepad button.</param>
        /// <param name="_Gamepad">The gamepad, <c>null</c> for <c>Gamepad.current</c>.</param>
        /// <returns><c>true</c> while held.</returns>
        public static bool GetGamepadButton(GamepadButton _Button, Gamepad _Gamepad = null)
        {
            return IsPressed(GamepadButtonId(_Button, _Gamepad));
        }

        /// <summary>
        /// Pass-through for <c>touchscreen.touches[index].press.isPressed</c>. Not rate limited.
        /// </summary>
        /// <param name="_TouchIndex">The touch slot (0 = first finger).</param>
        /// <param name="_Touchscreen">The touchscreen, <c>null</c> for <c>Touchscreen.current</c>.</param>
        /// <returns><c>true</c> while the finger is down.</returns>
        public static bool GetTouch(int _TouchIndex = 0, Touchscreen _Touchscreen = null)
        {
            return IsPressed(TouchId(_TouchIndex, _Touchscreen));
        }

        #endregion

        // Device Resolution
        #region Device Resolution

        /// <summary>
        /// Returns the id of a key on the given or current keyboard, <see cref="InputId.None"/> without a keyboard.
        /// Presses are recorded per device, so the query must address the device that produced them.
        /// </summary>
        /// <param name="_Key">The key.</param>
        /// <param name="_Keyboard">The keyboard, <c>null</c> for <c>Keyboard.current</c>.</param>
        /// <returns>The input id.</returns>
        private static InputId KeyId(Key _Key, Keyboard _Keyboard)
        {
            _Keyboard = _Keyboard ?? Keyboard.current;

            return _Keyboard == null ? InputId.None : InputId.Key(_Key, _Keyboard);
        }

        /// <summary>
        /// Returns the id of a button on the given or current mouse, <see cref="InputId.None"/> without a mouse.
        /// </summary>
        /// <param name="_Button">The mouse button.</param>
        /// <param name="_Mouse">The mouse, <c>null</c> for <c>Mouse.current</c>.</param>
        /// <returns>The input id.</returns>
        private static InputId MouseButtonId(MouseButton _Button, Mouse _Mouse)
        {
            _Mouse = _Mouse ?? Mouse.current;

            return _Mouse == null ? InputId.None : InputId.MouseButton(_Button, _Mouse);
        }

        /// <summary>
        /// Returns the id of a button on the given or current gamepad, <see cref="InputId.None"/> without a gamepad.
        /// </summary>
        /// <param name="_Button">The gamepad button.</param>
        /// <param name="_Gamepad">The gamepad, <c>null</c> for <c>Gamepad.current</c>.</param>
        /// <returns>The input id.</returns>
        private static InputId GamepadButtonId(GamepadButton _Button, Gamepad _Gamepad)
        {
            _Gamepad = _Gamepad ?? Gamepad.current;

            return _Gamepad == null ? InputId.None : InputId.GamepadButton(_Button, _Gamepad);
        }

        /// <summary>
        /// Returns the id of a touch slot on the given or current touchscreen, <see cref="InputId.None"/> without one.
        /// </summary>
        /// <param name="_TouchIndex">The touch slot.</param>
        /// <param name="_Touchscreen">The touchscreen, <c>null</c> for <c>Touchscreen.current</c>.</param>
        /// <returns>The input id.</returns>
        private static InputId TouchId(int _TouchIndex, Touchscreen _Touchscreen)
        {
            _Touchscreen = _Touchscreen ?? Touchscreen.current;

            return _Touchscreen == null ? InputId.None : InputId.Touch(_TouchIndex, _Touchscreen);
        }

        #endregion

        // Introspection
        #region Introspection

        /// <summary>
        /// Returns whether a press of the input is waiting for the interval to pass.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns><c>true</c> if a press is pending.</returns>
        public static bool IsPending(InputId _Input)
        {
            return guards.TryGetValue(_Input, out InputPressGuard var_Guard) && var_Guard.IsPending;
        }

        /// <summary>
        /// Returns the seconds until the input may fire again, <c>0</c> if it may fire now.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The remaining cooldown in seconds.</returns>
        public static double GetRemainingCooldown(InputId _Input)
        {
            if (!guards.TryGetValue(_Input, out InputPressGuard var_Guard))
            {
                return 0.0;
            }

            return var_Guard.GetRemainingCooldown(InputPressTracker.Now(), MinPressInterval);
        }

        /// <summary>
        /// Returns the raw presses of the input within the monitored window.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The raw presses within the window.</returns>
        public static int GetPressCount(InputId _Input)
        {
            return ResolveTracker().GetPressCount(_Input);
        }

        /// <summary>
        /// Returns the raw peak presses per second of the input within the monitored window.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The raw peak presses per second.</returns>
        public static int GetPeakPressesPerSecond(InputId _Input)
        {
            return ResolveTracker().GetPeakPressesPerSecond(_Input);
        }

        /// <summary>
        /// Returns whether the <see cref="InputCheatingDetector"/> currently flags the input. <c>false</c> without a detector.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns><c>true</c> if flagged as cheating.</returns>
        public static bool IsFlaggedAsCheating(InputId _Input)
        {
            ResolveDetector();

            return detector != null && detector.IsFlagged(_Input);
        }

        #endregion
    }
}

#endif
