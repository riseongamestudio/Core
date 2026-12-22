using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Editor {
    /// <summary>
    /// Finds, makes and moves a pack's settings asset, which the game loads from Resources by its name.<br/>
    /// A new asset goes to Assets/RiseOn/Resources; one found elsewhere is the project's still, under any folder, so a page can report it and offer <see cref="MoveToResources{T}"/>.
    /// </summary>
    /// <example><code>
    /// var settings = SettingsAssetUtility.LoadOrCreate&lt;MySettings&gt;(MySettings.ResourceName);
    /// if (SettingsAssetUtility.OutsideResources&lt;MySettings&gt;(MySettings.ResourceName) is { } path) Report($"{path} is outside a Resources folder");
    /// </code></example>
    public static class SettingsAssetUtility {
        /// <summary>Where a new settings asset goes.</summary>
        public static string DefaultPath(string resourceName) {
            ValidateName(resourceName);
            return "Assets/RiseOn/Resources/" + resourceName + ".asset";
        }

        /// <summary>The path of the project's <typeparamref name="T"/> named <paramref name="resourceName"/>, in any folder; null when there is none.</summary>
        public static string FindPath<T>(string resourceName) where T : ScriptableObject {
            ValidateName(resourceName);
            return AssetFindUtility.Paths("t:" + typeof(T).Name).FirstOrDefault(path => Path.GetFileNameWithoutExtension(path) == resourceName);
        }

        /// <summary>What an action's preview lists when it writes this settings asset: an update of the project's asset, or its creation.</summary>
        public static FileChange PlannedChange<T>(string resourceName) where T : ScriptableObject {
            var path = FindPath<T>(resourceName);
            return path == null
                ? new FileChange(DefaultPath(resourceName), "", "", "create")
                : new FileChange(path, CoreActions.Hash(path), "", "update");
        }

        private static void ValidateName(string resourceName) {
            if (string.IsNullOrWhiteSpace(resourceName) || resourceName is "." or ".." || resourceName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || resourceName.Contains('/') || resourceName.Contains('\\')) throw new ArgumentException("Use an asset name without a folder.", nameof(resourceName));
        }

        /// <summary>The project's asset; null when there is none.</summary>
        public static T Find<T>(string resourceName) where T : ScriptableObject {
            var path = FindPath<T>(resourceName);
            return path == null ? null : AssetDatabase.LoadAssetAtPath<T>(path);
        }

        /// <summary>The project's asset, made at <see cref="DefaultPath"/> when there is none.</summary>
        public static T LoadOrCreate<T>(string resourceName) where T : ScriptableObject {
            var found = Find<T>(resourceName);
            if (found) return found;

            var path = DefaultPath(resourceName);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            AssetDatabase.Refresh();
            var settings = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(settings, path);
            AssetDatabase.SaveAssets();
            AssetFindUtility.Invalidate();
            return settings;
        }

        /// <summary>The asset's path when the game cannot load it, because its Resources key differs or its folder is excluded from the player; null when it can, or when there is none.</summary>
        public static string OutsideResources<T>(string resourceName) where T : ScriptableObject {
            var path = FindPath<T>(resourceName);
            if (path == null) return null;

            var parts = path.Split('/');
            if (parts.Any(part => part.Equals("Editor", StringComparison.OrdinalIgnoreCase)) || parts.Any(part => part.Equals("StreamingAssets", StringComparison.OrdinalIgnoreCase))) return path;
            var resources = path.LastIndexOf("/Resources/", StringComparison.OrdinalIgnoreCase);
            if (resources < 0) return path;

            var key = path.Substring(resources + "/Resources/".Length);
            return Path.ChangeExtension(key, null).Equals(resourceName, StringComparison.OrdinalIgnoreCase) ? null : path;
        }

        /// <summary>Moves the asset to <see cref="DefaultPath"/>, logging why when it cannot.</summary>
        public static void MoveToResources<T>(string resourceName) where T : ScriptableObject {
            var path = FindPath<T>(resourceName);
            if (path == null) return;

            Directory.CreateDirectory(Path.GetDirectoryName(DefaultPath(resourceName))!);
            AssetDatabase.Refresh();
            var error = AssetDatabase.MoveAsset(path, DefaultPath(resourceName));
            AssetFindUtility.Invalidate();
            if (!string.IsNullOrEmpty(error)) Debug.LogError($"{nameof(SettingsAssetUtility)}: {path} could not move to {DefaultPath(resourceName)} ({error})");
        }
    }
}