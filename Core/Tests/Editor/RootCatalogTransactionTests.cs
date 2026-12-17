using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiseOn.Core.Tests {
    public sealed class RootCatalogTransactionTests {
        const string Name = "com.riseon.catalogtransactionfixture";
        string root, manifest;
        Func<string> priorRoot;
        Func<string[], string[], UnityEditor.PackageManager.Requests.AddAndRemoveRequest> priorStart;
        Action<string, string> priorWriter;
        string Job => Path.Combine(root, "Library", "RiseOn", "package-job.json");

        [SetUp] public void SetUp() {
            root = Path.Combine(Path.GetTempPath(), "catalog-transaction-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "Packages"));
            manifest = Path.Combine(root, "Packages", "manifest.json");
            File.WriteAllText(manifest, "{\r\n  \"dependencies\": {}\r\n}\r\n", new UTF8Encoding(true));
            priorStart = PackageJobs.StartRequest; priorWriter = PackageJobs.WriteDurable;
            priorRoot = PackageJobs.ProjectRoot;
            PackageJobs.ProjectRoot = () => root;
        }
        [TearDown] public void TearDown() {
            PackageJobs.End(); PackageJobs.StartRequest = priorStart; PackageJobs.WriteDurable = priorWriter;
            PackageJobs.ProjectRoot = priorRoot;
            Directory.Delete(root, true);
        }
        void Seed(string phase, RootRegistryScopes.ManifestChange change) {
            Directory.CreateDirectory(Path.GetDirectoryName(Job));
            File.WriteAllText(Job, new JObject {
                ["id"] = Guid.NewGuid().ToString("N"), ["operation"] = "Catalog fixture", ["phase"] = phase,
                ["manifestPath"] = manifest, ["registryApplied"] = true, ["startedUtc"] = 0, ["timeoutSeconds"] = 1,
                ["add"] = new JArray(Name + "@1.0.0"), ["remove"] = new JArray(),
                ["registryChange"] = JObject.FromObject(change)
            }.ToString());
        }
        [Test] public void DependencyEditsRetainRequiredRoutingAndReportIncompleteRollback() {
            var change = RootRegistryScopes.Capture(manifest, new[] { Name }); change.Apply();
            var json = JObject.Parse(File.ReadAllText(manifest)); json["dependencies"][Name] = "1.0.0";
            File.WriteAllText(manifest, json.ToString()); var edited = File.ReadAllBytes(manifest);
            Assert.Throws<IOException>(() => change.Restore());
            Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(edited));
        }
        [Test] public void AConcurrentOpenWriterCannotBeReplacedBetweenComparisonAndCommit() {
            var change = RootRegistryScopes.Capture(manifest, new[] { Name }); var before = File.ReadAllBytes(manifest);
            using (var writer = new FileStream(manifest, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
                Assert.Throws<IOException>(() => change.Apply());
            Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(before));
        }
        [Test] public void PreparedRecoveryRestoresExactBytesBeforeDispatch() {
            var before = File.ReadAllBytes(manifest); var change = RootRegistryScopes.Capture(manifest, new[] { Name });
            Seed("prepared", change); change.Apply(); LogAssert.Expect(LogType.Error, new Regex("failed after reload")); PackageJobs.ReconcilePersisted();
            Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(before));
            Assert.That(File.Exists(Job), Is.False);
            Assert.That(PackageJobs.LastResult().status, Is.EqualTo("partialFailure"));
        }
        [Test] public void ExpiredDispatchedRecoveryPreservesConfigurationAndFullRecoveryImages() {
            var change = RootRegistryScopes.Capture(manifest, new[] { Name }); Seed("dispatched", change); change.Apply();
            var before = File.ReadAllBytes(manifest); LogAssert.Expect(LogType.Error, new Regex("failed after reload")); PackageJobs.ReconcilePersisted();
            Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(before));
            Assert.That(PackageJobs.IsRunning, Is.False);
            var recovery = Directory.GetFiles(Path.GetDirectoryName(Job), "package-job-recovery-*.json").Single();
            var snapshot = JObject.Parse(File.ReadAllText(recovery));
            Assert.That((string)snapshot["registryChange"]["before"], Is.EqualTo(change.before));
            Assert.That((string)snapshot["registryChange"]["after"], Is.EqualTo(change.after));
            Assert.That(PackageJobs.LastResult().status, Is.EqualTo("partialFailure"));
        }
        [Test] public void RelocatedRecoveryNeverWritesTheOriginalProjectManifest() {
            var change = RootRegistryScopes.Capture(manifest, new[] { Name });
            change.path = Path.Combine(root, "old-manifest.json");
            File.WriteAllBytes(change.path, Convert.FromBase64String(change.after)); Seed("dispatched", change);
            var before = File.ReadAllBytes(change.path); LogAssert.Expect(LogType.Error, new Regex("failed after reload")); PackageJobs.ReconcilePersisted();
            Assert.That(File.ReadAllBytes(change.path), Is.EqualTo(before));
            Assert.That(PackageJobs.LastResult().status, Is.EqualTo("partialFailure"));
        }
        [Test] public void TerminalWriteFailureRetainsTheOnlyActiveJournalAndPreventsReplacement() {
            Directory.CreateDirectory(Path.Combine(root, "Library", "RiseOn", "package-job-result.json"));
            PackageJobs.StartRequest = (_, _) => throw new IOException("fixture dispatch failure");
            LogAssert.Expect(LogType.Error, new Regex("failed before Package Manager started"));
            LogAssert.Expect(LogType.Error, new Regex("Package terminal receipt could not be saved"));
            PackageJobs.ChangeCatalog("Catalog fixture", new[] { Name + "@1.0.0" }, Array.Empty<string>(), manifest, new[] { Name }, _ => { });
            Assert.That(File.Exists(Job), Is.True);
            var before = File.ReadAllBytes(Job); var starts = 0;
            LogAssert.Expect(LogType.Error, new Regex("Package terminal receipt could not be saved"));
            Assert.That(PackageJobs.Begin("External retry fixture"), Is.Null);
            PackageJobs.StartRequest = (_, _) => { starts++; throw new IOException("must not dispatch"); };
            LogAssert.Expect(LogType.Error, new Regex("Package terminal receipt could not be saved"));
            PackageJobs.ChangeCatalog("Retry fixture", new[] { Name + "@1.0.0" }, Array.Empty<string>(), manifest, new[] { Name }, _ => { });
            Assert.That(starts, Is.EqualTo(0));
            Assert.That((string)JObject.Parse(File.ReadAllText(Job))["operation"], Is.EqualTo("Catalog fixture"));
        }
        [Test] public void FailedApplyNeverRollsBackScopesWrittenByAnotherOwner() {
            byte[] concurrent = null;
            PackageJobs.WriteDurable = (path, json) => {
                Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, json);
                var change = JObject.Parse(json)["registryChange"];
                if (concurrent == null) { concurrent = Convert.FromBase64String((string)change["after"]); File.WriteAllBytes(manifest, concurrent); }
            };
            var starts = 0; PackageJobs.StartRequest = (_, _) => { starts++; throw new IOException("must not dispatch"); };
            LogAssert.Expect(LogType.Error, new Regex("failed before Package Manager started"));
            PackageJobs.ChangeCatalog("Catalog fixture", new[] { Name + "@1.0.0" }, Array.Empty<string>(), manifest, new[] { Name }, _ => { });
            Assert.That(starts, Is.EqualTo(0)); Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(concurrent));
        }
        [Test] public void CleanPrecommitFailureLeavesNoTemporaryManifestImages() {
            var change = RootRegistryScopes.Capture(manifest, new[] { Name });
            var before = File.ReadAllBytes(manifest);
            var beforeCommit = RootRegistryScopes.BeforeCommit;
            try {
                RootRegistryScopes.BeforeCommit = _ => throw new IOException("fixture precommit failure");
                Assert.Throws<IOException>(() => change.Apply());
                Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(before));
                Assert.That(Directory.GetFiles(Path.GetDirectoryName(manifest)), Is.EqualTo(new[] { manifest }));
            } finally { RootRegistryScopes.BeforeCommit = beforeCommit; }
        }
        [Test] public void NoopRoutingPersistsRequiredRegistryPolicyBeforeDispatch() {
            RootRegistryScopes.Install(manifest, new[] { Name });
            var before = File.ReadAllBytes(manifest);
            bool inspected = false;
            PackageJobs.StartRequest = (_, _) => {
                var state = JObject.Parse(File.ReadAllText(Job));
                Assert.That(state["registryChange"].Type, Is.EqualTo(JTokenType.Null));
                Assert.That(state["registryPackages"].Values<string>(), Does.Contain(Name));
                Assert.That((string)state["phase"], Is.EqualTo("dispatched"));
                inspected = true; throw new IOException("fixture inspected no-op dispatch");
            };
            LogAssert.Expect(LogType.Error, new Regex("failed before Package Manager started"));
            PackageJobs.ChangeCatalog("Catalog fixture", new[] { Name + "@1.0.0" }, Array.Empty<string>(), manifest, new[] { Name }, _ => { });
            Assert.That(inspected, Is.True);
            Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(before));
        }
        [Test] public void ScopesAndRecoveryImagesAreDurableBeforeUpmDispatch() {
            bool inspected = false;
            PackageJobs.StartRequest = (_, _) => {
                var state = JObject.Parse(File.ReadAllText(Job));
                Assert.That((string)state["phase"], Is.EqualTo("dispatched"));
                Assert.That((bool)state["registryApplied"], Is.True);
                Assert.That((string)state["registryChange"]["before"], Is.Not.Empty);
                Assert.That((string)state["registryChange"]["after"], Is.Not.Empty);
                Assert.That(File.ReadAllText(manifest), Does.Contain("com.riseon"));
                inspected = true; throw new IOException("fixture inspected dispatch");
            };
            LogAssert.Expect(LogType.Error, new Regex("failed before Package Manager started"));
            PackageJobs.ChangeCatalog("Catalog fixture", new[] { Name + "@1.0.0" }, Array.Empty<string>(), manifest, new[] { Name }, _ => { });
            Assert.That(inspected, Is.True);
        }
        [Test] public void AWriterInTheAtomicCommitWindowIsRestoredAndItsExactImageRetained() {
            var change = RootRegistryScopes.Capture(manifest, new[] { Name });
            var concurrent = Encoding.UTF8.GetBytes("{\"dependencies\":{\"org.concurrent\":\"2.0.0\"},\"custom\":23}");
            var beforeCommit = RootRegistryScopes.BeforeCommit;
            try {
                RootRegistryScopes.BeforeCommit = path => File.WriteAllBytes(path, concurrent);
                Assert.Throws<IOException>(() => change.Apply());
                Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(concurrent));
                var image = Directory.GetFiles(Path.GetDirectoryName(manifest), "*.conflict").Single();
                Assert.That(File.ReadAllBytes(image), Is.EqualTo(concurrent));
            } finally { RootRegistryScopes.BeforeCommit = beforeCommit; }
        }
    }
}
