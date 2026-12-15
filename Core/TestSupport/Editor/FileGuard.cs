using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

namespace RiseOn.Utility.TestSupport {
    /// <summary>Restores project file and meta bytes and removes only the empty asset folders created by this scope.</summary>
    public sealed class FileGuard : IDisposable {
        private readonly Dictionary<string, byte[]> originals = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> folders = new();
        private readonly HashSet<string> files = new(StringComparer.OrdinalIgnoreCase);
        private bool disposed;

        /// <summary>Guards files below Assets; creates their missing folders through the AssetDatabase.</summary>
        public FileGuard(params string[] paths) {
            if (paths == null) throw new ArgumentNullException(nameof(paths));
            var assets = Path.GetFullPath("Assets") + Path.DirectorySeparatorChar;
            var normalized = paths.Select(path => Path.GetFullPath(path ?? throw new ArgumentNullException(nameof(paths)))).ToArray();
            if (normalized.Any(path => !path.StartsWith(assets, StringComparison.OrdinalIgnoreCase))) throw new ArgumentException("Guarded files must be below Assets.", nameof(paths));
            try {
                foreach (var fullPath in normalized) {
                    var path = "Assets/" + fullPath.Substring(assets.Length).Replace('\\', '/');
                    files.Add(path);
                    Save(path, originals); Save(path + ".meta", originals);
                    var missing = new Stack<string>();
                    for (var folder = GetParent(path); !AssetDatabase.IsValidFolder(folder); folder = GetParent(folder)) missing.Push(folder);
                    foreach (var folder in missing) {
                        if (Directory.Exists(folder)) throw new IOException("AssetDatabase does not know this existing folder: " + folder);
                        if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(GetParent(folder), Path.GetFileName(folder)))) throw new IOException("Could not create asset folder: " + folder);
                        folders.Add(folder);
                    }
                }
            } catch (Exception error) {
                try { Dispose(); }
                catch (Exception cleanup) { throw new AggregateException("File guard setup and cleanup failed.", error, cleanup); }
                throw;
            }

            static void Save(string path, Dictionary<string, byte[]> originals) {
                if (!originals.ContainsKey(path)) originals.Add(path, File.Exists(path) ? File.ReadAllBytes(path) : null);
            }
            static string GetParent(string path) {
                return Path.GetDirectoryName(path).Replace('\\', '/');
            }
        }

        /// <summary>Restores exact original bytes, including a missing file or meta; reports cleanup failures.</summary>
        public void Dispose() {
            if (disposed) return;
            var errors = new List<Exception>();
            foreach (var file in originals) {
                try {
                    if (file.Value == null) {
                        if (!files.Contains(file.Key) || !AssetDatabase.DeleteAsset(file.Key)) File.Delete(file.Key);
                    } else if (!File.Exists(file.Key) || !File.ReadAllBytes(file.Key).SequenceEqual(file.Value)) File.WriteAllBytes(file.Key, file.Value);
                }
                catch (Exception error) { errors.Add(new IOException("Could not restore " + file.Key, error)); }
            }
            foreach (var folder in folders.AsEnumerable().Reverse()) {
                try {
                    if (!Directory.Exists(folder)) continue;
                    if (Directory.EnumerateFileSystemEntries(folder).Any()) throw new IOException("Guarded folder still contains unguarded files: " + folder);
                    if (!AssetDatabase.DeleteAsset(folder)) throw new IOException("Could not remove guarded folder: " + folder);
                } catch (Exception error) { errors.Add(error); }
            }
            disposed = true;
            if (errors.Count > 0) throw new AggregateException("File guard cleanup failed.", errors);
        }
    }
}