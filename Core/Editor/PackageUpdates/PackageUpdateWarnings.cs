using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace RiseOn.Core.Editor {
    /// <summary>Tells the developer which RiseOn packages are behind: a window once each time the Editor opens, and a log warning in every build.</summary>
    [InitializeOnLoad] internal static class PackageUpdateWarnings {
        // Lasts until the Editor quits, so a compile or Play Mode does not ask again.
        private const string ToldKey = "RiseOn.PackageUpdates.Told";

        internal static bool Told => SessionState.GetBool(ToldKey, false);

        static PackageUpdateWarnings() {
            if (Application.isBatchMode || Told) return;

            EditorApplication.delayCall += Check;
        }

        private static void Check() {
            // Play Mode started before the answer came: the next load asks.
            if (!PackageUpdateSettings.instance.Warn || EditorApplication.isPlayingOrWillChangePlaymode) return;

            PackageUpdates.ReadNewest(newest => {
                // No answer from the registry, such as offline. The next load, after a compile, asks again.
                if (newest.Count == 0) return;

                SessionState.SetBool(ToldKey, true);
                var updates = Current(newest);
                if (updates.Count > 0) PackageUpdateWindow.Open(updates);
            });
        }

        internal static List<PackageUpdate> Current(IReadOnlyList<RootCatalogAvailablePackage> newest) => PackageUpdates.Find(RootCatalogInstalledReader.Read(), newest)
            .Where(update => !PackageUpdateSettings.instance.IsSkipped(update.Package, update.Latest)).ToList();

        internal static string Message(IReadOnlyList<PackageUpdate> updates) =>
            "RiseOn: " + (updates.Count == 1 ? "1 package has" : updates.Count + " packages have") + " a newer version: "
            + string.Join(", ", updates.Select(update => $"{update.Package} {update.Installed} -> {update.Latest}{(update.IsMajor ? " (major)" : "")}"))
            + ". Update, skip or turn this off in Project Settings > RiseOn.";
    }

    internal sealed class PackageUpdateBuildWarning : BuildPlayerProcessor {
        // Before the long steps, such as an Addressables build, so the warning is there from the start.
        public override int callbackOrder => int.MinValue;

        public override void PrepareForBuild(BuildPlayerContext context) {
            if (!PackageUpdateSettings.instance.Warn) return;

            var updates = PackageUpdateWarnings.Current(PackageUpdates.ReadNewest());
            if (updates.Count > 0) Debug.LogWarning(PackageUpdateWarnings.Message(updates));
        }
    }
}