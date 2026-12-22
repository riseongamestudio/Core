using System;
using System.Threading.Tasks;
using UnityEditor;
using Unity.Pipeline.Commands;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("RiseOn.Core.Tests")]
namespace RiseOn.Core.Editor {
    /// <summary>Thin Pipeline bridge. All behavior lives in IssueService so the settings UI and batch CLI share bytes and guards.</summary>
    internal static class RiseOnCliCommands {
        [CliCommand("riseon", "issues", "List setup issues from every registered RiseOn provider")]
        public static object Issues([CliArg("target", "Build target")] BuildTarget target = BuildTarget.NoTarget,
            [CliArg("pack", "Provider id")] string pack = null,
            [CliArg("scope", "settings, build or all")] string scope = "all",
            [CliArg("include-info", "Include informational issues")] bool includeInfo = false)
            => IssueService.Collect(target, pack, scope, includeInfo);

        [CliCommand("riseon", "actions", "List action schemas from every registered RiseOn provider")]
        public static object Actions([CliArg("pack", "Pack id")] string pack = null) => IssueService.DescribeActions(pack);

        [CliCommand("riseon", "settings", "List the RiseOn settings assets, or every value of one")]
        public static object Settings([CliArg("asset", "Asset path from the list")] string asset = null)
            => string.IsNullOrEmpty(asset) ? SettingsValues.List() : SettingsValues.Read(SettingsValues.Load(asset));

        [CliCommand("riseon", "run", "Preview or apply a registered RiseOn action")]
        public static async Task<object> Run([CliArg("action", "Action id", Required = true)] string action,
            [CliArg("input", "JSON input")] string input = "{}",
            [CliArg("mode", "preview or apply")] string mode = "preview",
            [CliArg("expected-revision", "Revision returned by preview")] string expectedRevision = null,
            [CliArg("request-id", "Idempotency key")] string requestId = null) {
            if (string.Equals(mode, "preview", StringComparison.OrdinalIgnoreCase)) return await IssueService.PreviewAsync(action, input);
            if (!string.Equals(mode, "apply", StringComparison.OrdinalIgnoreCase)) return new ActionResult { status = "unsupportedMode", errorCode = "unsupportedMode", message = mode };
            return await IssueService.ApplyAsync(action, input, expectedRevision, requestId);
        }

        [CliCommand("riseon", "fix", "Apply the selected fix action for a stable issue id")]
        public static async Task<object> Fix([CliArg("id", "Issue id", Required = true)] string id,
            [CliArg("action", "Fix action id")] string action = null,
            [CliArg("input", "JSON input")] string input = "{}",
            [CliArg("mode", "preview or apply")] string mode = "preview",
            [CliArg("expected-revision", "Revision returned by preview")] string expectedRevision = null,
            [CliArg("request-id", "Idempotency key")] string requestId = null) {
            if (string.Equals(mode, "preview", StringComparison.OrdinalIgnoreCase)) {
                return IssueService.PreviewFix(id, action, input);
            }
            if (!string.Equals(mode, "apply", StringComparison.OrdinalIgnoreCase)) return new ActionResult { status = "unsupportedMode", errorCode = "unsupportedMode", message = mode };
            return await IssueService.FixAsync(id, action, input, expectedRevision, requestId);
        }
    }
}