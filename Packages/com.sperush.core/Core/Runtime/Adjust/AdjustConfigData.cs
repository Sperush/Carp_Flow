using System;
using AdjustSdk;

namespace Sperush
{
    [Serializable]
    internal struct AdjustConfigData
    {
        public string AppToken;
        public string IapToken;
        public AdjustEnvironment Environment;
        public AdjustLogLevel LogLevel;
    }
}