using System.Collections.Generic;
using UnityEngine;

namespace Sperush
{
    public static class EventBus<T> where T : IEvent
    {
        static readonly HashSet<IEventBinding<T>> bindings = new HashSet<IEventBinding<T>>();

        public static void Register(EventBinding<T> binding) => bindings.Add(binding);
        public static void Deregister(EventBinding<T> binding) => bindings.Remove(binding);

        public static void Raise(T @event)
        {
            var snapshot = new HashSet<IEventBinding<T>>(bindings);

            foreach (var binding in snapshot)
            {
                if (bindings.Contains(binding))
                {
                    try
                    {
                        binding.OnEvent.Invoke(@event);
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogError($"Error in event handler for {typeof(T).Name}: {ex.Message}\n{ex.StackTrace}");
                    }

                    try
                    {
                        binding.OnEventNoArgs.Invoke();
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogError($"Error in no-args event handler for {typeof(T).Name}: {ex.Message}\n{ex.StackTrace}");
                    }
                }
            }
        }

        static void Clear()
        {
            Debug.Log($"Clearing {typeof(T).Name} bindings");
            bindings.Clear();
        }
    }
}