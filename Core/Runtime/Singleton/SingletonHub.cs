using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using Object = UnityEngine.Object;

namespace RiseOn.Utility {
    internal static class SingletonHub {
        public enum RegisterResult {
            Registered
          , AlreadyRegistered
          , Duplicate
        }

        private static readonly Dictionary<Type, Func<Singleton, bool>> matches = new();

        private static readonly Dictionary<Type, Singleton>   insDict  = new();
        private static readonly Dictionary<Singleton, Type[]> typeDict = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() {
            insDict.Clear();
            typeDict.Clear();
        }

        internal static void AddType<T>() where T : class, ISingleton<T> {
            matches.TryAdd(typeof(T), Match);

            static bool Match(Singleton ins) {
                if (ins is not ISingleton<T>) return false;
                if (ins is T) return true;
                throw new InvalidOperationException($"singleton '{ins.name}' implements ISingleton<{typeof(T).FullName}> but is not assignable to {typeof(T).FullName}.");
            }
        }

        private static bool TryGetCachedIns<T>(out T result) where T : class, ISingleton<T> {
            result = null;

            if (!insDict.TryGetValue(typeof(T), out var cachedIns)) {
                return false;
            }

            if (cachedIns == null) {
                Unregister(cachedIns);
                return false;
            }

            result = (T)(object)cachedIns;

            return true;
        }

        public static T Ins<T>() where T : class, ISingleton<T> {
            if (TryGetCachedIns<T>(out var cachedIns)) return cachedIns;

            foreach (var ins in Object.FindObjectsByType<Singleton>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                if (ins is not T) continue;
                ins.Awake();
                if (TryGetCachedIns<T>(out var newIns)) return newIns;
            }

            return null;
        }

        public static bool HasIns<T>() where T : class, ISingleton<T> {
            return TryGetCachedIns(out T _);
        }

        public static bool ExistIns<T>() where T : class, ISingleton<T> {
            return Ins<T>() != null;
        }

        public static RegisterResult Register(Singleton ins) {
            if (typeDict.ContainsKey(ins)) return RegisterResult.AlreadyRegistered;

            var insTypes = ListPool<Type>.Get();
            try {
                foreach (var pair in matches) {
                    if (!pair.Value(ins)) continue;
                    var insType = pair.Key;

                    if (insDict.TryGetValue(insType, out var oldIns)) {
                        if (oldIns != null) return RegisterResult.Duplicate;

                        Unregister(oldIns);
                    }

                    insTypes.Add(insType);
                }

                if (insTypes.Count is 0) {
                    throw new InvalidOperationException($"No generated singleton keys match singleton '{ins.name}'. Check the Utility source generator diagnostics in this assembly.");
                }

                typeDict.Add(ins, insTypes.ToArray());
                foreach (var type in insTypes) insDict.Add(type, ins);

                return RegisterResult.Registered;
            } finally {
                ListPool<Type>.Release(insTypes);
            }
        }

        public static void Unregister(Singleton ins) {
            if (!typeDict.Remove(ins, out var types)) return;
            foreach (var type in types) insDict.Remove(type);
        }
    }
}