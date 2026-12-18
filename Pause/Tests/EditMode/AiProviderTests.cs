using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using RiseOn.Core.Pause.Editor;

namespace RiseOn.Core.Pause.Tests {
    internal sealed class ValidIssueHandler { internal ValidIssueHandler() { throw new Exception("must never construct"); } }
    internal sealed class OtherValidIssueHandler { public OtherValidIssueHandler() {} }
    internal abstract class AbstractIssueHandler { }
    internal class GenericIssueHandler<T> { }
    internal sealed class PrivateConstructorIssueHandler { private PrivateConstructorIssueHandler() {} }
    public sealed partial class AiProviderTests {
        sealed class PrivateNestedHandler { }
        [Test] public void DefaultsAndValidHandlersHaveNoIssuesAndNeverConstruct() {
            Assert.IsEmpty(PauseIssueProvider.Describe(Array.Empty<Type>(), Array.Empty<Type>()));
            Assert.IsEmpty(PauseIssueProvider.Describe(new[] { typeof(ValidIssueHandler) }, new[] { typeof(OtherValidIssueHandler) }));
        }
        [Test] public void InvalidHandlerKindsRetainBlockingAllTargetPolicy() {
            foreach (var t in new[] { typeof(AbstractIssueHandler), typeof(GenericIssueHandler<>), typeof(PrivateConstructorIssueHandler), typeof(PrivateNestedHandler), typeof(IDisposable), typeof(int) }) {
                var d = PauseIssueProvider.Describe(new[] { t }, Array.Empty<Type>()).Single();
                Assert.AreEqual(IssueSeverity.Error, d.severity); Assert.IsTrue(d.blocking);
                Assert.AreEqual("all", d.target); Assert.AreEqual("build", d.scope);
                Assert.IsFalse(d.id.Contains(t.Name)); Assert.IsFalse(d.message.Contains(t.Name));
                Assert.AreEqual(64, d.subject.Substring("gameplay.".Length).Length);
                Assert.IsNull(d.edit); Assert.IsEmpty(d.fixes);
            }
        }
        [Test] public void MultipleRulesAndSeamsStayDistinctAndStable() {
            var types = new[] { typeof(PrivateNestedHandler), typeof(ValidIssueHandler) };
            var a = PauseIssueProvider.Describe(types, types);
            var b = PauseIssueProvider.Describe(types.Reverse(), types.Reverse());
            Assert.AreEqual(4, a.Length); CollectionAssert.AreEqual(a.Select(x => x.id), b.Select(x => x.id));
            Assert.AreEqual(4, a.Select(x => x.id).Distinct().Count());
            Assert.AreEqual(2, a.Count(x => x.ruleId.EndsWith("handler.multiple")));
        }
        [Test] public void UiMessagesRemainPrivateAndProjectionHasNoCallback() {
            var issue = PauseHandlerIssues.Validate(new[] { typeof(PrivateNestedHandler) }, "IGameplayPauseHandler", "gameplay").Single();
            StringAssert.Contains(typeof(PrivateNestedHandler).FullName, issue.Message);
            var d = SettingsIssueProjection.Describe("core.pause", issue);
            Assert.IsFalse(d.message.Contains(typeof(PrivateNestedHandler).FullName));
            Assert.IsNull(issue.Fix); Assert.IsNull(d.edit); Assert.IsEmpty(d.fixes);
        }
        static IEnumerable<Type> DeferredBroken() { yield return typeof(ValidIssueHandler); throw new Exception("private/path/secret"); }
        [Test] public void DeferredFailuresAreSanitizedAndNoPartialResultsEscape() {
            var error = Assert.Throws<InvalidOperationException>(() => PauseIssueProvider.Describe(DeferredBroken(), Array.Empty<Type>()));
            Assert.AreEqual("Pause issue collection failed.", error.Message); Assert.IsNull(error.InnerException);
        }
        [Test, Category("UnityRequired")] public void UnknownApplyIsANoOp() {
            Assert.IsTrue(ProviderRegistry.TryGetProvider("core.pause", out _));
            var result = IssueService.ApplyPlan(new ActionPlan { actionId = "core.pause.fix" }, "offline");
            Assert.AreEqual("notFound", result.status); Assert.IsFalse(result.changed); Assert.IsEmpty(result.changes);
        }
        [Test] public void NoPreviewActionExists() {
            Assert.IsEmpty(IssueService.DescribeActions("core.pause"));
            Assert.Throws<ArgumentException>(() => IssueService.Preview("core.pause.fix", "{}"));
        }
        [Test] public void ValidDuplicatesStillReportMultiplicity() {
            var d = PauseIssueProvider.Describe(new[] { typeof(ValidIssueHandler), typeof(OtherValidIssueHandler) }, Array.Empty<Type>()).Single();
            StringAssert.EndsWith("handler.multiple", d.ruleId); Assert.IsTrue(d.blocking);
        }
    }
}