using System;
using System.Collections.Generic;
using NUnit.Framework;
using RiseOn.Core.Editor;

namespace RiseOn.Core.Tests {
    public sealed class RootCompositionTests {
        [Test] public void UiCommandsAreDeferredAndDuplicateClicksAreRejected() {
            var queue = new List<Action>(); var calls = 0;
            using var commands = new RootDeferredCommands(queue.Add, run => queue.Remove(run));
            Assert.That(commands.Post(() => calls++), Is.True);
            Assert.That(commands.Post(() => calls++), Is.False);
            Assert.That(calls, Is.Zero);
            for (var i = 0; i < 100; i++) Assert.That(commands.Pending, Is.True);
            Assert.That(calls, Is.Zero);
            queue[0]();
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(commands.Pending, Is.False);
            queue[0]();
            Assert.That(calls, Is.EqualTo(1));
        }
        [Test] public void DeactivationCancelsCommandsEvenIfSchedulerRetainsTheDelegate() {
            var queue = new List<Action>(); var calls = 0;
            var commands = new RootDeferredCommands(queue.Add, run => queue.Remove(run));
            commands.Post(() => calls++); var stale = queue[0];
            commands.Dispose(); stale();
            Assert.That(queue, Is.Empty);
            Assert.That(calls, Is.Zero);
            Assert.That(commands.Post(() => calls++), Is.False);
        }
        [Test] public void DeferredCommandFailuresAreVisibleAndNextCommandCanRecover() {
            var queue = new List<Action>(); var changes = 0;
            using var commands = new RootDeferredCommands(queue.Add, run => queue.Remove(run));
            commands.Changed += () => changes++;
            commands.Post(() => throw new InvalidOperationException("fixture")); queue[0](); queue.Clear();
            Assert.That(commands.Error, Does.Contain("fixture"));
            commands.Post(() => { }); queue[0]();
            Assert.That(commands.Error, Is.Null);
            Assert.That(changes, Is.EqualTo(2));
        }
        [Test] public void ExactInstalledGraphRetainsMissingAndReverseEdgesWithoutAnotherInventory() {
            var graph = new RootPackageGraph(new[] {
                new RootPackageRow("com.riseon.future", "Future", "8.0.0", "Local", new[] {
                    new RootPackageDependencyRow("com.riseon.new-unlisted", "^2.0.0"),
                    new RootPackageDependencyRow("com.riseon.base", "7.0.0") }),
                new RootPackageRow("com.riseon.base", "Base", "7.0.0", "Registry") });
            Assert.That(graph.Incoming("com.riseon.base")[0].From.Name, Is.EqualTo("com.riseon.future"));
            Assert.That(graph.Incoming("com.riseon.new-unlisted")[0].To, Is.Null);
            Assert.That(graph.Outgoing("com.riseon.future").Count, Is.EqualTo(2));
            Assert.That(graph.Incoming("com.riseon.new-unlisted")[0].Description, Does.Contain("not registered"));
        }
    }
}