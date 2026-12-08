// Unity
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
// GUPS
using GUPS.AntiCheat.Protected.Input;
#endif

namespace GUPS.AntiCheat.Demo.Demo_AutoClick
{
    /// <summary>
    /// Reads the target's fire button with <see cref="ProtectedInput.WasPressedThisFrame"/>.
    /// </summary>
    /// <remarks>
    /// Presses faster than the limit are kept until the cooldown passes. Once that input is flagged, further shots do not score.
    /// </remarks>
    /// <seealso cref="CheatAbleTargetFire"/>
    /// <seealso cref="ShootingTarget"/>
    public class ProtectedTargetFire : MonoBehaviour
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

            if (!ProtectedInput.WasPressedThisFrame(this.target.FireAction))
            {
                return;
            }

            if (this.target.IsFlagged)
            {
                this.target.BlockHit();
            }
            else
            {
                this.target.ScoreHit();
            }
        }
#endif
    }
}
