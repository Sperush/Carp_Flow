// System
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

// Unity
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// GUPS
using GUPS.AntiCheat.Core.Punisher;
using GUPS.AntiCheat.Detector;

namespace GUPS.AntiCheat.Demo
{
    /// <summary>
    /// Modal explainer shown in front of a demo. Continues with detectors restored, or with detectors and punishers turned off.
    /// </summary>
    /// <seealso cref="DemoSession"/>
    [DefaultExecutionOrder(-1000)]
    public class DemoIntroDialog : MonoBehaviour
    {
        /// <summary>
        /// Heading on the card.
        /// </summary>
        [SerializeField]
        [Tooltip("Heading shown at the top of the dialog.")]
        private string title = "This demo";

        /// <summary>
        /// Body copy describing the demo. Set this per scene.
        /// </summary>
        [SerializeField]
        [TextArea(4, 10)]
        [Tooltip("Short explanation of what this demo shows. Each scene can use its own text.")]
        private string explainer = "Short explanation of what this demo shows.";

        /// <summary>
        /// Label that receives <see cref="title"/>.
        /// </summary>
        [SerializeField]
        private Text titleText;

        /// <summary>
        /// Label that receives <see cref="explainer"/>.
        /// </summary>
        [SerializeField]
        private Text bodyText;

        /// <summary>
        /// Continues with detectors and punishers turned off.
        /// </summary>
        [SerializeField]
        private Button withoutButton;

        /// <summary>
        /// Continues with each detector restored to the activity it had in the scene.
        /// </summary>
        [SerializeField]
        private Button withButton;

        /// <summary>
        /// Optional extra work after the player chooses With Anti-Cheat.
        /// </summary>
        [SerializeField]
        private UnityEvent onWithAntiCheat = new UnityEvent();

        /// <summary>
        /// Optional extra work after the player chooses Without Anti-Cheat.
        /// </summary>
        [SerializeField]
        private UnityEvent onWithoutAntiCheat = new UnityEvent();

        /// <summary>
        /// <see cref="Time.timeScale"/> captured before the dialog holds it at zero.
        /// </summary>
        private float capturedTimeScale = 1f;

        /// <summary>
        /// <c>true</c> until a button is pressed.
        /// </summary>
        private bool waiting;

        /// <summary>
        /// Detector activity from before the dialog parked them.
        /// </summary>
        private readonly List<DetectorState> parkedDetectors = new List<DetectorState>();

        /// <summary>
        /// Remembers one detector's <see cref="ADetector.IsActive"/> value.
        /// </summary>
        private struct DetectorState
        {
            public ADetector Detector;
            public bool WasActive;
        }

        private void Awake()
        {
            this.capturedTimeScale = Time.timeScale;
            this.waiting = true;
            Time.timeScale = 0f;
            DemoSession.Clear();
            this.ApplyText();
            this.WireButtons();
            this.StartCoroutine(this.HoldTimeScale());
        }

        private void Start()
        {
            this.ParkDetectors();
        }

        private void LateUpdate()
        {
            if (this.waiting)
            {
                Time.timeScale = 0f;
            }
        }

        /// <summary>
        /// Puts <see cref="Time.timeScale"/> back to zero after other scripts run, until a button is pressed.
        /// </summary>
        private IEnumerator HoldTimeScale()
        {
            WaitForEndOfFrame var_Wait = new WaitForEndOfFrame();

            while (this.waiting)
            {
                yield return var_Wait;

                if (this.waiting)
                {
                    Time.timeScale = 0f;
                }
            }
        }

        private void OnValidate()
        {
            this.ApplyText();
        }

        /// <summary>
        /// Copies <see cref="title"/> and <see cref="explainer"/> onto the labels.
        /// </summary>
        private void ApplyText()
        {
            if (this.titleText != null)
            {
                string var_Title = this.title ?? string.Empty;

                if (this.titleText.text != var_Title)
                {
                    this.titleText.text = var_Title;
                }
            }

            if (this.bodyText != null)
            {
                string var_Body = this.explainer ?? string.Empty;

                if (this.bodyText.text != var_Body)
                {
                    this.bodyText.text = var_Body;
                }
            }
        }

        /// <summary>
        /// Listens to the two continue buttons.
        /// </summary>
        private void WireButtons()
        {
            if (this.withoutButton != null)
            {
                this.withoutButton.onClick.AddListener(this.ContinueWithout);
            }

            if (this.withButton != null)
            {
                this.withButton.onClick.AddListener(this.ContinueWith);
            }
        }

        /// <summary>
        /// Stores each detector's <see cref="ADetector.IsActive"/> and turns them off for the explainer.
        /// </summary>
        private void ParkDetectors()
        {
            this.parkedDetectors.Clear();

            ADetector[] var_Detectors = Object.FindObjectsByType<ADetector>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < var_Detectors.Length; i++)
            {
                ADetector var_Detector = var_Detectors[i];

                this.parkedDetectors.Add(new DetectorState
                {
                    Detector = var_Detector,
                    WasActive = var_Detector.IsActive
                });

                var_Detector.IsActive = false;
            }
        }

        /// <summary>
        /// Puts detectors back to the activity they had when the dialog opened.
        /// </summary>
        private void RestoreDetectors()
        {
            for (int i = 0; i < this.parkedDetectors.Count; i++)
            {
                DetectorState var_State = this.parkedDetectors[i];

                if (var_State.Detector == null)
                {
                    continue;
                }

                var_State.Detector.IsActive = var_State.WasActive;
            }
        }

        /// <summary>
        /// Turns off punishers that expose a writable <c>IsActive</c> property.
        /// </summary>
        private void DeactivatePunishers()
        {
            MonoBehaviour[] var_Behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < var_Behaviours.Length; i++)
            {
                if (var_Behaviours[i] is IPunisher var_Punisher)
                {
                    SetPunisherActive(var_Punisher, false);
                }
            }
        }

        /// <summary>
        /// Writes <paramref name="active"/> when the concrete punisher has a setter. <see cref="IPunisher.IsActive"/> itself is read-only.
        /// </summary>
        /// <param name="punisher">Punisher to update.</param>
        /// <param name="active">New activity.</param>
        private static void SetPunisherActive(IPunisher punisher, bool active)
        {
            PropertyInfo var_Property = punisher.GetType().GetProperty(nameof(IPunisher.IsActive));

            if (var_Property != null && var_Property.CanWrite && var_Property.PropertyType == typeof(bool))
            {
                var_Property.SetValue(punisher, active);
            }
        }

        private void ContinueWithout()
        {
            this.Begin(false);
        }

        private void ContinueWith()
        {
            this.Begin(true);
        }

        /// <summary>
        /// Applies the choice, resumes time, and hides the overlay.
        /// </summary>
        /// <param name="withAntiCheat"><c>true</c> to restore detectors.</param>
        private void Begin(bool withAntiCheat)
        {
            if (!this.waiting)
            {
                return;
            }

            this.waiting = false;
            DemoSession.Choose(withAntiCheat);

            if (withAntiCheat)
            {
                this.RestoreDetectors();

                if (this.onWithAntiCheat != null)
                {
                    this.onWithAntiCheat.Invoke();
                }
            }
            else
            {
                this.DeactivatePunishers();

                if (this.onWithoutAntiCheat != null)
                {
                    this.onWithoutAntiCheat.Invoke();
                }
            }

            Time.timeScale = this.capturedTimeScale;
            this.gameObject.SetActive(false);
        }
    }
}
