using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;

namespace RiseOn.Core.Tests {
    public sealed class PackageCatalogPreparationTests {
        [Test] public async Task LocalMetadataUsesCatalogRoutingWithoutAddingLocalPackageScopes() {
            var root = Path.Combine(Path.GetTempPath(), "riseon-catalog-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "package.json");
            var metadata = new JObject { ["name"] = "com.riseon.fixture.local", ["version"] = "1.0.0",
                ["dependencies"] = new JObject { ["com.applovin.mediation.ads"] = "8.6.5", ["com.unity.modules.audio"] = "1.0.0" } }.ToString();
            File.WriteAllText(path, metadata);
            try {
                var request = "file:" + root;
                var prepared = await PackageInstallPreparation.Prepare("{}", new PackageChangeInput { add = new[] { request }, remove = Array.Empty<string>() }, false);
                Assert.That(prepared.add, Is.EqualTo(new[] { request }));
                Assert.That(prepared.registryPackages, Does.Contain("com.applovin.mediation.ads"));
                Assert.That(prepared.registryPackages, Does.Contain("com.google.external-dependency-manager"));
                Assert.That(prepared.registryPackages.Any(p => p.StartsWith("com.riseon.", StringComparison.Ordinal)), Is.False);
                Assert.That(prepared.registryPackages, Is.EqualTo(prepared.registryPackages.OrderBy(p => p, StringComparer.Ordinal).ToArray()));
                Assert.That(File.ReadAllText(path), Is.EqualTo(metadata));
            } finally { File.Delete(path); Directory.Delete(root); }
        }

        [Test] public async Task RemovalPreparationHasNoCatalogRoutes() {
            var prepared = await PackageInstallPreparation.Prepare("{}", new PackageChangeInput { add = Array.Empty<string>(), remove = new[] { "com.riseon.fixture.local" } }, false);
            Assert.That(prepared.registryPackages, Is.Empty);
            Assert.That(prepared.graph, Is.Empty);
        }
    }
}