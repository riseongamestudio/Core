using System;
using NUnit.Framework;
using RiseOn.Core.Editor;
using RiseOn.Core.PlatformKit.Editor;

namespace RiseOn.Core.PlatformKit.Tests {
    public sealed class AiProviderTests {
        [Test] public void MissingAssetIsOptionalInfoWithNoCreateAction() {
            var d = PlatformKitIssueProvider.Describe(true, false)[0];
            Assert.AreEqual(IssueSeverity.Info, d.severity); Assert.IsFalse(d.blocking);
            Assert.AreEqual("all", d.target); Assert.AreEqual("settings", d.scope);
            Assert.AreEqual(PlatformKitValidation.DefaultsMessage, d.message);
            Assert.IsEmpty(d.fixes); Assert.IsNull(d.edit);
        }
        [Test] public void InvalidPrefabIsUiErrorWithoutInventingBuildGuard() {
            var d = PlatformKitIssueProvider.Describe(false, true)[0];
            Assert.AreEqual(IssueSeverity.Error, d.severity); Assert.IsFalse(d.blocking);
            Assert.AreEqual("all", d.target); Assert.AreEqual("settings", d.scope);
            Assert.AreEqual(PlatformKitValidation.PrefabMessage, d.message);
            Assert.IsEmpty(d.fixes); Assert.IsNull(d.edit);
        }
        [Test, Category("UnityRequired")] public void UnknownApplyIsANoOp() {
            Assert.IsTrue(ProviderRegistry.TryGetProvider("core.platformkit", out _));
            var result = IssueService.ApplyPlan(new ActionPlan { actionId = "core.platformkit.fix" }, "offline");
            Assert.AreEqual("notFound", result.status); Assert.IsFalse(result.changed); Assert.IsEmpty(result.changes);
        }
        [Test] public void NoPreviewActionExists() {
            Assert.IsEmpty(IssueService.DescribeActions("core.platformkit"));
            Assert.Throws<ArgumentException>(() => IssueService.Preview("core.platformkit.fix", "{}"));
        }
        [Test] public void ValidOrDefaultPrefabNeedsNoDiagnostics() {
            Assert.IsEmpty(PlatformKitIssueProvider.Describe(false, false));
        }
        [Test] public void RepeatedDescriptionIsStableAndMissingAssetWins() {
            Assert.AreEqual(PlatformKitIssueProvider.Describe(true, false)[0].id, PlatformKitIssueProvider.Describe(true, true)[0].id);
            Assert.AreEqual(PlatformKitIssueProvider.Describe(false, true)[0].id, PlatformKitIssueProvider.Describe(false, true)[0].id);
        }
    }
}