using System;
using System.Collections.Generic;
using System.Linq;

namespace RiseOn.Core.Editor {
    internal enum RootCatalogState { Empty, Loading, Ready, Error, Cancelled }
    internal enum RootCatalogPackageState { Installed, Available, UpdateAvailable }
    internal enum RootCatalogOperationKind { Install, Update, Remove }

    internal sealed class RootCatalogDependency {
        internal readonly string Name;
        internal readonly string RequestedVersion;
        internal RootCatalogDependency(string name, string requestedVersion) {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Dependency name is required.", nameof(name));
            Name = name; RequestedVersion = requestedVersion ?? "";
        }
    }

    internal sealed class RootCatalogVersion {
        internal readonly string Version;
        internal readonly IReadOnlyList<RootCatalogDependency> Dependencies;
        internal readonly bool DependenciesKnown;
        internal RootCatalogVersion(string version, IEnumerable<RootCatalogDependency> dependencies = null, bool dependenciesKnown = true) {
            DependenciesKnown = dependenciesKnown;
            if (string.IsNullOrWhiteSpace(version)) throw new ArgumentException("Version is required.", nameof(version));
            Version = version;
            Dependencies = Array.AsReadOnly((dependencies ?? Array.Empty<RootCatalogDependency>()).Where(x => x != null).OrderBy(x => x.Name, StringComparer.Ordinal).ToArray());
        }
    }

    internal sealed class RootCatalogInstalledPackage {
        internal readonly string Name, DisplayName, Version, Source, RegistryUrl;
        internal readonly IReadOnlyList<RootCatalogDependency> Dependencies;
        internal RootCatalogInstalledPackage(string name, string displayName, string version, string source, string registryUrl, IEnumerable<RootCatalogDependency> dependencies = null) {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Package name is required.", nameof(name));
            Name = name; DisplayName = string.IsNullOrWhiteSpace(displayName) ? name : displayName; Version = version ?? ""; Source = source ?? ""; RegistryUrl = registryUrl ?? "";
            Dependencies = Array.AsReadOnly((dependencies ?? Array.Empty<RootCatalogDependency>()).Where(x => x != null).OrderBy(x => x.Name, StringComparer.Ordinal).ToArray());
        }
    }

    internal sealed class RootCatalogAvailablePackage {
        internal readonly string Name, DisplayName, RegistryUrl;
        internal readonly IReadOnlyList<RootCatalogVersion> Versions;
        internal RootCatalogAvailablePackage(string name, string displayName, string registryUrl, IEnumerable<RootCatalogVersion> versions) {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Package name is required.", nameof(name));
            Name = name; DisplayName = string.IsNullOrWhiteSpace(displayName) ? name : displayName; RegistryUrl = registryUrl ?? "";
            Versions = Array.AsReadOnly((versions ?? Array.Empty<RootCatalogVersion>()).Where(x => x != null).GroupBy(x => x.Version, StringComparer.Ordinal).Select(x => x.First()).OrderByDescending(x => x.Version, RootCatalogVersionComparer.Instance).ToArray());
        }
    }

    internal sealed class RootCatalogPackage {
        internal readonly string Name, DisplayName, RegistryUrl, InstalledVersion, InstalledSource;
        internal readonly IReadOnlyList<RootCatalogVersion> Versions;
        internal readonly IReadOnlyList<RootCatalogDependency> InstalledDependencies;
        internal readonly RootCatalogPackageState State;
        internal RootCatalogPackage(string name, string displayName, string registryUrl, string installedVersion, string installedSource,
            IEnumerable<RootCatalogVersion> versions, IEnumerable<RootCatalogDependency> installedDependencies) {
            Name = name; DisplayName = string.IsNullOrWhiteSpace(displayName) ? name : displayName; RegistryUrl = registryUrl ?? "";
            InstalledVersion = installedVersion ?? ""; InstalledSource = installedSource ?? "";
            Versions = Array.AsReadOnly((versions ?? Array.Empty<RootCatalogVersion>()).ToArray());
            InstalledDependencies = Array.AsReadOnly((installedDependencies ?? Array.Empty<RootCatalogDependency>()).ToArray());
            var latest = Latest?.Version;
            State = string.IsNullOrWhiteSpace(InstalledVersion) ? RootCatalogPackageState.Available :
                !string.IsNullOrWhiteSpace(latest) && RootCatalogVersionComparer.Instance.Compare(latest, InstalledVersion) > 0 ? RootCatalogPackageState.UpdateAvailable : RootCatalogPackageState.Installed;
        }
        internal RootCatalogVersion Latest => Versions.FirstOrDefault(x => !RootCatalogVersionComparer.IsPrerelease(x.Version)) ??
            (string.IsNullOrWhiteSpace(InstalledVersion) || RootCatalogVersionComparer.IsPrerelease(InstalledVersion) ? Versions.FirstOrDefault() : null);
        internal IReadOnlyList<RootCatalogDependency> GraphDependencies {
            get {
                if (!string.IsNullOrWhiteSpace(InstalledVersion))
                    return InstalledDependencies;
                return Latest?.Dependencies ?? Array.Empty<RootCatalogDependency>();
            }
        }
        internal IReadOnlyList<RootCatalogDependency> DependencyContext(string version) {
            if (!string.IsNullOrWhiteSpace(InstalledVersion) && string.Equals(version, InstalledVersion, StringComparison.Ordinal)) return InstalledDependencies;
            return Versions.FirstOrDefault(x => string.Equals(x.Version, version, StringComparison.Ordinal))?.Dependencies ?? Array.Empty<RootCatalogDependency>();
        }
    }

    internal sealed class RootCatalogEdge {
        internal readonly RootCatalogPackage From;
        internal readonly string DependencyName, RequestedVersion;
        internal RootCatalogEdge(RootCatalogPackage from, string dependencyName, string requestedVersion) { From = from; DependencyName = dependencyName; RequestedVersion = requestedVersion ?? ""; }
    }

    internal sealed class RootCatalogSnapshot {
        internal static readonly RootCatalogSnapshot Empty = new RootCatalogSnapshot(Array.Empty<RootCatalogPackage>(), "");
        internal readonly IReadOnlyList<RootCatalogPackage> Packages;
        internal readonly IReadOnlyList<RootCatalogEdge> Edges;
        internal readonly string CoverageNote;
        readonly Dictionary<string, RootCatalogPackage> byName;
        internal RootCatalogSnapshot(IEnumerable<RootCatalogPackage> packages, string coverageNote) {
            Packages = Array.AsReadOnly((packages ?? Array.Empty<RootCatalogPackage>()).Where(x => x != null).OrderBy(x => x.Name, StringComparer.Ordinal).ToArray());
            byName = Packages.ToDictionary(x => x.Name, StringComparer.Ordinal); CoverageNote = coverageNote ?? "";
            Edges = Array.AsReadOnly(Packages.SelectMany(x => {
                var dependencies = x.GraphDependencies;
                return dependencies.Select(d => new RootCatalogEdge(x, d.Name, d.RequestedVersion));
            }).ToArray());
        }
        internal RootCatalogPackage Find(string name) => name != null && byName.TryGetValue(name, out var value) ? value : null;
        internal IReadOnlyList<RootCatalogEdge> Outgoing(string name) => Edges.Where(x => string.Equals(x.From.Name, name, StringComparison.Ordinal)).ToArray();
        internal IReadOnlyList<RootCatalogEdge> Incoming(string name) => Edges.Where(x => string.Equals(x.DependencyName, name, StringComparison.Ordinal)).ToArray();
        internal IReadOnlyList<RootCatalogPackage> Filter(string query, bool installedOnly) {
            query = query ?? "";
            return Packages.Where(x => (!installedOnly || !string.IsNullOrWhiteSpace(x.InstalledVersion)) &&
                (query.Length == 0 || x.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || x.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
        }
    }

    internal sealed class RootCatalogSourceResult {
        internal readonly IReadOnlyList<RootCatalogAvailablePackage> Available;
        internal readonly string Error, CoverageNote;
        internal readonly long HttpStatus, HttpBytes;
        internal readonly bool Truncated;
        internal RootCatalogSourceResult(IEnumerable<RootCatalogAvailablePackage> available, string error = null, string coverageNote = null, long httpStatus = 0, long httpBytes = 0, bool truncated = false) {
            Available = Array.AsReadOnly((available ?? Array.Empty<RootCatalogAvailablePackage>()).ToArray()); Error = error; CoverageNote = coverageNote ?? ""; HttpStatus = httpStatus; HttpBytes = httpBytes; Truncated = truncated;
        }
    }

    internal interface IRootCatalogRequest : IDisposable { bool IsCompleted { get; } void Cancel(); }
    internal interface IRootCatalogProgressSource : IRootCatalogSource {
        IRootCatalogRequest Start(IReadOnlyList<RootCatalogInstalledPackage> installed, Action<RootCatalogSourceResult> completed,
            Action<IReadOnlyList<RootCatalogAvailablePackage>> progress);
    }
    internal interface IRootCatalogSource {
        IRootCatalogRequest Start(IReadOnlyList<RootCatalogInstalledPackage> installed, Action<RootCatalogSourceResult> completed);
    }
    internal interface IRootCatalogOperationRequest : IDisposable { bool IsCompleted { get; } bool IsSuccess { get; } string Error { get; } void Cancel(); }
    internal interface IRootCatalogOperationRouter { IRootCatalogOperationRequest Start(RootCatalogOperationRequest request); }

    internal sealed class RootCatalogOperationRequest {
        internal readonly RootCatalogOperationKind Kind;
        internal readonly string PackageName, Version, ExpectedInstalledVersion;
        internal readonly IReadOnlyList<RootCatalogDependency> DependencyContext;
        internal RootCatalogOperationRequest(RootCatalogOperationKind kind, string packageName, string version, string expectedInstalledVersion, IEnumerable<RootCatalogDependency> dependencyContext) {
            Kind = kind; PackageName = packageName; Version = version ?? ""; ExpectedInstalledVersion = expectedInstalledVersion ?? "";
            DependencyContext = Array.AsReadOnly((dependencyContext ?? Array.Empty<RootCatalogDependency>()).ToArray());
        }
        internal string PackageId => string.IsNullOrWhiteSpace(Version) ? PackageName : PackageName + "@" + Version;
    }

    internal static class RootCatalogOperationValidation {
        internal static string Validate(RootCatalogOperationRequest operation, IEnumerable<RootCatalogInstalledPackage> installed) {
            if (operation == null || string.IsNullOrWhiteSpace(operation.PackageName) || !operation.PackageName.StartsWith("com.riseon.", StringComparison.Ordinal)) return "Select a RiseOn package before changing it.";
            if (operation.Kind != RootCatalogOperationKind.Remove && !RootCatalogVersionComparer.IsValid(operation.Version)) return "Select a valid package version before changing it.";
            var current = (installed ?? Array.Empty<RootCatalogInstalledPackage>()).FirstOrDefault(x => x != null && string.Equals(x.Name, operation.PackageName, StringComparison.Ordinal));
            if (operation.Kind == RootCatalogOperationKind.Install) return current == null ? null : "Package is already installed; refresh before installing.";
            if (current == null) return "Package is no longer installed; refresh before changing it.";
            if (!string.Equals(current.Version, operation.ExpectedInstalledVersion ?? "", StringComparison.Ordinal)) return "Installed version changed; refresh before changing the package.";
            if (operation.Kind == RootCatalogOperationKind.Update && !string.Equals(current.Source, "Registry", StringComparison.OrdinalIgnoreCase)) return "Only registry packages can be updated from the RiseOn catalog; preserve the current " + current.Source + " source.";
            return null;
        }
    }

    static class RootCatalogOperationOwnership {
        // Static state is confined to this Editor domain/project, with no persistent
        // preference, machine mutex or cross-project exclusion. Its poll is NOT owned
        // by a SettingsProvider, so actual UPM ownership outlives every page instance.
        internal static OwnedRequest Current { get; private set; }
        internal static bool Busy => starting || (Current != null && !Current.IsCompleted);
        static bool starting;
        internal static OwnedRequest Start(IRootCatalogOperationRouter router, RootCatalogOperationRequest operation, Action<Action> schedule) {
            if (Busy) throw new InvalidOperationException("Another catalog package operation is still running.");
            starting = true;
            try { Current = new OwnedRequest(router.Start(operation), operation, schedule); return Current; }
            finally { starting = false; }
        }
        internal sealed class OwnedRequest : IRootCatalogOperationRequest {
            IRootCatalogOperationRequest actual;
            readonly Action<Action> schedule;
            internal readonly RootCatalogOperationRequest Operation;
            internal OwnedRequest(IRootCatalogOperationRequest actual, RootCatalogOperationRequest operation, Action<Action> schedule) {
                this.actual = actual ?? throw new InvalidOperationException("UPM router returned no request."); this.schedule = schedule; Operation = operation; schedule(Poll);
            }
            void Poll() {
                if (IsCompleted) return;
                if (!actual.IsCompleted) { schedule(Poll); return; }
                IsSuccess = actual.IsSuccess; Error = actual.Error; IsCompleted = true;
                actual.Dispose(); actual = null;
            }
            public bool IsCompleted { get; private set; }
            public bool IsSuccess { get; private set; }
            public string Error { get; private set; }
            public void Cancel() { }
            public void Dispose() { } // Observers do not own the actual UPM request.
        }
    }

    internal sealed class RootCatalogOperationQueue : IDisposable {
        readonly Action<Action> schedule, cancel;
        readonly IRootCatalogOperationRouter router;
        readonly Func<RootCatalogOperationRequest, string> validate;
        Action poll;
        IRootCatalogOperationRequest request;
        RootCatalogOperationRequest current;
        bool active = true;
        internal long Serial { get; private set; }
        internal bool Pending => request != null || current != null;
        internal RootCatalogOperationRequest Current => current;
        internal string Error { get; private set; }
        internal event Action Changed;
        internal event Action<bool, string> Completed;
        internal RootCatalogOperationQueue(Action<Action> schedule, Action<Action> cancel, IRootCatalogOperationRouter router, Func<RootCatalogOperationRequest, string> validate = null) {
            this.schedule = schedule; this.cancel = cancel; this.router = router ?? throw new ArgumentNullException(nameof(router)); this.validate = validate;
            if (RootCatalogOperationOwnership.Busy) {
                request = RootCatalogOperationOwnership.Current; current = RootCatalogOperationOwnership.Current?.Operation; poll = Poll; schedule(poll);
            }
        }
        internal bool Enqueue(RootCatalogOperationRequest operation) {
            if (!active || Pending || operation == null || RootCatalogOperationOwnership.Busy) return false;
            string validationError;
            try { validationError = validate?.Invoke(operation); }
            catch (Exception error) { Error = "Installed package validation failed: " + error.Message; Changed?.Invoke(); return false; }
            if (!string.IsNullOrWhiteSpace(validationError)) { Error = validationError; Changed?.Invoke(); return false; }
            current = operation; Error = null; Serial++;
            try { request = RootCatalogOperationOwnership.Start(router, operation, schedule); }
            catch (Exception error) { Error = error.Message; current = null; request = null; Changed?.Invoke(); return false; }
            poll = Poll; schedule(poll); Changed?.Invoke(); return true;
        }
        void Poll() {
            if (!active || request == null) return;
            if (!request.IsCompleted) { schedule(poll); return; }
            var success = request.IsSuccess; Error = success ? null : (request.Error ?? "Package Manager operation failed.");
            request.Dispose(); request = null; current = null; poll = null; Changed?.Invoke(); Completed?.Invoke(success, Error);
        }
        internal void Cancel() {
            if (request == null) return;
            Error = "Package operation is still running; cancellation applies to discovery only."; Changed?.Invoke();
        }
        public void Dispose() { if (!active) return; active = false; if (poll != null) cancel(poll); Changed = null; }
    }

    internal sealed class RootCatalogSession : IDisposable {
        readonly Action<Action> schedule, cancel;
        readonly Func<RootCatalogInstalledPackage[]> readInstalled;
        readonly IRootCatalogSource source;
        internal readonly RootCatalogOperationQueue Operations;
        DiscoveryFlight flight;
        sealed class DiscoveryFlight {
            IRootCatalogRequest request;
            bool closed, cancelled;
            internal void Attach(IRootCatalogRequest value) {
                if (value == null) throw new InvalidOperationException("Catalog source returned no request.");
                if (closed) { if (cancelled) value.Cancel(); value.Dispose(); } else request = value;
            }
            internal void Close(bool cancelRequest) {
                if (closed) return; closed = true; cancelled = cancelRequest;
                var previous = request; request = null;
                if (cancelRequest) previous?.Cancel();
                previous?.Dispose();
            }
        }
        long revision;
        bool active;
        internal RootCatalogState State { get; private set; } = RootCatalogState.Empty;
        internal RootCatalogSnapshot Snapshot { get; private set; } = RootCatalogSnapshot.Empty;
        internal string Error { get; private set; }
        internal string Filter { get; private set; } = "";
        internal bool InstalledOnly { get; private set; }
        internal bool DiscoveryPending => flight != null;
        internal bool Pending => DiscoveryPending || Operations.Pending || RootCatalogOperationOwnership.Busy;
        internal event Action Changed;
        internal RootCatalogSession(Action<Action> schedule, Action<Action> cancel, Func<RootCatalogInstalledPackage[]> readInstalled, IRootCatalogSource source, IRootCatalogOperationRouter router) {
            this.schedule = schedule; this.cancel = cancel; this.readInstalled = readInstalled ?? throw new ArgumentNullException(nameof(readInstalled)); this.source = source ?? throw new ArgumentNullException(nameof(source)); Operations = new RootCatalogOperationQueue(schedule, cancel, router, ValidateOperation); Operations.Changed += OnChanged; Operations.Completed += OperationCompleted;
        }
        IReadOnlyList<RootCatalogPackage> visible = Array.Empty<RootCatalogPackage>(); string visibleFilter; bool visibleInstalledOnly; RootCatalogSnapshot visibleSnapshot;
        internal IReadOnlyList<RootCatalogPackage> Visible => visible;
        void RebuildVisible() {
            if (ReferenceEquals(visibleSnapshot, Snapshot) && string.Equals(visibleFilter, Filter, StringComparison.Ordinal) && visibleInstalledOnly == InstalledOnly) return;
            visible = Snapshot.Filter(Filter, InstalledOnly); visibleSnapshot = Snapshot; visibleFilter = Filter; visibleInstalledOnly = InstalledOnly;
        }
        internal void Activate() { if (active) return; active = true; Refresh(); }
        internal void Refresh() {
            if (!active) return;
            revision++; var token = revision; CloseDiscovery(true); Error = null; State = RootCatalogState.Loading;
            RootCatalogInstalledPackage[] installed;
            try { installed = readInstalled() ?? Array.Empty<RootCatalogInstalledPackage>(); }
            catch (Exception error) { State = RootCatalogState.Error; Error = "Installed package read failed: " + error.Message; Changed?.Invoke(); return; }
            var started = new DiscoveryFlight(); flight = started;
            Snapshot = MergeInstalled(installed, Array.Empty<RootCatalogAvailablePackage>(), ""); RebuildVisible(); Changed?.Invoke();
            if (!active || token != revision) { started.Close(true); return; }
            try {
                void Finish(RootCatalogSourceResult result) => Complete(token, installed, result);
                void ShowIndex(IReadOnlyList<RootCatalogAvailablePackage> available) {
                    if (!active || token != revision || flight != started) return;
                    Snapshot = MergeInstalled(installed, available, "");
                    RebuildVisible();
                    Changed?.Invoke();
                }
                started.Attach(source is IRootCatalogProgressSource progressive
                    ? progressive.Start(installed, Finish, ShowIndex) : source.Start(installed, Finish));
            }
            catch (Exception error) {
                started.Close(true);
                if (!active || !ReferenceEquals(flight, started)) return;
                flight = null; revision++; State = RootCatalogState.Error; Error = "Catalog request failed: " + error.Message; Changed?.Invoke();
            }
        }
        internal void InvalidateInstalled() => Refresh();
        internal void SetFilter(string filter, bool installedOnly) { Filter = filter ?? ""; InstalledOnly = installedOnly; RebuildVisible(); Changed?.Invoke(); }
        internal bool Enqueue(RootCatalogOperationRequest operation) => Operations.Enqueue(operation);
        internal void Cancel() {
            if (!active || flight == null) return; revision++; CloseDiscovery(true); State = RootCatalogState.Cancelled; Error = null; RebuildVisible(); Changed?.Invoke();
        }
        void CloseDiscovery(bool cancelRequest) { var previous = flight; flight = null; previous?.Close(cancelRequest); }
        RootCatalogSnapshot MergeInstalled(IReadOnlyList<RootCatalogInstalledPackage> installed, IReadOnlyList<RootCatalogAvailablePackage> available, string note) {
            var byName = new Dictionary<string, RootCatalogInstalledPackage>(StringComparer.Ordinal);
            foreach (var item in installed.Where(x => x != null && x.Name.StartsWith("com.riseon.", StringComparison.Ordinal))) byName[item.Name] = item;
            var byAvailable = (available ?? Array.Empty<RootCatalogAvailablePackage>()).Where(x => x != null && x.Name.StartsWith("com.riseon.", StringComparison.Ordinal)).ToDictionary(x => x.Name, StringComparer.Ordinal);
            var names = byName.Keys.Concat(byAvailable.Keys).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            return new RootCatalogSnapshot(names.Select(name => { byName.TryGetValue(name, out var i); byAvailable.TryGetValue(name, out var a); return new RootCatalogPackage(name, i?.DisplayName ?? a?.DisplayName, i?.RegistryUrl ?? a?.RegistryUrl, i?.Version, i?.Source, a?.Versions, i?.Dependencies); }), note);
        }
        void Complete(long token, IReadOnlyList<RootCatalogInstalledPackage> installed, RootCatalogSourceResult result) {
            if (!active || token != revision) return;
            revision++; // A source may callback during Dispose, or call twice.
            CloseDiscovery(false);
            if (result == null) { State = RootCatalogState.Error; Error = "Catalog returned no result."; Changed?.Invoke(); return; }
            Snapshot = MergeInstalled(installed, result.Available, result.CoverageNote + (result.Truncated ? " Some package versions are missing from this result. Refresh the catalog to retry." : "")); RebuildVisible();
            State = string.IsNullOrWhiteSpace(result.Error) ? RootCatalogState.Ready : RootCatalogState.Error; Error = result.Error; Changed?.Invoke();
        }
        void OnChanged() => Changed?.Invoke();
        void OperationCompleted(bool success, string error) { if (active && success) Refresh(); }
        string ValidateOperation(RootCatalogOperationRequest operation) => RootCatalogOperationValidation.Validate(operation, readInstalled());
        public void Dispose() { active = false; revision++; CloseDiscovery(true); Operations.Changed -= OnChanged; Operations.Completed -= OperationCompleted; Operations.Dispose(); Changed = null; }
    }

    internal sealed class RootCatalogVersionComparer : IComparer<string> {
        internal static readonly RootCatalogVersionComparer Instance = new RootCatalogVersionComparer();
        internal static bool IsPrerelease(string value) => value != null && value.Split('+')[0].IndexOf('-') >= 0;
        internal static bool IsValid(string value) { SemVer parsed; return value != null && SemVer.TryParse(value, out parsed); }
        public int Compare(string left, string right) {
            if (ReferenceEquals(left, right)) return 0; if (left == null) return -1; if (right == null) return 1;
            SemVer a, b;
            if (!SemVer.TryParse(left, out a) || !SemVer.TryParse(right, out b)) return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
            for (var i = 0; i < 3; i++) { var cmp = CompareDigits(a.Core[i], b.Core[i]); if (cmp != 0) return cmp; }
            if (a.Pre.Length == 0) return b.Pre.Length == 0 ? 0 : 1;
            if (b.Pre.Length == 0) return -1;
            for (var i = 0; i < Math.Max(a.Pre.Length, b.Pre.Length); i++) {
                if (i >= a.Pre.Length) return -1; if (i >= b.Pre.Length) return 1;
                var an = IsDigits(a.Pre[i]); var bn = IsDigits(b.Pre[i]);
                if (an && bn) { var cmp = CompareDigits(a.Pre[i], b.Pre[i]); if (cmp != 0) return cmp; }
                else if (an != bn) return an ? -1 : 1;
                else { var cmp = string.Compare(a.Pre[i], b.Pre[i], StringComparison.Ordinal); if (cmp != 0) return cmp; }
            }
            // Build metadata is deliberately ignored: 1.0.0+one and 1.0.0+two
            // have equal precedence and neither can displace the other.
            return 0;
        }
        static bool IsDigits(string value) => !string.IsNullOrEmpty(value) && value.All(c => c >= '0' && c <= '9');
        static int CompareDigits(string left, string right) {
            left = TrimZeros(left); right = TrimZeros(right);
            var cmp = left.Length.CompareTo(right.Length); return cmp != 0 ? cmp : string.CompareOrdinal(left, right);
        }
        static string TrimZeros(string value) { var i = 0; while (i + 1 < value.Length && value[i] == '0') i++; return value.Substring(i); }
        struct SemVer {
            internal string[] Core, Pre;
            internal static bool TryParse(string value, out SemVer result) {
                result = new SemVer { Core = new[] { "0", "0", "0" }, Pre = Array.Empty<string>() };
                var build = value.Split('+');
                if (build.Length > 2 || (build.Length == 2 && !build[1].Split('.').All(Identifier))) return false;
                var coreAndPre = build[0].Split(new[] { '-' }, 2); var core = coreAndPre[0].Split('.');
                if (core.Length != 3 || core.Any(x => !IsDigits(x) || (x.Length > 1 && x[0] == '0'))) return false;
                if (coreAndPre.Length == 2 && coreAndPre[1].Length == 0) return false;
                result.Core = core; result.Pre = coreAndPre.Length == 1 || coreAndPre[1].Length == 0 ? Array.Empty<string>() : coreAndPre[1].Split('.');
                return result.Pre.All(x => Identifier(x) && (!IsDigits(x) || x.Length == 1 || x[0] != '0'));
            }
            static bool Identifier(string value) => value.Length > 0 && value.All(c => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-');
        }
    }
}