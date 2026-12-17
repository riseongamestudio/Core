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
    }

    /// <summary>Reads exact UPM metadata before preview. It never calls Add, Resolve or writes the manifest.</summary>
    internal static class PackageInstallPreparation {
        internal static async Task<PreparedPackageChange> Prepare(string requestedJson, PackageChangeInput input, bool allowSearch) {
            var graph = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var visited = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var request in input.add) await Visit(request);
            return new PreparedPackageChange { requestedJson = requestedJson, unityVersion = Application.unityVersion,
                add = input.add, remove = input.remove,
                graph = graph.Select(pair => pair.Key + "\n" + pair.Value).ToArray() };

            async Task<string> Visit(string request, string expectedName = null) {
                string name, resolved, metadata;
                KeyValuePair<string, string>[] dependencies;
                if (request.StartsWith("file:", StringComparison.Ordinal)) {
                    var raw = request.Substring(5);
                    if (!Path.IsPathFullyQualified(raw))
                        throw new ArgumentException("Dependency metadata requires absolute file: references: " + request);
                    var path = Path.GetFullPath(raw);
                    metadata = File.ReadAllText(Path.Combine(path, "package.json"));
                    var parsed = JObject.Parse(metadata);
                    name = (string)parsed["name"] ?? throw new ArgumentException("Package name is missing.");
                    if (name.StartsWith("com.riseon.", StringComparison.Ordinal) && !PackageVersionRange.IsExactVersion((string)parsed["version"]))
                        throw new ArgumentException("Package metadata requires an exact version: " + name);
                    resolved = "file:" + path.Replace('\\', '/');
                    dependencies = (parsed["dependencies"] as JObject)?.Properties().Select(p => new KeyValuePair<string, string>(p.Name, (string)p.Value)).ToArray() ?? Array.Empty<KeyValuePair<string, string>>();
                } else {
                    name = Identity(request);
                    // UPM owns third-party graphs, including their version ranges.
                    if (!name.StartsWith("com.riseon.", StringComparison.Ordinal)) return request;
                    var requestedVersion = request.Length > name.Length ? request.Substring(name.Length + 1) : null;
                    if (requestedVersion != null && !PackageVersionRange.IsExactVersion(requestedVersion))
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
                    if (info.name != name || !PackageVersionRange.IsExactVersion(info.version))
                        throw new ArgumentException("UPM returned invalid package identity or version: " + request);
                    resolved = name + "@" + info.version;
                    dependencies = (info.dependencies ?? Array.Empty<DependencyInfo>()).Select(d => new KeyValuePair<string, string>(d.name, d.version)).ToArray();
                    // Canonical representation rather than UPM result serialization/order.
                    metadata = resolved + "\n" + string.Join("\n", dependencies.OrderBy(d => d.Key, StringComparer.Ordinal).Select(d => d.Key + "@" + d.Value));
                }
                if (expectedName != null && name != expectedName)
                    throw new ArgumentException("Dependency metadata identity does not match " + expectedName + ": " + name);
                if (!name.StartsWith("com.riseon.", StringComparison.Ordinal)) return request;
                if (input.remove.Contains(name, StringComparer.Ordinal))
                    throw new ArgumentException("Cannot remove a package required by the install graph: " + name);
                if (visited.TryGetValue(name, out var previous)) {
                    if (previous != resolved) throw new ArgumentException("Conflicting package graph identities: " + name);
                    return resolved;
                }
                visited.Add(name, resolved);
                graph.Add(resolved, metadata);
                foreach (var dependency in dependencies.OrderBy(d => d.Key, StringComparer.Ordinal)) {
                    if (!dependency.Key.StartsWith("com.riseon.", StringComparison.Ordinal)) continue;
                    if (string.IsNullOrEmpty(dependency.Value)) throw new ArgumentException("Missing dependency version: " + dependency.Key);
                    var next = dependency.Value.StartsWith("file:", StringComparison.Ordinal) ? dependency.Value : dependency.Key + "@" + dependency.Value;
                    await Visit(next, dependency.Key);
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