// Unity
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GUPS.AntiCheat.Demo.Demo_Protected
{
    /// <summary>
    /// Spawns <see cref="Bullet"/> instances at the player's position while fire is held, throttled by <see cref="fireRate"/>.
    /// Uses the Input System (left mouse or space) when it is enabled, and the legacy Fire1 button or space when the old Input Manager is enabled.
    /// </summary>
    /// <seealso cref="Bullet"/>
    public class PlayerShoot : MonoBehaviour
    {
        /// <summary>
        /// Bullet prefab instantiated on each shot.
        /// </summary>
        public GameObject bullet;

        /// <summary>
        /// Minimum delay between consecutive shots, in seconds.
        /// </summary>
        private float fireRate = 0.5f;

        /// <summary>
        /// Earliest Unity time at which the next shot is allowed.
        /// </summary>
        private float nextFire = 0.0f;

#if ENABLE_INPUT_SYSTEM
        /// <summary>
        /// Fire input action (left mouse button or space).
        /// </summary>
        private InputAction fireAction;

        private void Awake()
        {
            this.fireAction = new InputAction("Fire", InputActionType.Button);
            this.fireAction.AddBinding("<Mouse>/leftButton");
            this.fireAction.AddBinding("<Keyboard>/space");
        }

        private void OnEnable() => this.fireAction.Enable();
        private void OnDisable() => this.fireAction.Disable();
#endif

        /// <summary>
        /// Fire a bullet when the player presses the fire button in a certain interval.
        /// </summary>
        private void Update()
        {
            if (this.IsFireHeld() && Time.time > this.nextFire)
            {
                this.nextFire = Time.time + this.fireRate;
                this.Fire();
            }
        }

        /// <summary>
        /// Returns true while fire is held on any enabled input backend.
        /// </summary>
        private bool IsFireHeld()
        {
            bool held = false;

#if ENABLE_INPUT_SYSTEM
            held |= this.fireAction.IsPressed();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            held |= Input.GetButton("Fire1") || Input.GetKey(KeyCode.Space);
#endif

            return held;
        }

        /// <summary>
        /// Instantiates a single <see cref="bullet"/> prefab above the player.
        /// </summary>
        private void Fire()
        {
            Vector3 bulletPosition = this.transform.position + new Vector3(0.0f, 0.5f, 0.0f);
            Instantiate(this.bullet, bulletPosition, Quaternion.identity);
        }
    }
}
