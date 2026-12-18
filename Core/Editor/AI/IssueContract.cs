using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Editor {
    public enum IssueSeverity { Info, Warning, Error }
    public enum IssueFixKind { Mutation, EditRequired, Navigation, ExternalStep }
    public enum ActionKind { Mutation, Edit, Navigation, ExternalStep }

    [Serializable]
    public sealed class IssueFix {
        public string actionId;
        public IssueFixKind kind;
        public string inputJson;
        public IssueFix() { }
        public IssueFix(string id, IssueFixKind kind, string inputJson = null) { actionId = id; this.kind = kind; this.inputJson = inputJson; }
    }

    [Serializable]
    public sealed class IssueEditLocator {
        public string subject;
        public string key;
        public string settingsPath;
        public IssueEditLocator() { }
        public IssueEditLocator(string subject, string key, string settingsPath = null) { this.subject = subject; this.key = key; this.settingsPath = settingsPath; }
    }

    /// <summary>Stable, serializable setup diagnostic shared by settings UI and the AI CLI.</summary>
    [Serializable]
    public sealed class IssueDescriptor {
        public string id;
        public string ruleId;
        public IssueSeverity severity;
        public bool blocking;
        public string target;
        public string message;
        public string scope = "settings";
        public string subject;
        public IssueEditLocator edit;
        public List<IssueFix> fixes = new();

        public IssueDescriptor() { }
        public IssueDescriptor(string id, string ruleId, IssueSeverity severity, bool blocking, string target, string message,
            IssueEditLocator edit = null, IEnumerable<IssueFix> fixes = null) : this(id, ruleId, severity, blocking, target, message, edit?.subject, edit, fixes) { }
        public IssueDescriptor(string id, string ruleId, IssueSeverity severity, bool blocking, string target, string message,
            string subject, IssueEditLocator edit = null, IEnumerable<IssueFix> fixes = null) {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Issue id is required", nameof(id));
            if (string.IsNullOrWhiteSpace(ruleId)) throw new ArgumentException("Issue rule is required", nameof(ruleId));
            this.id = id; this.ruleId = ruleId; this.severity = severity; this.blocking = blocking;
            this.target = string.IsNullOrWhiteSpace(target) ? "all" : target;
            this.scope = blocking || !string.Equals(this.target, "all", StringComparison.OrdinalIgnoreCase) ? "build" : "settings";
            this.message = message ?? string.Empty; this.subject = string.IsNullOrWhiteSpace(subject) ? id : subject; this.edit = edit;
            if (fixes != null) this.fixes = fixes.Where(x => x != null).ToList();
        }

        public bool Concerns(BuildTarget buildTarget) => target == "NoTarget" || string.Equals(target, "all", StringComparison.OrdinalIgnoreCase) || string.Equals(target, buildTarget.ToString(), StringComparison.OrdinalIgnoreCase);

        public void Draw() {
            var type = severity == IssueSeverity.Error || blocking ? MessageType.Error : severity == IssueSeverity.Info ? MessageType.Info : MessageType.Warning;
            var choices = fixes.Where(CanApplyFix).ToArray();
            var buttons = choices.Select(fix => (new GUIContent(fix.kind == IssueFixKind.Mutation ? "Fix" : "Open"), true)).ToList();
            if (edit != null) buttons.Add((new GUIContent("Edit"), true));
            var picked = HelpBoxUtility.Draw((string.IsNullOrEmpty(target) || target == "NoTarget" ? "" : target + ": ") + message, type, buttons.ToArray());
            if (picked >= 0 && picked < choices.Length) {
                var fix = choices[picked];
                _ = IssueService.RunFromEditorAsync(fix.actionId, fix.inputJson ?? "{}");
            } else if (edit != null && picked == choices.Length) {
                if (!string.IsNullOrEmpty(edit.settingsPath)) SettingsService.OpenProjectSettings(edit.settingsPath);
                var path = AssetDatabase.GUIDToAssetPath(edit.subject);
                var asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset != null) { Selection.activeObject = asset; SettingsFocus.Request(asset, edit.key); }
            }
        }

        internal static bool CanApplyFix(IssueFix fix) {
            if (!ProviderRegistry.TryGetAction(fix.actionId, out var action)) return false;
            return fix.kind == IssueFixKind.Mutation && (fix.inputJson != null || !HasInput(action.Descriptor.inputSchema))
                || fix.kind is IssueFixKind.Navigation or IssueFixKind.ExternalStep && !Application.isBatchMode;
        }

        internal static bool HasInput(string schema) {
            try { return JObject.Parse(string.IsNullOrWhiteSpace(schema) ? "{}" : schema).Properties().Any(); }
            catch { return true; }
        }

        public static void Draw(IEnumerable<IssueDescriptor> issues) { foreach (var issue in issues ?? Array.Empty<IssueDescriptor>()) issue.Draw(); }
        public static string StableId(string provider, string value, string suffix = "") => (provider + "/" + value + "/" + suffix).ToLowerInvariant().Replace(" ", "-");
    }

    [Serializable]
    public sealed class IssueSnapshot {
        public int schemaVersion = 1;
        public bool complete = true;
        public List<ProviderSnapshot> providers = new();
        public List<IssueDescriptor> issues = new();
        public List<string> providerErrors = new();
        public List<string> unavailableProviders = new();
    }

    [Serializable]
    public sealed class ProviderSnapshot {
        public string id;
        public string displayName;
        public ProviderSnapshot() { }
        public ProviderSnapshot(string id, string displayName) { this.id = id; this.displayName = displayName; }
    }

    [Serializable]
    public sealed class ActionDescriptor {
        public string id;
        public string description;
        public string inputSchema = "{}";
        public ActionKind kind;
        public string sideEffects;
        public bool headless = true;
        public bool undo;
        public bool requiresRequestId;
        public bool asynchronous;
        public bool requiresRecompile;
    }

    public interface IIssueProvider {
        string Id { get; }
        string DisplayName { get; }
        IEnumerable<IssueDescriptor> Collect(IssueCollectContext context);
    }

    public sealed class IssueCollectContext {
        public BuildTarget Target { get; }
        public string Pack { get; }
        public string Scope { get; }
        public bool IncludeInfo { get; }
        public IssueCollectContext(BuildTarget target, string pack = null, string scope = "all", bool includeInfo = false) { Target = target; Pack = pack; Scope = scope; IncludeInfo = includeInfo; }
    }
}