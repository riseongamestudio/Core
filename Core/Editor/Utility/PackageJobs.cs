using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditorInternal;
using UnityEngine;
using System.IO;
using System.Text;
using System.Linq;

namespace RiseOn.Utility.Editor {
    /// <summary>
    /// The package changes settings pages ask for, one at a time, as Unity's Package Manager window takes one: from the press until the Package Manager is done, every button that changes packages waits, since the Package Manager resolves every package again before anything compiles, and the one pressed spins in place of its text.<br/>
    /// Durable requests reconcile the exact requested state after a domain reload.
    /// </summary>
    public static class PackageJobs {
        [Serializable] sealed class DurableJob { public string id; public string operation; public string[] add; public string[] remove; public long startedUtc; public int timeoutSeconds = 120; public string rollbackPath; public string rollbackSnapshot; }
        // The button pressed last, by the key its page gave it, which spins while the change it started runs.
        private static string pressed;
        private static object currentJob;
        private static bool ownsRequest;
        // The durable operation currently represented by the in-memory lock. This makes repeated
        // registeredPackages callbacks idempotent instead of tearing down a still-unresolved job.
        private static string durableJobId;

        /// <summary>What runs, such as "Installing LevelPlay"; null while nothing does.</summary>
        public static string Running { get; private set; }

        static string JobPath => Path.Combine(Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory(), "Library", "RiseOn", "package-job.json");
        static string FailurePath => Path.Combine(Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory(), "Library", "RiseOn", "package-job-failure.json");
        static string ResultPath => Path.Combine(Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory(), "Library", "RiseOn", "package-job-result.json");

        public static bool IsRunning => Running != null;

        // Packages asked to go: their classes stay loaded until the domain reloads, which clears this.
        private static readonly HashSet<string> removing = new();

        /// <summary>Whether the package was asked to go, so a page does not take its classes back in the meantime.</summary>
        public static bool Removes(string package) => removing.Contains(package);

        /// <summary>
        /// Adds and removes packages in one request, as Unity's Package Manager window does; <paramref name="done"/> gets whether it worked.<br/>
        /// A failure goes to the Console as "<paramref name="what"/> failed".
        /// </summary>
        public static void Change(string what, string[] add, string[] remove, Action<bool> done = null, object owner = null, UnityEngine.Object rollbackAsset = null, string rollbackSnapshot = null) {
            if (owner != null && !ReferenceEquals(owner, currentJob) || IsRunning && owner == null) { done?.Invoke(false); return; }
            var durable = new DurableJob { id = Guid.NewGuid().ToString("N"), operation = what, add = add ?? Array.Empty<string>(), remove = remove ?? Array.Empty<string>(), startedUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), rollbackPath = rollbackAsset == null ? null : AssetDatabase.GetAssetPath(rollbackAsset), rollbackSnapshot = rollbackSnapshot };
            SessionState.SetString("RiseOn.PackageJobs.LastId", durable.id);
            try { Persist(durable); }
            catch (Exception error) { Debug.LogError($"{what} did not start: durable job could not be saved: {error.Message}"); WriteTerminal(durable, false, "Durable job could not be saved."); if (owner != null) End(); done?.Invoke(false); return; }
            UnityEditor.PackageManager.Requests.AddAndRemoveRequest request;
            try { request = StartRequest(add, remove); }
            catch (Exception error) { if (owner != null) End(); else ClearPersisted(); Debug.LogError($"{what} failed before Package Manager started: {error.Message}"); WriteTerminal(durable, false, "Package Manager request could not start."); done?.Invoke(false); return; }
            if (remove != null) removing.UnionWith(remove);
            if (owner == null) Begin(what);
            durableJobId = durable.id;
            ownsRequest = true;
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
                if (worked && !PackageStateReached(durable)) {
                    if (!TimedOut(durable)) return;
                    worked = false;
                }
                EditorApplication.update -= completed;
                if (!worked) {
                    if (remove != null) removing.ExceptWith(remove);
                    Debug.LogError($"{what} failed: {request.Error?.message ?? "Package state did not settle before the durable timeout."}");
                }
                worked = WriteTerminal(durable, worked, worked ? null : request.Error?.message ?? "Package state did not settle before the durable timeout.");
                End(); done?.Invoke(worked);
            }
        }

        /// <summary>
        /// For an SDK's own way of changing packages, such as AppLovin's, which edits the manifest and resolves: the button pressed spins, with <paramref name="what"/> on hover, until <see cref="End"/>, or until the Package Manager registers the packages again.
        /// </summary>
        public static object Begin(string what) {
            if (IsRunning) return null;
            currentJob = new object();
            ownsRequest = false;
            Running = what;
            InternalEditorUtility.RepaintAllViews();
            return currentJob;
        }

        public static void End() {
            currentJob = null;
            ownsRequest = false;
            durableJobId = null;
            Running = null;
            pressed = null;
            InternalEditorUtility.RepaintAllViews();
            ClearPersisted();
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
            ReconcilePersisted();
            Events.registeredPackages += _ => {
                if (IsRunning && !ownsRequest) ReconcilePersisted();
            };
        }

        internal static Func<string[], string[], UnityEditor.PackageManager.Requests.AddAndRemoveRequest> StartRequest = (add, remove) => Client.AddAndRemove(add, remove);
        internal static Action<string, string> WriteDurable = WriteAtomic;
        static void WriteAtomic(string path, string value) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var staged = path + ".staged";
            try { File.WriteAllText(staged, value, new UTF8Encoding(false)); if (File.Exists(path)) File.Replace(staged, path, null); else File.Move(staged, path); }
            finally { if (File.Exists(staged)) File.Delete(staged); }
        }
        static void Persist(DurableJob job) => WriteDurable(JobPath, JsonUtility.ToJson(job));
        static void ClearPersisted() { try { if (File.Exists(JobPath)) File.Delete(JobPath); } catch { } }
        internal static void ReconcilePersisted() {
            DurableJob loaded = null;
            try {
                if (!File.Exists(JobPath)) { return; }
                var job = loaded = JsonUtility.FromJson<DurableJob>(File.ReadAllText(JobPath, Encoding.UTF8));
                if (job == null || string.IsNullOrEmpty(job.operation)) { ClearPersisted(); return; }
                if (currentJob != null || IsRunning) {
                    // A second callback must reuse the existing durable reconciliation. Never call
                    // End here: it deletes the receipt and unlocks the project before the requested
                    // state has been observed.
                    if (ownsRequest || string.Equals(durableJobId, job.id, StringComparison.Ordinal)) return;
                    return;
                }
                Running = job.operation + " (reconciling)";
                currentJob = new object(); ownsRequest = false;
                durableJobId = job.id;
                removing.UnionWith(job.remove ?? Array.Empty<string>());
                if (TimedOut(job)) { Fail(job, "Package Manager job exceeded its durable timeout during reload reconciliation."); return; }
                var reconciliation = currentJob;
                EditorApplication.CallbackFunction poll = null;
                poll = () => {
                    if (currentJob != reconciliation) { EditorApplication.update -= poll; return; }
                    if (!IsRunning) { EditorApplication.update -= poll; return; }
                if (PackageStateReached(job) && !EditorApplication.isCompiling) { EditorApplication.update -= poll; WriteTerminal(job, true, null); End(); return; }
                    if (PackageFailureDetected(job)) { EditorApplication.update -= poll; Fail(job, "Package Manager left the requested manifest/lock state unresolved after reload."); return; }
                };
                EditorApplication.update += poll;
            } catch (Exception error) {
                if (loaded != null) Fail(loaded, "Could not reconcile the durable Package Manager job: " + error.Message);
                else ClearPersisted();
            }
        }
        static bool PackageStateReached(DurableJob job) {
            return (job.add ?? Array.Empty<string>()).All(value => MatchesRequested(value))
                && (job.remove ?? Array.Empty<string>()).All(value => UnityEditor.PackageManager.PackageInfo.FindForPackageName(value) == null);
        }
        internal static bool MatchesVersion(string requested, string name, string version, string packageId) {
            if (string.IsNullOrEmpty(name)) return false;
            // Compare the requested identity, not a prefix or merely package presence.
            return requested == name || requested == name + "@" + version || requested == packageId;
        }
        static bool MatchesRequested(string requested) {
            if (requested.StartsWith("file:", StringComparison.Ordinal)) {
                var projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory();
                var relative = requested.Substring(5).Trim();
                var path = Path.GetFullPath(Path.IsPathRooted(relative) ? relative : Path.Combine(projectRoot, relative)).TrimEnd('/', '\\');
                return UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(info => string.Equals(Path.GetFullPath(info.resolvedPath).TrimEnd('/', '\\'), path, StringComparison.OrdinalIgnoreCase));
            }
            return UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(info => MatchesVersion(requested, info.name, info.version, info.packageId));
        }
        static bool TimedOut(DurableJob job) => DateTimeOffset.UtcNow.ToUnixTimeSeconds() - job.startedUtc >= Math.Max(1, job.timeoutSeconds);
        static bool PackageFailureDetected(DurableJob job) => TimedOut(job);
        static void Fail(DurableJob job, string message) {
            foreach (var package in job.remove ?? Array.Empty<string>()) removing.Remove(package);
            try { Directory.CreateDirectory(Path.GetDirectoryName(FailurePath)); File.WriteAllText(FailurePath, JsonUtility.ToJson(new Failure { id = job.id, operation = job.operation, message = message, utc = DateTimeOffset.UtcNow.ToUnixTimeSeconds() }), Encoding.UTF8); } catch { }
            WriteTerminal(job, false, message);
            Debug.LogError($"{job.operation} failed after reload: {message}");
            currentJob = null; ownsRequest = false; durableJobId = null; Running = null; pressed = null; ClearPersisted(); InternalEditorUtility.RepaintAllViews();
        }
        static bool WriteTerminal(DurableJob job, bool success, string message) {
            if (!success && !string.IsNullOrEmpty(job.rollbackPath)) {
                try {
                    var asset = AssetDatabase.LoadMainAssetAtPath(job.rollbackPath);
                    if (asset == null) throw new InvalidOperationException("Rollback asset was not found.");
                    EditorJsonUtility.FromJsonOverwrite(job.rollbackSnapshot, asset); EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset);
                } catch (Exception failure) { message += " Rollback failed: " + failure.GetType().Name; }
            }
            try { WriteAtomic(ResultPath, JsonUtility.ToJson(new Terminal { id = job.id, operation = job.operation, success = success, message = message, utc = DateTimeOffset.UtcNow.ToUnixTimeSeconds() })); }
            catch (Exception failure) { Debug.LogError("Package terminal receipt could not be saved: " + failure.GetType().Name); return false; }
            return success;
        }
        public static ActionResult LastResult() {
            if (IsRunning) return new ActionResult { status = "busy", errorCode = "busy", message = "Package Manager is still running." };
            if (!File.Exists(ResultPath)) return new ActionResult { status = "notFound", errorCode = "notFound", message = "No terminal package result is available." };
            var result = JsonUtility.FromJson<Terminal>(File.ReadAllText(ResultPath, Encoding.UTF8));
            if (result.id != SessionState.GetString("RiseOn.PackageJobs.LastId", result.id)) return new ActionResult { status = "partialFailure", errorCode = "packageReceiptMissing", message = "The latest package job has no matching terminal receipt." };
            return result.success ? new ActionResult { status = "applied", changed = true, message = result.id + ": " + result.operation } : new ActionResult { status = "partialFailure", errorCode = "packageJobFailed", message = result.id + ": " + result.message };
        }
        [Serializable] sealed class Terminal { public string id; public string operation; public bool success; public string message; public long utc; }
        [Serializable] sealed class Failure { public string id; public string operation; public string message; public long utc; }
    }
}