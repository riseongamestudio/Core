using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;

namespace RiseOn.Core.Tests {
    public sealed class RootPackagePresentationTests {
        static RootCatalogPackage Package() => new RootCatalogPackage("com.riseon.core", "RiseOn Core", "", "8.0.0", "Registry",
            new[] { new RootCatalogVersion("8.1.0"), new RootCatalogVersion("8.0.0") }, null);

        [Test] public void RemovedVersionSelectionRecoversToLatestAvailableVersion() {
            var package = Package();
            Assert.That(RootPackagePresentation.SelectedVersion(package, "7.0.0"), Is.SameAs(package.Latest));
        }
        [Test] public void ExplicitOlderVersionRemainsSelectedAndDefaultHasDependencyContext() {
            var package = Package();
            Assert.That(RootPackagePresentation.SelectedVersion(package, "8.0.0"), Is.SameAs(package.Versions[1]));
            Assert.That(RootPackagePresentation.SelectedVersion(package, null), Is.SameAs(package.Latest));
        }
        [Test] public void PackageWithoutRegistryVersionsHasNoChangeTarget() {
            var package = new RootCatalogPackage("com.riseon.core", "Core", "", "8.0.0", "Local", null, null);
            Assert.That(RootPackagePresentation.SelectedVersion(package, "8.0.0"), Is.Null);
        }
        static RootOverviewContribution Owner(string id, bool reports, Func<RootOverviewContributionSnapshot> read) =>
            new RootOverviewContribution(id, id, "Project/RiseOn/" + id, reports, read);
        static void Tick(List<Action> queue) {
            var work = queue.ToArray(); queue.Clear(); foreach (var run in work) run();
        }
        [Test] public void PackageRefreshPreservesOwnerActionFailureUntilAnotherActionSucceeds() {
            var queue = new List<Action>(); var store = new RootOverviewStore(); var fail = true;
            using var registration = store.Register(Owner("owner", true, () => new RootOverviewContributionSnapshot(actions: new[] {
                new RootOverviewAction("run", "Run", () => { if (fail) throw new InvalidOperationException("action refusal"); })
            })));
            using var session = new RootOverviewSession(store, queue.Add, run => queue.Remove(run), () => Array.Empty<RootPackageRow>());
            session.Activate(); Tick(queue);
            session.RunAction(session.Snapshot.Actions.Single()); Tick(queue); Tick(queue);
            session.InvalidatePackages(); Tick(queue);
            Assert.That(session.Error, Does.Contain("action refusal"));
            fail = false; session.RunAction(session.Snapshot.Actions.Single()); Tick(queue); Tick(queue);
            Assert.That(session.Error, Is.Null);
        }
        [Test] public void SuccessfulOwnerActionDoesNotEraseFailedPackageInventory() {
            var queue = new List<Action>(); var store = new RootOverviewStore(); var fail = true;
            using var registration = store.Register(Owner("owner", true, () => new RootOverviewContributionSnapshot(actions: new[] {
                new RootOverviewAction("run", "Run", () => { })
            })));
            using var session = new RootOverviewSession(store, queue.Add, run => queue.Remove(run), () => {
                if (fail) throw new InvalidOperationException("inventory refusal"); return Array.Empty<RootPackageRow>();
            });
            session.Activate(); Tick(queue);
            session.RunAction(session.Snapshot.Actions.Single()); Tick(queue); Tick(queue);
            Assert.That(session.Error, Does.Contain("inventory refusal"));
            fail = false; session.InvalidatePackages(); Tick(queue);
            Assert.That(session.Error, Is.Null);
        }
        [Test] public void SnapshotFailureWithoutIssueContributorStillReportsTheActualIssueCount() {
            var store = new RootOverviewStore();
            using var registration = store.Register(Owner("owner", false, () => throw new InvalidOperationException("snapshot refusal")));
            var snapshot = RootOverviewSnapshot.Capture(store);
            Assert.That(snapshot.IssueSummary, Does.StartWith("1 issue(s)"));
        }
        [Test] public void ErrorsSortBeforeWarningsAndInfoRegardlessOfOwnerName() {
            var store = new RootOverviewStore();
            using var first = store.Register(Owner("a", true, () => new RootOverviewContributionSnapshot(issues: new[] {
                new RootOverviewIssue("info", "Info", RootOverviewSeverity.Info), new RootOverviewIssue("warning", "Warning")
            })));
            using var last = store.Register(Owner("z", true, () => new RootOverviewContributionSnapshot(issues: new[] {
                new RootOverviewIssue("error", "Error", RootOverviewSeverity.Error)
            })));
            Assert.That(RootOverviewSnapshot.Capture(store).Issues.Select(x => x.Issue.Severity),
                Is.EqualTo(new[] { RootOverviewSeverity.Error, RootOverviewSeverity.Warning, RootOverviewSeverity.Info }));
        }
    }
}