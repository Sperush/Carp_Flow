using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Sperush
{
    static class InterfaceInheritorFinder
    {
        private static readonly Dictionary<Type, List<Type>> _typeCache = new Dictionary<Type, List<Type>>();

        internal static List<Type> FindAllInheritorsOf<T>() where T : class
        {
            var interfaceType = typeof(T);
            
            if (_typeCache.TryGetValue(interfaceType, out var cachedTypes))
            {
                return new List<Type>(cachedTypes);
            }

            var inheritors = new List<Type>();
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();

            foreach (var assembly in assemblies)
            {
                ProcessAssembly(assembly, interfaceType, inheritors);
            }

            _typeCache[interfaceType] = new List<Type>(inheritors);
            return inheritors;
        }

        private static void ProcessAssembly(Assembly assembly, Type interfaceType, List<Type> inheritors)
        {
            try
            {
                var types = assembly.GetTypes();
                foreach (var type in types)
                {
                    if (IsValidInheritor(type, interfaceType))
                    {
                        inheritors.Add(type);
                    }
                }
            }
            catch (ReflectionTypeLoadException ex)
            {
                Debug.LogWarning($"Could not load types from assembly {assembly.FullName}: {ex.Message}");
            }
        }

        private static bool IsValidInheritor(Type type, Type interfaceType)
        {
            return interfaceType.IsAssignableFrom(type) &&
                   type != interfaceType &&
                   !type.IsAbstract &&
                   !type.IsInterface;
        }

        internal static List<T> CreateInstancesOfAllInheritors<T>() where T : class
        {
            var inheritorTypes = FindAllInheritorsOf<T>();
            var instances = new List<T>(inheritorTypes.Count);

            foreach (var type in inheritorTypes)
            {
                var instance = CreateInstance<T>(type);
                if (instance != null)
                {
                    instances.Add(instance);
                }
            }

            return instances;
        }

        private static T CreateInstance<T>(Type type) where T : class
        {
            try
            {
                if (type.GetConstructor(Type.EmptyTypes) == null)
                {
                    return null;
                }

                return (T)Activator.CreateInstance(type);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not create instance of {type.Name}: {e.Message}");
                return null;
            }
        }

        internal static void ClearCache()
        {
            _typeCache.Clear();
        }
    }
}