using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace RiseOn.Core.Editor {
    [Serializable] internal sealed class PreparedPackageChange {
        public string requestedJson;
        public string unityVersion;
        public string[] add;
        public string[] remove;
        public string[] graph;
        public string[] registryPackages;
    }

    /// <summary>Reads exact catalog/local metadata before preview. It never calls Add, Resolve or writes the manifest.</summary>
    internal static class PackageInstallPreparation {
        internal static async Task<PreparedPackageChange> Prepare(string requestedJson, PackageChangeInput input, bool allowCatalog) {
            var graph = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var visited = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var packages = new Dictionary<string, RootCatalogPackage>(StringComparer.Ordinal);
            var registryNames = new HashSet<string>(StringComparer.Ordinal);
            Task<RootCatalogSourceResult> catalog = null;
            var add = new List<string>();
            foreach (var request in input.add) {
                var resolved = await Visit(request);
                add.Add(request.StartsWith("file:", StringComparison.Ordinal) ? request : resolved);
            }
            // Resolve local file edges by their validated identity/version before reusing catalog routing.
            var snapshot = new RootCatalogSnapshot(packages.Values.Select(p => new RootCatalogPackage(p.Name, p.Name, p.RegistryUrl, null, null,
                p.Versions.Select(v => new RootCatalogVersion(v.Version, v.Dependencies.Select(d =>
                    d.RequestedVersion.StartsWith("file:", StringComparison.Ordinal) && packages.TryGetValue(d.Name, out var child) ? new RootCatalogDependency(d.Name, child.Versions[0].Version) : d))), null)), "");
            var required = packages.Values.SelectMany(p => p.Versions.SelectMany(v => RootRegistryScopes.Required(
                new RootCatalogOperationRequest(RootCatalogOperationKind.Install, p.Name, v.Version, null, null), snapshot)))
                .Where(name => !packages.ContainsKey(name) || registryNames.Contains(name)).Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal).ToArray();
            return new PreparedPackageChange { requestedJson = requestedJson, unityVersion = Application.unityVersion,
                add = add.ToArray(), remove = input.remove, registryPackages = required,
                graph = graph.Select(pair => pair.Key + "\n" + pair.Value).ToArray() };

            async Task<string> Visit(string request, string expectedName = null) {
                string name, resolved, metadata, version;
                KeyValuePair<string, string>[] dependencies;
                if (request.StartsWith("file:", StringComparison.Ordinal)) {
                    var raw = request.Substring(5);
                    if (!Path.IsPathFullyQualified(raw))
                        throw new ArgumentException("Dependency metadata requires absolute file: references: " + request);
                    var path = Path.GetFullPath(raw);
                    metadata = File.ReadAllText(Path.Combine(path, "package.json"));
                    var parsed = JObject.Parse(metadata);
                    name = (string)parsed["name"] ?? throw new ArgumentException("Package name is missing.");
                    version = (string)parsed["version"];
                    if (name.StartsWith("com.riseon.", StringComparison.Ordinal) && !PackageVersionRange.IsExactVersion(version))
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
                    if (!allowCatalog) throw new ArgumentException("Package metadata needs asynchronous preview. Use IssueService.PreviewAsync or the CLI preview command.");
                    catalog ??= PackageCatalogMetadata.ReadAsync();
                    var available = (await catalog).Available.FirstOrDefault(p => p.Name == name);
                    var selected = requestedVersion == null
                        ? available?.Versions.FirstOrDefault(v => !RootCatalogVersionComparer.IsPrerelease(v.Version)) ?? available?.Versions.FirstOrDefault()
                        : available?.Versions.FirstOrDefault(v => v.Version == requestedVersion);
                    if (selected == null || !selected.DependenciesKnown || !PackageVersionRange.IsExactVersion(selected.Version) ||
                        available.RegistryUrl != RootRiseOnRegistrySource.RegistryUrl)
                        throw new ArgumentException("Catalog did not return exact dependency metadata from the RiseOn registry: " + request);
                    version = selected.Version;
                    resolved = name + "@" + version;
                    registryNames.Add(name);
                    dependencies = selected.Dependencies.Select(d => new KeyValuePair<string, string>(d.Name, d.RequestedVersion)).ToArray();
                    // Bind the exact registry source and dependency metadata independently of response order.
                    metadata = resolved + "\n" + RootRiseOnRegistrySource.RegistryUrl + "\n" + string.Join("\n", dependencies.OrderBy(d => d.Key, StringComparer.Ordinal).Select(d => d.Key + "@" + d.Value));
                }
                if (expectedName != null && name != expectedName)
                    throw new ArgumentException("Dependency metadata identity does not match " + expectedName + ": " + name);
                if (!name.StartsWith("com.riseon.", StringComparison.Ordinal)) return request;
                if (input.remove.Contains(name, StringComparer.Ordinal))
                    throw new ArgumentException("Cannot remove a package required by the install graph: " + name);
                if (!visited.TryGetValue(name, out var found)) visited.Add(name, found = new List<string>());
                if (found.Contains(resolved)) return resolved;
                // Packs ask for the lowest version each works with, so one package may come up at several; the Package Manager takes the highest. A folder is one exact source.
                if (found.Count > 0 && found.Append(resolved).Any(value => value.StartsWith("file:", StringComparison.Ordinal)))
                    throw new ArgumentException("Conflicting package graph identities: " + name);
                found.Add(resolved);
                graph.Add(resolved, metadata);
                var known = packages.TryGetValue(name, out var package) ? package.Versions : Array.Empty<RootCatalogVersion>();
                packages[name] = new RootCatalogPackage(name, name, null, null, null,
                    known.Append(new RootCatalogVersion(version, dependencies.Select(d => new RootCatalogDependency(d.Key, d.Value)))), null);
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