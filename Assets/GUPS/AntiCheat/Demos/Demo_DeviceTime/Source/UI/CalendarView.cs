// System
using System;

// Unity
using UnityEngine;
using UnityEngine.UI;

using DemoSession = GUPS.AntiCheat.Demo.DemoSession;

namespace GUPS.AntiCheat.Demo.Demo_DeviceTime
{
    /// <summary>
    /// Month calendar and digital clock. After the intro dialog, adds either <see cref="ProtectedDeviceTime"/> or <see cref="CheatAbleDeviceTime"/> and draws that clock.
    /// </summary>
    /// <seealso cref="ProtectedDeviceTime"/>
    /// <seealso cref="CheatAbleDeviceTime"/>
    /// <seealso cref="GUPS.AntiCheat.Demo.DemoSession"/>
    public class CalendarView : MonoBehaviour
    {
        /// <summary>
        /// Month and year above the grid.
        /// </summary>
        [SerializeField]
        private Text monthText;

        /// <summary>
        /// Digital time of the selected clock.
        /// </summary>
        [SerializeField]
        private Text digitalText;

        /// <summary>
        /// Names the clock chosen on the intro dialog.
        /// </summary>
        [SerializeField]
        private Text sourceText;

        /// <summary>
        /// Parent of the 42 day labels. Uses a 7-column grid.
        /// </summary>
        [SerializeField]
        [Tooltip("Parent of the day labels. Uses a 7-column grid.")]
        private RectTransform grid;

        /// <summary>
        /// Inactive text cloned once per day cell. Its font is copied with the clone.
        /// </summary>
        [SerializeField]
        [Tooltip("Inactive text cloned once per day cell.")]
        private Text dayTemplate;

        /// <summary>
        /// Color of the selected day.
        /// </summary>
        [SerializeField]
        private Color todayColor = new Color(0.95f, 0.55f, 0.2f);

        /// <summary>
        /// Color of days in the displayed month.
        /// </summary>
        [SerializeField]
        private Color dayColor = new Color(0.93f, 0.94f, 0.96f);

        /// <summary>
        /// Color of days that belong to the previous or next month.
        /// </summary>
        [SerializeField]
        private Color otherMonthColor = new Color(0.45f, 0.48f, 0.55f);

        private Text[] dayLabels;
        private DateTime shownDate = DateTime.MinValue;

        /// <summary>
        /// Clock added once the player leaves the intro dialog.
        /// </summary>
        private IDeviceClock active;

        /// <summary>
        /// UTC instant currently drawn on the page. Before the dialog, this is <see cref="DateTime.UtcNow"/>.
        /// </summary>
        public DateTime SelectedUtc => this.active != null ? this.active.UtcNow : DateTime.UtcNow;

        private void Awake()
        {
            this.BuildDays();
        }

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
                    this.active = this.gameObject.AddComponent<ProtectedDeviceTime>();
                }
                else
                {
                    this.active = this.gameObject.AddComponent<CheatAbleDeviceTime>();
                }

                if (this.sourceText != null)
                {
                    this.sourceText.text = this.active.SourceName;
                }
            }

            DateTime selected = this.SelectedUtc;

            if (this.digitalText != null)
            {
                this.digitalText.text = selected.ToString("HH:mm:ss") + " UTC";
            }

            if (selected.Date != this.shownDate.Date || this.shownDate == DateTime.MinValue)
            {
                this.FillMonth(selected);
            }
        }

        /// <summary>
        /// Clones the day template into 42 labels under <see cref="grid"/>.
        /// </summary>
        private void BuildDays()
        {
            this.dayLabels = new Text[42];

            if (this.grid == null || this.dayTemplate == null)
            {
                return;
            }

            for (int i = 0; i < this.dayLabels.Length; i++)
            {
                Text label = Instantiate(this.dayTemplate, this.grid);
                label.gameObject.SetActive(true);
                label.name = "Day " + i.ToString();
                label.raycastTarget = false;
                this.dayLabels[i] = label;
            }
        }

        /// <summary>
        /// Fills the grid for the month of <paramref name="selected"/> and highlights that day.
        /// </summary>
        /// <param name="selected">UTC date to show. Monday is the first column.</param>
        private void FillMonth(DateTime selected)
        {
            this.shownDate = selected;

            if (this.monthText != null)
            {
                this.monthText.text = selected.ToString("MMMM yyyy");
            }

            if (this.dayLabels == null)
            {
                return;
            }

            DateTime first = new DateTime(selected.Year, selected.Month, 1);
            int leading = ((int)first.DayOfWeek + 6) % 7;
            DateTime cursor = first.AddDays(-leading);

            for (int i = 0; i < this.dayLabels.Length; i++)
            {
                Text label = this.dayLabels[i];

                if (label == null)
                {
                    cursor = cursor.AddDays(1);
                    continue;
                }

                label.text = cursor.Day.ToString();

                if (cursor.Date == selected.Date)
                {
                    label.color = this.todayColor;
                }
                else if (cursor.Month == selected.Month)
                {
                    label.color = this.dayColor;
                }
                else
                {
                    label.color = this.otherMonthColor;
                }

                cursor = cursor.AddDays(1);
            }
        }
    }
}
