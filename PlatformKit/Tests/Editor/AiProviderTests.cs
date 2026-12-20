using System.Collections.Generic;
using NUnit.Framework;
using RiseOn.Core.Editor;
using RiseOn.Core.PlatformKit.Editor;

namespace RiseOn.Core.PlatformKit.Tests {
    public sealed class AiProviderTests {
        [Test] public void MissingAssetIsOptionalInfoWithCreateAction() {
            var d = PlatformKitIssueProvider.Describe(true, false)[0];
            Assert.AreEqual(IssueSeverity.Info, d.severity); Assert.IsFalse(d.blocking);
            Assert.AreEqual("all", d.target); Assert.AreEqual("settings", d.scope);
            Assert.AreEqual(PlatformKitValidation.DefaultsMessage, d.message);
            Assert.AreEqual(1, d.fixes.Count); Assert.AreEqual(PlatformKitSetupAction.Create, d.fixes[0].actionId); Assert.IsNull(d.edit);
        }
        [Test] public void InvalidPrefabIsUiErrorWithoutInventingBuildGuard() {
            var d = PlatformKitIssueProvider.Describe(false, true)[0];
            Assert.AreEqual(IssueSeverity.Error, d.severity); Assert.IsFalse(d.blocking);
            Assert.AreEqual("all", d.target); Assert.AreEqual("settings", d.scope);
            Assert.AreEqual(PlatformKitValidation.PrefabMessage, d.message);
            Assert.IsEmpty(d.fixes); Assert.IsNull(d.edit);
        }
        [Test, Category("UnityRequired")] public void SettingsActionsAreTypedAndDiscoverable() {
            Assert.IsTrue(ProviderRegistry.TryGetProvider("core.platformkit", out _));
            foreach (var id in new[] { PlatformKitSetupAction.Create, PlatformKitSetupAction.Validate, PlatformKitSetupAction.PreviewSettings, PlatformKitSetupAction.ApplySettings }) {
                Assert.IsTrue(ProviderRegistry.TryGetAction(id, out var action), id);
                Assert.IsInstanceOf<ITypedCoreAction>(action); Assert.IsTrue(action.Descriptor.headless, id);
            }
        }
        [Test] public void UnknownApplyIsStillANoOpError() {
            var result = IssueService.ApplyPlan(new ActionPlan { actionId = "core.platformkit.fix" }, "offline");
            Assert.AreEqual("notFound", result.status); Assert.IsFalse(result.changed); Assert.IsEmpty(result.changes);
        }
        [Test] public void ActionRejectsStaleRevisionAndPreservesNoOp() {
            var backend = new FakeBackend(); var action = new PlatformKitSetupAction(PlatformKitSetupAction.ApplySettings, backend);
            var plan = action.Preview("{}"); backend.revision = "r2";
            Assert.AreEqual("stalePlan", action.Apply(plan, "r1").status);
            backend.state = "s2"; var noOp = action.Preview("{}");
            Assert.AreEqual("noOp", action.Apply(noOp, "r2").status);
        }
        [Test] public void ActionReadbackReportsObservedWrite() {
            var backend = new FakeBackend { changes = new List<FileChange> { new("Assets/RiseOn/PlatformKit/Resources/PlatformKitSettings.asset", "before", "", "update") } };
            var action = new PlatformKitSetupAction(PlatformKitSetupAction.ApplySettings, backend); var plan = action.Preview("{}");
            var result = action.Apply(plan, plan.revision);
            Assert.AreEqual("applied", result.status); Assert.IsTrue(result.changed); Assert.AreEqual("after", result.changes[0].afterHash); Assert.IsTrue(backend.applied);
        }
        [Test] public void ValidOrDefaultPrefabNeedsNoDiagnostics() {
            Assert.IsEmpty(PlatformKitIssueProvider.Describe(false, false));
        }
        [Test] public void RepeatedDescriptionIsStableAndMissingAssetWins() {
            Assert.AreEqual(PlatformKitIssueProvider.Describe(true, false)[0].id, PlatformKitIssueProvider.Describe(true, true)[0].id);
            Assert.AreEqual(PlatformKitIssueProvider.Describe(false, true)[0].id, PlatformKitIssueProvider.Describe(false, true)[0].id);
        }

        sealed class FakeBackend : IPlatformKitSetupBackend {
            internal string revision = "r1"; internal string state = "s1"; internal List<FileChange> changes = new(); internal bool applied;
            public string Revision => revision; public string State => state;
            public List<FileChange> Preview(string id) => changes.ConvertAll(change => new FileChange(change.path, change.beforeHash, change.afterHash, change.operation));
            public void Apply(string id) => applied = true;
            public List<FileChange> Readback(List<FileChange> entries) { foreach (var entry in entries) entry.afterHash = "after"; return entries; }
        }
    }
}