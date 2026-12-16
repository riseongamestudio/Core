using System;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;

namespace RiseOn.Core.Tests {
    public sealed class PackageBuiltInRequirementsTests {
        [TestCase("com.riseon.paint")]
        [TestCase("com.riseon.core.renderer")]
        public void VerifiedEditorBranchesHaveDifferentRequirements(string consumer) {
            Assert.That(PackageBuiltInRequirements.Additional("6000.3.19f1", new[] { consumer }, Array.Empty<string>(), Array.Empty<string>(), null, null), Is.Empty);
            Assert.That(For("6000.7.0f1", consumer), Is.EqualTo(new[] { "com.unity.modules.spritemask@1.0.0" }));
        }
        [Test] public void UnrelatedProjectsDoNotReceiveModule() {
            Assert.That(For("6000.7.0f1", "com.riseon.audio"), Is.Empty);
            Assert.That(For("6000.7.0f1", "com.riseon.outline"), Is.Empty);
        }
        [Test] public void TransitiveCyclesTerminateAndReachConsumer() {
            var graph = PackageBuiltInRequirements.Closure(new[] { "a" }, name => name switch {
                "a" => new[] { "b" }, "b" => new[] { "a", "com.riseon.paint" }, _ => Array.Empty<string>()
            });
            Assert.That(graph, Is.EqualTo(new[] { "a", "b", "com.riseon.paint" }));
            Assert.That(PackageBuiltInRequirements.Additional("6000.7.0f1", graph, new[] { "a" }, Array.Empty<string>(), "1.0.0", null), Has.Length.EqualTo(1));
        }
        [Test] public void ExistingModuleIsNotDuplicated() {
            Assert.That(PackageBuiltInRequirements.Additional("6000.7.0f1", new[] { "com.riseon.paint" }, Array.Empty<string>(), Array.Empty<string>(), "1.0.0", "1.0.0"), Is.Empty);
        }
        [Test] public void RemoveConflictAndMissingCatalogAreRejected() {
            Assert.Throws<ArgumentException>(() => PackageBuiltInRequirements.Additional("6000.7.0f1", new[] { "com.riseon.paint" }, Array.Empty<string>(), new[] { PackageBuiltInRequirements.SpriteMask }, "1.0.0", null));
            Assert.That(PackageBuiltInRequirements.Additional("6000.7.0f1", new[] { "com.riseon.paint" }, Array.Empty<string>(), Array.Empty<string>(), null, null), Is.Empty);
        }
        [Test] public void ActualCapabilityWorksForOtherEditorBranches() {
            Assert.That(For("6000.8.0f1", "com.riseon.paint"), Has.Length.EqualTo(1));
        }
        static string[] For(string unity, string consumer) => PackageBuiltInRequirements.Additional(unity, new[] { consumer }, Array.Empty<string>(), Array.Empty<string>(), "1.0.0", null);
    }
}