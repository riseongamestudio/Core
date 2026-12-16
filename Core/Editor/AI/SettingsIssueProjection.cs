using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;

namespace RiseOn.Core.Editor {
    /// <summary>Explicit, immutable identity and safe text for an opt-in settings diagnostic.</summary>
    public sealed class SettingsIssueIdentity {
        public string Rule { get; }
        public string Subject { get; }
        public string SafeMessage { get; }
        public BuildTarget? DescriptorTarget { get; }
        internal SettingsIssueIdentity(string rule, string subject, string safeMessage, BuildTarget? descriptorTarget) {
            if (string.IsNullOrWhiteSpace(rule) || rule.Any(c => !(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c is '.' or '-'))) throw new ArgumentException("A stable lowercase diagnostic rule is required.", nameof(rule));
            if (string.IsNullOrWhiteSpace(subject)) throw new ArgumentException("A stable diagnostic subject is required.", nameof(subject));
            if (string.IsNullOrWhiteSpace(safeMessage)) throw new ArgumentException("Explicit safe diagnostic text is required.", nameof(safeMessage));
            Rule = rule; Subject = subject; SafeMessage = safeMessage; DescriptorTarget = descriptorTarget;
        }
        /// <summary>Stable digest for public identifiers. For private values use SettingsIssue.WithPrivateIdentity.</summary>
        public static string HashSubject(string value) {
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value ?? ""))).Replace("-", "").ToLowerInvariant();
        }
    }

    /// <summary>Read-only, callback-free projection shared by opt-in pack validators.</summary>
    public static class SettingsIssueProjection {
        /// <summary>Materialize one snapshot. Private text is compared only within this call and is never exported or hashed.</summary>
        public static IssueDescriptor[] DescribeAll(string provider, IEnumerable<SettingsIssue> issues) {
            var subjects = new Dictionary<(string Rule, BuildTarget Target, string Message), string>();
            return Merge(issues.Select(issue => {
                if (issue == null || !issue.PrivateSubject) return Describe(provider, issue);
                var key = (issue.Identity.Rule, issue.Identity.DescriptorTarget ?? issue.Target, issue.Message);
                if (!subjects.TryGetValue(key, out var subject)) {
                    subject = "diagnostic-" + subjects.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    subjects.Add(key, subject);
                }
                return Describe(provider, issue, subject);
            }));
        }

        public static IssueDescriptor Describe(string provider, SettingsIssue issue) => Describe(provider, issue, null);

        static IssueDescriptor Describe(string provider, SettingsIssue issue, string privateSubject) {
            if (string.IsNullOrWhiteSpace(provider)) throw new ArgumentException("A provider identity is required.", nameof(provider));
            if (issue == null) throw new ArgumentNullException(nameof(issue));
            var identity = issue.Identity ?? throw new InvalidOperationException("Settings diagnostic has not opted in to descriptor projection.");
            if (issue.PrivateSubject && privateSubject == null) throw new InvalidOperationException("Private diagnostics require a collection. Use DescribeAll.");
            var subject = privateSubject ?? identity.Subject;
            var platform = identity.DescriptorTarget ?? issue.Target;
            var target = platform == BuildTarget.NoTarget ? "all" : platform.ToString();
            var descriptor = new IssueDescriptor(provider + "/" + identity.Rule + "/" + Uri.EscapeDataString(subject) + "/" + target,
                provider + "." + identity.Rule,
                issue.Blocking ? IssueSeverity.Error : issue.IsInfo ? IssueSeverity.Info : IssueSeverity.Warning,
                issue.Blocking, target, identity.SafeMessage, subject);
            // A platform-specific informational setup note remains visible in a
            // settings-only query; target specificity does not turn it into a build error.
            if (issue.IsInfo) descriptor.scope = "settings";
            return descriptor;
        }

        /// <summary>Coalesce only identical repeated diagnostics from multi-target validation. Conflicts fail visibly.</summary>
        public static IssueDescriptor[] Merge(IEnumerable<IssueDescriptor> descriptors) {
            var result = new List<IssueDescriptor>();
            var seen = new Dictionary<string, IssueDescriptor>(StringComparer.Ordinal);
            foreach (var issue in descriptors) {
                if (!seen.TryGetValue(issue.id, out var previous)) { seen.Add(issue.id, issue); result.Add(issue); continue; }
                if (previous.ruleId != issue.ruleId || previous.subject != issue.subject || previous.target != issue.target
                    || previous.message != issue.message || previous.scope != issue.scope || previous.severity != issue.severity
                    || previous.blocking != issue.blocking || previous.edit != null || issue.edit != null || previous.fixes.Count != 0 || issue.fixes.Count != 0)
                    throw new InvalidOperationException("Conflicting diagnostics share the stable identity: " + issue.id);
            }
            return result.ToArray();
        }
    }
}