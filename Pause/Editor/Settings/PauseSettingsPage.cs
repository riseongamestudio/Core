using System;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Pause.Editor {
    internal static class PauseSettingsPage {
        private static IDisposable gameplayPreview;
        private static IDisposable audioPreview;

        static PauseSettingsPage() {
            EditorApplication.playModeStateChanged += state => {
                if (state is PlayModeStateChange.ExitingPlayMode) Release();
            };
            AssemblyReloadEvents.beforeAssemblyReload += Release;
        }

        [SettingsProvider]
        private static SettingsProvider Create() {
            return new SettingsProvider("Project/RiseOn/Pause", SettingsScope.Project) {
                label = "Pause",
                guiHandler = _ => Draw(),
                deactivateHandler = Release
            };
        }

        internal static void Draw() {
            using var page = SettingsPage.Begin();
            string error = HandlerValidation.Error();
            if (error.Length > 0) {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                if (GUILayout.Button("Show errors in Console")) {
                    Debug.LogError(error);
                    EditorApplication.ExecuteMenuItem("Window/General/Console");
                }
            }
            EditorGUILayout.HelpBox("Keep each pause handle until its owner finishes. Gameplay and audio requests are independent.", MessageType.Info);

            DrawSeam("Gameplay", HandlerType<IGameplayPauseHandler>(),
                "Default: saves Time.timeScale, sets it to 0, then restores it.",
                IGameplayPauseHandler.IsPaused, ref gameplayPreview, IGameplayPauseHandler.EditorPause);
            DrawSeam("Audio", HandlerType<IAudioPauseHandler>(),
                "Default: saves AudioListener.pause, sets it to true, then restores it.",
                IAudioPauseHandler.IsPaused, ref audioPreview, IAudioPauseHandler.EditorPause);
            if (!EditorApplication.isPlaying) {
                Release();
                EditorGUILayout.HelpBox("Enter Play mode to preview pause requests. No settings asset is needed.", MessageType.None);
            }

            static Type HandlerType<T>() {
                var types = TypeCache.GetTypesDerivedFrom<T>();
                return types.Count == 1 ? types[0] : null;
            }

            static void DrawSeam(string title, Type handler, string description, bool paused, ref IDisposable preview, Func<IDisposable> acquire) {
                using var section = new Section(title, "Generated handler and independent pause lifetime.");
                if (handler != null) ScriptUtils.Field(new GUIContent("Custom"), handler);
                else EditorGUILayout.LabelField("Handler", "Default");
                EditorGUILayout.LabelField(description, EditorStyles.wordWrappedLabel);
                if (!EditorApplication.isPlaying) return;
                EditorGUILayout.LabelField(paused ? "Paused by live requests" : "No live requests");
                if (GUILayout.Button(preview == null ? "Pause " + title.ToLowerInvariant() : "Release preview")) {
                    if (preview == null) preview = acquire();
                    else { preview.Dispose(); preview = null; }
                }
            }
        }

        private static void Release() {
            try { gameplayPreview?.Dispose(); }
            finally {
                gameplayPreview = null;
                try { audioPreview?.Dispose(); }
                finally { audioPreview = null; }
            }
        }
    }
}
