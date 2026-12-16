using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Tests {
    public sealed class AiBoundaryReviewTests {
        [Serializable] public sealed class Child {
            [Secret, JsonProperty("wireSecret")] public string value;
            public int ordinary;
        }
        [Serializable] public sealed class Nested { public Child child; }
        [Serializable] public sealed class Grouped { public Dictionary<string, Child[]> children; }
        [Serializable] public abstract class Base { }
        [Serializable] public sealed class Implementation : Base { [Secret] public string value; }
        [Serializable] public sealed class Managed { [SerializeReference] public Base child; }
        [Serializable] public sealed class Numeric { public float number; }
        [Serializable] public sealed class Recursive { public Recursive next; public int number; }

        [Test] public void InstallerIsRegisteredAsAnEditorMenuCommand() {
            var method = typeof(CoreActions).GetMethod(nameof(CoreActions.InstallAiGuide));
            Assert.That(method.GetCustomAttributes(typeof(MenuItem), false).Length, Is.EqualTo(1));
        }
        [Test] public void NestedWireSecretUsesSingleUseLeaseAndRedactsResults() {
            var calls = 0;
            var action = new TypedCoreAction<Nested>(new ActionDescriptor { id = "review.nested" }, _ => null,
                input => { calls++; Assert.That(input.child.ordinary, Is.EqualTo(7)); return new ActionResult { status = "applied", message = input.child.value }; });
            var plan = action.Preview("{\"child\":{\"wireSecret\":\"synthetic-review-canary\",\"ordinary\":7}}");
            Assert.That(plan.inputJson, Does.Not.Contain("synthetic-review-canary"));
            Assert.That(plan.secretToken, Is.Not.Null.And.Not.Empty);
            Assert.That(action.Apply(plan, plan.revision).message, Does.Not.Contain("synthetic-review-canary"));
            Assert.That(action.Apply(plan, plan.revision).errorCode, Is.EqualTo("secretActionFailed"));
            Assert.That(calls, Is.EqualTo(1));
        }
        [Test] public void DictionaryArraySecretKeepsSchemaAndMaskingConsistent() {
            var action = new TypedCoreAction<Grouped>(new ActionDescriptor { id = "review.grouped" }, _ => null, _ => new ActionResult { status = "applied" });
            var plan = action.Preview("{\"children\":{\"arbitrary.key\":[{\"wireSecret\":\"synthetic-review-canary\"}]}}");
            Assert.That(action.GeneratedSchema, Does.Contain("\"secret\":true"));
            Assert.That(plan.inputJson, Does.Not.Contain("synthetic-review-canary"));
            Assert.That(action.Apply(plan, plan.revision).status, Is.EqualTo("applied"));
        }
        [TestCase(null)] [TestCase("")] [TestCase("missing")]
        public void NestedInlineSecretCannotReplaceMissingLease(string token) {
            var calls = 0;
            var action = new TypedCoreAction<Nested>(new ActionDescriptor { id = "review.nested.inline" }, _ => null, _ => { calls++; return new ActionResult { status = "applied" }; });
            var plan = new ActionPlan { actionId = action.Descriptor.id, revision = Revision.Current(), secretToken = token, inputJson = "{\"child\":{\"wireSecret\":\"synthetic-review-canary\"}}" };
            Assert.That(action.Apply(plan, plan.revision).errorCode, Is.EqualTo("secretActionFailed"));
            Assert.That(calls, Is.Zero);
        }
        [Test] public void ManagedReferenceSecretIsMaskedAndInlineReplayCannotBypassLease() {
            var calls = 0;
            var action = new TypedCoreAction<Managed>(new ActionDescriptor { id = "review.managed" }, _ => null,
                input => { calls++; return new ActionResult { status = "applied", message = ((Implementation)input.child).value }; });
            var input = ActionInput.Serialize(new Managed { child = new Implementation { value = "synthetic-review-canary" } });
            var plan = action.Preview(input);
            Assert.That(plan.inputJson, Does.Not.Contain("synthetic-review-canary"));
            Assert.That(action.Apply(plan, plan.revision).message, Does.Not.Contain("synthetic-review-canary"));
            var forged = new ActionPlan { actionId = action.Descriptor.id, revision = plan.revision, inputJson = input };
            Assert.That(action.Apply(forged, plan.revision).errorCode, Is.EqualTo("secretActionFailed"));
            Assert.That(calls, Is.EqualTo(1));
        }
        [Test] public void NestedValidationFailureCannotLeakTheValue() {
            var action = new TypedCoreAction<Nested>(new ActionDescriptor { id = "review.nested.validation" },
                input => "Rejected " + input.child.value, _ => new ActionResult { status = "applied" });
            var error = Assert.Throws<ArgumentException>(() => action.Preview("{\"child\":{\"wireSecret\":\"synthetic-review-canary\"}}"));
            Assert.That(error.Message, Does.Not.Contain("synthetic-review-canary"));
        }
        [TestCase("1e100")] [TestCase("-1e100")]
        public void FiniteJsonNumberMustNotOverflowSingle(string number) {
            Assert.Throws<ArgumentException>(() => ActionInput.Parse<Numeric>("{\"number\":" + number + "}"));
        }
        [TestCase("3.4028234e38")] [TestCase("-3.4028234e38")] [TestCase("0")]
        public void FiniteSingleValuesStillRoundTrip(string number) {
            var input = ActionInput.Parse<Numeric>("{\"number\":" + number + "}");
            Assert.That(float.IsInfinity(input.number) || float.IsNaN(input.number), Is.False);
            Assert.That(ActionInput.Parse<Numeric>(ActionInput.Serialize(input)).number, Is.EqualTo(input.number));
        }
        [Test] public void RecursiveOrdinaryDtoDoesNotRequireASecretLease() {
            var action = new TypedCoreAction<Recursive>(new ActionDescriptor { id = "review.recursive" }, _ => null,
                input => new ActionResult { status = input.next.number == 9 ? "applied" : "partialFailure" });
            var plan = action.Preview("{\"next\":{\"number\":9}}");
            Assert.That(string.IsNullOrEmpty(plan.secretToken), Is.True);
            Assert.That(action.Apply(plan, plan.revision).status, Is.EqualTo("applied"));
        }
    }
}