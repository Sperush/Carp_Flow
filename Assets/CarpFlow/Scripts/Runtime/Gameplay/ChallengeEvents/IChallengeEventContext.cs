using System.Collections.Generic;
using CarpFlow.Core;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Narrow gameplay facade passed to <see cref="IChallengeEventHandler"/> implementations so each event
    /// stays decoupled from <see cref="ChallengeEventController"/>, HUD widgets, and VFX rigs.
    /// </summary>
    public interface IChallengeEventContext
    {
        Pond Pond { get; }
        BoardLayout Layout { get; }
        GateView Gate { get; }
        IReadOnlyList<Lane> Lanes { get; }
        System.Random Rng { get; }
        Vector3 PondCenterWorld { get; }
        int RemainingFishCount { get; }
        int UnlockedNonEmptyLaneCount { get; }
        float NowUnscaled { get; }
        bool IsAnyEventActive { get; }

        void PlayFeedback(FeedbackId id);
        void PlayFeedback(FeedbackId id, FeedbackContext ctx);
        void ReportProgress(int step, int maxSteps, Vector3 worldPos);
        void CompleteActiveEarly(float rewardDuration, int rewardStacks = 0);
        void NotifyFrostSectors(float[] sectors, Vector3 hitWorldPos);
        void NotifyGateBounce(Vector3 worldPos);
    }
}
