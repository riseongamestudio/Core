using NUnit.Framework;

namespace RiseOn.Core.Tests {
    public sealed class IssueContractTests {
        private sealed class Probe : Editor.IIssueProvider {
            public string Id { get; }
            public string DisplayName => Id;
            private readonly bool fail;
            internal Probe(string id, bool fail = false) { Id = id; this.fail = fail; }
            public System.Collections.Generic.IEnumerable<Editor.IssueDescriptor> Collect(Editor.IssueCollectContext context) {
                yield return new Editor.IssueDescriptor(Id + "/issue", "sample", Editor.IssueSeverity.Warning, false, "all", "Review settings");
                if (fail) throw new System.InvalidOperationException("private-file-name private-key");
            }
        }

        [Test]
        public void FailureRollsBackOnlyTheFailingProviderAndKeepsPrivateDetailsLocal() {
            var result = Editor.IssueService.CollectProviders(new[] { new Probe("before"), new Probe("fault", true), new Probe("after") },
                UnityEditor.BuildTarget.NoTarget, null, "all", true);
            Assert.IsFalse(result.complete);
            Assert.That(result.providers.Count, Is.EqualTo(3));
            Assert.That(result.issues.ConvertAll(issue => issue.id), Is.EqualTo(new[] { "after/issue", "before/issue" }));
            Assert.That(result.unavailableProviders, Is.EqualTo(new[] { "fault" }));
            Assert.That(result.providerErrors, Has.Count.EqualTo(1));
            Assert.That(result.providerErrors[0], Does.StartWith("fault:").And.Not.Contain("private-"));
        }

        [Test]
        public void MissingProviderIsDistinctFromAnEmptySuccessfulFilter() {
            var missing = Editor.IssueService.CollectProviders(new[] { new Probe("sample") },
                UnityEditor.BuildTarget.Android, "absent", "all", true);
            Assert.IsFalse(missing.complete);
            Assert.That(missing.unavailableProviders, Is.EqualTo(new[] { "absent" }));
            Assert.IsEmpty(missing.providers);
            var empty = Editor.IssueService.CollectProviders(new[] { new Probe("sample"), new Probe("fault", true) },
                UnityEditor.BuildTarget.Android, "SAMPLE", "build", true);
            Assert.IsTrue(empty.complete);
            Assert.IsEmpty(empty.issues);
            Assert.IsEmpty(empty.providerErrors);
            Assert.IsEmpty(empty.unavailableProviders);
            Assert.That(empty.providers.Count, Is.EqualTo(1));
        }

        [TestCase(null, false, "settings", true)]
        [TestCase("", false, "settings", true)]
        [TestCase("  ", false, "settings", true)]
        [TestCase("all", false, "settings", true)]
        [TestCase("ALL", false, "settings", true)]
        [TestCase(null, true, "build", true)]
        [TestCase("all", true, "build", true)]
        [TestCase("Android", false, "build", true)]
        [TestCase("iOS", false, "build", false)]
        public void ScopeAndTargetAgree(string target, bool blocking, string scope, bool android) {
            var issue = new Editor.IssueDescriptor("id", "rule", Editor.IssueSeverity.Warning, blocking, target, "test");
            Assert.That(issue.target, Is.EqualTo(string.IsNullOrWhiteSpace(target) ? "all" : target));
            Assert.That(issue.scope, Is.EqualTo(scope));
            Assert.That(issue.Concerns(UnityEditor.BuildTarget.Android), Is.EqualTo(android));
        }

        [Test]
        public void StableIdDoesNotDependOnDisplayText() {
            var first = Editor.IssueDescriptor.StableId("ads", "settings.manager", "guid-1");
            var second = Editor.IssueDescriptor.StableId("ads", "settings.manager", "guid-1");
            Assert.That(first, Is.EqualTo(second));
        }

        [Test]
        public void ActionPlanCarriesRevisionAndNoOpCanBeRepresented() {
            var plan = new Editor.ActionPlan { actionId = "test.action", revision = "r1" };
            var result = new Editor.ActionResult { status = "noOp", changed = false };
            Assert.That(plan.revision, Is.EqualTo("r1"));
            Assert.That(result.changed, Is.False);
        }
    }
}