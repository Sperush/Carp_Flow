using System;
using System.Linq;
using System.Reflection;
using Sperush;

namespace Sperush.Adjust
{
    class AdjustDebugger : DebuggerCategoryT<AdjustDebugger>
    {
        const string DEBUG_CATEGORY = "SperushAdjust";

        public static void LogInfo(string message) => Debugger.LogInfo(message, DEBUG_CATEGORY);
        public static void LogError(string message) => Debugger.LogError(message, DEBUG_CATEGORY);
        public static void LogWarning(string message) => Debugger.LogWarning(message, DEBUG_CATEGORY);

	    private SperushAdjust Instance => SperushAdjust.Instance;

        public override DebuggerButton[] Buttons => new[]
        {
            new DebuggerButton("Switch Sandbox Mode", SperushAdjust.SwitchSandboxMode),
        };

        public override DebuggerField[] Fields => new[]
        {
            new DebuggerField("AppToken:", Instance.AppToken),
            new DebuggerField("IAPToken:", Instance.IAPToken),
            new DebuggerField("Environment", Instance.Environment.ToString()),
            new DebuggerField("Adjust Id", Instance.AdjustId),
            new DebuggerField("Campaign Name", Instance.CampaignName),
            new DebuggerField("Campaign Type", Instance.GetCampaignType().ToString()),
            new DebuggerField("Is Force Sandbox Mode", SperushAdjust.IsForceSandboxMode.ToString()),
            new DebuggerField("Event List (Success & Failure)", GetStringEventList())
        };

        static string GetStringEventList()
        {
            if (!IAdjustEventCallbackListProvider.Exist) return "NULL";

            var provider = IAdjustEventCallbackListProvider.Instance;
            // Combine và convert sang EventWithStatus
            var allEvents = provider.CallbackEventList;

            if (allEvents.Count == 0)
                return "No events found";

            var sb = new System.Text.StringBuilder();
            
            // Header với rich text formatting
            sb.AppendLine($"<size=14><b>Event Summary</b></size>");
            sb.AppendLine($"<color=#FFFFFF>Total Events: <b>{allEvents.Count}</b></color>");
            sb.AppendLine($"<color=#CCCCCC>{new string('=', 60)}</color>");

			for (int i = allEvents.Count - 1; i >= 0; i--)
			{
				var item = allEvents[i];
				var displayIndex = (allEvents.Count - i);
				sb.AppendLine($"<color=#FFFF00><b>[{displayIndex}]</b></color> {item.Status}");
				sb.AppendLine($"  • {item.TokenFormatted}");
				sb.AppendLine($"  • {item.TimeFormatted}");
				sb.AppendLine($"  • {item.MessageFormatted}");
				var jsonStr = (item.JsonResponse != null && item.JsonResponse.Count > 0)
					? JsonUtility.PrettyFormatJson(item.JsonResponse)
					: "{}";
				sb.AppendLine($"  • <color=#FFFFFF>Json: {jsonStr}</color>");

				// Thêm separator giữa các events (trừ event cuối cùng ở đầu danh sách)
				if (i > 0)
				{
					sb.AppendLine($"<color=#666666>{new string('-', 40)}</color>");
				}
			}

            return sb.ToString();
        }

    }
}