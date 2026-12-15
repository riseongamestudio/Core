using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.Editor {
    public static class Revision {
        static readonly Dictionary<string, Func<string>> contexts = new(StringComparer.Ordinal);
        public static void RegisterContext(string id, Func<string> snapshot) { contexts[id] = snapshot; }
        public static string Current() {
            var root = Directory.GetParent(Application.dataPath).FullName;
            var dependencies = ImportedDependencies(root);
            // Unity tracks import dependencies, including source and packages resolved outside the project.
            // Include unsaved authoring too: a UI edit must invalidate a CLI preview before it reaches disk.
            var dirty = Resources.FindObjectsOfTypeAll<ScriptableObject>().Where(asset => EditorUtility.IsPersistent(asset) && EditorUtility.IsDirty(asset))
                .OrderBy(AssetDatabase.GetAssetPath, StringComparer.Ordinal).Select(asset => AssetDatabase.GetAssetPath(asset) + ":" + EditorJsonUtility.ToJson(asset));
            return UtilityActions.HashText(Files(root, new[] { "Assets", "Packages", "ProjectSettings", "Docs/AI", ".claude/skills/riseon-setup", ".agents/skills/riseon-setup" }, new[] { "CLAUDE.md", "AGENTS.md", "Packages/manifest.json", "Packages/packages-lock.json" })
                + "\n" + EditorUserBuildSettings.activeBuildTarget + "\n" + dependencies + "\n" + string.Join("\n", dirty) + "\n" + string.Join("\n", contexts.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + ":" + pair.Value())));
        }

        static readonly ImportedDependencySnapshot imported = new();
        static string DependencyStamp(string root) => root + "\n" + EditorUserBuildSettings.activeBuildTarget + "\n"
            + AssetDatabase.GlobalArtifactDependencyVersion + "\n" + AssetDatabase.GlobalArtifactProcessedVersion;
        static string ImportedDependencies(string root) {
            for (int attempt = 0; attempt < 3; attempt++) {
                var before = DependencyStamp(root);
                var paths = AssetDatabase.GetAllAssetPaths().Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal))
                    .OrderBy(path => path, StringComparer.Ordinal).ToArray();
                var value = imported.Get(before, paths, path => path + ":" + AssetDatabase.GetAssetDependencyHash(path));
                if (before == DependencyStamp(root)) return value;
                // Never publish a revision assembled across two import generations.
                imported.Clear();
            }
            throw new InvalidOperationException("Imported dependencies changed while collecting the revision; retry after import completes.");
        }

        public static string Files(string root, string[] directories, string[] extra = null) {
            var paths = directories.Select(name => Path.Combine(root, name)).Where(Directory.Exists).SelectMany(dir => Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                .Concat((extra ?? Array.Empty<string>()).Select(name => Path.Combine(root, name)).Where(File.Exists)).Distinct(StringComparer.Ordinal).OrderBy(path => path, StringComparer.Ordinal);
            using var hash = new RevisionContentHash();
            var buffer = new byte[65536];
            foreach (var path in paths) {
                // Length-delimited records distinguish renames, additions, and different file boundaries.
                var label = Encoding.UTF8.GetBytes(path.Substring(root.Length).Replace('\\', '/'));
                hash.AppendData(BitConverter.GetBytes(label.Length)); hash.AppendData(label);
                using var stream = File.OpenRead(path);
                hash.AppendData(BitConverter.GetBytes(stream.Length));
                int count; while ((count = stream.Read(buffer, 0, buffer.Length)) > 0) hash.AppendData(buffer, 0, count);
            }
            return BitConverter.ToString(hash.Finish()).Replace("-", "").ToLowerInvariant();
        }
    }
}