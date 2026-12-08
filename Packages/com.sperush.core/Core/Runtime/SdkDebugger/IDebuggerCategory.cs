using System;
using JetBrains.Annotations;

namespace Sperush
{
    public interface IDebuggerCategory
    {
        string Name { get; }
        [CanBeNull]
        DebuggerButton[] Buttons { get; }
        [CanBeNull]
        DebuggerField[] Fields { get; }
        [CanBeNull]
        DebuggerObjectField[] ObjectFields { get; }
    }

    public abstract class DebuggerCategoryT<T> : IDebuggerCategory where T : IDebuggerCategory, new()
    {
        public string Name => typeof(T).Name.CamelCaseToWords();
        public virtual DebuggerButton[] Buttons { get; } = Array.Empty<DebuggerButton>();
        public virtual DebuggerField[] Fields { get; } = Array.Empty<DebuggerField>();
        public virtual DebuggerObjectField[] ObjectFields { get; set; } = Array.Empty<DebuggerObjectField>();
    }

    public class DebuggerButton
    {
        internal string Name;
        internal System.Action Action;

        public DebuggerButton(string name, Action action)
        {
            Name = name;
            Action = action;
        }

        public DebuggerButton()
        {
        }
    }

    public class DebuggerField
    {
        internal string Name;
        internal string Value;

        public DebuggerField(string name, string value)
        {
            Name = name;
            Value = value;
        }

        public DebuggerField()
        {
        }
    }

    public class DebuggerObjectField
    {
        internal string Name;
        [CanBeNull]
        internal object Value;

        public DebuggerObjectField(string name, object value)
        {
            Name = name;
            Value = value;
        }

        public DebuggerObjectField()
        {
        }
    }
}