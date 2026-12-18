using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using Object = UnityEngine.Object;

namespace RiseOn.Core.Tests {
    public sealed class RootSettingsOverviewTests {
        // No native Unity object API is called by the managed tests; reference identity represents the owner handle.
        static Object Owner() => new Object();
        static RootOverviewContribution Contributor(string id, Func<RootOverviewContributionSnapshot> read = null, bool reportsIssues = true) =>
            new RootOverviewContribution(id, id, "Project/RiseOn/" + id, reportsIssues, read ?? (() => RootOverviewContributionSnapshot.Empty));
        sealed class Queue {
            internal readonly List<Action> Work = new List<Action>();
            internal void Add(Action run) => Work.Add(run);
            internal void Cancel(Action run) => Work.Remove(run);
            internal void Tick() { var pending = Work.ToArray(); Work.Clear(); foreach (var run in pending) run(); }
        }
        static RootOverviewSession Session(RootOverviewStore store, Queue queue, Func<RootPackageRow[]> read = null) =>
            new RootOverviewSession(store, queue.Add, queue.Cancel, read ?? (() => Array.Empty<RootPackageRow>()));
        static RootOverviewSortingDescriptor Sort(Object owner, Func<int> get, Action<int, int> set, string scope = null, string band = "Recommended cover 10000..19999",
            string id = "order", IEnumerable<string> coexist = null, Func<string> validate = null) =>
            new RootOverviewSortingDescriptor(id, "Order", owner, "sortingOrder", 15000, -32768, 32767, band, get, set, validate, scope, "Test owner scope", coexist);

        [Test] public void RegistrationDisposalAndReregistrationDoNotRemoveNewOwner() {
            var store = new RootOverviewStore(); var first = store.Register(Contributor("owner")); var revision = store.Revision;
            Assert.Throws<InvalidOperationException>(() => store.Register(Contributor("owner")));
            first.Dispose(); Assert.That(store.Revision, Is.GreaterThan(revision));
            using var second = store.Register(Contributor("owner")); first.Dispose();
            Assert.That(store.Registered().Length, Is.EqualTo(1));
        }
        [Test] public void InvalidationIsDeferredCoalescedAndCancelledOnDispose() {
            var store = new RootOverviewStore(); var queue = new Queue(); var calls = 0;
            using var registration = store.Register(Contributor("owner", () => { calls++; return RootOverviewContributionSnapshot.Empty; }));
            var session = Session(store, queue); session.Activate(); store.Invalidate(); store.Invalidate();
            Assert.That(calls, Is.Zero); Assert.That(queue.Work.Count, Is.EqualTo(1));
            queue.Tick(); Assert.That(calls, Is.EqualTo(1));
            store.Invalidate(); session.Dispose(); queue.Tick();
            Assert.That(calls, Is.EqualTo(1)); Assert.That(queue.Work, Is.Empty);
            session.Activate(); queue.Tick(); Assert.That(calls, Is.EqualTo(2)); session.Dispose();
        }
        [Test] public void SnapshotAndSortingGettersAreNotCalledByRepeatedReads() {
            var store = new RootOverviewStore(); var queue = new Queue(); var getters = 0; var validators = 0; var owner = Owner();
            using var registration = store.Register(Contributor("owner", () => new RootOverviewContributionSnapshot(sorting: new[] {
                Sort(owner, () => { getters++; return 15000; }, (_, __) => {}, validate: () => { validators++; return null; })
            })));
            using var session = Session(store, queue); session.Activate(); queue.Tick();
            for (var i = 0; i < 20; i++) { var value = session.Snapshot.Sorting[0].Value; var summary = session.Snapshot.IssueSummary; }
            Assert.That(getters, Is.EqualTo(1)); Assert.That(validators, Is.EqualTo(1));
        }
        [Test] public void PackageReaderRunsOnlyOnActivationOrExplicitPackageInvalidation() {
            var store = new RootOverviewStore(); var queue = new Queue(); var reads = 0;
            using var session = Session(store, queue, () => { reads++; return Array.Empty<RootPackageRow>(); });
            session.Activate(); queue.Tick(); store.Invalidate(); queue.Tick();
            Assert.That(reads, Is.EqualTo(1));
            session.InvalidatePackages(); session.InvalidatePackages(); queue.Tick(); Assert.That(reads, Is.EqualTo(2));
        }
        [Test] public void OwnerEditReceivesCapturedValueAndOnlyOwnerCallbackMutates() {
            var store = new RootOverviewStore(); var queue = new Queue(); var value = 15000; var owner = Owner(); var edits = 0;
            using var registration = store.Register(Contributor("owner", () => new RootOverviewContributionSnapshot(sorting: new[] {
                Sort(owner, () => value, (expected, next) => { Assert.That(expected, Is.EqualTo(value)); edits++; value = next; })
            })));
            using var session = Session(store, queue); session.Activate(); queue.Tick();
            var row = session.Snapshot.Sorting.Single(); Assert.That(ReferenceEquals(row.Descriptor.OwnerAsset, owner), Is.True);
            session.EditSorting(row, 15001); Assert.That(value, Is.EqualTo(15000)); Assert.That(session.Pending, Is.True);
            queue.Tick(); Assert.That(edits, Is.EqualTo(1)); Assert.That(value, Is.EqualTo(15001));
            queue.Tick(); Assert.That(session.Snapshot.Sorting.Single().Value, Is.EqualTo(15001));
        }
        [Test] public void InvalidRangeAndStaleSnapshotNeverReachOwnerMutation() {
            var store = new RootOverviewStore(); var queue = new Queue(); var owner = Owner(); var edits = 0;
            using var registration = store.Register(Contributor("owner", () => new RootOverviewContributionSnapshot(sorting: new[] { Sort(owner, () => 15000, (_, __) => edits++) })));
            using var session = Session(store, queue); session.Activate(); queue.Tick();
            session.EditSorting(session.Snapshot.Sorting.Single(), 99999); queue.Tick();
            Assert.That(edits, Is.Zero); Assert.That(session.Error, Does.Contain("valid range")); queue.Tick();
            session.EditSorting(session.Snapshot.Sorting.Single(), 123);
            store.Invalidate(); queue.Tick();
            Assert.That(edits, Is.Zero); Assert.That(session.Error, Does.Contain("changed"));
        }
        [Test] public void CallbackFailureIsVisibleAndOtherContributorsSurvive() {
            var store = new RootOverviewStore(); var queue = new Queue(); var good = new RootOverviewAction("act", "Act", () => throw new InvalidOperationException("owner refusal"));
            using var bad = store.Register(Contributor("bad", () => throw new InvalidOperationException("snapshot refusal")));
            using var owner = store.Register(Contributor("good", () => new RootOverviewContributionSnapshot(actions: new[] { good })));
            using var session = Session(store, queue); session.Activate(); queue.Tick();
            Assert.That(session.Snapshot.Issues.Count, Is.EqualTo(1)); Assert.That(session.Snapshot.Actions.Count, Is.EqualTo(1));
            session.RunAction(session.Snapshot.Actions.Single()); queue.Tick();
            Assert.That(session.Error, Does.Contain("owner refusal"));
        }
        [Test] public void SortingReadFailureDoesNotHideHealthySortingRows() {
            var store = new RootOverviewStore(); var queue = new Queue(); var owner = Owner();
            using var token = store.Register(Contributor("owner", () => new RootOverviewContributionSnapshot(sorting: new[] {
                Sort(owner, () => throw new InvalidOperationException("getter failed"), (_, __) => {}, id: "bad"),
                Sort(owner, () => 15000, (_, __) => {}, id: "good")
            })));
            using var session = Session(store, queue); session.Activate(); queue.Tick();
            Assert.That(session.Snapshot.Sorting.Count, Is.EqualTo(1)); Assert.That(session.Snapshot.Issues.Single().Issue.Message, Does.Contain("getter failed"));
        }
        [Test] public void EmptyAndSortingOnlyCoverageNeverClaimProjectHealth() {
            var store = new RootOverviewStore(); var queue = new Queue(); using var session = Session(store, queue);
            session.Activate(); queue.Tick(); Assert.That(session.Snapshot.IssueSummary, Does.Contain("not been assessed"));
            using var token = store.Register(Contributor("sort-only", reportsIssues: false)); queue.Tick();
            Assert.That(session.Snapshot.IssueContributorCount, Is.Zero); Assert.That(session.Snapshot.IssueSummary, Does.Contain("No issue contributors"));
        }
        [Test] public void DependencyRowsResolveVersionsReverseEdgesAndMissingPackages() {
            var graph = new RootPackageGraph(new[] {
                new RootPackageRow("com.riseon.owner", "Owner", "7.0.0", "Embedded", new[] { new RootPackageDependencyRow("com.riseon.dep", "2.0.0"), new RootPackageDependencyRow("missing", "1.0.0") }),
                new RootPackageRow("com.riseon.dep", "Dep", "2.1.0", "Registry")
            });
            Assert.That(graph.Outgoing("com.riseon.owner").First().To.Version, Is.EqualTo("2.1.0"));
            Assert.That(graph.Incoming("com.riseon.dep").Single().From.Name, Is.EqualTo("com.riseon.owner"));
            Assert.That(graph.Outgoing("com.riseon.owner").Last().Description, Does.Contain("not registered"));
        }
        [Test] public void EqualNumbersAndDifferentBandsDoNotProveConflictOrCoexistence() {
            var owner = Owner(); var a = Contributor("a"); var b = Contributor("b");
            var first = new RootSortingRow(a, Sort(owner, () => 15000, (_, __) => {}, "overlay", "Loading"), 15000, null);
            var second = new RootSortingRow(b, Sort(owner, () => 15000, (_, __) => {}, "overlay", "Cover"), 15000, null);
            Assert.That(new RootSortingFinding(first, second).Relation, Is.EqualTo(RootSortingRelation.PotentialOverlap));
            var unknown = new RootSortingRow(b, Sort(owner, () => 15000, (_, __) => {}, band: "Cover"), 15000, null);
            Assert.That(new RootSortingFinding(first, unknown).Relation, Is.EqualTo(RootSortingRelation.UnknownScope));
            first = new RootSortingRow(a, Sort(owner, () => 15000, (_, __) => {}, coexist: new[] { "b/order" }), 15000, null);
            second = new RootSortingRow(b, Sort(owner, () => 15000, (_, __) => {}, coexist: new[] { "a/order" }), 15000, null);
            Assert.That(new RootSortingFinding(first, second).Relation, Is.EqualTo(RootSortingRelation.KnownCoexistence));
        }
        [Test] public void RegistrationDuringCaptureQueuesSuccessorRevision() {
            var store = new RootOverviewStore(); var queue = new Queue(); IDisposable added = null;
            using var first = store.Register(Contributor("a", () => {
                if (added == null) added = store.Register(Contributor("b"));
                return RootOverviewContributionSnapshot.Empty;
            }));
            using var session = Session(store, queue); session.Activate(); queue.Tick();
            Assert.That(session.Pending, Is.True); queue.Tick(); Assert.That(session.Snapshot.Owners.Count, Is.EqualTo(2)); added.Dispose();
        }
        [Test] public void DisposingSessionCancelsQueuedOwnerActions() {
            var store = new RootOverviewStore(); var queue = new Queue(); var calls = 0;
            using var token = store.Register(Contributor("owner", () => new RootOverviewContributionSnapshot(actions: new[] { new RootOverviewAction("action", "Action", () => calls++) })));
            var session = Session(store, queue); session.Activate(); queue.Tick(); session.RunAction(session.Snapshot.Actions.Single()); session.Dispose(); queue.Tick();
            Assert.That(calls, Is.Zero);
        }
        [Test] public void ReplacedAssetIsRejectedByOwnerBeforeUndoOrDirty() {
            var store = new RootOverviewStore(); var queue = new Queue(); var capturedOwner = Owner(); var currentOwner = capturedOwner; var mutations = 0;
            using var token = store.Register(Contributor("owner", () => new RootOverviewContributionSnapshot(sorting: new[] {
                Sort(capturedOwner, () => 15000, (_, __) => {
                    if (!ReferenceEquals(currentOwner, capturedOwner)) throw new InvalidOperationException("Owner asset changed");
                    mutations++;
                })
            })));
            using var session = Session(store, queue); session.Activate(); queue.Tick();
            currentOwner = Owner(); session.EditSorting(session.Snapshot.Sorting.Single(), 15001); queue.Tick();
            Assert.That(mutations, Is.Zero); Assert.That(session.Error, Does.Contain("Owner asset changed"));
        }
        [Test] public void LocalProjectInvalidationRejectsAlreadyQueuedEdit() {
            var store = new RootOverviewStore(); var queue = new Queue(); var owner = Owner(); var edits = 0;
            using var token = store.Register(Contributor("owner", () => new RootOverviewContributionSnapshot(sorting: new[] { Sort(owner, () => 15000, (_, __) => edits++) })));
            using var session = Session(store, queue); session.Activate(); queue.Tick();
            session.EditSorting(session.Snapshot.Sorting.Single(), 15001); session.Invalidate(); queue.Tick();
            Assert.That(edits, Is.Zero); Assert.That(session.Error, Does.Contain("changed"));
        }
        [Test] public void DescriptorRequiresRealOwnerHandleAndSnapshotsCopyLists() {
            Assert.Throws<ArgumentNullException>(() => Sort(null, () => 15000, (_, __) => {}));
            var values = new List<RootOverviewAction> { new RootOverviewAction("first", "First", () => {}) };
            var snapshot = new RootOverviewContributionSnapshot(actions: values); values.Clear();
            Assert.That(snapshot.Actions.Count, Is.EqualTo(1));
        }
    }
}