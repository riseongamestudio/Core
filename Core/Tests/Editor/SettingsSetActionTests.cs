using System;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Tests {
    public sealed class SettingsSetActionTests {
        const string Path = "Assets/RiseOnSettingsSetTest.asset";

        [SetUp] public void Create() => AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<RootOverviewTestOwner>(), Path);
        [TearDown] public void Delete() => AssetDatabase.DeleteAsset(Path);

        [Test] public void AValueIsListedPreviewedAndApplied() {
            var number = Numbers()[0];
            var next = (long.Parse(number.value) + 1).ToString();
            var json = Input(number.path, next);
            var plan = IssueService.Preview("core.settings.set", json);
            Assert.That(plan.changes.Select(change => change.path), Is.EqualTo(new[] { Path }));
            Assert.That(plan.warnings, Is.EqualTo(new[] { $"{number.path}: {number.value} -> {next}" }));
            Assert.That(Numbers()[0].value, Is.EqualTo(number.value), "Preview must not write.");
            var result = IssueService.ApplyPlan(plan, plan.revision);
            Assert.That(result.status, Is.EqualTo("applied"), result.message);
            Assert.That(Numbers()[0].value, Is.EqualTo(next));
            Assert.That(IssueService.Preview("core.settings.set", json).changes, Is.Empty);
        }

        [Test] public void WrongInputSaysWhatIsNeeded() {
            var number = Numbers()[0];
            Assert.That(Assert.Throws<ArgumentException>(() => IssueService.Preview("core.settings.set", Input(number.path, "many"))).Message, Does.Contain("a whole number"));
            Assert.That(Assert.Throws<ArgumentException>(() => IssueService.Preview("core.settings.set", Input("no.such.path", "1"))).Message, Does.Contain("no.such.path"));
            Assert.That(Assert.Throws<ArgumentException>(() => SettingsValues.Load("Assets")).Message, Does.Contain("riseon settings"));
        }

        [TestCase("rootMaterialHex", true)]
        [TestCase("apiSecret", true)]
        [TestCase("sortingOrder", false)]
        public void SecretsAreKnownByName(string path, bool expected) => Assert.That(SettingsValues.IsSecret(path), Is.EqualTo(expected));

        static SettingsValue[] Numbers() => SettingsValues.Read(SettingsValues.Load(Path)).Where(value => value.type == "Integer").ToArray();
        static string Input(string path, string value) => $"{{\"asset\":\"{Path}\",\"values\":[{{\"path\":\"{path}\",\"value\":\"{value}\"}}]}}";
    }
}