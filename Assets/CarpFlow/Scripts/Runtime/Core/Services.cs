using System;
using System.Collections.Generic;

namespace CarpFlow.Core
{
    /// <summary>Minimal service locator. Services register once at boot and are resolved by interface/type.</summary>
    public static class Services
    {
        private static readonly Dictionary<Type, object> Map = new();

        public static void Register<T>(T service) where T : class
        {
            if (service == null) return;
            Map[typeof(T)] = service;
            var concreteType = service.GetType();
            Map[concreteType] = service;
            for (var t = concreteType.BaseType; t != null && t != typeof(object); t = t.BaseType)
            {
                Map[t] = service;
            }
            foreach (var iface in concreteType.GetInterfaces())
            {
                Map[iface] = service;
            }
        }

        public static void Unregister<T>() where T : class => Map.Remove(typeof(T));

        public static T Get<T>() where T : class => Map.TryGetValue(typeof(T), out var s) ? (T)s : null;

        public static bool TryGet<T>(out T service) where T : class
        {
            service = Get<T>();
            return service != null;
        }
    }

    /// <summary>Type-safe static event bus. Use structs as event payloads (see GameEvents.cs).</summary>
    public static class EventBus<T> where T : struct
    {
        private static event Action<T> Handlers;

        public static void Subscribe(Action<T> handler) => Handlers += handler;
        public static void Unsubscribe(Action<T> handler) => Handlers -= handler;
        public static void Raise(T evt) => Handlers?.Invoke(evt);
    }
}
