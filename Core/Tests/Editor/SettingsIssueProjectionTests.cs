using System;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Core.Tests {
    public sealed class SettingsIssueProjectionTests {
        [TestCase(true, IssueSeverity.Error)] [TestCase(false, IssueSeverity.Warning)]
        public void ProjectionPreservesUiAndDoesNotInvokeCallbacks(bool blocking, IssueSeverity severity) {
            bool called = false; Action callback = () => called = true;
            var issue = new SettingsIssue(BuildTarget.Android, blocking, "private-symbol token-id C:/private/path", "Fix", callback, null, "privateField");
            var same = issue.WithIdentity("catalog.invalid", "catalog", "Catalog needs review.");
            var descriptor = SettingsIssueProjection.Describe("example", issue);
            Assert.AreSame(issue, same); Assert.AreSame(callback, issue.Fix); Assert.AreEqual("Fix", issue.FixLabel);
            Assert.AreEqual("private-symbol token-id C:/private/path", issue.Message); Assert.AreEqual("privateField", issue.FieldPath);
            Assert.AreEqual(severity, descriptor.severity); Assert.AreEqual(blocking, descriptor.blocking); Assert.AreEqual("Android", descriptor.target);
            Assert.AreEqual("Catalog needs review.", descriptor.message); Assert.IsFalse(called); Assert.IsEmpty(descriptor.fixes); Assert.IsNull(descriptor.edit);
        }
        [Test] public void InfoTargetOverrideDoesNotChangeOriginalUiAndRemainsSettingsScoped() {
            var issue = SettingsIssue.Info("UI only").WithIdentity("setup.optional", "settings", "Optional setup.", BuildTarget.iOS);
            var descriptor = SettingsIssueProjection.Describe("example", issue);
            Assert.AreEqual(BuildTarget.NoTarget, issue.Target); Assert.IsTrue(issue.IsInfo); Assert.AreEqual("UI only", issue.Message);
            Assert.AreEqual("iOS", descriptor.target); Assert.AreEqual("settings", descriptor.scope); Assert.AreEqual(IssueSeverity.Info, descriptor.severity);
        }
        [Test] public void PrivateSubjectsAreScopedToOneCollectionAndNeverContainValuesOrDigests() {
            SettingsIssue Make(string text) => new SettingsIssue(BuildTarget.Android, true, text, "Private fix",
                () => Assert.Fail("Fix must not run")).WithPrivateIdentity("private", "Review settings.");
            var a = Make("game.one"); var b = Make("game.two");
            var first = SettingsIssueProjection.DescribeAll("p", new[] { a, b, Make("game.one"), a });
            var second = SettingsIssueProjection.DescribeAll("p", new[] { b });
            Assert.AreEqual(2, first.Length);
            Assert.AreEqual("p/private/diagnostic-0/Android", first[0].id);
            Assert.AreEqual("diagnostic-1", first[1].subject);
            Assert.AreEqual(first[0].id, second[0].id);
            Assert.AreEqual("game.one", a.Message);
            Assert.That(first[0].fixes, Is.Empty);
            Assert.That(first[0].edit, Is.Null);
            Assert.Throws<InvalidOperationException>(() => SettingsIssueProjection.Describe("p", a));
        }
        [Test] public void PrivatePolicyConflictsFailAndInfoTargetsRemainScoped() {
            var a = new SettingsIssue(BuildTarget.Android, true, "same").WithPrivateIdentity("rule", "Review.");
            var b = new SettingsIssue(BuildTarget.Android, false, "same").WithPrivateIdentity("rule", "Review.");
            Assert.Throws<InvalidOperationException>(() => SettingsIssueProjection.DescribeAll("p", new[] { a, b }));
            var info = SettingsIssue.Info("same").WithPrivateIdentity("rule", "Review.", BuildTarget.iOS);
            var stable = SettingsIssue.Info("public").WithIdentity("rule", "diagnostic", "Review.");
            var set = SettingsIssueProjection.DescribeAll("p", new[] { info, stable });
            Assert.AreEqual("settings", set[0].scope); Assert.AreEqual("iOS", set[0].target);
            Assert.AreEqual("diagnostic", set[1].subject);
        }
        [Test] public void UntaggedIssueFailsVisibly() { Assert.Throws<InvalidOperationException>(() => SettingsIssueProjection.Describe("example", SettingsIssue.Info("private"))); }
        [Test] public void ExplicitSafeTextIsMandatory() { Assert.Throws<ArgumentException>(() => SettingsIssue.Info("secret").WithIdentity("rule", "subject", null)); }
        [Test] public void BlockingOrTargetedUiIssuesCannotBeRetargetedByMetadata() {
            Assert.Throws<ArgumentException>(() => new SettingsIssue(BuildTarget.Android, true, "error").WithIdentity("rule", "subject", "safe", BuildTarget.iOS));
            Assert.Throws<ArgumentException>(() => new SettingsIssue(BuildTarget.NoTarget, false, "warning").WithIdentity("rule", "subject", "safe", BuildTarget.iOS));
        }
        [Test] public void IdentityCannotBeChangedAfterOptIn() {
            var issue = SettingsIssue.Info("note").WithIdentity("one", "subject", "safe");
            Assert.Throws<InvalidOperationException>(() => issue.WithIdentity("two", "subject", "different"));
            Assert.AreEqual("one", issue.Identity.Rule);
        }
        [Test] public void PublicIdentifiersUseFullDeterministicHash() {
            var hash = SettingsIssueIdentity.HashSubject("public platform ID"); Assert.AreEqual(64, hash.Length);
            Assert.AreEqual(hash, SettingsIssueIdentity.HashSubject("public platform ID")); Assert.AreNotEqual(hash, SettingsIssueIdentity.HashSubject("other"));
            Assert.IsFalse(hash.Contains("private"));
        }
        [Test] public void IdentityIgnoresUiTextAndExplicitSafeMessageChanges() {
            IssueDescriptor Make(string ui, string safe) => SettingsIssueProjection.Describe("example", new SettingsIssue(BuildTarget.Android, true, ui).WithIdentity("rule", "stable-guid", safe));
            Assert.AreEqual(Make("private-a", "safe-a").id, Make("private-b", "safe-b").id);
        }
        [Test] public void IdentitySeparatesSubjectBoundariesAndTargets() {
            IssueDescriptor Make(string subject, BuildTarget target) => SettingsIssueProjection.Describe("example", new SettingsIssue(target, true, "ui").WithIdentity("rule", subject, "safe"));
            Assert.AreNotEqual(Make("a/b", BuildTarget.Android).id, Make("a%2Fb", BuildTarget.Android).id);
            Assert.AreNotEqual(Make("x", BuildTarget.Android).id, Make("x", BuildTarget.iOS).id);
        }
        [Test] public void MergeRemovesOnlyExactRepeatedAllTargetDiagnostics() {
            IssueDescriptor Make(string safe) => SettingsIssueProjection.Describe("example", new SettingsIssue(BuildTarget.NoTarget, true, "private").WithIdentity("rule", "catalog", safe));
            Assert.AreEqual(1, SettingsIssueProjection.Merge(new[] { Make("safe"), Make("safe") }).Length);
            Assert.Throws<InvalidOperationException>(() => SettingsIssueProjection.Merge(new[] { Make("safe"), Make("conflicting") }));
        }
    }
}