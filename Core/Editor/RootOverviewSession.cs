using System;
using System.Collections.Generic;
using System.Linq;

namespace RiseOn.Core.Editor {
    internal sealed class RootOwnerRow {
        internal readonly RootOverviewContribution Owner;
        internal readonly RootOverviewContributionSnapshot Snapshot;
        internal RootOwnerRow(RootOverviewContribution owner, RootOverviewContributionSnapshot snapshot) { Owner = owner; Snapshot = snapshot; }
    }

    internal sealed class RootIssueRow {
        internal readonly RootOverviewContribution Owner;
        internal readonly RootOverviewIssue Issue;
        internal RootIssueRow(RootOverviewContribution owner, RootOverviewIssue issue) { Owner = owner; Issue = issue; }
    }

    internal sealed class RootActionRow {
        internal readonly RootOverviewContribution Owner;
        internal readonly RootOverviewAction Action;
        internal RootActionRow(RootOverviewContribution owner, RootOverviewAction action) { Owner = owner; Action = action; }
    }

    internal sealed class RootSortingRow {
        internal readonly RootOverviewContribution Owner;
        internal readonly RootOverviewSortingDescriptor Descriptor;
        internal readonly int Value;
        internal readonly string Validation;
        internal string Key => Owner.Id + "/" + Descriptor.Id;
        internal RootSortingRow(RootOverviewContribution owner, RootOverviewSortingDescriptor descriptor, int value, string validation) {
            Owner = owner; Descriptor = descriptor; Value = value; Validation = validation;
        }
    }

    internal enum RootSortingRelation { PotentialOverlap, KnownCoexistence, UnknownScope }
    internal sealed class RootSortingFinding {
        internal readonly RootSortingRow First, Second;
        internal readonly RootSortingRelation Relation;
        internal RootSortingFinding(RootSortingRow first, RootSortingRow second) {
            First = first; Second = second;
            var a = first.Descriptor; var b = second.Descriptor;
            Relation = a.CoexistsWith.Contains(second.Key) && b.CoexistsWith.Contains(first.Key) ? RootSortingRelation.KnownCoexistence :
                !string.IsNullOrWhiteSpace(a.ScopeKey) && a.ScopeKey == b.ScopeKey ? RootSortingRelation.PotentialOverlap : RootSortingRelation.UnknownScope;
        }
        internal string Message => First.Owner.OwnerTitle + " / " + Second.Owner.OwnerTitle + " share order " + First.Value + ": " +
            (Relation == RootSortingRelation.KnownCoexistence ? "owners explicitly declare coexistence." :
             Relation == RootSortingRelation.PotentialOverlap ? "shared sorting domain; inspect owner pages for possible overlap." :
             "cross-pack sorting scope is unknown. A matching number alone does not establish a conflict.");
    }

    internal sealed class RootOverviewSnapshot {
        internal static readonly RootOverviewSnapshot Empty = new RootOverviewSnapshot(-1, Array.Empty<RootOwnerRow>(), Array.Empty<RootIssueRow>(), Array.Empty<RootActionRow>(), Array.Empty<RootSortingRow>());
        internal readonly long Revision;
        internal readonly IReadOnlyList<RootOwnerRow> Owners;
        internal readonly IReadOnlyList<RootIssueRow> Issues;
        internal readonly IReadOnlyList<RootActionRow> Actions;
        internal readonly IReadOnlyList<RootSortingRow> Sorting;
        internal readonly IReadOnlyList<RootSortingFinding> SortingFindings;
        internal readonly int IssueContributorCount;
        internal string IssueSummary => Issues.Count != 0 ? Issues.Count + " issue(s) reported by registered owners. Build validators still run independently." : IssueContributorCount == 0 ? "No issue contributors are registered. Project health has not been assessed." :
            Issues.Count == 0 ? "Registered owners reported no issues. Other installed packs have not been assessed here; build validators still run independently." :
            Issues.Count + " issue(s) reported by registered owners. Build validators still run independently.";
        internal RootOverviewSnapshot(long revision, IEnumerable<RootOwnerRow> owners, IEnumerable<RootIssueRow> issues,
            IEnumerable<RootActionRow> actions, IEnumerable<RootSortingRow> sorting) {
            Revision = revision; Owners = Array.AsReadOnly(owners.ToArray()); Issues = Array.AsReadOnly(issues.OrderByDescending(x => x.Issue.Severity).ThenBy(x => x.Owner.OwnerTitle, StringComparer.Ordinal).ThenBy(x => x.Issue.Id, StringComparer.Ordinal).ToArray());
            Actions = Array.AsReadOnly(actions.ToArray()); Sorting = Array.AsReadOnly(sorting.OrderBy(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).ToArray());
            IssueContributorCount = Owners.Count(x => x.Owner.ReportsIssues);
            var findings = new List<RootSortingFinding>();
            for (var i = 0; i < Sorting.Count; i++) for (var j = i + 1; j < Sorting.Count && Sorting[i].Value == Sorting[j].Value; j++)
                findings.Add(new RootSortingFinding(Sorting[i], Sorting[j]));
            SortingFindings = findings.AsReadOnly();
        }
        internal static RootOverviewSnapshot Capture(RootOverviewStore store) {
            var revision = store.Revision;
            var owners = new List<RootOwnerRow>(); var issues = new List<RootIssueRow>(); var actions = new List<RootActionRow>(); var sorting = new List<RootSortingRow>();
            foreach (var owner in store.Registered()) {
                RootOverviewContributionSnapshot value;
                try {
                    value = owner.Read() ?? throw new InvalidOperationException("Owner returned no snapshot.");
                    if (!owner.ReportsIssues && value.Issues.Count != 0) throw new InvalidOperationException("Owner must declare ReportsIssues before returning diagnostics.");
                    owners.Add(new RootOwnerRow(owner, value));
                } catch (Exception error) {
                    owners.Add(new RootOwnerRow(owner, RootOverviewContributionSnapshot.Empty));
                    issues.Add(Error(owner, "snapshot-error", "Owner snapshot failed: " + error.Message)); continue;
                }
                issues.AddRange(value.Issues.Select(x => new RootIssueRow(owner, x)));
                actions.AddRange(value.Actions.Select(x => new RootActionRow(owner, x)));
                foreach (var descriptor in value.Sorting) {
                    try {
                        var number = descriptor.GetValue();
                        var validation = descriptor.Validate?.Invoke();
                        if (number < descriptor.Minimum || number > descriptor.Maximum) validation = "Current order is outside the owner's valid range. " + validation;
                        sorting.Add(new RootSortingRow(owner, descriptor, number, validation));
                    } catch (Exception error) { issues.Add(Error(owner, descriptor.Id + "-read-error", descriptor.Label + " could not be read: " + error.Message)); }
                }
            }
            return new RootOverviewSnapshot(revision, owners, issues, actions, sorting);
        }
        static RootIssueRow Error(RootOverviewContribution owner, string id, string message) => new RootIssueRow(owner, new RootOverviewIssue(id, message, RootOverviewSeverity.Error));
    }

    /// <summary>One page session. Invalidations coalesce; owner/discovery callbacks never execute while drawing.</summary>
    internal sealed class RootOverviewSession : IDisposable {
        readonly RootOverviewStore store;
        readonly Action<Action> schedule, cancel;
        readonly Func<RootPackageRow[]> readPackages;
        readonly HashSet<Action> commands = new HashSet<Action>();
        readonly Action refresh;
        bool active, queued, packagesDirty = true;
        internal RootOverviewSnapshot Snapshot { get; private set; } = RootOverviewSnapshot.Empty;
        internal RootPackageGraph Packages { get; private set; } = RootPackageGraph.Empty;
        string packageError, commandError;
        internal string Error => packageError == null ? commandError : commandError == null ? packageError : packageError + "\n" + commandError;
        internal bool Pending => queued || commands.Count != 0 || Snapshot.Revision != store.Revision;
        internal event Action Changed;

        internal RootOverviewSession(RootOverviewStore store, Action<Action> schedule, Action<Action> cancel, Func<RootPackageRow[]> readPackages) {
            this.store = store; this.schedule = schedule; this.cancel = cancel; this.readPackages = readPackages; refresh = Refresh;
        }
        internal void Activate() {
            if (active) return;
            active = true; store.Changed += Invalidate; packagesDirty = true; Invalidate();
        }
        internal void Invalidate() {
            if (!active || queued) return;
            queued = true; schedule(refresh);
        }
        internal void InvalidatePackages() { packagesDirty = true; Invalidate(); }
        void Refresh() {
            queued = false;
            if (!active) return;
            var next = RootOverviewSnapshot.Capture(store);
            if (packagesDirty) {
                packagesDirty = false;
                try { Packages = new RootPackageGraph(readPackages()); packageError = null; }
                catch (Exception error) { packageError = "Package snapshot failed: " + error.Message; Packages = RootPackageGraph.Empty; }
            }
            Snapshot = next;
            if (Snapshot.Revision != store.Revision) Invalidate(); // Registration during capture requires another revision.
            Changed?.Invoke();
        }
        internal void RunAction(RootActionRow row) => Run(row.Owner, row.Action);
        internal void RunIssueAction(RootIssueRow row) { if (row.Issue.Action != null) Run(row.Owner, row.Issue.Action); }
        void Run(RootOverviewContribution owner, RootOverviewAction action) {
            var captured = Snapshot;
            if (!action.Enabled || Pending) return;
            QueueCommand(() => {
                RequireCurrent(captured, owner);
                if (!captured.Actions.Any(x => ReferenceEquals(x.Owner, owner) && ReferenceEquals(x.Action, action)) &&
                    !captured.Issues.Any(x => ReferenceEquals(x.Owner, owner) && ReferenceEquals(x.Issue.Action, action)))
                    throw new InvalidOperationException("Action no longer belongs to this snapshot.");
                action.Invoke();
            });
        }
        internal void EditSorting(RootSortingRow row, int next) {
            var captured = Snapshot;
            if (Pending) return;
            QueueCommand(() => {
                RequireCurrent(captured, row.Owner);
                if (!captured.Sorting.Contains(row)) throw new InvalidOperationException("Sorting row no longer belongs to this snapshot.");
                if (next < row.Descriptor.Minimum || next > row.Descriptor.Maximum) throw new ArgumentOutOfRangeException(nameof(next), "Order is outside the owner's valid range.");
                row.Descriptor.SetValue(row.Value, next);
            });
        }
        void RequireCurrent(RootOverviewSnapshot captured, RootOverviewContribution owner) {
            if (queued || !ReferenceEquals(captured, Snapshot) || captured.Revision != store.Revision || !store.Registered().Contains(owner))
                throw new InvalidOperationException("Overview changed. Refresh and review the owner before editing.");
        }
        void QueueCommand(Action run) {
            Action command = null;
            command = () => {
                commands.Remove(command);
                if (!active) return;
                try { run(); commandError = null; }
                catch (Exception error) { commandError = "Owner action failed: " + error.Message; }
                finally { store.Invalidate(); }
            };
            commands.Add(command); schedule(command);
        }
        public void Dispose() {
            if (!active) return;
            active = false; store.Changed -= Invalidate;
            if (queued) cancel(refresh);
            foreach (var command in commands) cancel(command);
            commands.Clear(); queued = false;
            Changed = null; Snapshot = RootOverviewSnapshot.Empty;
        }
    }
}