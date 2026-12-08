using System;

namespace Sperush.Advertisement
{
    class AdMaxDebugger : DebuggerCategoryT<AdMaxDebugger>
    {
        IAdService AdService => IAdService.Exist ? IAdService.Instance : null;

        public override DebuggerButton[] Buttons => new[]
        {
            new DebuggerButton("Show Debugger Panel", PanelAdMaxDebugger.Show),
            new DebuggerButton("Show Max Debugger", MaxSdk.ShowMediationDebugger),
        };

        public override DebuggerObjectField[] ObjectFields => Array.Empty<DebuggerObjectField>();
    }
}