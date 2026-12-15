using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace RiseOn.Utility.Editor {
    [Serializable] public sealed class PackageChangeInput {
        public string[] add;
        public string[] remove;
    }

    /// <summary>One atomic UPM request, with an identifier policy owned by the registering pack.</summary>
    public sealed class PackageChangeAction : IAsyncUtilityAction {
        static readonly Regex packageName = new(@"\A[a-z0-9]+(?:[.-][a-z0-9]+)+\z");
        static readonly Regex version = new(@"\A[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?\z");
        readonly Func<string, bool> permits;
        public ActionDescriptor Descriptor { get; }

        public PackageChangeAction(string id, string description, Func<string, bool> permits) {
            this.permits = permits ?? throw new ArgumentNullException(nameof(permits));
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
                    ActionInput.Require(split < 0 || adding && version.IsMatch(request.Substring(split + 1)), "Use a package name, name@version, or a local file: package directory for additions; removals require names.");
                }
                ActionInput.Require(name != null && packageName.IsMatch(name) && permits(name), "Package is outside this action's supported identifier policy.");
                return name;
            }
        }

        public ActionPlan Preview(string json) {
            Parse(json);
            return new ActionPlan { actionId = Descriptor.id, inputJson = json ?? "{}", revision = Revision.Current() };
        }

        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            return new ActionResult { status = "unsupportedMode", errorCode = "unsupportedMode", message = "Package changes require asynchronous execution." };
        }

        public async Task<ActionResult> ApplyAsync(ActionPlan plan, string expectedRevision) {
            if (plan == null || plan.revision != expectedRevision || plan.revision != Revision.Current()) return new ActionResult { status = "stalePlan", errorCode = "stalePlan" };
            var input = Parse(plan.inputJson);
            var completion = new TaskCompletionSource<bool>();
            PackageJobs.Change(Descriptor.description, input.add, input.remove, worked => completion.TrySetResult(worked));
            return await completion.Task
                ? new ActionResult { status = "applied", changed = true }
                : new ActionResult { status = "partialFailure", errorCode = "packageJobFailed", message = "Package Manager did not reach the requested terminal state." };
        }
    }
}