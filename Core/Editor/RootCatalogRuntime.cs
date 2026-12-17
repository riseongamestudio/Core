using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.PackageManager;
using System.IO;
using UnityEngine.Networking;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RiseOn.Core.Editor {
    internal static class RootCatalogInstalledReader {
        internal static RootCatalogInstalledPackage[] Read() => PackageInfo.GetAllRegisteredPackages()
            .Where(x => x != null && !string.IsNullOrWhiteSpace(x.name))
            .Select(x => new RootCatalogInstalledPackage(x.name, x.displayName, x.version, x.source.ToString(), x.registry?.url,
                (x.dependencies ?? Array.Empty<DependencyInfo>()).Select(d => new RootCatalogDependency(d.name, d.version))))
            .ToArray();
    }

    /// <summary>SearchAll is intentionally not used for this scope: Unity 6 docs say it queries the main Unity registry only.</summary>
    internal sealed class RootRiseOnRegistrySource : IRootCatalogProgressSource {
        internal const string Endpoint = "https://upm.riseongamestudio.com/-/all";
        internal const string RegistryUrl = "https://upm.riseongamestudio.com";
        internal const int MaxBytes = 8 * 1024 * 1024;
        internal const int MaxPackages = 256;
        internal const int MaxPackageDetailRequests = 128;
        internal const int MaxVersions = 64;
        internal const int MaxDependencies = 128;
        internal const int MaxSeconds = 20;
        internal static string PackageUrl(string name) => RegistryUrl + "/" + name;
        internal const string CoverageNote = "Available RiseOn packages depend on the registry catalog. Installed packages remain visible if the catalog is unavailable.";
        public IRootCatalogRequest Start(IReadOnlyList<RootCatalogInstalledPackage> installed, Action<RootCatalogSourceResult> completed) =>
            Start(installed, completed, null);
        public IRootCatalogRequest Start(IReadOnlyList<RootCatalogInstalledPackage> installed, Action<RootCatalogSourceResult> completed,
            Action<IReadOnlyList<RootCatalogAvailablePackage>> progress) {
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            return new RootRegistryDiscoveryRequest(completed, installed, progress: progress);
        }
    }

    internal sealed class RootRegistryDiscoveryRequest : IRootCatalogRequest {
        const int MaxConcurrentDetails = 6;
        readonly Action<RootCatalogSourceResult> completed;
        readonly Action<IReadOnlyList<RootCatalogAvailablePackage>> progress;
        readonly List<RootCatalogAvailablePackage> packages = new List<RootCatalogAvailablePackage>();
        readonly List<string> failures = new List<string>();
        readonly List<Pending> active = new List<Pending>();
        readonly Func<string, UnityWebRequest> create;
        readonly Func<double> elapsed;
        readonly int maxBytes, maxDetails;
        readonly string[] installedNames;
        string[] names = Array.Empty<string>();
        int next;
        long bytes, firstStatus;
        bool cancelled, finished, truncated, indexReady, pumping;

        sealed class Pending {
            internal UnityWebRequest Request;
            internal SharedBudgetHandler Handler;
            internal readonly string Name;
            internal bool Closed;
            internal Pending(string name) { Name = name; }
        }
        sealed class SharedBudgetHandler : DownloadHandlerScript {
            readonly RootRegistryDiscoveryRequest owner;
            readonly List<byte> data = new List<byte>();
            internal bool Truncated { get; private set; }
            internal string Text => Encoding.UTF8.GetString(data.ToArray());
            internal SharedBudgetHandler(RootRegistryDiscoveryRequest owner) { this.owner = owner; }
            protected override bool ReceiveData(byte[] buffer, int length) {
                if (buffer == null || length <= 0) return true;
                if (owner.cancelled || owner.finished) return false;
                var take = Math.Min(length, (int)Math.Max(0, owner.maxBytes - owner.bytes));
                for (var i = 0; i < take; i++) data.Add(buffer[i]);
                owner.bytes += take;
                if (take == length) return true;
                Truncated = true; return false;
            }
            protected override byte[] GetData() => data.ToArray();
        }

        internal RootRegistryDiscoveryRequest(Action<RootCatalogSourceResult> completed, IReadOnlyList<RootCatalogInstalledPackage> installed = null,
            Func<string, UnityWebRequest> create = null, int maxBytes = RootRiseOnRegistrySource.MaxBytes, int maxDetails = RootRiseOnRegistrySource.MaxPackageDetailRequests,
            Func<double> elapsed = null, Action<IReadOnlyList<RootCatalogAvailablePackage>> progress = null) {
            this.completed = completed ?? throw new ArgumentNullException(nameof(completed)); this.create = create ?? UnityWebRequest.Get;
            this.maxBytes = Math.Max(1, maxBytes); this.maxDetails = Math.Max(0, maxDetails); this.progress = progress;
            installedNames = (installed ?? Array.Empty<RootCatalogInstalledPackage>()).Where(x => x != null && x.Name.StartsWith("com.riseon.", StringComparison.Ordinal)).Select(x => x.Name).ToArray();
            var timer = System.Diagnostics.Stopwatch.StartNew(); this.elapsed = elapsed ?? (() => timer.Elapsed.TotalSeconds);
            Begin(RootRiseOnRegistrySource.Endpoint, null);
        }
        public bool IsCompleted => finished;
        bool BudgetReached => bytes >= maxBytes || elapsed() >= RootRiseOnRegistrySource.MaxSeconds;
        IReadOnlyList<RootCatalogAvailablePackage> Snapshot() => Array.AsReadOnly(packages.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray());
        void PublishProgress() {
            if (progress == null || cancelled || finished) return;
            try { progress(Snapshot()); }
            catch (Exception error) { failures.Add("Catalog progress callback failed: " + error.Message); }
        }
        void Begin(string url, string expectedName) {
            if (cancelled || finished) return;
            if (BudgetReached) { FinishBudget(); return; }
            var slot = new Pending(expectedName) { Handler = new SharedBudgetHandler(this) };
            try {
                slot.Request = create(url) ?? throw new InvalidOperationException("Registry request factory returned null.");
                slot.Request.downloadHandler = slot.Handler;
                if (cancelled || finished) { Close(slot, true); return; }
                slot.Request.timeout = Math.Max(1, Math.Min(10, (int)Math.Ceiling(RootRiseOnRegistrySource.MaxSeconds - elapsed())));
                active.Add(slot);
                slot.Request.SendWebRequest().completed += _ => CompleteRequest(slot);
            } catch (Exception error) {
                if (slot.Closed) return;
                Close(slot, false);
                if (expectedName == null) Finish("Catalog request failed: " + error.Message);
                else failures.Add(expectedName + ": " + error.Message);
            }
        }
        void Close(Pending slot, bool abort) {
            if (slot.Closed) return;
            slot.Closed = true; active.Remove(slot);
            if (slot.Request == null) { slot.Handler.Dispose(); return; }
            try { if (abort) slot.Request.Abort(); }
            finally { slot.Request.Dispose(); }
        }
        void CompleteRequest(Pending slot) {
            if (cancelled || finished || slot.Closed || !active.Contains(slot)) return;
            var current = slot.Request; var detail = slot.Name != null;
            if (!detail) firstStatus = current.responseCode;
            truncated |= slot.Handler.Truncated || current.responseCode == 206;
            var error = current.responseCode == 206 ? "The registry returned a partial response." : slot.Handler.Truncated ? "Registry response exceeded the shared download budget and was truncated." :
                (current.result == UnityWebRequest.Result.Success ? null : current.error ?? "Registry request failed.");
            var body = slot.Handler.Text;
            Close(slot, false);
            if (!detail) {
                if (error != null) { Finish(error); return; }
                try {
                    var rows = RootCatalogRegistryParser.Parse(body, RootRiseOnRegistrySource.RegistryUrl, out var partial,
                        RootRiseOnRegistrySource.MaxPackages, RootRiseOnRegistrySource.MaxVersions, RootRiseOnRegistrySource.MaxDependencies);
                    truncated |= partial; packages.AddRange(rows);
                    var all = rows.Select(x => x.Name).Concat(installedNames).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                    if (all.Length > maxDetails) truncated = true;
                    names = all.Take(maxDetails).ToArray(); indexReady = true;
                } catch (Exception parseError) { Finish("Registry index parse failed: " + parseError.Message); return; }
                // Publish usable index rows before the first details request starts.
                PublishProgress(); Pump(); return;
            }
            if (error == null) try {
                var parsed = RootCatalogRegistryParser.ParsePackageDocument(body, RootRiseOnRegistrySource.RegistryUrl,
                    RootRiseOnRegistrySource.MaxVersions, RootRiseOnRegistrySource.MaxDependencies, out var partial);
                if (!string.Equals(parsed.Name, slot.Name, StringComparison.Ordinal)) throw new FormatException("Registry detail identity mismatch: requested " + slot.Name + ", received " + parsed.Name + ".");
                truncated |= partial; packages.RemoveAll(x => x.Name == parsed.Name); packages.Add(parsed);
                PublishProgress();
            } catch (Exception parseError) { failures.Add(slot.Name + ": " + parseError.Message); }
            else failures.Add(slot.Name + ": " + error);
            if (slot.Handler.Truncated) { FinishBudget(); return; }
            Pump();
        }
        void Pump() {
            if (pumping || cancelled || finished || !indexReady) return;
            pumping = true;
            try {
                while (!cancelled && !finished && next < names.Length && active.Count < MaxConcurrentDetails) {
                    if (BudgetReached) { FinishBudget(); return; }
                    var name = names[next++]; Begin(RootRiseOnRegistrySource.PackageUrl(name), name);
                }
                if (cancelled || finished) return;
                if (elapsed() >= RootRiseOnRegistrySource.MaxSeconds) { FinishBudget(); return; }
                if (next == names.Length && active.Count == 0) Finish(FailureSummary());
                else if (BudgetReached) FinishBudget();
            } finally { pumping = false; }
        }
        string FailureSummary() => failures.Count == 0 ? null : failures.Count + " package metadata request(s) failed; available rows are partial. " +
            string.Join("; ", failures.OrderBy(x => x, StringComparer.Ordinal).Take(3));
        void FinishBudget() { truncated = true; Finish("Catalog discovery budget reached; pending metadata requests were cancelled. Refresh to try again." + (failures.Count == 0 ? "" : " " + FailureSummary())); }
        void CloseAll() { foreach (var slot in active.ToArray()) Close(slot, true); }
        void Finish(string error) {
            if (finished || cancelled) return;
            finished = true; CloseAll();
            completed(new RootCatalogSourceResult(Snapshot(), error, RootRiseOnRegistrySource.CoverageNote, firstStatus, bytes, truncated));
        }
        public void Cancel() { if (finished || cancelled) return; cancelled = true; finished = true; CloseAll(); }
        public void Dispose() { Cancel(); }
    }

    internal sealed class RootUnityPackageOperationRouter : IRootCatalogOperationRouter {
        readonly Func<RootCatalogSnapshot> snapshot;
        readonly string manifest;
        internal RootUnityPackageOperationRouter(Func<RootCatalogSnapshot> snapshot, string manifest) {
            this.snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
            this.manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        }
        public IRootCatalogOperationRequest Start(RootCatalogOperationRequest request) {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var validation = RootCatalogOperationValidation.Validate(request, RootCatalogInstalledReader.Read());
            if (validation != null) throw new InvalidOperationException(validation);
            var add = request.Kind == RootCatalogOperationKind.Remove ? Array.Empty<string>() : new[] { request.PackageId };
            var remove = request.Kind == RootCatalogOperationKind.Remove ? new[] { request.PackageName } : Array.Empty<string>();
            if (PackageJobs.IsRunning) throw new InvalidOperationException("Another package change is still running.");
            var restore = request.Kind == RootCatalogOperationKind.Remove ? null :
                RootRegistryScopes.Install(manifest, RootRegistryScopes.Required(request, snapshot()));
            var result = new RootUnityPackageOperation();
            try {
                PackageJobs.Change(request.Kind + " " + request.PackageName, add, remove, ok => result.Complete(ok, restore));
                return result;
            } catch { restore?.Invoke(); throw; }
        }
        sealed class RootUnityPackageOperation : IRootCatalogOperationRequest {
            public bool IsCompleted { get; private set; }
            public bool IsSuccess { get; private set; }
            public string Error { get; private set; }
            internal void Complete(bool ok, Action restore) {
                IsSuccess = ok;
                if (!ok) {
                    Error = "Package Manager could not apply the package change. See Console for details.";
                    try { restore?.Invoke(); }
                    catch (Exception error) { Error += " Failed to restore registry scopes: " + error.Message; }
                }
                IsCompleted = true;
            }
            public void Cancel() { }
            public void Dispose() { }
        }
    }
}