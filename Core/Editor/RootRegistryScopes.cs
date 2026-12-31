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
            ("com.adjust", OpenUpm, "OpenUPM"),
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
                // These external providers use EDM4U, even when only a narrow provider scope exists.
                if (item.Name == Play || Matches(item.Name, "com.google.firebase") || Matches(item.Name, "com.applovin")) yield return "com.google.external-dependency-manager";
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
            return Format(json, original);
        }

        [Serializable]
        internal sealed class ManifestChange {
            public string path, before, after;

            internal void Apply() => Replace(path, Convert.FromBase64String(before), Convert.FromBase64String(after));

            internal bool IsCurrent() => JToken.DeepEquals(Parse(File.ReadAllBytes(path))["scopedRegistries"], Parse(Convert.FromBase64String(after))["scopedRegistries"]);

            internal void Restore() {
                var original = Convert.FromBase64String(before);
                var prepared = Convert.FromBase64String(after);
                var current = File.ReadAllBytes(path);
                if (current.SequenceEqual(original)) return;
                if (current.SequenceEqual(prepared)) { Replace(path, current, original); return; }
                // UPM may change dependencies before resolution fails. Undo only our registry
                // transaction while retaining those edits and any unrelated project settings.
                var json = Parse(current);
                // Once UPM or another tool has changed dependencies, the added routes may be
                // needed by the remaining graph. Preserve routing and the durable snapshot.
                if (!JToken.DeepEquals(json["dependencies"], Parse(original)["dependencies"]))
                    throw new IOException("Manifest dependencies changed; registry routing was retained for the remaining graph.");
                var priorScopes = Parse(original)["scopedRegistries"];
                var appliedScopes = Parse(prepared)["scopedRegistries"];
                if (JToken.DeepEquals(json["scopedRegistries"], priorScopes)) return;
                if (!JToken.DeepEquals(json["scopedRegistries"], appliedScopes))
                    throw new IOException("Registry scopes changed during the package operation; concurrent configuration was left unchanged.");
                if (priorScopes == null) json.Remove("scopedRegistries");
                else json["scopedRegistries"] = priorScopes.DeepClone();
                var text = Decode(current, out var offset);
                var restored = Format(json, text);
                Replace(path, current, current.Take(offset).Concat(new UTF8Encoding(false, true).GetBytes(restored)).ToArray());
            }
        }

        internal static ManifestChange Capture(string path, IEnumerable<string> names) {
            var before = File.ReadAllBytes(path);
            var original = Decode(before, out var offset);
            var prepared = Prepare(original, names);
            if (original == prepared) return null;
            var next = before.Take(offset).Concat(new UTF8Encoding(false, true).GetBytes(prepared)).ToArray();
            return new ManifestChange { path = Path.GetFullPath(path), before = Convert.ToBase64String(before), after = Convert.ToBase64String(next) };
        }

        internal static Action Install(string path, IEnumerable<string> names) {
            var change = Capture(path, names);
            if (change == null) return null;
            change.Apply();
            return change.Restore;
        }

        static string Decode(byte[] bytes, out int offset) {
            offset = bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191 ? 3 : 0;
            return new UTF8Encoding(false, true).GetString(bytes, offset, bytes.Length - offset);
        }
        static JObject Parse(byte[] bytes) => JObject.Parse(Decode(bytes, out _), new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        static string Format(JObject json, string original) {
            var newline = original.Contains("\r\n") ? "\r\n" : "\n";
            return json.ToString(Formatting.Indented).Replace("\r\n", "\n").Replace("\n", newline) +
                (original.EndsWith("\n", StringComparison.Ordinal) ? newline : "");
        }
        internal static Action<string> BeforeCommit;
        static void Replace(string path, byte[] expected, byte[] replacement) {
            path = Path.GetFullPath(path);
            var prefix = path + ".riseon-" + Guid.NewGuid().ToString("N");
            var stage = prefix + ".tmp";
            var displaced = prefix + ".conflict";
            var restoring = prefix + ".restoring";
            var recoveryConflict = prefix + ".recovery-conflict";
            bool attempted = false;
            try {
                if (!File.ReadAllBytes(path).SequenceEqual(expected))
                    throw new IOException("The package manifest changed before staging; refresh and try again.");
                Stage(stage, replacement);
                if (!File.ReadAllBytes(path).SequenceEqual(expected))
                    throw new IOException("The package manifest changed before replacement; refresh and try again.");
                BeforeCommit?.Invoke(path);
                attempted = true;
                AtomicReplace(stage, path, displaced, expected, replacement);
                if (File.ReadAllBytes(displaced).SequenceEqual(expected)) { File.Delete(displaced); return; }
                // File.Replace is not compare-and-swap. Retain its actual displaced image
                // and restore a flushed copy only while our replacement is still current.
                var recovery = "The live manifest changed again and was left unchanged.";
                if (File.ReadAllBytes(path).SequenceEqual(replacement)) {
                    Stage(restoring, File.ReadAllBytes(displaced));
                    if (File.ReadAllBytes(path).SequenceEqual(replacement)) {
                        AtomicReplace(restoring, path, recoveryConflict, replacement, File.ReadAllBytes(displaced));
                        if (File.ReadAllBytes(recoveryConflict).SequenceEqual(replacement)) File.Delete(recoveryConflict);
                        recovery = "The competing manifest was restored; inspect retained conflict images before retrying.";
                    }
                }
                throw new IOException("Concurrent manifest commit detected. No package request was dispatched by this write. " + recovery);
            } catch (Exception error) {
                // A clean precommit failure owns only the stage. After a replacement was
                // attempted, keep every available image because completion may be ambiguous.
                if (!attempted && File.Exists(stage)) File.Delete(stage);
                throw new IOException("Manifest update failed: " + error.Message + " Stop other manifest writers, compare '" + path +
                    "' with retained images (if present): '" + displaced + "', '" + recoveryConflict + "', '" + stage + "', '" + restoring +
                    "'. Restore the chosen complete image atomically, then refresh before retrying.", error);
            }
        }

        static void Stage(string path, byte[] bytes) {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }

        static void AtomicReplace(string stage, string path, string displaced, byte[] expected, byte[] replacement) {
            for (int attempt = 0; ; attempt++) {
                try { File.Replace(stage, path, displaced); return; }
                catch (IOException error) when (error.HResult == unchecked((int)0x80070497) && attempt < 2) {
                    // Retry only the known transient Windows replacement failure while all
                    // inputs demonstrably remain untouched. Never delete/move the live file.
                    if (File.Exists(displaced) || !File.Exists(stage) ||
                        !File.ReadAllBytes(stage).SequenceEqual(replacement) || !File.ReadAllBytes(path).SequenceEqual(expected)) throw;
                    System.Threading.Thread.Sleep(5 * (attempt + 1));
                }
            }
        }
    }
}