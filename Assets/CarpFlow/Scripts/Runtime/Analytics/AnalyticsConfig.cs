using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Analytics
{
    /// <summary>
    /// Where tracking goes and what is sent. Edit in the Inspector (menu CarpFlow &gt; Analytics Config).
    /// The Firebase project itself is chosen by google-services.json (Android) / GoogleService-Info.plist (iOS).
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Analytics Config", fileName = "AnalyticsConfig")]
    public class AnalyticsConfig : ScriptableObject
    {
        [Header("Firebase (send for real)")]
        [Tooltip("Send to Firebase while playing in the Editor (usually OFF to keep production data clean).")]
        public bool firebaseInEditor;
        [Tooltip("Send to Firebase from Development builds.")]
        public bool firebaseInDevelopmentBuild = true;
        [Tooltip("Send to Firebase from Release builds.")]
        public bool firebaseInReleaseBuild = true;

        [Header("Console log ([Track] lines)")]
        public bool consoleInEditor = true;
        public bool consoleInDevelopmentBuild = true;
        public bool consoleInReleaseBuild;

        [Header("Events")]
        [Tooltip("Event names that are never sent (e.g. screen_view, ui_track) – saves quota without touching code.")]
        public List<string> disabledEvents = new();

        [Header("Request & Traffic Optimization")]
        [Tooltip("Skip ui_track while inside a level (clicks are already captured in action_log 'U' tokens).")]
        public bool skipUiTrackDuringLevel = true;
        [Tooltip("Minimum seconds between identical ui_track (screen, button) clicks.")]
        public float uiClickCooldownSeconds = 1.5f;
        [Tooltip("Minimum seconds between identical screen_view events.")]
        public float screenViewCooldownSeconds = 1.5f;
        [Tooltip("Time window (seconds) to batch Koi pond feeding taps into one koi_feed event.")]
        public float koiFeedBatchWindowSeconds = 8f;
        [Tooltip("Minimum buffered action_log tokens before flushing on app pause.")]
        public int minPauseOverflowTokens = 16;

        public bool FirebaseEnabled => Application.isEditor ? firebaseInEditor
            : Debug.isDebugBuild ? firebaseInDevelopmentBuild : firebaseInReleaseBuild;

        public bool ConsoleEnabled => Application.isEditor ? consoleInEditor
            : Debug.isDebugBuild ? consoleInDevelopmentBuild : consoleInReleaseBuild;

        public bool IsEventEnabled(string eventName) => disabledEvents == null || !disabledEvents.Contains(eventName);
    }
}

