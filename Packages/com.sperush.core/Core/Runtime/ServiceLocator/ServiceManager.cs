using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sperush {
    public class ServiceManager {
        readonly Dictionary<Type, object> services = new Dictionary<Type, object>();
        public IEnumerable<object> RegisteredServices => services.Values;
        
        public bool TryGet<T>(out T service) where T : class {
            Type type = typeof(T);
            if (services.TryGetValue(type, out object obj))
            {
                if (obj is UnityEngine.Object unityObj && unityObj == null)
                {
                    services.Remove(type);
                    service = null;
                    return false;
                }

                service = obj as T;
                return service != null;
            }

            service = null;
            return false;
        }

        public T Get<T>() where T : class {
            Type type = typeof(T);
            if (services.TryGetValue(type, out object obj)) {
                return obj as T;
            }
            
            throw new ArgumentException($"ServiceManager.Get: Service of type {type.FullName} not registered");
        }

        public ServiceManager Register<T>(T service) {
            Type type = typeof(T);

            if (services.TryGetValue(type, out object existing) && !ReferenceEquals(existing, service))
            {
                if (existing is UnityEngine.Object existingUnity && existingUnity != null)
                {
                    Debug.LogWarning(
                        $"ServiceManager.Register: Replacing existing {type.FullName} ({existingUnity.name}) with {((service as UnityEngine.Object)?.name ?? service?.GetType().Name)}.");
                }
            }

            services[type] = service;
            return this;
        }

        public ServiceManager Register(Type type, object service) {
            if (!type.IsInstanceOfType(service)) {
                throw new ArgumentException("Type of service does not match type of service interface", nameof(service));
            }

            if (services.TryGetValue(type, out object existing) && !ReferenceEquals(existing, service))
            {
                if (existing is UnityEngine.Object existingUnity && existingUnity != null)
                {
                    Debug.LogWarning(
                        $"ServiceManager.Register: Replacing existing {type.FullName} ({existingUnity.name}) with {((service as UnityEngine.Object)?.name ?? service?.GetType().Name)}.");
                }
            }

            services[type] = service;
            return this;
        }
    }
}