// Unity
using UnityEngine;
using UnityEngine.UI;

using DemoSession = GUPS.AntiCheat.Demo.DemoSession;

namespace GUPS.AntiCheat.Demo.Demo_GameTime
{
    /// <summary>
    /// Analog clock. After the intro dialog, adds either <see cref="ProtectedGameTime"/> or <see cref="CheatAbleGameTime"/> and draws that timer.
    /// </summary>
    /// <seealso cref="ProtectedGameTime"/>
    /// <seealso cref="CheatAbleGameTime"/>
    /// <seealso cref="GUPS.AntiCheat.Demo.DemoSession"/>
    public class ClockHands : MonoBehaviour
    {
        /// <summary>
        /// Hour hand. Pivot sits at the tail so a Z rotation of 0 points at 12.
        /// </summary>
        [SerializeField]
        [Tooltip("Hour hand. Pivot sits at the tail so a Z rotation of 0 points at 12.")]
        private RectTransform hourHand;

        /// <summary>
        /// Minute hand. Pivot sits at the tail so a Z rotation of 0 points at 12.
        /// </summary>
        [SerializeField]
        [Tooltip("Minute hand. Pivot sits at the tail so a Z rotation of 0 points at 12.")]
        private RectTransform minuteHand;

        /// <summary>
        /// Second hand. Pivot sits at the tail so a Z rotation of 0 points at 12.
        /// </summary>
        [SerializeField]
        [Tooltip("Second hand. Pivot sits at the tail so a Z rotation of 0 points at 12.")]
        private RectTransform secondHand;

        /// <summary>
        /// Shows the clock face time.
        /// </summary>
        [SerializeField]
        private Text clockText;

        /// <summary>
        /// Names the timer chosen on the intro dialog.
        /// </summary>
        [SerializeField]
        private Text elapsedText;

        /// <summary>
        /// Timer added once the player leaves the intro dialog.
        /// </summary>
        private IGameClock active;

        private void LateUpdate()
        {
            if (this.active == null)
            {
                if (!DemoSession.HasChosen)
                {
                    return;
                }

                if (DemoSession.WithAntiCheat)
                {
                    this.active = this.gameObject.AddComponent<ProtectedGameTime>();
                }
                else
                {
                    this.active = this.gameObject.AddComponent<CheatAbleGameTime>();
                }

                if (this.elapsedText != null)
                {
                    this.elapsedText.text = this.active.SourceName;
                }
            }

            this.ApplyHands(this.active.Elapsed);

            if (this.clockText != null)
            {
                this.clockText.text = FormatFace(this.active.Elapsed);
            }
        }

        /// <summary>
        /// Points the three hands at <paramref name="seconds"/>, clockwise from 12.
        /// </summary>
        /// <param name="seconds">Elapsed seconds. The face wraps every 12 hours.</param>
        private void ApplyHands(float seconds)
        {
            if (seconds < 0f)
            {
                seconds = 0f;
            }

            // Positive Z is counter-clockwise in Unity UI, so clock motion uses the negative angle.
            this.SetHand(this.hourHand, -seconds / 3600f * 30f);
            this.SetHand(this.minuteHand, -seconds / 60f * 6f);
            this.SetHand(this.secondHand, -seconds * 6f);
        }

        /// <summary>
        /// Formats elapsed seconds as a 12-hour clock face.
        /// </summary>
        /// <param name="seconds">Elapsed seconds.</param>
        private static string FormatFace(float seconds)
        {
            if (seconds < 0f)
            {
                seconds = 0f;
            }

            int total = Mathf.FloorToInt(seconds);
            int hour = (total / 3600) % 12;

            if (hour == 0)
            {
                hour = 12;
            }

            int minute = (total / 60) % 60;
            int second = total % 60;
            return hour.ToString("00") + ":" + minute.ToString("00") + ":" + second.ToString("00");
        }

        /// <summary>
        /// Applies a clockwise angle when the hand exists.
        /// </summary>
        /// <param name="hand">Hand rect, or <c>null</c>.</param>
        /// <param name="angle">Degrees clockwise from 12, already negated for Unity UI.</param>
        private void SetHand(RectTransform hand, float angle)
        {
            if (hand == null)
            {
                return;
            }

            hand.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
