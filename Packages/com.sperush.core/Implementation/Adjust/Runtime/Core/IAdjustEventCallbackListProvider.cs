using System.Collections.Generic;

namespace Sperush.Adjust
{
    interface IAdjustEventCallbackListProvider : IGlobalService<IAdjustEventCallbackListProvider>
    {
        public List<EventWithStatus> CallbackEventList { get; }
    }
}