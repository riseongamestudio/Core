using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RiseOn.Utility.Pause.Editor {
    [InitializeOnLoad]
    internal sealed class HandlerValidation : IPreprocessBuildWithReport {
        static HandlerValidation() {
            AssemblyReloadEvents.beforeAssemblyReload += PauseSession.Reset;
            EditorApplication.playModeStateChanged += state => {
                if (state is PlayModeStateChange.ExitingEditMode) {
                    string error = Error();
                    if (error.Length is 0) return;
                    EditorApplication.isPlaying = false;
                    Debug.LogError(error);
                }
                if (state is PlayModeStateChange.ExitingPlayMode) PauseSession.Reset();
            };
        }

        [DidReloadScripts(int.MinValue)]
        private static void SealAfterReload() {
            if (!EditorApplication.isPlaying) return;
            IGameplayPauseHandler.SealRegistration();
            IAudioPauseHandler.SealRegistration();
        }

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) {
            string error = Error();
            if (error.Length > 0) throw new BuildFailedException(error);
        }

        internal static string Error() {
            return string.Join("\n", Validate(TypeCache.GetTypesDerivedFrom<IGameplayPauseHandler>(), nameof(IGameplayPauseHandler))
                .Concat(Validate(TypeCache.GetTypesDerivedFrom<IAudioPauseHandler>(), nameof(IAudioPauseHandler))));
        }

        internal static IEnumerable<string> Validate(IEnumerable<Type> candidates, string seam) {
            var types = candidates.OrderBy(type => type.AssemblyQualifiedName, StringComparer.Ordinal).ToArray();
            foreach (var type in types) {
                bool constructor = type.GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                    .Any(each => each.GetParameters().Length is 0 && (each.IsPublic || each.IsAssembly || each.IsFamilyOrAssembly));
                if (!type.IsClass || type.IsAbstract || type.IsGenericType || type.IsNested || !constructor) {
                    yield return "PAUSE001: " + type.FullName + " must be a concrete, non-generic, top-level class with a public or internal parameterless constructor for " + seam + ".";
                }
            }
            if (types.Length > 1) yield return "PAUSE002: Keep one implementation of " + seam + ": " + string.Join(", ", types.Select(type => type.FullName + " (" + type.Assembly.GetName().Name + ")"));
        }

        internal static string HandlerName<T>() {
            var types = TypeCache.GetTypesDerivedFrom<T>();
            return types.Count is 0 ? "Default" : string.Join(", ", types.Select(type => type.FullName));
        }

        internal static Type HandlerType<T>() => SingleHandler(TypeCache.GetTypesDerivedFrom<T>());

        internal static Type SingleHandler(IEnumerable<Type> candidates) {
            var types = candidates.Take(2).ToArray();
            return types.Length is 1 ? types[0] : null;
        }
    }
}