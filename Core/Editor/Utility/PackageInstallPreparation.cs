using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RiseOn.Core.Editor {
    [Serializable] internal sealed class PreparedPackageChange {
        public string requestedJson;
        public string unityVersion;
        public string[] add;
        public string[] remove;
        public string[] graph;
        public string builtInManifest;
        public string[] automatic;
    }

    /// <summary>Reads exact UPM metadata before preview. It never calls Add, Resolve or writes the manifest.</summary>
    internal static class PackageInstallPreparation {
        static readonly System.Text.RegularExpressions.Regex exactVersion = new(@"\A\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?\z");
        static string BuiltInPath => Path.Combine(EditorApplication.applicationContentsPath, "Resources", "PackageManager", "BuiltInPackages", PackageBuiltInRequirements.SpriteMask, "package.json");

        internal static async Task<PreparedPackageChange> Prepare(string requestedJson, PackageChangeInput input, bool allowSearch) {
            // The installed Editor catalog is authoritative. In 6000.3 this module is
            // absent; in 6000.7 it is a separately installable builtin. Do not infer
            // capability (or reject other Editors) from a version string.
            var manifest = File.Exists(BuiltInPath) ? File.ReadAllText(BuiltInPath) : "";
            if (input.add.Length == 0 || manifest.Length == 0)
                return new PreparedPackageChange { requestedJson = requestedJson, unityVersion = Application.unityVersion,
                    add = input.add, remove = input.remove, graph = Array.Empty<string>(), automatic = Array.Empty<string>(), builtInManifest = manifest };

            var graph = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var visited = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var request in input.add) await Visit(request);
            var module = manifest.Length == 0 ? null : JObject.Parse(manifest);
            if ((visited.ContainsKey("com.riseon.paint") || visited.ContainsKey("com.riseon.core.renderer")) &&
                ((string)module?["name"] != PackageBuiltInRequirements.SpriteMask || (string)module["type"] != "module"))
                throw new ArgumentException("The Editor Sprite Mask builtin metadata is invalid. Install was not started.");
            var installed = PackageInfo.FindForPackageName(PackageBuiltInRequirements.SpriteMask);
            var automatic = PackageBuiltInRequirements.Additional(Application.unityVersion, visited.Keys,
                input.add.Select(Identity), input.remove,
                (string)module?["name"] == PackageBuiltInRequirements.SpriteMask && (string)module["type"] == "module" ? (string)module["version"] : null,
                installed?.version);
            return new PreparedPackageChange { requestedJson = requestedJson, unityVersion = Application.unityVersion,
                add = input.add.Concat(automatic).ToArray(), remove = input.remove, automatic = automatic,
                graph = graph.Select(pair => pair.Key + "\n" + pair.Value).ToArray(), builtInManifest = manifest };

            async Task<string> Visit(string request) {
                string name, resolved, metadata;
                KeyValuePair<string, string>[] dependencies;
                if (request.StartsWith("file:", StringComparison.Ordinal)) {
                    var raw = request.Substring(5);
                    var path = Path.GetFullPath(raw);
                    metadata = File.ReadAllText(Path.Combine(path, "package.json"));
                    var parsed = JObject.Parse(metadata);
                    name = (string)parsed["name"] ?? throw new ArgumentException("Package name is missing.");
                    resolved = "file:" + path.Replace('\\', '/');
                    dependencies = (parsed["dependencies"] as JObject)?.Properties().Select(p => new KeyValuePair<string, string>(p.Name, (string)p.Value)).ToArray() ?? Array.Empty<KeyValuePair<string, string>>();
                } else {
                    name = Identity(request);
                    // Third-party graphs belong to UPM. Their transitive versions/ranges
                    // are unrelated to the RiseOn builtin requirement.
                    if (!name.StartsWith("com.riseon.", StringComparison.Ordinal)) return request;
                    var requestedVersion = request.Length > name.Length ? request.Substring(name.Length + 1) : null;
                    if (requestedVersion != null && !exactVersion.IsMatch(requestedVersion))
                        throw new ArgumentException("Dependency metadata requires exact registry versions or absolute file: references: " + request);
                    var info = PackageInfo.FindForPackageName(name);
                    if (info == null || requestedVersion == null || info.version != requestedVersion) {
                        if (!allowSearch) throw new ArgumentException("Package metadata needs asynchronous preview. Use IssueService.PreviewAsync or the CLI preview command.");
                        var search = Client.Search(request);
                        var deadline = EditorApplication.timeSinceStartup + 60;
                        while (!search.IsCompleted) {
                            if (EditorApplication.timeSinceStartup >= deadline) throw new ArgumentException("Package metadata search timed out: " + request + ". No install was started.");
                            await Task.Delay(25);
                        }
                        if (search.Status != StatusCode.Success) throw new ArgumentException("Package metadata search failed: " + request + ": " + search.Error?.message);
                        info = search.Result.FirstOrDefault(p => p.name == name && (requestedVersion == null || p.version == requestedVersion));
                        if (info == null) throw new ArgumentException("UPM did not return exact dependency metadata: " + request + ". No install was started.");
                    }
                    resolved = name + "@" + info.version;
                    dependencies = (info.dependencies ?? Array.Empty<DependencyInfo>()).Select(d => new KeyValuePair<string, string>(d.name, d.version)).ToArray();
                    // Canonical representation rather than UPM result serialization/order.
                    metadata = resolved + "\n" + string.Join("\n", dependencies.OrderBy(d => d.Key, StringComparer.Ordinal).Select(d => d.Key + "@" + d.Value));
                }
                if (!name.StartsWith("com.riseon.", StringComparison.Ordinal)) return request;
                if (visited.TryGetValue(name, out var previous)) {
                    if (previous != resolved) throw new ArgumentException("Conflicting package graph identities: " + name);
                    return resolved;
                }
                visited.Add(name, resolved);
                graph.Add(resolved, metadata);
                foreach (var dependency in dependencies.OrderBy(d => d.Key, StringComparer.Ordinal)) {
                    // Only RiseOn-owned edges can introduce the known consumers. Do not
                    // resolve or impose exact-version rules on unrelated third-party UPM graphs.
                    if (!dependency.Key.StartsWith("com.riseon.", StringComparison.Ordinal)) continue;
                    var next = dependency.Value.StartsWith("file:", StringComparison.Ordinal) ? dependency.Value : dependency.Key + "@" + dependency.Value;
                    await Visit(next);
                }
                return resolved;
            }
        }
        static string Identity(string value) {
            var split = value.IndexOf('@');
            return split < 0 ? value : value.Substring(0, split);
        }
    }
}