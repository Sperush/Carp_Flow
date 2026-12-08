using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CarpFlow.Tutorial
{
    /// <summary>When a sequence starts.</summary>
    public enum TutorialTrigger
    {
        /// <summary>Starts on the given level number.</summary>
        AtLevel,
        /// <summary>Starts on the first level that contains the given lane mechanic.</summary>
        FirstMechanic,
        /// <summary>Starts on the unlock level of the given booster (read from BoosterConfig).</summary>
        BoosterIntro,
    }

    public enum TutorialMechanic
    {
        Cloud,
        Cave,
        Bamboo,
        MagneticSchool,
    }

    /// <summary>What a step points at. Add a value here + one case in <see cref="TutorialTargets"/> to support a new target.</summary>
    public enum TutorialTargetKind
    {
        None,
        LaneHead,
        Lane,
        TaskSlot,
        Pond,
        CloudFish,
        Cave,
        Bamboo,
        /// <summary>Any UI element carrying a <see cref="TutorialAnchor"/> with the matching key.</summary>
        UIAnchor,
        /// <summary>A linked magnetic fish school and its spirit tether on a lane.</summary>
        MagneticSchool,
        /// <summary>An individual selectable fish currently swimming in the pond.</summary>
        PondFish,
    }

    /// <summary>What finishes a step.</summary>
    public enum TutorialAdvance
    {
        TapAnywhere,
        FishReleased,
        TaskCompleted,
        BoosterActivated,
        BoosterTargeting,
        BoosterFinished,
        Delay,
        PondSwiped,
        PondReversed,
    }

    [Serializable]
    public class TutorialStep
    {
        [Tooltip("Nội dung hiển thị. Hỗ trợ {boosterName} = tên booster của sequence. Để trống = ẩn bong bóng chữ.")]
        [TextArea(2, 4)] public string message;

        [Header("Target")]
        public TutorialTargetKind target = TutorialTargetKind.None;
        [Tooltip("Chỉ số làn / ô nhiệm vụ. -1 = tự chọn mục tiêu phù hợp đầu tiên.")]
        public int index = -1;
        [Tooltip("Key của TutorialAnchor (khi target = UIAnchor). Hỗ trợ {booster}, ví dụ booster_{booster}.")]
        public string anchorKey;
        [Tooltip("Nới rộng vùng sáng quanh mục tiêu (đơn vị canvas).")]
        public float padding = 16f;

        [Header("Advance")]
        public TutorialAdvance advance = TutorialAdvance.TapAnywhere;
        [Tooltip("Thời gian chờ (giây) khi advance = Delay.")]
        public float delay = 2f;
        [Tooltip("> 0: tự động qua bước sau N giây (an toàn khi người chơi bị kẹt).")]
        public float timeout;

        [Header("Presentation")]
        public bool showHand = true;
        [Tooltip("Làm tối màn hình và chỉ cho phép chạm vào vùng mục tiêu.")]
        public bool dim = true;
        [Tooltip("Tạm dừng gameplay trong lúc hiển thị bước này (dùng cho bước giới thiệu).")]
        public bool pauseGame;
    }

    [Serializable]
    public class TutorialSequence
    {
        [Tooltip("ID duy nhất, dùng để lưu trạng thái đã xem. Đổi ID = người chơi sẽ xem lại.")]
        public string id = "new_tutorial";
        public bool enabled = true;

        [Header("Trigger")]
        public TutorialTrigger trigger = TutorialTrigger.AtLevel;
        public int level = 1;
        public TutorialMechanic mechanic;
        public BoosterId booster;

        [Header("Booster Intro")]
        [Tooltip("Tặng N lượt nếu người chơi đang có 0 booster (để có thể thực hành).")]
        public int grantBoosterIfEmpty = 1;

        public List<TutorialStep> steps = new();
    }

    /// <summary>Single asset holding every tutorial + the overlay look. Assign it in GameConfig.tutorials.</summary>
    [CreateAssetMenu(menuName = "CarpFlow/Tutorial Config", fileName = "TutorialConfig")]
    public class TutorialConfig : ScriptableObject
    {
        public bool enabled = true;
        public bool allowSkip = true;
        [Tooltip("Thời gian tối thiểu (giây) chặn bấm qua bước mới để người chơi kịp đọc nội dung.")]
        [Range(0.2f, 2f)] public float minAdvanceDelay = 0.75f;

        [Header("Hand")]
        public Sprite handSprite;
        public Vector2 handSize = new(150f, 150f);
        [Tooltip("Vị trí ngón tay so với tâm mục tiêu (đơn vị canvas).")]
        public Vector2 handOffset = new(45f, -70f);
        [Tooltip("Hướng + biên độ nhấp nhô của bàn tay.")]
        public Vector2 handBob = new(0f, 35f);
        public float handBobDuration = 0.45f;
        public float handRotation;

        [Header("Dark Panel & Highlight")]
        public Color dimColor = new(0f, 0f, 0f, 0.65f);
        [Tooltip("Sorting layer dùng chung cho DarkPanel và đối tượng được highlight.")]
        public string sortingLayer = "Default";
        [Tooltip("Order của DarkPanel: phải lớn hơn mọi thứ trong gameplay/HUD bình thường.")]
        public int dimSortingOrder = 60;
        [Tooltip("Order gán cho đối tượng được highlight (mặc định = SortOrder.Highlight).")]
        public int highlightSortingOrder = 100;
        [Tooltip("Plane Distance của DarkPanel (Screen Space - Camera), giống DarkPanel trong scene.")]
        public float dimPlaneDistance = 20f;

        [Header("Look")]
        public Sprite bubbleSprite;
        public Color bubbleColor = new(1f, 1f, 1f, 0.96f);
        public Color textColor = new(0.16f, 0.2f, 0.3f, 1f);
        public TMP_FontAsset font;
        public float fontSize = 42f;
        public float bubbleWidth = 860f;

        [Header("Texts")]
        public string tapToContinueText = "Chạm để tiếp tục";
        public string skipText = "Bỏ qua";

        [Header("Sequences")]
        public List<TutorialSequence> sequences = new();
    }
}
