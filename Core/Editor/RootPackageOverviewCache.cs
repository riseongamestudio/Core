using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.PackageManager;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RiseOn.Core.Editor {
    internal sealed class RootPackageDependencyRow {
        internal readonly string Name, RequestedVersion;
        internal RootPackageDependencyRow(string name, string requestedVersion) { Name = name; RequestedVersion = requestedVersion ?? ""; }
    }
    internal sealed class RootPackageRow {
        internal readonly string Name, DisplayName, Version, Source;
        internal readonly IReadOnlyList<RootPackageDependencyRow> Dependencies;
        internal RootPackageRow(string name, string displayName, string version, string source, IEnumerable<RootPackageDependencyRow> dependencies = null) {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Package name is required.", nameof(name));
            Name = name; DisplayName = string.IsNullOrWhiteSpace(displayName) ? name : displayName; Version = version ?? ""; Source = source ?? "";
            Dependencies = Array.AsReadOnly((dependencies ?? Array.Empty<RootPackageDependencyRow>()).OrderBy(x => x.Name, StringComparer.Ordinal).ToArray());
        }
    }
    internal sealed class RootPackageEdge {
        internal readonly RootPackageRow From, To;
        internal readonly RootPackageDependencyRow Dependency;
        internal RootPackageEdge(RootPackageRow from, RootPackageRow to, RootPackageDependencyRow dependency) { From = from; To = to; Dependency = dependency; }
        internal string Description => Dependency.Name + " - requested " + Dependency.RequestedVersion + " - " + (To == null ? "not registered" : "installed " + To.Version);
    }
    internal sealed class RootPackageGraph {
        internal static readonly RootPackageGraph Empty = new RootPackageGraph(Array.Empty<RootPackageRow>());
        internal readonly IReadOnlyList<RootPackageRow> Packages;
        internal readonly IReadOnlyList<RootPackageEdge> Edges;
        readonly Dictionary<string, RootPackageRow> byName;
        readonly Dictionary<string, IReadOnlyList<RootPackageEdge>> outgoing, incoming;
        internal RootPackageGraph(IEnumerable<RootPackageRow> packages) {
            var rows = (packages ?? Array.Empty<RootPackageRow>()).OrderByDescending(x => x.Name.StartsWith("com.riseon.", StringComparison.Ordinal)).ThenBy(x => x.Name, StringComparer.Ordinal).ToArray();
            byName = rows.ToDictionary(x => x.Name, StringComparer.Ordinal);
            Packages = Array.AsReadOnly(rows);
            Edges = Array.AsReadOnly(rows.SelectMany(from => from.Dependencies.Select(d => new RootPackageEdge(from, Find(d.Name), d))).ToArray());
            outgoing = Edges.GroupBy(x => x.From.Name).ToDictionary(g => g.Key, g => (IReadOnlyList<RootPackageEdge>)Array.AsReadOnly(g.ToArray()), StringComparer.Ordinal);
            incoming = Edges.GroupBy(x => x.Dependency.Name).ToDictionary(g => g.Key, g => (IReadOnlyList<RootPackageEdge>)Array.AsReadOnly(g.ToArray()), StringComparer.Ordinal);
        }
        internal RootPackageRow Find(string name) => byName.TryGetValue(name, out var row) ? row : null;
        internal IReadOnlyList<RootPackageEdge> Outgoing(string name) => outgoing.TryGetValue(name, out var rows) ? rows : Array.Empty<RootPackageEdge>();
        internal IReadOnlyList<RootPackageEdge> Incoming(string name) => incoming.TryGetValue(name, out var rows) ? rows : Array.Empty<RootPackageEdge>();
    }
    internal static class RootPackageOverviewCache {
        // Called only by RootOverviewSession's deferred refresh at activation, explicit refresh or registeredPackages.
        internal static RootPackageRow[] Read() => PackageInfo.GetAllRegisteredPackages()
            .Where(x => x != null && !string.IsNullOrWhiteSpace(x.name))
            .Select(x => new RootPackageRow(x.name, x.displayName, x.version, x.source.ToString(),
                (x.dependencies ?? Array.Empty<DependencyInfo>()).Select(d => new RootPackageDependencyRow(d.name, d.version)))).ToArray();
    }
}