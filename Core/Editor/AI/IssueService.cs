using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Editor {
    public interface IAsyncCoreAction : ICoreAction {
        Task<ActionResult> ApplyAsync(ActionPlan plan, string expectedRevision);
    }
    public interface IAsyncPreviewCoreAction {
        Task<ActionPlan> PreviewAsync(string inputJson);
    }
    public static class IssueService {
        static bool applying;
        public static void RequireMutation() { if (!applying) throw new InvalidOperationException("Settings writes must run through IssueService.Apply."); }
        public static IssueSnapshot Collect(BuildTarget target = BuildTarget.NoTarget, string pack = null, string scope = "all", bool includeInfo = false) {
            return CollectProviders(ProviderRegistry.Providers, target, pack, scope, includeInfo);
        }
        internal static IssueSnapshot CollectProviders(IEnumerable<IIssueProvider> providers, BuildTarget target,
            string pack, string scope, bool includeInfo) {
            scope = (scope ?? "all").Trim().ToLowerInvariant();
            if (scope is not ("all" or "settings" or "build")) throw new ArgumentException("scope must be settings, build or all.");
            var result = new IssueSnapshot(); var context = new IssueCollectContext(target, pack, scope, includeInfo);
            foreach (var provider in providers) {
                if (!string.IsNullOrEmpty(pack) && !string.Equals(pack, provider.Id, StringComparison.OrdinalIgnoreCase)) continue;
                result.providers.Add(new ProviderSnapshot(provider.Id, provider.DisplayName));
                int start = result.issues.Count;
                try {
                    foreach (var issue in provider.Collect(context) ?? Array.Empty<IssueDescriptor>()) {
                        if (issue == null || !includeInfo && issue.severity == IssueSeverity.Info || target != BuildTarget.NoTarget && !issue.Concerns(target) || scope != "all" && !string.Equals(issue.scope, scope, StringComparison.OrdinalIgnoreCase)) continue;
                        result.issues.Add(issue);
                    }
                } catch (Exception) {
                    // Lazy providers can fail after yielding a fix. Never publish that partial set or private exception text.
                    result.issues.RemoveRange(start, result.issues.Count - start);
                    result.complete = false;
                    result.unavailableProviders.Add(provider.Id);
                    result.providerErrors.Add(provider.Id + ": Validation could not complete. Inspect the pack settings locally.");
                }
            }
            if (!string.IsNullOrEmpty(pack) && result.providers.Count == 0) {
                result.complete = false;
                result.unavailableProviders.Add(pack);
            }
            result.issues = result.issues.OrderBy(issue => issue.id, StringComparer.Ordinal).ToList(); return result;
        }
        public static IReadOnlyList<ActionDescriptor> DescribeActions(string pack = null) => ProviderRegistry.Actions.Select(action => action.Descriptor).Where(action => string.IsNullOrEmpty(pack) || action.id.StartsWith(pack + ".", StringComparison.OrdinalIgnoreCase)).OrderBy(action => action.id, StringComparer.Ordinal).ToArray();
        public static ActionPlan Preview(string actionId, string inputJson) {
            if (!ProviderRegistry.TryGetAction(actionId, out var action)) throw new ArgumentException("Unknown action: " + actionId);
            var plan = action.Preview(inputJson ?? "{}");
            plan.actionId = actionId; plan.revision = Revision.Current(); plan.inputHash = PlanHash(plan);
            return plan;
        }
        /// <summary>Metadata discovery is read-only; the returned plan binds the full install batch.</summary>
        public static async Task<ActionPlan> PreviewAsync(string actionId, string inputJson) {
            if (!ProviderRegistry.TryGetAction(actionId, out var action)) throw new ArgumentException("Unknown action: " + actionId);
            if (action is not IAsyncPreviewCoreAction asynchronous) return Preview(actionId, inputJson);
            var revision = Revision.Current();
            var plan = await asynchronous.PreviewAsync(inputJson ?? "{}");
            if (revision != Revision.Current()) throw new ArgumentException("The project changed during dependency discovery. Preview again.");
            plan.actionId = actionId; plan.revision = revision; plan.inputHash = PlanHash(plan);
            return plan;
        }
        static string PlanHash(ActionPlan plan) => CoreActions.HashText(plan.actionId + "\n" + plan.inputJson + "\n" + plan.revision + "\n" + plan.secretToken + "\n" + plan.preparationJson);
        static ActionResult Error(string code, string message = null) => new() { status = code, errorCode = code, message = message };
        static ActionResult Validate(ActionPlan plan, string expectedRevision, out ICoreAction action) {
            action = null;
            if (plan == null || string.IsNullOrWhiteSpace(expectedRevision)) return Error("invalidInput", "A preview plan and expected revision are required.");
            if (!ProviderRegistry.TryGetAction(plan.actionId, out action)) return Error("notFound", plan.actionId);
            if (plan.inputHash != PlanHash(plan)) return Error("invalidInput", "Plan input changed after preview.");
            if (plan.revision != expectedRevision || plan.revision != Revision.Current()) return Error("stalePlan", "The project changed after preview.");
            if (applying || PackageJobs.IsRunning) return Error("busy");
            if (Application.isBatchMode && !action.Descriptor.headless) return Error("externalStepRequired", action.Descriptor.description);
            return null;
        }
        public static ActionResult ApplyPlan(ActionPlan plan, string expectedRevision) {
            var error = Validate(plan, expectedRevision, out var action); if (error != null) return error;
            if (action is IAsyncCoreAction && action.Descriptor.asynchronous) return Error("unsupportedMode", "This action requires ApplyPlanAsync.");
            applying = true;
            try { return action.Apply(plan, expectedRevision); }
            catch (ArgumentException failure) { return Error("invalidInput", failure.Message); }
            catch (Exception failure) { return Error("partialFailure", failure.Message); }
            finally { applying = false; }
        }
        public static async Task<ActionResult> ApplyPlanAsync(ActionPlan plan, string expectedRevision) {
            var error = Validate(plan, expectedRevision, out var action); if (error != null) return error;
            applying = true;
            try { return action is IAsyncCoreAction asynchronous ? await asynchronous.ApplyAsync(plan, expectedRevision) : action.Apply(plan, expectedRevision); }
            catch (ArgumentException failure) { return Error("invalidInput", failure.Message); }
            catch (Exception failure) { return Error("partialFailure", failure.Message); }
            finally { applying = false; }
        }
        /// <summary>Editor workflows use one asynchronous entry point for synchronous and asynchronous actions.</summary>
        public static async Task<ActionResult> RunFromEditorAsync(string id, string inputJson = "{}") {
            ActionResult result;
            try { var plan = await PreviewAsync(id, inputJson); result = await ApplyPlanAsync(plan, plan.revision); }
            catch (ArgumentException error) { result = Error("invalidInput", error.Message); }
            catch (Exception error) { result = Error("partialFailure", error.Message); }
            if (result.errorCode != null) Debug.LogError(result.message ?? result.status);
            return result;
        }
        static ActionResult ReadPlan(string id, string json, string requestId, out ActionPlan plan) {
            plan = null;
            if (!ProviderRegistry.TryGetAction(id, out var action)) return Error("notFound", id);
            if (action.Descriptor.requiresRequestId && string.IsNullOrWhiteSpace(requestId)) return Error("invalidInput", "requestId is required for this action.");
            try { plan = JsonUtility.FromJson<ActionPlan>(json ?? "{}"); } catch { }
            return plan == null || plan.actionId != id ? Error("invalidInput", "Apply requires the unmodified preview plan.") : null;
        }
        public static ActionResult Apply(string actionId, string inputJson, string expectedRevision, string requestId = null) {
            var error = ReadPlan(actionId, inputJson, requestId, out var plan); return error ?? ApplyPlan(plan, expectedRevision);
        }
        public static async Task<ActionResult> ApplyAsync(string actionId, string inputJson, string expectedRevision, string requestId = null) {
            var error = ReadPlan(actionId, inputJson, requestId, out var plan); return error ?? await ApplyPlanAsync(plan, expectedRevision);
        }
        static ActionResult FindFix(string issueId, string actionId, out IssueFix fix) {
            fix = null;
            var issue = Collect(includeInfo: true).issues.FirstOrDefault(value => value.id == issueId);
            if (issue == null) return Error("notFound", issueId);
            fix = actionId == null ? issue.fixes.FirstOrDefault() : issue.fixes.FirstOrDefault(value => value.actionId == actionId);
            if (fix == null) return Error("needsInput", "Select an available fix.");
            return fix.kind != IssueFixKind.Mutation ? Error(fix.kind == IssueFixKind.EditRequired ? "needsInput" : "externalStepRequired", "Use the issue edit locator or external setup step.") : null;
        }
        public static object PreviewFix(string issueId, string actionId, string inputJson) {
            var error = FindFix(issueId, actionId, out var fix); if (error != null) return error;
            try { return Preview(fix.actionId, inputJson == "{}" ? fix.inputJson ?? inputJson : inputJson); }
            catch (ArgumentException failure) { return Error("invalidInput", failure.Message); }
        }
        public static ActionResult Fix(string issueId, string actionId, string inputJson, string expectedRevision, string requestId = null) {
            var error = FindFix(issueId, actionId, out var fix); return error ?? Apply(fix.actionId, inputJson, expectedRevision, requestId);
        }
        public static async Task<ActionResult> FixAsync(string issueId, string actionId, string inputJson, string expectedRevision, string requestId = null) {
            var error = FindFix(issueId, actionId, out var fix); return error ?? await ApplyAsync(fix.actionId, inputJson, expectedRevision, requestId);
        }
    }
}