using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiseOn.Core.Tests {
    public sealed class PackageChangeTests {
        const string Id = "utils.pack.change";
        [TestCase("{}")]
        [TestCase("{\"add\":[\"com.riseon.foo@1.0.0\",\"com.riseon.foo@2.0.0\"]}")]
        [TestCase("{\"add\":[\"com.riseon.foo\"],\"remove\":[\"com.riseon.foo\"]}")]
        [TestCase("{\"remove\":[\"com.riseon.foo@1.0.0\"]}")]
        [TestCase("{\"add\":[\"com.riseon.foo@https://outside\"]}")]
        [TestCase("{\"add\":[\"com.riseon..bad\"]}")]
        [TestCase("{\"add\":[\"com.google.ads.mobile.mediation.applovin@13.5.0\"]}")]
        public void SharedExecutorRejectsInvalidOrOutOfPolicyBatchesBeforeStarting(string json) {
            Assert.Throws<ArgumentException>(() => IssueService.Preview(Id, json));
            Assert.That(PackageJobs.IsRunning, Is.False);
        }

        [UnityTest] public IEnumerator MixedBatchSubmitsExactlyOneRequestAndPropagatesRequestFailure() {
            var start = PackageJobs.StartRequest; var writer = PackageJobs.WriteDurable;
            var calls = 0; string[] added = null, removed = null;
            var local = Path.Combine(Path.GetTempPath(), "riseon-batch-" + Guid.NewGuid().ToString("N"));
            var paths = new[] { "a", "b" }.Select(name => Path.Combine(local, name)).ToArray();
            foreach (var path in paths) { Directory.CreateDirectory(path); File.WriteAllText(Path.Combine(path, "package.json"), "{\"name\":\"com.riseon." + Path.GetFileName(path) + "\",\"version\":\"1.0.0\"}"); }
            try {
                PackageJobs.WriteDurable = (_, _) => { };
                PackageJobs.StartRequest = (add, remove) => { calls++; added = add; removed = remove; throw new IOException("injected request failure"); };
                LogAssert.Expect(LogType.Error, new Regex("failed before Package Manager started"));
                LogAssert.Expect(LogType.Error, "Package Manager did not reach the requested terminal state.");
                var pending = IssueService.RunFromEditorAsync(Id, ActionInput.Serialize(new PackageChangeInput { add = paths.Select(path => "file:" + path).ToArray(), remove = new[] { "com.riseon.c", "com.riseon.d" } }));
                while (!pending.IsCompleted) yield return null;
                Assert.That(calls, Is.EqualTo(1)); Assert.That(added, Has.Length.EqualTo(2)); Assert.That(removed, Has.Length.EqualTo(2));
                Assert.That(pending.Result.errorCode, Is.EqualTo("packageJobFailed")); Assert.That(pending.Result.changed, Is.False);
                Assert.That(PackageJobs.IsRunning, Is.False);
            } finally { PackageJobs.End(); PackageJobs.StartRequest = start; PackageJobs.WriteDurable = writer; Directory.Delete(local, true); }
        }

        [Test] public void LocalPackagesAreAuthorizedByManifestIdentity() {
            var root = Path.Combine(Path.GetTempPath(), "riseon-package-policy-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
            try {
                File.WriteAllText(Path.Combine(root, "package.json"), "{\"name\":\"com.riseon.adapter\",\"version\":\"1.0.0\"}");
                var input = ActionInput.Serialize(new PackageChangeInput { add = new[] { "file:" + root } });
                Assert.DoesNotThrow(() => IssueService.Preview(Id, input));
                File.WriteAllText(Path.Combine(root, "package.json"), "{\"name\":\"com.other.adapter\",\"version\":\"1.0.0\"}");
                Assert.Throws<ArgumentException>(() => IssueService.Preview(Id, input));
            } finally { Directory.Delete(root, true); }
        }
    }
}