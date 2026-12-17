using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RiseOn.Core.Editor {
    // Project-local routing policy. Reading or refreshing the catalog never edits the project.
    internal static class RootRegistryScopes {
        const string RiseOn = "https://upm.riseongamestudio.com";
        const string OpenUpm = "https://package.openupm.com";
        const string Max = "https://unity.packages.applovin.com";
        const string Play = "com.google.play.games";
        static readonly (string scope, string url, string label)[] Routes = {
            ("com.riseon", RiseOn, "RiseOn"),
            ("com.google.firebase", RiseOn, "RiseOn"),
            ("com.apple.unityplugin", RiseOn, "RiseOn"),
            ("appsflyer-unity-plugin", RiseOn, "RiseOn"),
            ("com.google", OpenUpm, "OpenUPM"),
            ("com.cysharp", OpenUpm, "OpenUPM"),
            ("com.annulusgames", OpenUpm, "OpenUPM"),
            ("com.applovin", Max, "AppLovin MAX")
        };

        internal static IEnumerable<string> Required(RootCatalogOperationRequest request, RootCatalogSnapshot snapshot) {
            if (request.Kind == RootCatalogOperationKind.Remove) yield break;
            var stack = new Stack<RootCatalogDependency>();
            stack.Push(new RootCatalogDependency(request.PackageName, request.Version));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (stack.Count != 0) {
                var item = stack.Pop();
                if (!seen.Add(item.Name + "@" + item.RequestedVersion)) continue;
                yield return item.Name;
                // These external providers use EDM4U, even if the project has no Google scope yet.
                if (Matches(item.Name, "com.google.firebase") || Matches(item.Name, "com.applovin")) yield return "com.google.external-dependency-manager";
                if (!item.Name.StartsWith("com.riseon.", StringComparison.Ordinal)) continue;
                var package = snapshot.Find(item.Name);
                var version = package?.Versions.FirstOrDefault(x => x.Version == item.RequestedVersion);
                var deps = (version?.DependenciesKnown == true ? version.Dependencies : null) ?? (package?.InstalledVersion == item.RequestedVersion ? package.InstalledDependencies : null);
                if (deps == null) throw new InvalidOperationException("Missing registry metadata for " + item.Name + "@" + item.RequestedVersion + ". Refresh the catalog to retry.");
                foreach (var dependency in deps) stack.Push(dependency);
            }
        }

        static bool Matches(string name, string scope) =>
            name == scope || name.StartsWith(scope + ".", StringComparison.Ordinal);
        static string Url(JObject row) => ((string)row["url"] ?? "").TrimEnd('/').ToLowerInvariant();
        static JArray Scopes(JObject row) => row["scopes"] as JArray ??
            throw new InvalidDataException("Invalid scopes in Packages/manifest.json.");

        internal static string Prepare(string original, IEnumerable<string> names) {
            var json = JObject.Parse(original, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            var registries = json["scopedRegistries"] == null ? new JArray() :
                json["scopedRegistries"] as JArray ?? throw new InvalidDataException("Invalid scopedRegistries in Packages/manifest.json.");
            var rows = registries.Cast<JObject>().ToList();
            bool changed = false;
            var migrated = new HashSet<JObject>();
            foreach (var name in names.Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal)) {
                var route = Routes.FirstOrDefault(r => Matches(name, r.scope));
                if (route.scope == null) continue; // Unity built-ins and custom sources stay untouched.
                if (name == Play) foreach (var row in rows.Where(r => Url(r) == RiseOn)) {
                    foreach (var old in Scopes(row).Where(v => (string)v == Play).ToArray()) {
                        old.Remove(); migrated.Add(row); changed = true;
                    }
                }
                var matches = rows.SelectMany(row => Scopes(row).Values<string>()
                    .Where(s => !string.IsNullOrEmpty(s) && Matches(name, s)).Select(s => (row, scope: s)))
                    .OrderByDescending(m => m.scope.Length).ToArray();
                if (matches.Length > 0) {
                    var winner = matches[0];
                    if (matches.Any(m => m.scope == winner.scope && Url(m.row) != Url(winner.row)))
                        throw new InvalidDataException("Conflicting package registries for " + winner.scope + ".");
                    if (Url(winner.row) == route.url) continue;
                    if (winner.scope.Length >= route.scope.Length)
                        throw new InvalidDataException("An existing registry already owns " + winner.scope + ". Its source was left unchanged.");
                }
                var registry = rows.FirstOrDefault(r => Url(r) == route.url);
                if (registry == null) {
                    var label = route.label;
                    for (int i = 2; rows.Any(r => string.Equals((string)r["name"], label, StringComparison.OrdinalIgnoreCase)); i++)
                        label = route.label + " " + i;
                    registry = new JObject { ["name"] = label, ["url"] = route.url, ["scopes"] = new JArray() };
                    rows.Add(registry); registries.Add(registry);
                }
                Scopes(registry).Add(route.scope);
                changed = true;
            }
            if (!changed) return original;
            foreach (var row in migrated.Where(r => Scopes(r).Count == 0).ToArray()) row.Remove();
            json["scopedRegistries"] = registries;
            var newline = original.Contains("\r\n") ? "\r\n" : "\n";
            return json.ToString(Formatting.Indented).Replace("\r\n", "\n").Replace("\n", newline) +
                (original.EndsWith("\n", StringComparison.Ordinal) ? newline : "");
        }

        internal static Action Install(string path, IEnumerable<string> names) {
            var before = File.ReadAllBytes(path);
            var utf8 = new UTF8Encoding(false, true);
            int offset = before.Length >= 3 && before[0] == 239 && before[1] == 187 && before[2] == 191 ? 3 : 0;
            string original = utf8.GetString(before, offset, before.Length - offset);
            var prepared = Prepare(original, names);
            if (original == prepared) return null;
            var next = before.Take(offset).Concat(utf8.GetBytes(prepared)).ToArray();
            Replace(before, next);
            return () => { if (File.ReadAllBytes(path).SequenceEqual(next)) Replace(next, before); };

            void Replace(byte[] expected, byte[] replacement) {
                var stage = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try {
                    File.WriteAllBytes(stage, replacement);
                    if (!File.ReadAllBytes(path).SequenceEqual(expected))
                        throw new IOException("The package manifest changed. Refresh and try again.");
                    File.Replace(stage, path, null);
                } finally { if (File.Exists(stage)) File.Delete(stage); }
            }
        }
    }
}