using UnityEngine;

namespace Flameworks.Runtime.Inspector
{
    /// <summary>
    /// Credit: HungNB(RCore) - 2025
    /// </summary>
    public class AutoFillAttribute : PropertyAttribute
    {
        public string Path { get; private set; }

        public AutoFillAttribute(string path = "")
        {
            Path = path;
        }
    }
}