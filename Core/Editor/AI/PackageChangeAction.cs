using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace RiseOn.Core.Editor {
    [Serializable] public sealed class PackageChangeInput {
        public string[] add;
        public string[] remove;
    }

    /// <summary>One atomic UPM request, with an identifier policy owned by the registering pack.</summary>
    public sealed class PackageChangeAction : IAsyncCoreAction, IAsyncPreviewCoreAction {
        static readonly Regex packageName = new(@"\A[a-z0-9]+(?:[.-][a-z0-9]+)+\z");
        readonly Func<string, bool> permits;
        readonly bool prepareDependencies;
        public ActionDescriptor Descriptor { get; }

        public PackageChangeAction(string id, string description, Func<string, bool> permits, bool prepareDependencies = false) {
            this.permits = permits ?? throw new ArgumentNullException(nameof(permits));
            this.prepareDependencies = prepareDependencies;
            Descriptor = new ActionDescriptor { id = id, description = description, kind = ActionKind.Mutation, asynchronous = true, sideEffects = "Changes project packages in one durable Package Manager request" };
        }

        PackageChangeInput Parse(string json) {
            var input = ActionInput.Parse<PackageChangeInput>(json);
            input.add ??= Array.Empty<string>(); input.remove ??= Array.Empty<string>();
            ActionInput.Require(input.add.Length + input.remove.Length > 0, "Provide at least one package to add or remove.");
            var added = input.add.Select(value => Identity(value, true, permits)).ToArray();
            var removed = input.remove.Select(value => Identity(value, false, permits)).ToArray();
            ActionInput.Require(added.Distinct(StringComparer.Ordinal).Count() == added.Length && removed.Distinct(StringComparer.Ordinal).Count() == removed.Length, "A package may occur only once in each operation.");
            ActionInput.Require(!added.Intersect(removed, StringComparer.Ordinal).Any(), "A package cannot be both added and removed.");
            return input;

            static string Identity(string request, bool adding, Func<string, bool> permits) {
                ActionInput.Require(!string.IsNullOrWhiteSpace(request), "Package identifiers cannot be empty.");
                string name;
                if (adding && request.StartsWith("file:", StringComparison.Ordinal)) {
                    // Validate the identity UPM will install, not the spelling of the local folder.
                    var path = Path.GetFullPath(request.Substring(5));
                    var manifest = JObject.Parse(File.ReadAllText(Path.Combine(path, "package.json")));
                    name = (string)manifest["name"];
                } else {
                    var split = request.IndexOf('@');
                    name = split < 0 ? request : request.Substring(0, split);
                    ActionInput.Require(split < 0 || adding && PackageVersionRange.IsExactVersion(request.Substring(split + 1)), "Use a package name, name@version, or a local file: package directory for additions; removals require names.");
                }
                ActionInput.Require(name != null && packageName.IsMatch(name) && permits(name), "Package is outside this action's supported identifier policy.");
                return name;
            }
        }

        public ActionPlan Preview(string json) {
            var input = Parse(json);
            if (!prepareDependencies) return new ActionPlan { actionId = Descriptor.id, inputJson = json ?? "{}", revision = Revision.Current() };
            var prepared = PackageInstallPreparation.Prepare(json ?? "{}", input, false);
            // Local metadata takes the synchronous path. Registry preview is asynchronous.
            if (!prepared.IsCompleted) throw new ArgumentException("Use asynchronous package preview.");
            return Plan(prepared.GetAwaiter().GetResult());
        }

        public async Task<ActionPlan> PreviewAsync(string json) {
            if (!prepareDependencies) return Preview(json);
            var input = Parse(json);
            using (PackageJobs.Reading()) return Plan(await PackageInstallPreparation.Prepare(json ?? "{}", input, true));
        }

        ActionPlan Plan(PreparedPackageChange prepared) => new() {
            actionId = Descriptor.id, inputJson = prepared.requestedJson, preparationJson = JsonUtility.ToJson(prepared), revision = Revision.Current(),
            requiresRecompile = true
        };

        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            return new ActionResult { status = "unsupportedMode", errorCode = "unsupportedMode", message = "Package changes require asynchronous execution." };
        }

        public async Task<ActionResult> ApplyAsync(ActionPlan plan, string expectedRevision) {
            if (plan == null || plan.revision != expectedRevision || plan.revision != Revision.Current()) return new ActionResult { status = "stalePlan", errorCode = "stalePlan" };
            if (!prepareDependencies) {
                var unchanged = Parse(plan.inputJson);
                var original = new TaskCompletionSource<bool>();
                PackageJobs.Change(Descriptor.description, unchanged.add, unchanged.remove, worked => original.TrySetResult(worked));
                return await original.Task ? new ActionResult { status = "applied", changed = true }
                    : new ActionResult { status = "partialFailure", errorCode = "packageJobFailed", message = "Package Manager did not reach the requested terminal state." };
            }
            var prepared = JsonUtility.FromJson<PreparedPackageChange>(plan.preparationJson);
            if (prepared == null || prepared.requestedJson == null) throw new ArgumentException("Preview the package change again with current metadata.");
            var input = Parse(prepared.requestedJson);
            if (ActionInput.Serialize(Parse(plan.inputJson)) != ActionInput.Serialize(input))
                throw new ArgumentException("Prepared dependency graph does not belong to the requested input.");
            var current = await PackageInstallPreparation.Prepare(prepared.requestedJson, input, true);
            if (JsonUtility.ToJson(current) != plan.preparationJson || plan.revision != Revision.Current())
                return new ActionResult { status = "stalePlan", errorCode = "stalePlan", message = "Package dependency metadata, Editor version or project state changed after preview." };
            var completion = new TaskCompletionSource<bool>();
            PackageJobs.ChangeCatalog(Descriptor.description, prepared.add, prepared.remove,
                Path.Combine(PackageJobs.ProjectRoot(), "Packages", "manifest.json"), prepared.registryPackages, worked => completion.TrySetResult(worked));
            return await completion.Task
                ? new ActionResult { status = "applied", changed = true }
                : new ActionResult { status = "partialFailure", errorCode = "packageJobFailed", message = "Package Manager did not reach the requested terminal state." };
        }
    }
}