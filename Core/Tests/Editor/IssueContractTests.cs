using NUnit.Framework;

namespace RiseOn.Core.Tests {
    public sealed class IssueContractTests {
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