using System;
using System.Collections.Generic;
using System.Globalization;

namespace CarpFlow.RemoteConfig
{
    /// <summary>Where a <see cref="RemoteValue{T}"/> currently takes its value from (highest priority first).</summary>
    public enum RemoteSource
    {
        Override, // forced from the Inspector (Editor / development builds by default)
        Server,   // fetched from the Remote Config backend
        Local,    // local value set in the Inspector
        Fallback, // code / ScriptableObject default
    }

    /// <summary>Server-side values (Firebase, a JSON file, a test stub...).</summary>
    public interface IRemoteConfigSource
    {
        bool IsReady { get; }
        bool TryGet(string key, out string raw);
    }

    /// <summary>Optional extension for sources supporting explicit async fetch-and-activate.</summary>
    public interface IRefreshableRemoteConfigSource : IRemoteConfigSource
    {
        System.Threading.Tasks.Task<bool> RefreshAsync(bool force = false);
    }

    /// <summary>Inspector-side values (see <see cref="RemoteConfigAsset"/>).</summary>
    public interface IRemoteConfigLayer
    {
        bool TryGetOverride(string key, out string raw);
        bool TryGetLocal(string key, out string raw);
    }

    /// <summary>
    /// Static entry point. Gameplay never reads raw keys: it reads typed values declared in <see cref="RemoteKeys"/>.
    /// Resolution order: Override → Server → Local → Fallback.
    /// </summary>
    public static class Remote
    {
        private static IRemoteConfigSource _source;
        private static IRemoteConfigLayer _layer;
        private static bool _lastReady;
        private static readonly List<RemoteValueBase> _all = new();

        /// <summary>Raised whenever <see cref="Invalidate"/> runs (server fetch, local edit, or override toggle).</summary>
        public static event Action Changed;

        /// <summary>Bumped whenever any layer changes, so cached values re-resolve lazily.</summary>
        internal static int Generation { get; private set; }

        /// <summary>Every declared remote value (filled when <see cref="RemoteKeys"/> is first touched).</summary>
        public static IReadOnlyList<RemoteValueBase> All => _all;

        internal static void Register(RemoteValueBase v) => _all.Add(v);

        public static void SetSource(IRemoteConfigSource source)
        {
            _source = source;
            _lastReady = false;
            Invalidate();
        }

        public static void SetLayer(IRemoteConfigLayer layer)
        {
            _layer = layer;
            Invalidate();
        }

        /// <summary>Forces every value to re-resolve (call after editing values at runtime).</summary>
        public static void Invalidate()
        {
            Generation++;
            Changed?.Invoke();
        }

        public static System.Threading.Tasks.Task<bool> RefreshAsync(bool force = false)
        {
            if (_source is IRefreshableRemoteConfigSource refreshable)
                return refreshable.RefreshAsync(force);
            return System.Threading.Tasks.Task.FromResult(IsReady);
        }

        public static bool IsReady
        {
            get
            {
                bool ready = _source != null && _source.IsReady;
                if (ready != _lastReady)
                {
                    _lastReady = ready;
                    Invalidate();
                }
                return ready;
            }
        }

        public static bool TryGetServer(string key, out string raw)
        {
            raw = null;
            return IsReady && _source.TryGet(key, out raw) && !string.IsNullOrEmpty(raw);
        }

        public static bool TryGetOverride(string key, out string raw)
        {
            raw = null;
            return _layer != null && _layer.TryGetOverride(key, out raw) && !string.IsNullOrEmpty(raw);
        }

        public static bool TryGetLocal(string key, out string raw)
        {
            raw = null;
            return _layer != null && _layer.TryGetLocal(key, out raw) && !string.IsNullOrEmpty(raw);
        }
    }

    /// <summary>Non-generic view of a remote value (used by the Inspector and debug tools).</summary>
    public abstract class RemoteValueBase
    {
        public string Key { get; }
        public string Tip { get; }

        protected RemoteValueBase(string key, string tip)
        {
            Key = key;
            Tip = tip;
            Remote.Register(this);
        }

        public abstract Type ValueType { get; }
        public abstract RemoteSource Source { get; }
        public abstract string ValueString { get; }
        public abstract string FallbackString { get; }
        public abstract bool IsValid(string raw);

        /// <summary>Optional list of allowed values (the Inspector shows a dropdown). Null = free input.</summary>
        public virtual string[] Options => null;
    }

    /// <summary>
    /// A typed remote value. Resolved once per <see cref="Remote.Generation"/>, so reading <see cref="Value"/>
    /// in hot paths is a field read (plus the fallback delegate when nothing overrides it).
    /// </summary>
    public abstract class RemoteValue<T> : RemoteValueBase
    {
        private readonly Func<T> _fallback;
        private int _generation = -1;
        private RemoteSource _source = RemoteSource.Fallback;
        private T _value;

        protected RemoteValue(string key, Func<T> fallback, string tip) : base(key, tip) => _fallback = fallback;

        public T Value
        {
            get
            {
                Resolve();
                return _source == RemoteSource.Fallback ? Fallback : _value;
            }
        }

        public T Fallback => _fallback != null ? _fallback() : default;

        public override Type ValueType => typeof(T);

        public override RemoteSource Source
        {
            get
            {
                Resolve();
                return _source;
            }
        }

        public override string ValueString => Format(Value);
        public override string FallbackString => Format(Fallback);
        public override bool IsValid(string raw) => raw != null && TryParse(raw.Trim(), out _);

        private void Resolve()
        {
            _ = Remote.IsReady; // bumps Generation when the server becomes ready
            if (_generation == Remote.Generation) return;
            _generation = Remote.Generation;

            if (Try(Remote.TryGetOverride(Key, out var raw), raw)) _source = RemoteSource.Override;
            else if (Try(Remote.TryGetServer(Key, out raw), raw)) _source = RemoteSource.Server;
            else if (Try(Remote.TryGetLocal(Key, out raw), raw)) _source = RemoteSource.Local;
            else _source = RemoteSource.Fallback;
        }

        private bool Try(bool found, string raw) => found && TryParse(raw.Trim(), out _value);

        protected abstract bool TryParse(string raw, out T value);
        protected virtual string Format(T value) => value?.ToString() ?? string.Empty;

        public static implicit operator T(RemoteValue<T> v) => v.Value;
        public override string ToString() => $"{Key}={ValueString} ({Source})";
    }

    public sealed class RemoteInt : RemoteValue<int>
    {
        public RemoteInt(string key, Func<int> fallback, string tip = null) : base(key, fallback, tip) { }
        protected override bool TryParse(string raw, out int v) =>
            int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
        protected override string Format(int v) => v.ToString(CultureInfo.InvariantCulture);
    }

    public sealed class RemoteFloat : RemoteValue<float>
    {
        public RemoteFloat(string key, Func<float> fallback, string tip = null) : base(key, fallback, tip) { }
        protected override bool TryParse(string raw, out float v) =>
            float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        protected override string Format(float v) => v.ToString(CultureInfo.InvariantCulture);
    }

    public sealed class RemoteBool : RemoteValue<bool>
    {
        public RemoteBool(string key, Func<bool> fallback, string tip = null) : base(key, fallback, tip) { }
        protected override bool TryParse(string raw, out bool v)
        {
            switch (raw.ToLowerInvariant())
            {
                case "1": case "true": case "yes": case "on": v = true; return true;
                case "0": case "false": case "no": case "off": v = false; return true;
                default: v = false; return false;
            }
        }
        protected override string Format(bool v) => v ? "true" : "false";
    }

    public sealed class RemoteString : RemoteValue<string>
    {
        private readonly Func<string[]> _options;

        public RemoteString(string key, Func<string> fallback, string tip = null, Func<string[]> options = null)
            : base(key, fallback, tip) => _options = options;

        public override string[] Options => _options?.Invoke();
        protected override bool TryParse(string raw, out string v) { v = raw; return true; }
    }
}
