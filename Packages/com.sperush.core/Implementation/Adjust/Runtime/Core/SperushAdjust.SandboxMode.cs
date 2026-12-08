using UnityEngine;

namespace Sperush.Adjust
{
    partial class SperushAdjust
    {
        static IPrefs<bool> _forceSandboxMode = new IPrefs<bool>("zego_adjust_force_sandbox_mode", false);

        public static bool IsForceSandboxMode => _forceSandboxMode.HasKey() && _forceSandboxMode.Value;

        public static void SwitchSandboxMode()
        {
            _forceSandboxMode.Value = !_forceSandboxMode.Value;
            Application.Quit();
        }
    }
}