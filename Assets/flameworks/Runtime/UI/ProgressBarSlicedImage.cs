using System.Collections;
using UnityEngine;

namespace Flameworks.Runtime.UI
{
    public class ProgressBarSlicedImage : MonoBehaviour
    {
        [Tooltip("The RectTransform of the Fill Image.")]
        [SerializeField] private RectTransform fillRectTransform;

        [Tooltip("The RectTransform of the parent container.")]
        [SerializeField] private RectTransform containerRectTransform;

        [Tooltip("Current progress value (0.0 to 1.0). Can be adjusted in Inspector for testing.")]
        [Range(0f, 1f)]
        [SerializeField] private float currentProgress = 0.5f; // Example starting value

    private void Awake()
    {
        // If container isn't assigned, assume this script is on the container
        if (containerRectTransform == null)
        {
            containerRectTransform = GetComponent<RectTransform>();
        }

        if (fillRectTransform == null)
        {
            Debug.LogError("Fill RectTransform is not assigned in the Inspector!", this);
            enabled = false; // Disable script if setup is wrong
            return;
        }

        if (containerRectTransform == null)
        {
            Debug.LogError("Container RectTransform could not be found!", this);
            enabled = false; // Disable script if setup is wrong
            return;
        }
    }

    private void Start()
    {
        // Set initial progress
        UpdateProgress(currentProgress);
    }

    // Call this method from other scripts to update the progress bar
    public void UpdateProgress(float progress)
    {
        // Clamp progress value between 0 and 1
        currentProgress = Mathf.Clamp01(progress);

        if (fillRectTransform == null || containerRectTransform == null)
        {
            // Should have been caught in Awake, but good practice
            return;
        }

        // Get the width of the container
        // Using rect.width ensures we get the actual rendered width,
        // respecting parent layouts and anchors.
        float containerWidth = containerRectTransform.rect.width;

        // Ensure width is valid before calculating
        if (containerWidth <= 0) {
            // Handle zero or negative width case if necessary,
            // maybe set right margin to 0 or some default
            Debug.LogWarning("Container width is zero or negative.", this);
            // Optionally set a default state:
            // fillRectTransform.offsetMax = new Vector2(0, fillRectTransform.offsetMax.y);
            return;
        }

        // Calculate the required 'Right' margin
        // Right margin = TotalWidth * (percentage that is NOT filled)
        float rightMargin = containerWidth * (1f - currentProgress);

        // Apply the margin
        // offsetMax.x corresponds to '-Right'
        // offsetMax.y corresponds to '-Top'
        // We only want to change Right, so we keep the existing y value
        fillRectTransform.offsetMax = new Vector2(-rightMargin, fillRectTransform.offsetMax.y);

        // --- Optional: Update if Left margin is not zero ---
        // If your 'Left' value in the inspector is not 0, make sure it's set correctly.
        // You usually set Left once in the inspector (e.g., to 0 or 5).
        // If you needed to change Left via script too:
        // float leftMargin = 0f; // Or your desired fixed left margin
        // fillRectTransform.offsetMin = new Vector2(leftMargin, fillRectTransform.offsetMin.y);
        // Then the rightMargin calculation might need adjustment if Left changes dynamically,
        // but for a fixed Left, the calculation above works.
    }

    // --- Optional: Allow setting progress in Inspector during Play mode ---
    #if UNITY_EDITOR
    void OnValidate()
    {
        // Update the progress bar visually in the editor when the slider is changed
        // Use TryGetComponent in case the script is added before Awake runs in edit mode
        if (fillRectTransform == null) 
            Debug.LogWarning("Fill RectTransform is not assigned in the Inspector!", this);
        if (containerRectTransform == null) 
            Debug.LogWarning("Container RectTransform is not assigned in the Inspector!", this);
        
        if (fillRectTransform == null || containerRectTransform == null)
            return;

        if (Application.isPlaying && fillRectTransform != null && containerRectTransform != null)
        {
             UpdateProgress(currentProgress);
        } else if (fillRectTransform != null && containerRectTransform != null) {
             // Basic update in edit mode (might not be perfectly accurate if layout is complex)
             float containerWidth = containerRectTransform.rect.width;
             if(containerWidth > 0) {
                float rightMargin = containerWidth * (1f - currentProgress);
                fillRectTransform.offsetMax = new Vector2(-rightMargin, fillRectTransform.offsetMax.y);
             }
        }
    }
    #endif
    }
}
