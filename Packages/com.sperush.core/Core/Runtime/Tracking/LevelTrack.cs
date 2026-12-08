using System.Collections.Generic;
using Firebase.Analytics;

namespace Sperush.Tracking
{
    public static class LevelTrack
    {
        public static LevelTrackScript CreateStartLevelEvent(int level)
        {
            var newEvent = new LevelTrackScript();
            newEvent.SetLevel(level)
                .SetActionType(LevelTrackScript.ACTION_TYPE._start)
                .SetActionName(LevelTrackScript.ACTION_NAME._start);
            return newEvent;
        }

        public static LevelTrackScript CreateWinLevelEvent(int level)
        {
            var newEvent = new LevelTrackScript();
            newEvent.SetLevel(level)
                .SetActionType(LevelTrackScript.ACTION_TYPE._end)
                .SetActionName(LevelTrackScript.ACTION_NAME._end)
                .SetResult(LevelTrackScript.RESULT._win)
                .SetProgress(100);
            return newEvent;
        }

        public static LevelTrackScript CreateLoseLevelEvent(int level)
        {
            var newEvent = new LevelTrackScript();
            newEvent.SetLevel(level)
                .SetActionType(LevelTrackScript.ACTION_TYPE._end)
                .SetActionName(LevelTrackScript.ACTION_NAME._end)
                .SetResult(LevelTrackScript.RESULT._lose);
            return newEvent;
        }

        public static LevelTrackScript CreateReviveEvent(int level)
        {
            var newEvent = new LevelTrackScript();
            newEvent.SetLevel(level)
                .SetActionType(LevelTrackScript.ACTION_TYPE._action)
                .SetActionName(LevelTrackScript.ACTION_NAME._revive);
            return newEvent;
        }

        public static LevelTrackScript CreateUseHelperEvent(int level, string helperName)
        {
            var newEvent = new LevelTrackScript();
            newEvent.SetLevel(level)
                .SetActionType(LevelTrackScript.ACTION_TYPE._action)
                .SetActionName(LevelTrackScript.ACTION_NAME._helper)
                .SetHelperName(helperName);
            return newEvent;
        }
    }

    public class LevelTrackScript : TrackingScriptBase
    {
        public override string EventName => "level_track";

        public override Parameter[] Parameters
        {
            get
            {
                var parameters = new List<Parameter>();

                // Thêm các field không null vào danh sách parameters
                parameters.Add(new Parameter("action_type", action_type.ToString()));
                parameters.Add(new Parameter("action_name", action_name.ToString()));
                parameters.Add(new Parameter("level", level.ToString()));
                if (!string.IsNullOrEmpty(mode)) parameters.Add(new Parameter("mode", mode));
                if (result != RESULT.NONE) parameters.Add(new Parameter("result", result.ToString()));
                if (duration != 0) parameters.Add(new Parameter("duration", duration.ToString()));
                if (progress != 0) parameters.Add(new Parameter("progress", progress.ToString()));
                if (!string.IsNullOrEmpty(lose_reason)) parameters.Add(new Parameter("lose_reason", lose_reason));
                if (is_use_booster != IS_USE_BOOSTER.NONE)
                    parameters.Add(new Parameter("is_use_booster", is_use_booster.ToString()));
                if (is_view_ads != IS_VIEW_ADS.NONE)
                    parameters.Add(new Parameter("is_view_ads", is_view_ads.ToString()));
                if (!string.IsNullOrEmpty(revive_reason)) parameters.Add(new Parameter("revive_reason", revive_reason));
                if (!string.IsNullOrEmpty(revive_type)) parameters.Add(new Parameter("revive_type", revive_type));
                if (!string.IsNullOrEmpty(helper_name)) parameters.Add(new Parameter("helper_name", helper_name));

                return parameters.ToArray();
            }
        }


        public enum ACTION_TYPE
        {
            NONE,
            _start,
            _end,
            _action
        }

        public enum ACTION_NAME
        {
            NONE,
            _start,
            _die,
            _end,
            _surrender,
            _revive,
            _helper
        }

        public enum RESULT
        {
            NONE,
            _win,
            _lose
        }

        public enum IS_USE_BOOSTER
        {
            NONE,
            _0,
            _1,
        }

        public enum IS_VIEW_ADS
        {
            NONE,
            _0,
            _1
        }

        ACTION_TYPE action_type { get; set; }
        ACTION_NAME action_name { get; set; }
        int level { get; set; }
        string mode { get; set; }
        RESULT result { get; set; }
        int duration { get; set; }
        int progress { get; set; }
        string lose_reason { get; set; }
        IS_USE_BOOSTER is_use_booster { get; set; }
        IS_VIEW_ADS is_view_ads { get; set; }
        string revive_reason { get; set; }
        string revive_type { get; set; }
        string helper_name { get; set; }

        public LevelTrackScript SetLevel(int level)
        {
            this.level = level;
            return this;
        }
        
        public LevelTrackScript SetMode(string mode)
        {
            this.mode = mode;
            return this;
        }

        public LevelTrackScript SetActionType(ACTION_TYPE actionType)
        {
            this.action_type = actionType;
            return this;
        }

        public LevelTrackScript SetActionName(ACTION_NAME actionName)
        {
            this.action_name = actionName;
            return this;
        }

        public LevelTrackScript SetResult(RESULT result)
        {
            this.result = result;
            return this;
        }

        public LevelTrackScript SetDuration(int duration)
        {
            this.duration = duration;
            return this;
        }

        public LevelTrackScript SetProgress(int progress)
        {
            this.progress = progress;
            return this;
        }

        // set lose reason in lose event
        public LevelTrackScript SetLoseReason(string loseReason)
        {
            this.lose_reason = loseReason;
            return this;
        }

        // set is use booster in level
        public LevelTrackScript SetIsUseBooster(bool isUseBooster)
        {
            this.is_use_booster = isUseBooster ? IS_USE_BOOSTER._1 : IS_USE_BOOSTER._0;
            return this;
        }

        // set is view ads in level
        public LevelTrackScript SetIsViewAds(bool isViewAds)
        {
            this.is_view_ads = isViewAds ? IS_VIEW_ADS._1 : IS_VIEW_ADS._0;
            return this;
        }

        // set revive reason in revive event
        public LevelTrackScript SetReviveReason(string reviveReason)
        {
            this.revive_reason = reviveReason;
            return this;
        }

        // set revive type in revive event
        public LevelTrackScript SetReviveType(string reviveType)
        {
            this.revive_type = reviveType;
            return this;
        }

        // set helper name in helper event
        public LevelTrackScript SetHelperName(string helperName)
        {
            this.helper_name = helperName;
            return this;
        }
    }
}