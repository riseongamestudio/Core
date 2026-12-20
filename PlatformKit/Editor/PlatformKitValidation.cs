using System;
using UnityEngine;

namespace RiseOn.Core.PlatformKit.Editor {
    internal static class PlatformKitValidation {
        internal const string DefaultsMessage = "Create project settings to customize PlatformKit. Defaults work without an asset.";
        internal const string PrefabMessage = "Choose a prefab with a UIDocument.";
        internal const string SortingMessage = "PlatformKit sorting order must be between 30000 and 32767.";
        internal static bool InvalidPrefab(GameObject prefab) => prefab != null && prefab.GetComponent<UnityEngine.UIElements.UIDocument>() == null;
        internal static void RequireValid(PlatformKitSettingsAsset asset) {
            if (asset == null) throw new InvalidOperationException("Create PlatformKit settings first.");
            if (InvalidPrefab(asset.CustomizationPrefab)) throw new InvalidOperationException(PrefabMessage);
            if (asset.SortingOrder < 30000 || asset.SortingOrder > 32767) throw new InvalidOperationException(SortingMessage);
        }
    }
}