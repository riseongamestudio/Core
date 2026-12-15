using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace RiseOn.Utility.Editor {
    [Serializable]
    public sealed class ActionPlan {
        public string actionId;
        public string inputJson;
        public string revision;
        public string inputHash;
        public string secretToken;
        public List<FileChange> changes = new();
        public bool requiresRecompile;
        public string[] warnings = Array.Empty<string>();
    }

    [Serializable]
    public sealed class FileChange {
        public string path;
        public string beforeHash;
        public string afterHash;
        public string operation;
        public FileChange() { }
        public FileChange(string path, string beforeHash, string afterHash, string operation) { this.path = path; this.beforeHash = beforeHash; this.afterHash = afterHash; this.operation = operation; }
    }

    [Serializable]
    public sealed class ActionResult {
        public string status;
        public bool changed;
        public List<FileChange> changes = new();
        public IssueSnapshot issuesBefore;
        public IssueSnapshot issuesAfter;
        public bool requiresRecompile;
        public bool undo;
        public bool rollback;
        public string[] warnings = Array.Empty<string>();
        public string errorCode;
        public string message;
    }

    public interface IUtilityAction {
        ActionDescriptor Descriptor { get; }
        ActionPlan Preview(string inputJson);
        ActionResult Apply(ActionPlan plan, string expectedRevision);
    }

    public interface ITypedUtilityAction : IUtilityAction {
        Type InputType { get; }
        string GeneratedSchema { get; }
    }

    public static class ProviderRegistry {
        static readonly Dictionary<string, IIssueProvider> providers = new(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, IUtilityAction> actions = new(StringComparer.OrdinalIgnoreCase);
        static bool builtIns;

        public static IReadOnlyCollection<IIssueProvider> Providers { get { EnsureBuiltIns(); return providers.Values.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray(); } }
        public static IReadOnlyCollection<IUtilityAction> Actions { get { EnsureBuiltIns(); return actions.Values.OrderBy(x => x.Descriptor.id, StringComparer.Ordinal).ToArray(); } }

        public static void Register(IIssueProvider provider) {
            if (provider == null || string.IsNullOrWhiteSpace(provider.Id)) throw new ArgumentException("Provider id is required", nameof(provider));
            if (providers.ContainsKey(provider.Id)) throw new InvalidOperationException("Duplicate provider id: " + provider.Id);
            providers.Add(provider.Id, provider);

        }
        public static void Register(IIssueProvider provider, params IUtilityAction[] suppliedActions) {
            var batch = suppliedActions ?? Array.Empty<IUtilityAction>();
            if (provider == null || providers.ContainsKey(provider.Id)) throw new InvalidOperationException("Duplicate or missing provider");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var action in batch) {
                if (action is not ITypedUtilityAction || action.Descriptor == null || string.IsNullOrWhiteSpace(action.Descriptor.id) || !ids.Add(action.Descriptor.id) || actions.ContainsKey(action.Descriptor.id)) throw new InvalidOperationException("Duplicate or missing action in provider " + provider.Id);
            }
            // Validate the whole batch before mutating either registry. A failed assembly initializer must not leave a half-provider behind.
            providers.Add(provider.Id, provider);
            foreach (var action in batch) actions.Add(action.Descriptor.id, action);
        }
        public static IUtilityAction Register<TInput>(IUtilityAction action, List<IUtilityAction> batch = null) where TInput : class, new() {
            var typed = new TypedUtilityAction<TInput>(action);
            if (batch == null) Register(typed); else batch.Add(typed);
            return typed;
        }
        public static IUtilityAction Register<TInput>(ActionDescriptor descriptor, Func<TInput, string> validate, Func<TInput, ActionResult> apply) where TInput : class, new() {
            var typed = new TypedUtilityAction<TInput>(descriptor, validate, apply); Register(typed); return typed;
        }
        public static void Register(IUtilityAction action) {
            if (action is not ITypedUtilityAction || action.Descriptor == null || string.IsNullOrWhiteSpace(action.Descriptor.id)) throw new ArgumentException("Action descriptor is required", nameof(action));
            if (actions.ContainsKey(action.Descriptor.id)) throw new InvalidOperationException("Duplicate action id: " + action.Descriptor.id);
            actions.Add(action.Descriptor.id, action);
        }
        public static bool TryGetProvider(string id, out IIssueProvider provider) { EnsureBuiltIns(); return providers.TryGetValue(id, out provider); }
        public static bool TryGetAction(string id, out IUtilityAction action) { EnsureBuiltIns(); return actions.TryGetValue(id, out action); }
        public static void ResetForTests() { providers.Clear(); actions.Clear(); builtIns = false; }

        static void EnsureBuiltIns() {
            if (builtIns) return;
            builtIns = true;
            Register(new UtilityProvider());
            Register<EmptyActionInput>(new AiInstallAction());
            Register<EmptyActionInput>(new UnityCliInstallAction());

        }

    }

    sealed class UtilityProvider : IIssueProvider {
        public string Id => "utils";
        public string DisplayName => "RiseOn Utility";

        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) {
            if (UtilityActions.UnityCliIssue is { } cliIssue) yield return cliIssue;
            if (!UtilityActions.HasAiGuide()) yield return new IssueDescriptor("utils/ai-guide/missing/all", "ai-guide.missing", IssueSeverity.Info, false, "all", "The RiseOn AI guide is missing or out of date in this project.", fixes: new[] { new IssueFix("utils.ai.install", IssueFixKind.Mutation) });
        }
    }

}