using System;
using NUnit.Framework;
using RiseOn.Utility.Editor;
using UnityEngine;

namespace RiseOn.Utility.Tests {
    public sealed class SerializedPlanRoundTripTests {
        [Serializable] public sealed class Plain { public int value; }
        [Serializable] public sealed class Sensitive { [Secret] public string value; }

        [Test]
        public void NonSecretPlanSurvivesActualJsonUtilityDeserializeAndAsyncApply() {
            var id = "test.roundtrip." + Guid.NewGuid().ToString("N");
            var calls = 0;
            ProviderRegistry.Register<Plain>(new ActionDescriptor { id = id }, _ => null,
                input => { calls++; Assert.That(input.value, Is.EqualTo(23)); return new ActionResult { status = "applied", changed = true }; });
            var plan = IssueService.Preview(id, "{\"value\":23}");
            var wire = JsonUtility.ToJson(plan);
            var parsed = JsonUtility.FromJson<ActionPlan>(wire);
            // Unity 6.7 converts a JSON null string field to empty, so a token-null branch is insufficient.
            Assert.That(string.IsNullOrEmpty(parsed.secretToken), Is.True);
            var result = IssueService.ApplyAsync(id, wire, plan.revision).GetAwaiter().GetResult();
            Assert.That(result.status, Is.EqualTo("applied"));
            Assert.That(calls, Is.EqualTo(1));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("null")]
        public void SecretPlanWithoutLiveTokenCannotFallBackToInlineInput(string token) {
            var id = "test.secret.missing." + Guid.NewGuid().ToString("N");
            var calls = 0;
            var action = ProviderRegistry.Register<Sensitive>(new ActionDescriptor { id = id }, _ => null,
                input => { calls++; return new ActionResult { status = "applied" }; });
            var plan = IssueService.Preview(id, "{\"value\":\"private-test-value\"}");
            plan.secretToken = token;
            plan.inputJson = "{\"value\":\"private-test-value\"}";
            var result = action.Apply(plan, plan.revision);
            Assert.That(result.errorCode, Is.EqualTo("secretActionFailed"));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void SecretPlanRoundTripUsesLeaseThenRejectsReplay() {
            var id = "test.secret.roundtrip." + Guid.NewGuid().ToString("N");
            var calls = 0;
            ProviderRegistry.Register<Sensitive>(new ActionDescriptor { id = id }, _ => null,
                input => { calls++; Assert.That(input.value, Is.EqualTo("private-test-value")); return new ActionResult { status = "applied" }; });
            var plan = IssueService.Preview(id, "{\"value\":\"private-test-value\"}");
            var wire = JsonUtility.ToJson(plan);
            Assert.That(wire, Does.Not.Contain("private-test-value"));
            Assert.That(IssueService.Apply(id, wire, plan.revision).status, Is.EqualTo("applied"));
            Assert.That(IssueService.Apply(id, wire, plan.revision).errorCode, Is.EqualTo("secretActionFailed"));
            Assert.That(calls, Is.EqualTo(1));
        }
    }
}