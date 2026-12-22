using System;
using System.Collections.Generic;
using System.Linq;
using Object = UnityEngine.Object;

namespace RiseOn.Core.Editor {
    /// <summary>Editor-only owner contribution. Register once at editor load and dispose before assembly reload.</summary>
    public sealed class RootOverviewContribution {
        public string Id { get; }
        public string OwnerTitle { get; }
        public string SettingsPath { get; }
        public bool ReportsIssues { get; }
        internal Func<RootOverviewContributionSnapshot> Read { get; }
        public RootOverviewContribution(string id, string ownerTitle, string settingsPath, bool reportsIssues, Func<RootOverviewContributionSnapshot> snapshot) {
            Id = RootOverviewContract.Id(id);
            if (string.IsNullOrWhiteSpace(ownerTitle)) throw new ArgumentException("Owner title is required.", nameof(ownerTitle));
            if (string.IsNullOrWhiteSpace(settingsPath) || !settingsPath.StartsWith("Project/RiseOn/", StringComparison.Ordinal))
                throw new ArgumentException("Use the owner's Project/RiseOn settings path.", nameof(settingsPath));
            OwnerTitle = ownerTitle; SettingsPath = settingsPath; ReportsIssues = reportsIssues;
            Read = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        }
    }

    public enum RootOverviewSeverity { Info, Warning, Error }

    public sealed class RootOverviewAction {
        public string Id { get; }
        public string Title { get; }
        public bool Enabled { get; }
        public string DisabledReason { get; }
        internal Action Invoke { get; }
        /// <param name="invoke">Owner rechecks its captured asset/revision before mutating; owns Undo, dirty/save and validation.</param>
        public RootOverviewAction(string id, string title, Action invoke, bool enabled = true, string disabledReason = null) {
            Id = RootOverviewContract.Id(id);
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Action title is required.", nameof(title));
            Title = title; Invoke = invoke ?? throw new ArgumentNullException(nameof(invoke)); Enabled = enabled; DisabledReason = disabledReason;
        }
    }

    public sealed class RootOverviewIssue {
        public string Id { get; }
        public string Message { get; }
        public RootOverviewSeverity Severity { get; }
        public RootOverviewAction Action { get; }
        public Object FieldAsset { get; }
        public string FieldPath { get; }
        public RootOverviewIssue(string id, string message, RootOverviewSeverity severity = RootOverviewSeverity.Warning,
            RootOverviewAction action = null, Object fieldAsset = null, string fieldPath = null) {
            Id = RootOverviewContract.Id(id);
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("Issue message is required.", nameof(message));
            Message = message; Severity = severity; Action = action; FieldAsset = fieldAsset; FieldPath = fieldPath;
        }
    }

    /// <summary>Uses the actual owner asset. Utility persists no value. Getters run only in a deferred snapshot.</summary>
    public sealed class RootOverviewSortingDescriptor {
        public string Id { get; }
        public string Label { get; }
        public Object OwnerAsset { get; }
        public string PropertyPath { get; }
        public int DefaultValue { get; }
        public int Minimum { get; }
        public int Maximum { get; }
        public string Band { get; }
        public string ScopeKey { get; }
        public string ScopeNote { get; }
        public IReadOnlyList<string> CoexistsWith { get; }
        internal Func<int> GetValue { get; }
        internal Func<string> Validate { get; }
        internal Action<int, int> SetValue { get; }
        /// <param name="setValue">Receives expected previous and next value. Owner rejects stale/replaced assets before Undo/mutation, then dirty/save and validates.</param>
        /// <param name="scopeKey">Shared key for a proven comparable sorting domain. Empty means unknown.</param>
        /// <param name="coexistsWith">Fully qualified sorting IDs (owner-id/local-id) with an explicit coexistence contract; both owners must declare the pair.</param>
        public RootOverviewSortingDescriptor(string id, string label, Object ownerAsset, string propertyPath,
            int defaultValue, int minimum, int maximum, string band, Func<int> getValue, Action<int, int> setValue,
            Func<string> validate = null, string scopeKey = null, string scopeNote = null, IEnumerable<string> coexistsWith = null) {
            Id = RootOverviewContract.Id(id);
            if (ReferenceEquals(ownerAsset, null)) throw new ArgumentNullException(nameof(ownerAsset), "Supply the actual owner settings asset.");
            if (string.IsNullOrWhiteSpace(propertyPath)) throw new ArgumentException("Supply the owner's serialized property path.", nameof(propertyPath));
            if (string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(band)) throw new ArgumentException("Label and meaningful band description are required.");
            if (minimum > maximum || defaultValue < minimum || defaultValue > maximum) throw new ArgumentException("Default must be within the owner's valid range.");
            Label = label; OwnerAsset = ownerAsset; PropertyPath = propertyPath; DefaultValue = defaultValue; Minimum = minimum; Maximum = maximum; Band = band;
            GetValue = getValue ?? throw new ArgumentNullException(nameof(getValue)); SetValue = setValue ?? throw new ArgumentNullException(nameof(setValue)); Validate = validate;
            ScopeKey = scopeKey ?? ""; ScopeNote = scopeNote ?? "Cross-pack coexistence has not been verified.";
            CoexistsWith = Array.AsReadOnly((coexistsWith ?? Array.Empty<string>()).ToArray());
        }
    }

    public sealed class RootOverviewContributionSnapshot {
        public IReadOnlyList<RootOverviewIssue> Issues { get; }
        public IReadOnlyList<RootOverviewAction> Actions { get; }
        public IReadOnlyList<RootOverviewSortingDescriptor> Sorting { get; }
        public RootOverviewContributionSnapshot(IEnumerable<RootOverviewIssue> issues = null, IEnumerable<RootOverviewAction> actions = null,
            IEnumerable<RootOverviewSortingDescriptor> sorting = null) {
            Issues = RootOverviewContract.Items(issues, x => x.Id); Actions = RootOverviewContract.Items(actions, x => x.Id); Sorting = RootOverviewContract.Items(sorting, x => x.Id);
        }
        public static RootOverviewContributionSnapshot Empty { get; } = new RootOverviewContributionSnapshot();
    }

    internal static class RootOverviewContract {
        internal static string Id(string id) {
            if (string.IsNullOrWhiteSpace(id) || id.Any(c => !(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_')))
                throw new ArgumentException("Use a nonempty stable ID containing letters, digits, dots, underscores or hyphens.", nameof(id));
            return id;
        }
        internal static IReadOnlyList<T> Items<T>(IEnumerable<T> items, Func<T, string> id) where T : class {
            var copy = (items ?? Array.Empty<T>()).ToArray();
            if (copy.Any(x => x == null) || copy.Select(id).Distinct(StringComparer.Ordinal).Count() != copy.Length)
                throw new ArgumentException("Snapshot items must be nonnull and have unique local IDs.");
            return Array.AsReadOnly(copy);
        }
    }

    /// <summary>Minimal explicit Editor registry. Installed owners register independently of opening their settings pages.</summary>
    public static class RootOverviewRegistry {
        internal static readonly RootOverviewStore Store = new RootOverviewStore(() => RootSettingsPages.All);
        public static long Revision => Store.Revision;
        public static IDisposable Register(RootOverviewContribution contribution) => Store.Register(contribution);
        public static void Invalidate() => Store.Invalidate();
    }

    // Separate store instances let tests avoid clearing installed owners' registrations. All editor calls run on the editor thread.
    internal sealed class RootOverviewStore {
        readonly Dictionary<string, RootOverviewContribution> items = new Dictionary<string, RootOverviewContribution>(StringComparer.Ordinal);
        readonly Func<IReadOnlyList<RootOverviewContribution>> pages;
        internal RootOverviewStore(Func<IReadOnlyList<RootOverviewContribution>> pages = null) { this.pages = pages; }
        internal long Revision { get; private set; }
        internal event Action Changed;
        internal IDisposable Register(RootOverviewContribution contribution) {
            if (contribution == null) throw new ArgumentNullException(nameof(contribution));
            if (items.ContainsKey(contribution.Id)) throw new InvalidOperationException("Duplicate ROOT overview owner: " + contribution.Id);
            items.Add(contribution.Id, contribution); Invalidate();
            return new Lease(this, contribution);
        }
        internal RootOverviewContribution[] Registered() => items.Values
            .Concat((pages?.Invoke() ?? Array.Empty<RootOverviewContribution>()).Where(page => items.Values.All(item => item.SettingsPath != page.SettingsPath)))
            .OrderBy(x => x.OwnerTitle, StringComparer.Ordinal).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray();
        internal void Invalidate() {
            Revision++;
            if (Changed == null) return;
            foreach (Action notify in Changed.GetInvocationList()) {
                try { notify(); } catch (Exception) { /* A faulty observer must not prevent other sessions receiving invalidation. */ }
            }
        }
        sealed class Lease : IDisposable {
            RootOverviewStore store;
            readonly RootOverviewContribution owner;
            internal Lease(RootOverviewStore store, RootOverviewContribution owner) { this.store = store; this.owner = owner; }
            public void Dispose() {
                if (store == null) return;
                var previous = store; store = null;
                if (previous.items.TryGetValue(owner.Id, out var current) && ReferenceEquals(current, owner)) { previous.items.Remove(owner.Id); previous.Invalidate(); }
            }
        }
    }
}