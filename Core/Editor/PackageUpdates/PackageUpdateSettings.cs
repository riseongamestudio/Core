using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Editor {
    /// <summary>Whether the Editor warns about old RiseOn packages, and the versions the team chose to skip. In ProjectSettings, so the whole team shares it.</summary>
    [FilePath("ProjectSettings/RiseOnPackageUpdates.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class PackageUpdateSettings : ScriptableSingleton<PackageUpdateSettings> {
        [SerializeField] private bool warn = true;

        // "com.riseon.auth@11.0.1": no warning until the registry has a version newer than this one.
        [SerializeField] private List<string> skipped = new();

        private string saved;

        internal bool Warn => warn;
        internal IReadOnlyList<string> Skipped => skipped;

        private void OnEnable() => saved = EditorJsonUtility.ToJson(this);

        internal bool IsSkipped(string package, string latest) => skipped.Any(entry => Parse(entry) is var (name, version) && name == package && RootCatalogVersionComparer.Instance.Compare(latest, version) <= 0);

        internal void SetWarn(bool value) => Change(() => warn = value);

        internal void Skip(IEnumerable<(string Package, string Version)> versions) => Change(() => {
            foreach (var (package, version) in versions) {
                Remove(package);
                skipped.Add(package + "@" + version);
            }
            skipped.Sort(StringComparer.Ordinal);
        });

        internal void Unskip(string package) => Change(() => Remove(package));

        internal void Set(bool warned, IEnumerable<string> versions) => Change(() => {
            warn = warned;
            skipped = versions.Distinct(StringComparer.Ordinal).OrderBy(entry => entry, StringComparer.Ordinal).ToList();
        });

        /// <summary>Writes the file when a value changed since the last write, such as after an undo.</summary>
        internal void SaveChanges() {
            var current = EditorJsonUtility.ToJson(this);
            if (current == saved) return;

            Save(true);
            saved = current;
        }

        internal static bool IsValid(string entry) => entry != null && entry.StartsWith("com.riseon.", StringComparison.Ordinal) && RootCatalogVersionComparer.IsValid(Parse(entry).Version);

        private void Remove(string package) => skipped.RemoveAll(entry => Parse(entry).Name == package);

        private void Change(Action change) {
            Undo.RecordObject(this, "Change package update warnings");
            change();
            SaveChanges();
        }

        private static (string Name, string Version) Parse(string entry) {
            var split = entry.IndexOf('@');
            return split < 0 ? (entry, "") : (entry[..split], entry[(split + 1)..]);
        }
    }
}