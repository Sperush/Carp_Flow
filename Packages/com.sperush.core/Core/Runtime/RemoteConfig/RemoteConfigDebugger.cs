using System;
using System.Linq;
using System.Text;

namespace Sperush
{
    class RemoteConfigDebugger : IDebuggerCategory
    {
        public string Name => "Remote Config";

        public DebuggerButton[] Buttons
        {
            get
            {
                if (!IRemoteConfig.Exist)
                    return Array.Empty<DebuggerButton>();

                return new DebuggerButton[]
                {
                    new("Show all (dialog)", ShowAllInDialog),
                };
            }
        }

        public DebuggerField[] Fields
        {
            get
            {
                if (!IRemoteConfig.Exist)
                {
                    return new DebuggerField[]
                    {
                        new("Remote Config", "Not registered"),
                    };
                }

                var rc = IRemoteConfig.Instance;
                return new DebuggerField[]
                {
                    new("Is Data Fetched", rc.IsDataFetched.ToString()),
                };
            }
        }

        public DebuggerObjectField[] ObjectFields => Array.Empty<DebuggerObjectField>();

        static void ShowAllInDialog()
        {
            if (!IRemoteConfig.Exist)
                return;

            var rc = IRemoteConfig.Instance;
            var sb = new StringBuilder();
            sb.AppendLine($"IsDataFetched: {rc.IsDataFetched}");
            sb.AppendLine();
            foreach (var kv in rc.CachedRemoteConfigValues.OrderBy(x => x.Key, StringComparer.Ordinal))
                sb.AppendLine($"{kv.Key} = {kv.Value}");

            SdkDebugger.ShowStringInfo("Remote Config", sb.ToString());
        }
    }
}
