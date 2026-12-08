// Unity
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GUPS.AntiCheat.Demo.Demo_AutoClick
{
    /// <summary>
    /// Reads the target's fire button with <see cref="InputAction.WasPressedThisFrame"/> and scores every press.
    /// </summary>
    /// <seealso cref="ProtectedTargetFire"/>
    /// <seealso cref="ShootingTarget"/>
    public class CheatAbleTargetFire : MonoBehaviour
    {
#if ENABLE_INPUT_SYSTEM
        /// <summary>
        /// Target on the same GameObject.
        /// </summary>
        private ShootingTarget target;

        private void Awake()
        {
            this.target = this.GetComponent<ShootingTarget>();
        }

        private void Update()
        {
            if (this.target == null || this.target.FireAction == null)
            {
                return;
            }

            if (this.target.FireAction.WasPressedThisFrame())
            {
                this.target.ScoreHit();
            }
        }
#endif
    }
}
