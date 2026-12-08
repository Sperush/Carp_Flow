using System;
using UnityEngine;

namespace CarpFlow
{
    public enum DailyTaskType
    {
        PlayLevels,
        WinLevels,
        ReleaseKoi,
        AscendDragons,
        UseBoosters,
        WatchAds,
        SpinWheel,
    }

    [CreateAssetMenu(menuName = "CarpFlow/Daily Task Config", fileName = "DailyTaskConfig")]
    public class DailyTaskConfig : ScriptableObject
    {
        [Serializable]
        public class TaskTemplate
        {
            public DailyTaskType type;
            [Tooltip("Use {0} for the target amount.")]
            public string title = "Win {0} levels";
            public int target = 3;
            public Reward reward = new Reward(RewardType.Gems, 50);
            [Tooltip("Daily star points granted when this mission is claimed.")]
            public int starPoints = 20;
        }

        [Serializable]
        public class MilestoneChest
        {
            public int requiredPoints = 20;
            public Reward reward = new Reward(RewardType.Gems, 20);
        }

        public Reward[] rewardPool = Array.Empty<Reward>();
        public int tasksPerDay = 5;
        public TaskTemplate[] pool = Array.Empty<TaskTemplate>();
        [Tooltip("Granted when every daily task has been claimed.")]
        public Reward completionBonus = new Reward(RewardType.Gems, 20);

        [Header("Daily Star Milestone Chests")]
        public MilestoneChest[] milestoneChests = new[]
        {
            new MilestoneChest { requiredPoints = 20, reward = new Reward(RewardType.Gems, 5) },
            new MilestoneChest { requiredPoints = 40, reward = new Reward(RewardType.Gems, 10) },
            new MilestoneChest { requiredPoints = 60, reward = new Reward(RewardType.Gems, 10) },
            new MilestoneChest { requiredPoints = 80, reward = new Reward(RewardType.Gems, 15) },
            new MilestoneChest { requiredPoints = 100, reward = new Reward(RewardType.Gems, 20) },
        };

        [Header("Win Streak Milestones")]
        public int streakMilestone1 = 5;
        public int streakBonusPercent1 = 15;
        public Reward streakMilestone1Reward = new Reward(RewardType.Gems, 15);

        public int streakMilestone2 = 10;
        public int streakBonusPercent2 = 30;
        public Reward streakMilestone2Reward = new Reward(RewardType.Gems, 25);

        [Header("Win Streak Cyclic Gem Rewards")]
        [Tooltip("Consecutive wins required per chest milestone (e.g. 5 -> chests at 5, 10, 15, 20...).")]
        public int streakWinsPerChest = 5;
        [Tooltip("Gem reward for the 1st chest milestone in a win streak.")]
        public int streakBaseGemReward = 5;
        [Tooltip("Gem increment for each subsequent consecutive chest milestone (5, 10, 15, 20...).")]
        public int streakGemRewardStep = 5;
        [Tooltip("Optional max gem reward per chest (0 = unlimited).")]
        public int streakMaxGemReward = 25;
    }
}
