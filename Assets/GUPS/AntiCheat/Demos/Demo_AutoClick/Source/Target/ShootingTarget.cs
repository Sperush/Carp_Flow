// System
using System;

// Unity
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;

// GUPS
using GUPS.AntiCheat.Core.Input;
using GUPS.AntiCheat.Protected.Input;
#endif

using DemoSession = GUPS.AntiCheat.Demo.DemoSession;

namespace GUPS.AntiCheat.Demo.Demo_AutoClick
{
    /// <summary>
    /// A shooting-gallery target owned by one player. Builds the fire <see cref="InputAction"/>, then adds either
    /// <see cref="ProtectedTargetFire"/> or <see cref="CheatAbleTargetFire"/> after the intro dialog.
    /// </summary>
    /// <remarks>
    /// The target exposes the live statistics of its input so the HUD can show what the anti cheat sees. While the
    /// input is flagged as cheating, the disc turns red. Scoring is decided by the fire script that was loaded.
    /// </remarks>
    /// <seealso cref="ProtectedTargetFire"/>
    /// <seealso cref="CheatAbleTargetFire"/>
    public class ShootingTarget : MonoBehaviour
    {
#if ENABLE_INPUT_SYSTEM
        // Player
        #region Player

        /// <summary>
        /// The devices a target listens to.
        /// </summary>
        public enum EPlayerInput
        {
            /// <summary>
            /// Left mouse button or space bar.
            /// </summary>
            MouseAndKeyboard = 0,

            /// <summary>
            /// Gamepad south button (A / Cross).
            /// </summary>
            Gamepad = 1,
        }

        /// <summary>
        /// Display name of the player owning this target.
        /// </summary>
        [SerializeField]
        [Tooltip("Display name of the player owning this target.")]
        private string playerName = "Player 1";

        /// <summary>
        /// Gets the display name of the player owning this target.
        /// </summary>
        public string PlayerName => this.playerName;

        /// <summary>
        /// The devices the target listens to.
        /// </summary>
        [SerializeField]
        [Tooltip("The devices the target listens to.")]
        private EPlayerInput playerInput = EPlayerInput.MouseAndKeyboard;

        /// <summary>
        /// Gets a human readable description of the fire binding.
        /// </summary>
        public string BindingLabel => this.playerInput == EPlayerInput.Gamepad ? "Gamepad A / Cross" : "Left Mouse / Space";

        #endregion

        // Visuals
        #region Visuals

        /// <summary>
        /// Renderer of the target disc.
        /// </summary>
        [SerializeField]
        [Tooltip("Renderer of the target disc.")]
        private SpriteRenderer targetRenderer;

        /// <summary>
        /// Sprite shown while the input is clean.
        /// </summary>
        [SerializeField]
        [Tooltip("Sprite shown while the input is clean.")]
        private Sprite normalSprite;

        /// <summary>
        /// Sprite shown while the input is flagged as cheating.
        /// </summary>
        [SerializeField]
        [Tooltip("Sprite shown while the input is flagged as cheating.")]
        private Sprite flaggedSprite;

        /// <summary>
        /// Sprite of a bullet hole placed on the target for every scored hit.
        /// </summary>
        [SerializeField]
        [Tooltip("Sprite of a bullet hole placed on the target for every scored hit.")]
        private Sprite shotMarkSprite;

        /// <summary>
        /// Parent of the spawned bullet holes.
        /// </summary>
        [SerializeField]
        [Tooltip("Parent of the spawned bullet holes.")]
        private Transform shotMarkParent;

        /// <summary>
        /// Maximum number of bullet holes kept on the target; the oldest is recycled.
        /// </summary>
        [SerializeField]
        [Tooltip("Maximum number of bullet holes kept on the target; the oldest is recycled.")]
        private int maxShotMarks = 16;

        /// <summary>
        /// Radius (world units) in which bullet holes are placed.
        /// </summary>
        [SerializeField]
        [Tooltip("Radius (world units) in which bullet holes are placed.")]
        private float hitRadius = 0.5f;

        /// <summary>
        /// Spawned bullet holes, recycled round-robin.
        /// </summary>
        private SpriteRenderer[] shotMarks;

        /// <summary>
        /// Index of the next bullet hole to (re)use.
        /// </summary>
        private int nextShotMark;

        /// <summary>
        /// Current scale punch applied to the target after a hit.
        /// </summary>
        private float punch;

        #endregion

        // Input
        #region Input

        /// <summary>
        /// The fire action of this player.
        /// </summary>
        private InputAction fireAction;

        /// <summary>
        /// Gets the fire action of this player.
        /// </summary>
        public InputAction FireAction => this.fireAction;

        /// <summary>
        /// Gets the anti cheat identity of the fire action.
        /// </summary>
        public InputId Input => InputId.Action(this.fireAction);

        /// <summary>
        /// Gets the presses recorded for the fire action inside the monitor window.
        /// </summary>
        public int Presses => ProtectedInput.GetPressCount(this.Input);

        /// <summary>
        /// Gets the most presses within any second of the monitor window.
        /// </summary>
        public int PeakPressesPerSecond => ProtectedInput.GetPeakPressesPerSecond(this.Input);

        /// <summary>
        /// Gets whether a press is waiting for the cooldown to pass (kept, not dropped).
        /// </summary>
        public bool IsPending => ProtectedInput.IsPending(this.Input);

        /// <summary>
        /// Gets the remaining cooldown as a fraction of the minimum press interval (1 = just fired, 0 = ready).
        /// </summary>
        public float Cooldown => (float)(ProtectedInput.GetRemainingCooldown(this.Input) / ProtectedInput.MinPressInterval);

        /// <summary>
        /// Gets whether the detector currently flags this input as cheating.
        /// </summary>
        public bool IsFlagged => ProtectedInput.IsFlaggedAsCheating(this.Input);

        #endregion

        // Score
        #region Score

        /// <summary>
        /// Gets the shots that scored a hit.
        /// </summary>
        public int Hits { get; private set; }

        /// <summary>
        /// Gets the shots that were blocked because the input was flagged as cheating.
        /// </summary>
        public int BlockedHits { get; private set; }

        /// <summary>
        /// <c>true</c> after the intro dialog has chosen which fire script to load.
        /// </summary>
        private bool readerAdded;

        #endregion

        // Lifecycle
        #region Lifecycle

        private void Awake()
        {
            this.fireAction = new InputAction(this.playerName + " Fire", InputActionType.Button);

            if (this.playerInput == EPlayerInput.Gamepad)
            {
                this.fireAction.AddBinding("<Gamepad>/buttonSouth");
            }
            else
            {
                this.fireAction.AddBinding("<Mouse>/leftButton");
                this.fireAction.AddBinding("<Keyboard>/space");
            }

            this.shotMarks = new SpriteRenderer[Math.Max(1, this.maxShotMarks)];
        }

        private void OnEnable() => this.fireAction.Enable();

        private void OnDisable() => this.fireAction.Disable();

        private void OnDestroy() => this.fireAction?.Dispose();

        private void LateUpdate()
        {
            if (this.readerAdded || !DemoSession.HasChosen)
            {
                return;
            }

            this.readerAdded = true;

            if (DemoSession.WithAntiCheat)
            {
                this.gameObject.AddComponent<ProtectedTargetFire>();
            }
            else
            {
                this.gameObject.AddComponent<CheatAbleTargetFire>();
            }
        }

        private void Update()
        {
            // Swap the disc while the detector flags the input.
            if (this.targetRenderer != null)
            {
                Sprite var_Wanted = this.IsFlagged ? this.flaggedSprite : this.normalSprite;

                if (var_Wanted != null && this.targetRenderer.sprite != var_Wanted)
                {
                    this.targetRenderer.sprite = var_Wanted;
                }
            }

            // Decay the hit punch.
            if (this.punch > 0f)
            {
                this.punch = Mathf.MoveTowards(this.punch, 0f, Time.deltaTime * 2f);
                this.transform.localScale = Vector3.one * (1f + this.punch);
            }
        }

        #endregion

        // Shooting
        #region Shooting

        /// <summary>
        /// Scores a hit and places a bullet hole.
        /// </summary>
        public void ScoreHit()
        {
            this.Hits++;
            this.punch = 0.12f;
            this.PlaceShotMark();
        }

        /// <summary>
        /// Counts a shot that did not score because the input is flagged.
        /// </summary>
        public void BlockHit()
        {
            this.BlockedHits++;
        }

        /// <summary>
        /// Places (or recycles) a bullet hole at a random point on the disc.
        /// </summary>
        private void PlaceShotMark()
        {
            if (this.shotMarkSprite == null)
            {
                return;
            }

            SpriteRenderer var_Mark = this.shotMarks[this.nextShotMark];

            if (var_Mark == null)
            {
                GameObject var_GameObject = new GameObject("Shot Mark");
                var_GameObject.transform.SetParent(this.shotMarkParent != null ? this.shotMarkParent : this.transform, false);

                var_Mark = var_GameObject.AddComponent<SpriteRenderer>();
                var_Mark.sprite = this.shotMarkSprite;
                var_Mark.sortingOrder = this.targetRenderer != null ? this.targetRenderer.sortingOrder + 1 : 1;

                this.shotMarks[this.nextShotMark] = var_Mark;
            }

            Vector2 var_Offset = UnityEngine.Random.insideUnitCircle * this.hitRadius;
            var_Mark.transform.localPosition = new Vector3(var_Offset.x, var_Offset.y, 0f);
            var_Mark.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));

            this.nextShotMark = (this.nextShotMark + 1) % this.shotMarks.Length;
        }

        #endregion
#endif
    }
}
