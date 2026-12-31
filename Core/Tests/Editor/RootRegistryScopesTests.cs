using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using RiseOn.Core.Editor;

namespace RiseOn.Core.Tests {
    public sealed class RootRegistryScopesTests {
        const string A = "com.riseon.a", B = "com.riseon.b";
        static RootCatalogOperationRequest Install() => new RootCatalogOperationRequest(RootCatalogOperationKind.Install, A, "1.0.0", null, null);
        static RootCatalogPackage Package(string name, params string[] dependencies) =>
            new RootCatalogPackage(name, name, null, null, null, new[] {
                new RootCatalogVersion("1.0.0", dependencies.Select(x => new RootCatalogDependency(x, "1.0.0")))
            }, null);

        [Test] public void MissingScopesAreResolvedAcrossNestedPackagesAndCycles() {
            var graph = new RootCatalogSnapshot(new[] {
                Package(A, B, "com.unity.ugui"), Package(B, A, "com.google.firebase.app", "com.applovin.mediation.ads",
                    "com.apple.unityplugin.gamekit", "appsflyer-unity-plugin", "com.adjust.sdk", "com.cysharp.unitask", "com.annulusgames.lit-motion")
            }, "");
            var names = RootRegistryScopes.Required(Install(), graph).ToArray();
            Assert.That(names, Does.Contain("com.google.external-dependency-manager"));
            Assert.That(names.Count(x => x == A), Is.EqualTo(1));
            var after = RootRegistryScopes.Prepare("{}", names);
            foreach (var scope in new[] { "com.riseon", "com.google", "com.google.firebase", "com.applovin", "com.apple.unityplugin",
                "appsflyer-unity-plugin", "com.adjust", "com.annulusgames", "com.cysharp" })
                Assert.That(after, Does.Contain("\"" + scope + "\""));
            Assert.That(after, Does.Not.Contain("com.unity"));
            Assert.That(RootRegistryScopes.Prepare(after, names), Is.EqualTo(after));
        }
        [Test] public void NarrowPlayGamesScopeAlsoRoutesEdm4u() {
            var graph = new RootCatalogSnapshot(new[] { Package(A, "com.google.play.games") }, "");
            const string original = "{\"scopedRegistries\":[{\"name\":\"OpenUPM\",\"url\":\"https://package.openupm.com\",\"scopes\":[\"com.google.play.games\"]}]}";
            var names = RootRegistryScopes.Required(Install(), graph).ToArray();
            Assert.That(names, Does.Contain("com.google.external-dependency-manager"));
            Assert.That(RootRegistryScopes.Prepare(original, names), Does.Contain("\"com.google\""));
        }
        [Test] public void RegistryUndoPreservesUnrelatedManifestEditsAndReportsScopeConflicts() {
            var file = Path.GetTempFileName();
            try {
                File.WriteAllText(file, "{\"custom\":17}");
                var restore = RootRegistryScopes.Install(file, new[] { A });
                File.WriteAllText(file, File.ReadAllText(file).Replace("17", "18"));
                restore();
                Assert.That(File.ReadAllText(file), Does.Not.Contain("scopedRegistries"));
                Assert.That(File.ReadAllText(file), Does.Contain("18"));
                restore = RootRegistryScopes.Install(file, new[] { A });
                var concurrent = File.ReadAllText(file).Replace("\"com.riseon\"", "\"com.riseon\", \"org.custom\"");
                File.WriteAllText(file, concurrent);
                Assert.Throws<IOException>(() => restore());
                Assert.That(File.ReadAllText(file), Is.EqualTo(concurrent));
            } finally { File.Delete(file); }
        }
        [Test] public void MissingDetailsAreNotInterpretedAsAnEmptyDependencyList() {
            var flat = RootCatalogRegistryParser.Parse("{\"com.riseon.b\":{\"version\":\"1.0.0\"}}", "registry", out _).Single();
            var graph = new RootCatalogSnapshot(new[] { Package(A, B), new RootCatalogPackage(B, B, "", null, null, flat.Versions, null) }, "");
            Assert.Throws<InvalidOperationException>(() => RootRegistryScopes.Required(Install(), graph).ToArray());
            Assert.Throws<InvalidOperationException>(() => RootRegistryScopes.Required(Install(), RootCatalogSnapshot.Empty).ToArray());
        }
        [Test] public void ExistingCustomSourcesCannotBeHijackedOrSilentlyReplaced() {
            const string custom = "{\"scopedRegistries\":[{\"name\":\"Custom\",\"url\":\"https://example.org\",\"scopes\":[\"com.riseon\"]}]}";
            Assert.Throws<InvalidDataException>(() => RootRegistryScopes.Prepare(custom, new[] { A }));
            Assert.That(RootRegistryScopes.Prepare(custom, new[] { "com.unity.ugui", "com.riseonother" }), Is.EqualTo(custom));
        }
        [Test] public void PlayGamesMigrationPreservesFirebaseAndUnrelatedConfiguration() {
            const string original = "{\"custom\":17,\"scopedRegistries\":[{\"name\":\"Local\",\"url\":\"https://upm.riseongamestudio.com/\",\"scopes\":[\"com.google.play.games\",\"com.google.firebase\"]},{\"name\":\"Empty\",\"url\":\"https://upm.riseongamestudio.com\",\"scopes\":[]}]}";
            var after = RootRegistryScopes.Prepare(original, new[] { "com.google.play.games", "com.google.firebase.app" });
            Assert.That(after, Does.Contain("https://package.openupm.com"));
            Assert.That(after, Does.Contain("\"com.google\""));
            Assert.That(after, Does.Not.Contain("com.google.play.games"));
            Assert.That(after, Does.Contain("com.google.firebase"));
            Assert.That(after, Does.Contain("\"Empty\""));
            Assert.That(after, Does.Contain("\"custom\": 17"));
        }
        [Test] public void RemoveDoesNotMigrateOrAddAnyScope() {
            var op = new RootCatalogOperationRequest(RootCatalogOperationKind.Remove, A, null, "1.0.0", null);
            Assert.That(RootRegistryScopes.Required(op, RootCatalogSnapshot.Empty), Is.Empty);
        }
        [Test] public void RollbackPreservesBytesAndNeverOverwritesAConcurrentEdit() {
            var file = Path.GetTempFileName();
            try {
                File.WriteAllText(file, "{\r\n}\r\n", new UTF8Encoding(true));
                var original = File.ReadAllBytes(file);
                var restore = RootRegistryScopes.Install(file, new[] { A });
                Assert.That(File.ReadAllBytes(file).Take(3), Is.EqualTo(original.Take(3)));
                Assert.That(RootRegistryScopes.Install(file, new[] { A }), Is.Null);
                restore();
                Assert.That(File.ReadAllBytes(file), Is.EqualTo(original));
                restore = RootRegistryScopes.Install(file, new[] { A });
                File.WriteAllText(file, "{\"concurrent\":true}");
                restore();
                Assert.That(File.ReadAllText(file), Is.EqualTo("{\"concurrent\":true}"));
            } finally { File.Delete(file); }
        }
    }
}