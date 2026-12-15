using NUnit.Framework;

namespace RiseOn.Utility.Tests {
    public sealed class IssueContractTests {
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