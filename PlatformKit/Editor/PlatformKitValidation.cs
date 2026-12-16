using UnityEngine;

namespace RiseOn.Core.PlatformKit.Editor {
    internal static class PlatformKitValidation {
        internal const string DefaultsMessage = "Create project settings to customize PlatformKit. Defaults work without an asset.";
        internal const string PrefabMessage = "Choose a prefab with a UIDocument.";
        internal static bool InvalidPrefab(GameObject prefab) => prefab != null && prefab.GetComponent<UnityEngine.UIElements.UIDocument>() == null;
    }
}