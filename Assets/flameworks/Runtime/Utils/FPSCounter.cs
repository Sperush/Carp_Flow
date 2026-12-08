using UnityEngine;
using TMPro; // Make sure to include the TextMesh Pro namespace

// Wrap the class definition within the desired namespace
namespace Flameworks.Runtime.Utils
{
    /// <summary>
    /// Calculates and displays the Frames Per Second (FPS) on a TextMeshProUGUI component.
    /// Uses an averaging method over a specified update interval for smoother display.
    /// Placed within the Flameworks.Runtime.Utils namespace.
    /// </summary>
    [RequireComponent(typeof(TextMeshProUGUI))] // Optional: Ensures a TMP component exists
    public class FPSCounter : MonoBehaviour
    {
        [Header("UI Settings")]
        [Tooltip("The TextMeshProUGUI component to display the FPS count.")]
        [SerializeField] private TextMeshProUGUI fpsText;

        [Header("FPS Calculation Settings")]
        [Tooltip("How often (in seconds) the FPS display should be updated.")]
        [SerializeField] private float updateInterval = 0.5f; // Update FPS display every 0.5 seconds

        // Internal variables for calculation
        private float accumulatedTime = 0f;
        private int frameCount = 0;
        private float timeSinceLastUpdate = 0f;
        private float currentFps = 0f;

        void Awake()
        {
            // Attempt to get the TextMeshProUGUI component if not assigned in the Inspector
            if (fpsText == null)
            {
                fpsText = GetComponent<TextMeshProUGUI>();
            }

            // Final check - disable script if no component is found
            if (fpsText == null)
            {
                Debug.LogError("FPSCounter: TextMeshProUGUI component not found or assigned!", this);
                enabled = false; // Disable this script
                return;
            }
        }

        void Start()
        {
            // Initialize display
            fpsText.text = "FPS";
            accumulatedTime = 0f;
            frameCount = 0;
            timeSinceLastUpdate = 0f;
        }

        void Update()
        {
            // Accumulate time passed since the last frame
            // Use unscaledDeltaTime to measure actual time passed, ignoring time scale changes (e.g., slow motion)
            accumulatedTime += Time.unscaledDeltaTime;
            timeSinceLastUpdate += Time.unscaledDeltaTime;
            frameCount++;

            // Check if the update interval has been reached
            if (timeSinceLastUpdate >= updateInterval)
            {
                // Calculate FPS for the interval
                // Avoid division by zero if accumulatedTime is somehow 0
                currentFps = (accumulatedTime > 0) ? (frameCount / accumulatedTime) : 0f;

                // Update the TextMesh Pro text
                // Using "F0" format specifier for zero decimal places (integer display)
                fpsText.text = currentFps.ToString("F0");

                // Reset counters for the next interval
                // Carry over any time overshoot for slightly better accuracy
                accumulatedTime = 0f;
                frameCount = 0;
                timeSinceLastUpdate -= updateInterval; // Subtract interval, don't just reset to 0
            }
        }
    }
} // End of namespace Flameworks.Runtime.Utils