using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditorInternal;
using UnityEngine;
using System.IO;
using System.Text;
using System.Linq;
using Newtonsoft.Json.Linq;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RiseOn.Core.Editor {
    /// <summary>
    /// The package changes settings pages ask for, one at a time, as Unity's Package Manager window takes one: from the press until the Package Manager is done, every button that changes packages waits, since the Package Manager resolves every package again before anything compiles, and the one pressed spins in place of its text.<br/>
    /// Durable requests reconcile the exact requested state after a domain reload.
    /// </summary>
    public static class PackageJobs {
        [Serializable] sealed class DurableJob { public string id; public string operation; public string phase; public string manifestPath; public bool registryApplied; public bool terminalSuccess; public string terminalMessage; public string[] registryPackages; public string[] packageState; public string[] add; public string[] remove; public long startedUtc; public int timeoutSeconds = 120; public string rollbackPath; public string rollbackSnapshot; public RootRegistryScopes.ManifestChange registryChange; }
        // The button pressed last, by the key its page gave it, which spins while the change it started runs.
        private static string pressed;
        private static object currentJob;
        private static bool ownsRequest;
        // The durable operation currently represented by the in-memory lock. This makes repeated
        // registeredPackages callbacks idempotent instead of tearing down a still-unresolved job.
        private static string durableJobId;

        /// <summary>What runs, such as "Installing LevelPlay"; null while nothing does.</summary>
        public static string Running { get; private set; }

        internal static Func<string> ProjectRoot = () => Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory();

        static string JobPath => Path.Combine(ProjectRoot(), "Library", "RiseOn", "package-job.json");
        static string FailurePath => Path.Combine(ProjectRoot(), "Library", "RiseOn", "package-job-failure.json");
        static string ResultPath => Path.Combine(ProjectRoot(), "Library", "RiseOn", "package-job-result.json");

        public static bool IsRunning => Running != null;

        // Packages asked to go: their classes stay loaded until the domain reloads, which clears this.
        private static readonly HashSet<string> removing = new();

        /// <summary>Whether the package was asked to go, so a page does not take its classes back in the meantime.</summary>
        public static bool Removes(string package) => removing.Contains(package);

        /// <summary>
        /// Adds and removes packages in one request, as Unity's Package Manager window does; <paramref name="done"/> gets whether it worked.<br/>
        /// A failure goes to the Console as "<paramref name="what"/> failed".
        /// </summary>
        public static void Change(string what, string[] add, string[] remove, Action<bool> done = null, object owner = null, UnityEngine.Object rollbackAsset = null, string rollbackSnapshot = null) =>
            ChangeCore(what, add, remove, done, owner, rollbackAsset, rollbackSnapshot, null);

        internal static void ChangeCatalog(string what, string[] add, string[] remove, string manifest, IEnumerable<string> registryPackages, Action<bool> done) {
            var required = registryPackages.ToArray();
            ChangeCore(what, add, remove, done, null, null, null,
                manifest == null || required.Length == 0 ? null : RootRegistryScopes.Capture(manifest, required), manifest, required);
        }

        static void ChangeCore(string what, string[] add, string[] remove, Action<bool> done, object owner, UnityEngine.Object rollbackAsset, string rollbackSnapshot, RootRegistryScopes.ManifestChange registryChange, string manifest = null, string[] registryPackages = null) {
            if (File.Exists(JobPath) && !IsRunning) ReconcilePersisted();
            if (File.Exists(JobPath) && !IsRunning) { done?.Invoke(false); return; }
            if (ownsRequest || durableJobId != null) { done?.Invoke(false); return; }
            if (owner != null && !ReferenceEquals(owner, currentJob) || IsRunning && owner == null) { done?.Invoke(false); return; }
            var durable = new DurableJob { id = Guid.NewGuid().ToString("N"), operation = what, phase = "prepared", manifestPath = manifest, registryPackages = registryPackages, packageState = RegisteredState(), add = add ?? Array.Empty<string>(), remove = remove ?? Array.Empty<string>(), startedUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), rollbackPath = rollbackAsset == null ? null : AssetDatabase.GetAssetPath(rollbackAsset), rollbackSnapshot = rollbackSnapshot, registryChange = registryChange };
            if (owner == null) Begin(what);
            durableJobId = durable.id; ownsRequest = true;
            SessionState.SetString("RiseOn.PackageJobs.LastId", durable.id);
            try { Persist(durable); }
            catch (Exception error) { Debug.LogError($"{what} did not start: durable job could not be saved: {error.Message}"); WriteTerminal(durable, false, "Durable job could not be saved."); Release(); done?.Invoke(false); return; }
            UnityEditor.PackageManager.Requests.AddAndRemoveRequest request;
            try { registryChange?.Apply(); durable.registryApplied = registryChange != null; durable.phase = "dispatched"; Persist(durable); request = StartRequest(add, remove); }
            catch (Exception error) { Debug.LogError($"{what} failed before Package Manager started: {error.Message}"); WriteTerminal(durable, false, "Package Manager request could not start."); Release(); done?.Invoke(false); return; }
            if (remove != null) removing.UnionWith(remove);
            var job = currentJob;
            EditorApplication.CallbackFunction completed = null;
            completed = () => Wait(request, durable, remove, what, done, completed, job);
            EditorApplication.update += completed;

            static void Wait(UnityEditor.PackageManager.Requests.AddAndRemoveRequest request, DurableJob durable, string[] remove, string what, Action<bool> done, EditorApplication.CallbackFunction completed, object job) {
                if (currentJob != job) {
                    EditorApplication.update -= completed;
                    return;
                }
                if (!request.IsCompleted) {
                    // Do not unlock an in-flight UPM mutation: its outcome is still unknown.
                    return;
                }

                var worked = request.Status is StatusCode.Success;
                if (worked && (!PackageStateReached(durable) || !ManifestStateReached(durable))) {
                    if (!TimedOut(durable)) return;
                    worked = false;
                }
                EditorApplication.update -= completed;
                if (!worked) {
                    if (remove != null) removing.ExceptWith(remove);
                    Debug.LogError($"{what} failed: {request.Error?.message ?? "Package state did not settle before the durable timeout."}");
                }
                worked = WriteTerminal(durable, worked, worked ? null : request.Error?.message ?? "Package state did not settle before the durable timeout.", request.Status != StatusCode.Success && durable.packageState.SequenceEqual(RegisteredState()));
                Release(); done?.Invoke(worked);
            }
        }

        /// <summary>
        /// For an SDK's own way of changing packages, such as AppLovin's, which edits the manifest and resolves: the button pressed spins, with <paramref name="what"/> on hover, until <see cref="End"/>, or until the Package Manager registers the packages again.
        /// </summary>
        public static object Begin(string what) {
            if (File.Exists(JobPath) && !IsRunning) ReconcilePersisted();
            if (File.Exists(JobPath)) return null;
            if (IsRunning) return null;
            currentJob = new object();
            ownsRequest = false;
            Running = what;
            InternalEditorUtility.RepaintAllViews();
            return currentJob;
        }

        /// <summary>Marks the button pressed as busy while a change's versions are read, which takes seconds; the change itself then takes over.</summary>
        internal static IDisposable Reading() {
            var button = pressed;
            return new ReadingLease(Begin("Reading package versions"), button);
        }

        private sealed class ReadingLease : IDisposable {
            private readonly object job;
            private readonly string button;

            internal ReadingLease(object job, string button) {
                this.job    = job;
                this.button = button;
            }

            public void Dispose() {
                // Another change was running already.
                if (job == null || job != currentJob) return;

                End();
                pressed = button;
            }
        }

        public static void End() {
            // Only an external SDK lease can be released by its caller. A UPM request owns
            // its journal until terminal persistence, including across a domain reload.
            if (ownsRequest || durableJobId != null) return;
            Release();
        }

        static void Release() {
            currentJob = null;
            ownsRequest = false;
            durableJobId = null;
            Running = null;
            pressed = null;
            InternalEditorUtility.RepaintAllViews();
        }

        /// <summary>
        /// A button that starts a package change, true when clicked: off while a change runs, the one that started it spinning meanwhile, with its text beside the spinner where the button has room, and what runs on hover.<br/>
        /// <paramref name="key"/> names the button on its page, such as the package and the button's text, so it spins again when the page draws it next.
        /// </summary>
        public static bool Button(Rect rect, GUIContent label, string key, bool enabled = true, GUIStyle style = null) {
            style ??= EditorStyles.miniButton;
            if (Spins(key)) {
                var content = Spinning(rect, label, style);
                EditorGUIUtility.SetIconSize(new Vector2(Section.IconSize, Section.IconSize));
                using (new EditorGUI.DisabledScope(true)) GUI.Button(rect, content, style);
                EditorGUIUtility.SetIconSize(Vector2.zero);
                // Over the disabled button, which shows no tooltip of its own.
                GUI.Label(rect, new GUIContent("", Running));
                return false;
            }

            using (new EditorGUI.DisabledScope(!enabled || IsRunning)) {
                if (!GUI.Button(rect, label, style)) return false;
            }

            pressed = key;
            return true;
        }

        /// <summary>Marks a control other than <see cref="Button"/> as the one starting a change, such as a version picked from a drop-down, so <see cref="Spins"/> says it spins.</summary>
        public static void Press(string key) {
            pressed = key;
        }

        /// <summary>Whether the control of <paramref name="key"/> started the change that runs.</summary>
        public static bool Spins(string key) => IsRunning && pressed == key;

        /// <summary>The spinner, with <paramref name="label"/>'s text where <paramref name="rect"/> has room for both in <paramref name="style"/> at an icon size of <see cref="Section.IconSize"/>, which the caller sets as it draws it.</summary>
        public static GUIContent Spinning(Rect rect, GUIContent label, GUIStyle style) {
            var both = SpinnerUtility.Content(label.text);
            EditorGUIUtility.SetIconSize(new Vector2(Section.IconSize, Section.IconSize));
            var fits = style.CalcSize(both).x <= rect.width;
            EditorGUIUtility.SetIconSize(Vector2.zero);
            return fits ? both : SpinnerUtility.Content("");
        }

        [InitializeOnLoadMethod]
        private static void Watch() {
            // Only the project Editor owns the manifest and its recovery journal.
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            ReconcilePersisted();
            Events.registeredPackages += _ => {
                if (IsRunning && !ownsRequest) {
                    if (durableJobId == null) Release();
                    else ReconcilePersisted();
                }
            };
        }

        internal static Func<string[], string[], UnityEditor.PackageManager.Requests.AddAndRemoveRequest> StartRequest = (add, remove) => Client.AddAndRemove(add, remove);
        internal static Action<string, string> WriteDurable = WriteAtomic;
        static void WriteAtomic(string path, string value) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var staged = path + "." + Guid.NewGuid().ToString("N") + ".staged";
            try {
                using (var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                    var bytes = new UTF8Encoding(false).GetBytes(value);
                    stream.Write(bytes, 0, bytes.Length); stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(staged, path, null); else File.Move(staged, path);
            }
            finally { if (File.Exists(staged)) File.Delete(staged); }
        }
        // Inline Unity serialization materializes null nested classes. A no-op scope change must
        // remain null across a reload, otherwise recovery treats it as a manifest write.
        static string SerializeJob(DurableJob job) =>
            JObject.FromObject(job, Newtonsoft.Json.JsonSerializer.Create()).ToString(Newtonsoft.Json.Formatting.None);
        static void Persist(DurableJob job) => WriteDurable(JobPath, SerializeJob(job));
        static void ClearPersisted() { try { if (File.Exists(JobPath)) File.Delete(JobPath); } catch { } }
        internal static void ReconcilePersisted() {
            DurableJob loaded = null;
            try {
                if (!File.Exists(JobPath)) { return; }
                var job = JObject.Parse(File.ReadAllText(JobPath, Encoding.UTF8), new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error }).ToObject<DurableJob>(Newtonsoft.Json.JsonSerializer.Create());
                if (job == null || string.IsNullOrEmpty(job.operation) || !Guid.TryParseExact(job.id, "N", out _))
                    throw new InvalidDataException("The durable package job is invalid; its file was retained.");
                loaded = job;
                if (currentJob != null || IsRunning) {
                    // A second callback must reuse the existing durable reconciliation. Never call
                    // release here: the requested state has not yet been observed.
                    if (ownsRequest || string.Equals(durableJobId, job.id, StringComparison.Ordinal)) return;
                    return;
                }
                Running = job.operation + " (reconciling)";
                currentJob = new object(); ownsRequest = false;
                durableJobId = job.id;
                removing.UnionWith(job.remove ?? Array.Empty<string>());
                if (!RecoveryPathIsLocal(job)) { Fail(job, "The durable job belongs to a different project path; no rollback was attempted.", false); return; }
                if (job.phase == "terminal") { WriteTerminal(job, job.terminalSuccess, job.terminalMessage, false); Release(); return; }
                if (job.phase == "prepared") { Fail(job, "The package request was interrupted before dispatch.", true); return; }
                if (job.phase != "dispatched") { Fail(job, "The durable job has no supported dispatch phase; no rollback was attempted."); return; }
                // Registered packages alone can be stale after restart. The current manifest
                // must still request this exact operation and retain its registry configuration.
                if (PackageStateReached(job) && ManifestStateReached(job) && !EditorApplication.isCompiling) { WriteTerminal(job, true, null); Release(); return; }
                if (TimedOut(job)) { Fail(job, "Package Manager job exceeded its durable timeout during reload reconciliation."); return; }
                var reconciliation = currentJob;
                EditorApplication.CallbackFunction poll = null;
                poll = () => {
                    if (currentJob != reconciliation) { EditorApplication.update -= poll; return; }
                    if (!IsRunning) { EditorApplication.update -= poll; return; }
                    if (PackageStateReached(job) && ManifestStateReached(job) && !EditorApplication.isCompiling) { EditorApplication.update -= poll; WriteTerminal(job, true, null); Release(); return; }
                    if (PackageFailureDetected(job)) { EditorApplication.update -= poll; Fail(job, "Package Manager left the requested manifest/lock state unresolved after reload."); return; }
                };
                EditorApplication.update += poll;
            } catch (Exception error) {
                if (loaded != null) Fail(loaded, "Could not reconcile the durable Package Manager job: " + error.Message);
                else {
                    Running = "Package job recovery required"; currentJob = new object(); durableJobId = "invalid";
                    Debug.LogError("Could not read the durable package job; the journal was retained: " + error.Message);
                }
            }
        }
        static bool RecoveryPathIsLocal(DurableJob job) {
            if (string.IsNullOrEmpty(job.manifestPath)) return job.registryChange == null;
            var expected = Path.GetFullPath(Path.Combine(ProjectRoot(), "Packages", "manifest.json"));
            return string.Equals(Path.GetFullPath(job.manifestPath), expected, StringComparison.OrdinalIgnoreCase) &&
                (job.registryChange == null || string.Equals(Path.GetFullPath(job.registryChange.path), expected, StringComparison.OrdinalIgnoreCase));
        }
        static bool ManifestStateReached(DurableJob job) {
            if (string.IsNullOrEmpty(job.manifestPath)) return true;
            try {
                var original = File.ReadAllText(job.manifestPath);
                var json = JObject.Parse(original, new Newtonsoft.Json.Linq.JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                // A routing no-op still has an expected source policy. Revalidate the full
                // required closure after dispatch/reload without changing concurrent files.
                if (job.registryPackages != null && RootRegistryScopes.Prepare(original, job.registryPackages) != original) return false;
                // A catalog add with no evidence of its source cannot be confirmed.
                if (job.registryPackages == null && job.registryChange == null && (job.add?.Length ?? 0) > 0) return false;
                var dependencies = json["dependencies"] as JObject;
                return (job.add ?? Array.Empty<string>()).All(value => {
                    if (value.StartsWith("file:", StringComparison.Ordinal)) {
                        var expected = LocalPath(value, ProjectRoot());
                        var metadata = JObject.Parse(File.ReadAllText(Path.Combine(expected, "package.json")));
                        var local = PackageInfo.GetAllRegisteredPackages().FirstOrDefault(info => info.source == PackageSource.Local &&
                            info.name == (string)metadata["name"] && info.version == (string)metadata["version"] &&
                            string.Equals(Path.GetFullPath(info.resolvedPath).TrimEnd('/', '\\'), expected, StringComparison.OrdinalIgnoreCase));
                        var declared = (string)dependencies?[local?.name ?? ""];
                        return declared != null && declared.StartsWith("file:", StringComparison.Ordinal) &&
                            string.Equals(LocalPath(declared, Path.GetDirectoryName(job.manifestPath)), expected, StringComparison.OrdinalIgnoreCase);
                    }
                    var split = value.IndexOf('@');
                    if (split <= 0) return false;
                    var name = value.Substring(0, split);
                    var installed = PackageInfo.FindForPackageName(name);
                    var route = (json["scopedRegistries"] as JArray ?? new JArray()).OfType<JObject>()
                        .SelectMany(row => (row["scopes"] as JArray ?? new JArray()).Values<string>()
                            .Where(scope => !string.IsNullOrEmpty(scope) && (name == scope || name.StartsWith(scope + ".", StringComparison.Ordinal)))
                            .Select(scope => new { scope, url = (string)row["url"] }))
                        .OrderByDescending(row => row.scope.Length).FirstOrDefault()?.url;
                    return (string)dependencies?[name] == value.Substring(split + 1) && installed?.source == PackageSource.Registry &&
                        (route == null || string.Equals(route.TrimEnd('/'), installed.registry?.url?.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));
                }) && (job.remove ?? Array.Empty<string>()).All(value => dependencies?[value] == null) && (job.registryChange == null || job.registryChange.IsCurrent());
            } catch { return false; }
        }
        static string LocalPath(string request, string relativeTo) {
            var path = request.Substring(5).Trim();
            return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(relativeTo, path)).TrimEnd('/', '\\');
        }
        static bool PackageStateReached(DurableJob job) {
            return (job.add ?? Array.Empty<string>()).All(value => MatchesRequested(value))
                && (job.remove ?? Array.Empty<string>()).All(value => UnityEditor.PackageManager.PackageInfo.FindForPackageName(value) == null);
        }
        static string[] RegisteredState() => PackageInfo.GetAllRegisteredPackages().Where(info => info != null)
            .Select(info => info.name + "\n" + info.version + "\n" + info.packageId + "\n" + info.resolvedPath).OrderBy(value => value, StringComparer.Ordinal).ToArray();
        internal static bool MatchesVersion(string requested, string name, string version, string packageId) {
            if (string.IsNullOrEmpty(name)) return false;
            // Compare the requested identity, not a prefix or merely package presence.
            return requested == name || requested == name + "@" + version || requested == packageId;
        }
        static bool MatchesRequested(string requested) {
            if (requested.StartsWith("file:", StringComparison.Ordinal)) {
                var projectRoot = ProjectRoot();
                var relative = requested.Substring(5).Trim();
                var path = Path.GetFullPath(Path.IsPathRooted(relative) ? relative : Path.Combine(projectRoot, relative)).TrimEnd('/', '\\');
                return UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(info => string.Equals(Path.GetFullPath(info.resolvedPath).TrimEnd('/', '\\'), path, StringComparison.OrdinalIgnoreCase));
            }
            return UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(info => MatchesVersion(requested, info.name, info.version, info.packageId));
        }
        static bool TimedOut(DurableJob job) => DateTimeOffset.UtcNow.ToUnixTimeSeconds() - job.startedUtc >= Math.Max(1, job.timeoutSeconds);
        static bool PackageFailureDetected(DurableJob job) => TimedOut(job);
        static void Fail(DurableJob job, string message, bool rollback = false) {
            foreach (var package in job.remove ?? Array.Empty<string>()) removing.Remove(package);
            try { Directory.CreateDirectory(Path.GetDirectoryName(FailurePath)); File.WriteAllText(FailurePath, JsonUtility.ToJson(new Failure { id = job.id, operation = job.operation, message = message, utc = DateTimeOffset.UtcNow.ToUnixTimeSeconds() }), Encoding.UTF8); } catch { }
            WriteTerminal(job, false, message, rollback);
            Debug.LogError($"{job.operation} failed after reload: {message}");
            Release();
        }
        static bool WriteTerminal(DurableJob job, bool success, string message, bool rollback = true) {
            bool recovery = !success && (!rollback || job.registryChange != null && !job.registryApplied);
            if (recovery) message += " Mutation ownership or final package state is unproven; configuration and recovery images were retained.";
            if (!success && rollback && job.registryApplied && job.registryChange != null) {
                try { job.registryChange.Restore(); }
                catch (Exception failure) { recovery = true; message += " Registry scope rollback failed: " + failure.Message; }
            }
            if (!success && rollback && !string.IsNullOrEmpty(job.rollbackPath)) {
                try {
                    var asset = AssetDatabase.LoadMainAssetAtPath(job.rollbackPath);
                    if (asset == null) throw new InvalidOperationException("Rollback asset was not found.");
                    EditorJsonUtility.FromJsonOverwrite(job.rollbackSnapshot, asset); EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset);
                } catch (Exception failure) { recovery = true; message += " Rollback failed: " + failure.GetType().Name; }
            }
            try {
                // Save recovery images before replacing the terminal receipt or retiring the
                // active journal. Failure of either write leaves the original journal intact.
                if (recovery) {
                    var recoveryPath = Path.Combine(Path.GetDirectoryName(JobPath), "package-job-recovery-" + job.id + ".json");
                    WriteAtomic(recoveryPath, SerializeJob(job));
                    message += " Recovery snapshot: " + recoveryPath;
                }
                job.phase = "terminal"; job.terminalSuccess = success; job.terminalMessage = message;
                if (File.Exists(JobPath)) Persist(job);
                WriteAtomic(ResultPath, JsonUtility.ToJson(new Terminal { id = job.id, operation = job.operation, success = success, message = message, utc = DateTimeOffset.UtcNow.ToUnixTimeSeconds() }));
                ClearPersisted();
            }
            catch (Exception failure) { Debug.LogError("Package terminal receipt could not be saved; journal retained at '" + JobPath + "'. Resolve the filesystem error, then refresh to reconcile: " + failure.Message); return false; }
            return success;
        }
        public static ActionResult LastResult() {
            if (IsRunning) return new ActionResult { status = "busy", errorCode = "busy", message = "Package Manager is still running." };
            if (File.Exists(JobPath)) return new ActionResult { status = "partialFailure", errorCode = "packageRecoveryRequired", message = "The durable package job at '" + JobPath + "' requires reconciliation. Resolve any logged manifest conflict, then refresh." };
            if (!File.Exists(ResultPath)) return new ActionResult { status = "notFound", errorCode = "notFound", message = "No terminal package result is available." };
            var result = JsonUtility.FromJson<Terminal>(File.ReadAllText(ResultPath, Encoding.UTF8));
            if (result.id != SessionState.GetString("RiseOn.PackageJobs.LastId", result.id)) return new ActionResult { status = "partialFailure", errorCode = "packageReceiptMissing", message = "The latest package job has no matching terminal receipt." };
            return result.success ? new ActionResult { status = "applied", changed = true, message = result.id + ": " + result.operation } : new ActionResult { status = "partialFailure", errorCode = "packageJobFailed", message = result.id + ": " + result.message };
        }
        [Serializable] sealed class Terminal { public string id; public string operation; public bool success; public string message; public long utc; }
        [Serializable] sealed class Failure { public string id; public string operation; public string message; public long utc; }
    }
}