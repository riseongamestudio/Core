using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEngine;

namespace RiseOn.Core.Tests {
    public sealed class ActionInputContractTests {
        [Test]
        public void UnknownFileHashesSurviveSerializedActionPlanRoundTrip() {
            var plan = new ActionPlan { actionId = "test.create" };
            plan.changes.Add(new FileChange("Assets/Settings.asset", null, null, "create"));
            plan.changes.Add(new FileChange("Assets/Existing.asset", "old", "new", "write"));
            var copy = JsonUtility.FromJson<ActionPlan>(JsonUtility.ToJson(plan));
            Assert.That(copy.changes.Count, Is.EqualTo(2));
            for (var i = 0; i < plan.changes.Count; i++) {
                Assert.That(copy.changes[i].beforeHash, Is.EqualTo(plan.changes[i].beforeHash));
                Assert.That(copy.changes[i].afterHash, Is.EqualTo(plan.changes[i].afterHash));
            }
            Assert.That(copy.changes[0].afterHash, Is.Empty);
            Assert.That(copy.changes[1].afterHash, Is.EqualTo("new"));
        }

        public enum Choice { First, Second }
        [Serializable] public sealed class Child {
            [JsonProperty("wireName", Required = Required.Always)] public int value;
            [JsonIgnore] public string ignored;
        }
        [Serializable] public sealed class Shapes {
            [JsonProperty(Required = Required.Always)] public Child child;
            public Dictionary<string, Child[]> map;
            public int? optional;
            public Choice choice;
            public float number;
            public bool enabled;
            [SerializeField] string hidden;
            public string Hidden => hidden;
        }
        const string Valid = "{\"child\":{\"wireName\":3},\"map\":{\"arbitraryKey\":[{\"wireName\":4}]},\"optional\":5,\"choice\":\"Second\",\"number\":1.5,\"enabled\":true,\"hidden\":\"serialized\"}";

        [Test] public void SchemaAndParserUseTheSameResolvedObjectDictionaryArrayAndNullableContracts() {
            var value = ActionInput.Parse<Shapes>(Valid);
            Assert.That(value.child.value, Is.EqualTo(3)); Assert.That(value.map["arbitraryKey"][0].value, Is.EqualTo(4));
            Assert.That(value.optional, Is.EqualTo(5)); Assert.That(value.choice, Is.EqualTo(Choice.Second)); Assert.That(value.Hidden, Is.EqualTo("serialized"));
            var roundtrip = ActionInput.Parse<Shapes>(ActionInput.Serialize(value));
            Assert.That(roundtrip.map["arbitraryKey"][0].value, Is.EqualTo(4));
            var schema = JObject.Parse(ActionInput.Schema<Shapes>());
            Assert.That((bool)schema["child"]["properties"]["wireName"]["required"], Is.True);
            Assert.That(schema["child"]["properties"]["ignored"], Is.Null);
            Assert.That((string)schema["map"]["additionalProperties"]["items"]["properties"]["wireName"]["type"], Is.EqualTo("integer"));
            Assert.That((bool)schema["optional"]["nullable"], Is.True);
            Assert.That(ActionInput.Parse<Shapes>(Valid.Replace("\"optional\":5", "\"optional\":null")).optional, Is.Null);
        }

        [TestCase("{\"child\":{\"wireName\":\"3\"}}")]
        [TestCase("{\"child\":{\"wireName\":3.5}}")]
        [TestCase("{\"child\":{\"wireName\":null}}")]
        [TestCase("{\"child\":{}}")]
        [TestCase("{\"child\":null}")]
        [TestCase("{\"child\":{\"wireName\":3,\"ignored\":\"x\"}}")]
        [TestCase("{\"child\":{\"WireName\":3}}")]
        [TestCase("{\"child\":{\"wireName\":3},\"map\":{\"key\":[{\"wireName\":4,\"unknown\":0}]}}")]
        [TestCase("{\"child\":{\"wireName\":3},\"map\":[]}")]
        [TestCase("{\"child\":{\"wireName\":3},\"choice\":\"Unknown\"}")]
        [TestCase("{\"child\":{\"wireName\":3},\"choice\":1}")]
        [TestCase("{\"child\":{\"wireName\":3},\"enabled\":1}")]
        [TestCase("{\"child\":{\"wireName\":3},\"optional\":true}")]
        [TestCase("{\"child\":{\"wireName\":3,\"wireName\":4}}")]
        [TestCase("{\"child\":{\"wireName\":3}} {}")]
        public void RejectsTheWholeClassOfAmbiguousOrCoercedInputs(string json) {
            Assert.Throws<ArgumentException>(() => ActionInput.Parse<Shapes>(json));
        }
    }
}