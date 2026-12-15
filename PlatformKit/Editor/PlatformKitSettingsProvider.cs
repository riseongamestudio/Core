using System.IO;
using RiseOn.Utility.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.PlatformKit.Editor
{
    internal static class PlatformKitSettingsProvider
    {
        internal const string AssetPath = "Assets/RiseOn/PlatformKit/Resources/PlatformKitSettings.asset";

        [SettingsProvider]
        static SettingsProvider Create()
        {
            var tree = new SettingsTree();
            PlatformKitSettingsAsset asset = null;
            return new SettingsProvider("Project/RiseOn/PlatformKit", SettingsScope.Project)
            {
                label = "PlatformKit",
                activateHandler = (_, _) => asset = LoadAsset(),
                guiHandler = _ =>
                {
                    using var page = SettingsPage.Begin();
                    if (asset == null)
                    {
                        EditorGUILayout.HelpBox("Create project settings to customize PlatformKit. Defaults work without an asset.", MessageType.Info);
                        if (GUILayout.Button("Create settings asset")) asset = CreateAsset();
                        return;
                    }
                    var prefab = asset.CustomizationPrefab;
                    if (prefab != null && prefab.GetComponent<UnityEngine.UIElements.UIDocument>() == null)
                        EditorGUILayout.HelpBox("Choose a prefab with a UIDocument.", MessageType.Error);
                    tree.Draw(asset);
                    PlatformKitSettings.Reload();
                    if (GUILayout.Button("Open component preview")) PlatformKitPreviewWindow.Open();
                },
                deactivateHandler = tree.Dispose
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
            PlatformKitSettings.Reload();
            return asset;
        }
    }
}