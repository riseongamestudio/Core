using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;

namespace RiseOn.Core.Tests {
    public sealed class PackageInstallPreparationTests {
        string root;
        [SetUp] public void SetUp() {
            root = Path.Combine(Path.GetTempPath(), "riseon-install-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }
        [TearDown] public void TearDown() { Directory.Delete(root, true); }

        string Package(string folder, string name, JObject dependencies = null, string version = "1.0.0") {
            var path = Path.Combine(root, folder);
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, "package.json"), new JObject {
                ["name"] = name, ["version"] = version, ["dependencies"] = dependencies ?? new JObject()
            }.ToString());
            return "file:" + path;
        }
        static PackageChangeInput Input(params string[] add) => new() { add = add, remove = Array.Empty<string>() };
        static PackageChangeAction Action() => new("test.pack.change", "Test package change", name => name.StartsWith("com.riseon.", StringComparison.Ordinal), true);

        [Test] public async Task LocalGraphVisitsTransitiveCyclesWithoutAnEditorCatalog() {
            var a = "file:" + Path.Combine(root, "a");
            var b = Package("b", "com.riseon.fixture.b", new JObject { ["com.riseon.fixture.a"] = a });
            Package("a", "com.riseon.fixture.a", new JObject { ["com.riseon.fixture.b"] = b });
            var prepared = await PackageInstallPreparation.Prepare("{}", Input(a), false);
            Assert.That(prepared.graph, Has.Length.EqualTo(2));
            Assert.That(prepared.graph, Is.EqualTo(prepared.graph.OrderBy(value => value, StringComparer.Ordinal).ToArray()));
            Assert.That(prepared.add, Is.EqualTo(new[] { a }));
        }
        [Test] public async Task DeclaredModulesDoNotCreateAutomaticRequestsOrWarnings() {
            var package = Package("a", "com.riseon.fixture.a", new JObject { ["com.unity.modules.audio"] = "1.0.0" });
            var plan = await Action().PreviewAsync(ActionInput.Serialize(Input(package)));
            var prepared = JObject.Parse(plan.preparationJson);
            Assert.That(prepared["add"].Values<string>(), Is.EqualTo(new[] { package }));
            Assert.That(prepared["automatic"], Is.Null);
            Assert.That(prepared["builtInManifest"], Is.Null);
            Assert.That(plan.warnings, Is.Empty);
        }
        [Test] public void LocalDependencyMustMatchDeclaredIdentity() {
            var other = Package("other", "com.riseon.fixture.other");
            var parent = Package("a", "com.riseon.fixture.a", new JObject { ["com.riseon.fixture.b"] = other });
            Assert.ThrowsAsync<ArgumentException>(async () => await PackageInstallPreparation.Prepare("{}", Input(parent), false));
        }
        [Test] public void ConflictingLocalIdentitiesAreRejected() {
            var first = Package("first", "com.riseon.fixture.same");
            var second = Package("second", "com.riseon.fixture.same");
            Assert.ThrowsAsync<ArgumentException>(async () => await PackageInstallPreparation.Prepare("{}", Input(first, second), false));
        }
        [Test] public void RequiredTransitivePackageCannotAlsoBeRemoved() {
            var child = Package("b", "com.riseon.fixture.b");
            var parent = Package("a", "com.riseon.fixture.a", new JObject { ["com.riseon.fixture.b"] = child });
            var input = Input(parent); input.remove = new[] { "com.riseon.fixture.b" };
            Assert.ThrowsAsync<ArgumentException>(async () => await PackageInstallPreparation.Prepare("{}", input, false));
        }
        [TestCase("^1.0.0")]
        [TestCase("01.0.0")]
        [TestCase("1.0.0-01")]
        [TestCase("1.0.0-alpha..1")]
        [TestCase("1.0.0+build..1")]
        [TestCase("")]
        [TestCase(null)]
        public void LocalVersionsMustBeExact(string version) {
            var package = Package("a", "com.riseon.fixture.a", version: version);
            Assert.ThrowsAsync<ArgumentException>(async () => await PackageInstallPreparation.Prepare("{}", Input(package), false));
        }
        [TestCase("^1.0.0")]
        [TestCase("")]
        [TestCase(null)]
        public void OwnedDependencyVersionsMustBeExact(string version) {
            var package = Package("a", "com.riseon.fixture.a", new JObject { ["com.riseon.fixture.b"] = version });
            Assert.ThrowsAsync<ArgumentException>(async () => await PackageInstallPreparation.Prepare("{}", Input(package), false));
        }
        [Test] public void RelativeFileReferencesAreRejected() {
            Assert.ThrowsAsync<ArgumentException>(async () => await PackageInstallPreparation.Prepare("{}", Input("file:relative"), false));
        }
        [Test] public async Task ThirdPartyVersionRangesRemainOwnedByUpm() {
            var package = Package("a", "com.riseon.fixture.a", new JObject { ["com.vendor.fixture"] = "^1.0.0" });
            var prepared = await PackageInstallPreparation.Prepare("{}", Input(package), false);
            Assert.That(prepared.graph, Has.Length.EqualTo(1));
        }
        [Test] public async Task RemovalOnlyPlanHasAnEmptyGraph() {
            var prepared = await PackageInstallPreparation.Prepare("{}", new PackageChangeInput { add = Array.Empty<string>(), remove = new[] { "com.riseon.fixture.a" } }, false);
            Assert.That(prepared.graph, Is.Empty);
            Assert.That(prepared.remove, Is.EqualTo(new[] { "com.riseon.fixture.a" }));
        }
        [Test] public async Task TransitiveMetadataDriftRejectsApplyBeforeAnyPackageRequest() {
            var child = Package("b", "com.riseon.fixture.b");
            var parent = Package("a", "com.riseon.fixture.a", new JObject { ["com.riseon.fixture.b"] = child });
            var action = Action();
            var plan = await action.PreviewAsync(ActionInput.Serialize(Input(parent)));
            Package("b", "com.riseon.fixture.b", version: "2.0.0");
            var result = await action.ApplyAsync(plan, plan.revision);
            Assert.That(result.status, Is.EqualTo("stalePlan"));
            Assert.That(PackageJobs.IsRunning, Is.False);
        }
        [Test] public async Task PreparedEvidenceCannotBeReboundToDifferentInput() {
            var first = Package("a", "com.riseon.fixture.a");
            var second = Package("b", "com.riseon.fixture.b");
            var action = Action();
            var plan = await action.PreviewAsync(ActionInput.Serialize(Input(first)));
            plan.inputJson = ActionInput.Serialize(Input(second));
            Assert.ThrowsAsync<ArgumentException>(async () => await action.ApplyAsync(plan, plan.revision));
            Assert.That(PackageJobs.IsRunning, Is.False);
        }
        [Test] public void SynchronousLocalPreviewUsesTheSameDependencyEvidence() {
            var package = Package("a", "com.riseon.fixture.a");
            var plan = Action().Preview(ActionInput.Serialize(Input(package)));
            Assert.That(JObject.Parse(plan.preparationJson)["graph"].Count(), Is.EqualTo(1));
            Assert.That(plan.requiresRecompile, Is.True);
        }
    }
}