using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RiseOn.Core.Editor {
    /// <summary>Small bounded parser for the npm-compatible registry metadata shape.</summary>
    internal static class RootCatalogRegistryParser {
        internal const string RiseOnScope = "com.riseon.";
        internal static RootCatalogAvailablePackage ParsePackageDocument(string json, string registryUrl, int maxVersions, int maxDependencies, out bool truncated) {
            truncated = false;
            var package = new Parser(json).ParseValue() as Dictionary<string, object>;
            if (package == null) throw new FormatException("Package metadata root is not an object.");
            var name = StringValue(package, "name");
            if (string.IsNullOrWhiteSpace(name) || !name.StartsWith(RiseOnScope, StringComparison.Ordinal)) throw new FormatException("Package metadata has no RiseOn name.");
            var versions = new List<RootCatalogVersion>(); var versionMap = ObjectValue(package, "versions");
            if (versionMap != null) foreach (var pair in versionMap) {
                var data = pair.Value as Dictionary<string, object>;
                if (data == null || (data.ContainsKey("dependencies") && ObjectValue(data, "dependencies") == null))
                    throw new FormatException("Invalid dependency metadata for " + pair.Key);
                var version = StringValue(data, "version") ?? pair.Key;
                versions.Add(new RootCatalogVersion(version, ReadDependencies(data == null ? null : ObjectValue(data, "dependencies"), maxDependencies, ref truncated)));
            }
            versions = BoundVersions(versions, maxVersions, ref truncated);
            if (versions.Count == 0 && !string.IsNullOrWhiteSpace(StringValue(package, "version"))) versions.Add(new RootCatalogVersion(StringValue(package, "version"), ReadDependencies(ObjectValue(package, "dependencies"), maxDependencies, ref truncated)));
            return new RootCatalogAvailablePackage(name, StringValue(package, "displayName") ?? name, registryUrl, versions);
        }
        internal static IReadOnlyList<RootCatalogAvailablePackage> Parse(string json, string registryUrl, out bool truncated, int maxPackages = 256, int maxVersions = 64, int maxDependencies = 128) {
            truncated = false;
            if (string.IsNullOrWhiteSpace(json)) return Array.Empty<RootCatalogAvailablePackage>();
            var root = new Parser(json).ParseValue() as Dictionary<string, object>;
            if (root == null) throw new FormatException("Registry metadata root is not an object.");
            var result = new List<RootCatalogAvailablePackage>();
            foreach (var pair in root.OrderBy(x => x.Key, StringComparer.Ordinal)) {
                if (result.Count >= maxPackages) { truncated = true; break; }
                if (!pair.Key.StartsWith(RiseOnScope, StringComparison.Ordinal)) continue;
                var package = pair.Value as Dictionary<string, object>; if (package == null) continue;
                var name = StringValue(package, "name") ?? pair.Key; if (!name.StartsWith(RiseOnScope, StringComparison.Ordinal)) continue;
                var display = StringValue(package, "displayName") ?? name;
                var versionsObject = ObjectValue(package, "versions"); var versions = new List<RootCatalogVersion>();
                if (versionsObject != null) foreach (var versionPair in versionsObject) {
                    var data = versionPair.Value as Dictionary<string, object>; var version = data == null ? versionPair.Key : (StringValue(data, "version") ?? versionPair.Key);
                    var dependencies = ReadDependencies(data == null ? null : ObjectValue(data, "dependencies"), maxDependencies, ref truncated);
                    versions.Add(new RootCatalogVersion(version, dependencies));
                }
                versions = BoundVersions(versions, maxVersions, ref truncated);
                // The retained RiseOn endpoint currently exposes a flat latest-package record
                // under /-/all rather than npm's full versions map. Preserve that public version
                // so installed/update state remains useful without inventing historical versions.
                if (versionsObject == null) {
                    var latest = StringValue(package, "version");
                    if (!string.IsNullOrWhiteSpace(latest)) versions.Add(new RootCatalogVersion(latest, ReadDependencies(ObjectValue(package, "dependencies"), maxDependencies, ref truncated), ObjectValue(package, "dependencies") != null));
                }
                result.Add(new RootCatalogAvailablePackage(name, display, registryUrl, versions));
            }
            return result;
        }
        static List<RootCatalogVersion> BoundVersions(List<RootCatalogVersion> versions, int max, ref bool truncated) {
            var sorted = versions.OrderByDescending(x => x.Version, RootCatalogVersionComparer.Instance).ToList();
            if (sorted.Count <= max) return sorted;
            truncated = true; var bounded = sorted.Take(Math.Max(0, max)).ToList();
            // Reserve the latest stable release even if a flood of newer prereleases
            // would otherwise evict it. Never suggest a prerelease to a stable user.
            var stable = sorted.FirstOrDefault(x => !RootCatalogVersionComparer.IsPrerelease(x.Version));
            if (bounded.Count != 0 && stable != null && !bounded.Contains(stable)) bounded[bounded.Count - 1] = stable;
            return bounded;
        }
        static IEnumerable<RootCatalogDependency> ReadDependencies(Dictionary<string, object> values, int max, ref bool truncated) {
            if (values == null) return Array.Empty<RootCatalogDependency>();
            var result = new List<RootCatalogDependency>(); foreach (var item in values.OrderBy(x => x.Key, StringComparer.Ordinal)) {
                if (result.Count >= max) throw new FormatException("Dependency list exceeds the registry limit.");
                result.Add(new RootCatalogDependency(item.Key, item.Value as string ?? Convert.ToString(item.Value, System.Globalization.CultureInfo.InvariantCulture) ?? ""));
            }
            return result;
        }
        static string StringValue(Dictionary<string, object> value, string key) => value != null && value.TryGetValue(key, out var result) ? result as string : null;
        static Dictionary<string, object> ObjectValue(Dictionary<string, object> value, string key) => value != null && value.TryGetValue(key, out var result) ? result as Dictionary<string, object> : null;

        sealed class Parser {
            readonly string text; int index;
            internal Parser(string text) { this.text = text; }
            internal object ParseValue() { Skip(); if (index >= text.Length) throw Error("Unexpected end of JSON."); switch (text[index]) { case '{': return ParseObject(); case '[': return ParseArray(); case '"': return ParseString(); case 't': return ParseLiteral("true", true); case 'f': return ParseLiteral("false", false); case 'n': return ParseLiteral("null", null); default: return ParseNumber(); } }
            Dictionary<string, object> ParseObject() { Expect('{'); var result = new Dictionary<string, object>(StringComparer.Ordinal); Skip(); if (Take('}')) return result; while (true) { Skip(); var key = ParseString(); Skip(); Expect(':'); result[key] = ParseValue(); Skip(); if (Take('}')) return result; Expect(','); } }
            List<object> ParseArray() { Expect('['); var result = new List<object>(); Skip(); if (Take(']')) return result; while (true) { result.Add(ParseValue()); Skip(); if (Take(']')) return result; Expect(','); } }
            string ParseString() { Expect('"'); var result = new System.Text.StringBuilder(); while (index < text.Length) { var c = text[index++]; if (c == '"') return result.ToString(); if (c != '\\') { result.Append(c); continue; } if (index >= text.Length) throw Error("Unterminated escape."); c = text[index++]; switch (c) { case '"': result.Append('"'); break; case '\\': result.Append('\\'); break; case '/': result.Append('/'); break; case 'b': result.Append('\b'); break; case 'f': result.Append('\f'); break; case 'n': result.Append('\n'); break; case 'r': result.Append('\r'); break; case 't': result.Append('\t'); break; case 'u': if (index + 4 > text.Length) throw Error("Invalid unicode escape."); result.Append((char)Convert.ToInt32(text.Substring(index, 4), 16)); index += 4; break; default: throw Error("Invalid escape."); } } throw Error("Unterminated string."); }
            object ParseNumber() { var start = index; while (index < text.Length && "-+0123456789.eE".IndexOf(text[index]) >= 0) index++; if (!double.TryParse(text.Substring(start, index - start), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value)) throw Error("Invalid number."); return value; }
            object ParseLiteral(string literal, object value) { if (index + literal.Length > text.Length || !string.Equals(text.Substring(index, literal.Length), literal, StringComparison.Ordinal)) throw Error("Invalid literal."); index += literal.Length; return value; }
            void Skip() { while (index < text.Length && char.IsWhiteSpace(text[index])) index++; }
            void Expect(char value) { Skip(); if (index >= text.Length || text[index++] != value) throw Error("Expected '" + value + "'."); }
            bool Take(char value) { Skip(); if (index < text.Length && text[index] == value) { index++; return true; } return false; }
            FormatException Error(string message) => new FormatException(message + " At character " + index + ".");
        }
    }
}