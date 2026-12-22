using NUnit.Framework;

namespace RiseOn.Core.Tests {
    internal sealed class PlannedLeaveTests {
        [Test] public void StaysActiveUntilEveryScreenClosed() {
            Assert.That(PlannedLeave.IsActive, Is.False);
            var first = PlannedLeave.Begin(); var second = PlannedLeave.Begin();
            first.Dispose(); first.Dispose();
            Assert.That(PlannedLeave.IsActive, Is.True);
            second.Dispose();
            Assert.That(PlannedLeave.IsActive, Is.False);
        }
    }
}