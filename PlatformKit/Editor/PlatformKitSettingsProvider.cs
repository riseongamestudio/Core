using System.IO;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.PlatformKit.Editor
{
    internal static class PlatformKitSettingsProvider
    {
        internal const string AssetPath = "Assets/RiseOn/PlatformKit/Resources/PlatformKitSettings.asset";

        [MenuItem("RiseOn/PlatformKit", priority = 1000)]
        private static void OpenSettings() { SettingsService.OpenProjectSettings("Project/RiseOn/PlatformKit"); }

        [SettingsProvider]
        static SettingsProvider Create()
        {
            var tree = new SettingsTree();
            PlatformKitSettingsAsset asset = null;
            void RefreshSettings()
            {
                asset = LoadAsset();
                PlatformKitSettings.InvalidateResources();
            }
            return new SettingsProvider("Project/RiseOn/PlatformKit", SettingsScope.Project)
            {
                label = "PlatformKit",
                activateHandler = (_, _) =>
                {
                    RefreshSettings();
                    Undo.undoRedoPerformed -= RefreshSettings;
                    Undo.undoRedoPerformed += RefreshSettings;
                    EditorApplication.projectChanged -= RefreshSettings;
                    EditorApplication.projectChanged += RefreshSettings;
                },
                guiHandler = _ =>
                {
                    using var page = SettingsPage.Begin();
                    if (asset == null)
                    {
                        EditorGUILayout.HelpBox(PlatformKitValidation.DefaultsMessage, MessageType.Info);
                        if (GUILayout.Button("Create settings asset")) asset = CreateAsset();
                        return;
                    }
                    var prefab = asset.CustomizationPrefab;
                    if (PlatformKitValidation.InvalidPrefab(prefab))
                        EditorGUILayout.HelpBox(PlatformKitValidation.PrefabMessage, MessageType.Error);
                    using (var change = new EditorGUI.ChangeCheckScope())
                    {
                        tree.Draw(asset);
                        if (change.changed) PlatformKitSettings.InvalidateResources();
                    }
                    if (GUILayout.Button("Open component preview")) PlatformKitPreviewWindow.Open();
                },
                deactivateHandler = () =>
                {
                    Undo.undoRedoPerformed -= RefreshSettings;
                    EditorApplication.projectChanged -= RefreshSettings;
                    tree.Dispose();
                    asset = null;
                }
            };
        }

        internal static PlatformKitSettingsAsset LoadAsset()
        {
            return AssetDatabase.LoadAssetAtPath<PlatformKitSettingsAsset>(AssetPath);
        }

        internal static PlatformKitSettingsAsset CreateAsset()
        {
            var asset = LoadAsset();
            if (asset != null) return asset;
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            AssetDatabase.Refresh();
            asset = ScriptableObject.CreateInstance<PlatformKitSettingsAsset>();
            AssetDatabase.CreateAsset(asset, AssetPath);
            DeferredSave.Request(asset);
            PlatformKitSettings.InvalidateResources();
            return asset;
        }
    }
}