using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Utility.Editor;
using RiseOn.Utility.TestSupport;
using UnityEditor;

namespace RiseOn.Utility.Tests {
    public enum CodeRenameNameofFixture { Max }

    public sealed class CodeRenameSnapshotTests {
        [TestCase(UnityEngine.RuntimePlatform.WindowsEditor, "", "dotnet.exe")]
        [TestCase(UnityEngine.RuntimePlatform.LinuxEditor, "", "dotnet")]
        [TestCase(UnityEngine.RuntimePlatform.OSXEditor, "Resources/Scripting", "dotnet")]
        public void BundledScriptingUsesTheEditorPlatformRoot(UnityEngine.RuntimePlatform platform, string relative, string executable) {
            var contents = Path.Combine("Editor", "Contents");
            var scripting = CodeRename.BundledScripting(contents, platform);
            var root = relative.Length is 0 ? contents : Path.Combine(contents, relative);
            Assert.That(scripting.Root, Is.EqualTo(root));
            Assert.That(scripting.Dotnet, Is.EqualTo(Path.Combine(root, "NetCoreRuntime", executable)));
            Assert.Throws<PlatformNotSupportedException>(() => CodeRename.BundledScripting(contents, UnityEngine.RuntimePlatform.OSXPlayer));
        }

        [Test]
        public void AcceptWithoutAPendingInverseDoesNotRequireItsFolder() {
            var folder = "Library/RiseOn/NoInverse_" + Guid.NewGuid().ToString("N");
            Assert.DoesNotThrow(() => CodeRename.Accept(folder + "/inverse.json"));
            Assert.That(Directory.Exists(folder), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NameofOverloadsPreserveUnrelatedNamesAndDetectConditionalBindings(bool conflict) {
            var path = "Assets/RenameNameof_" + Guid.NewGuid().ToString("N") + "/Caller.cs";
            using var guard = new FileGuard(path);
            EditorApplication.LockReloadAssemblies();
            AssetDatabase.StartAssetEditing();
            try {
                var aliases = conflict ? "#if RENAME_TARGET\nusing K = RiseOn.Utility.Tests.CodeRenameNameofFixture;\n#else\nusing K = System.Math;\n#endif\n" : "using K = System.Math;\n";
                var original = aliases + "using Keys = RiseOn.Utility.Tests.CodeRenameNameofFixture;\ninternal class NameofCaller { public Keys Value = Keys.Max; public string Label = nameof(K.Max); }";
                File.WriteAllText(path, original);
                if (conflict) {
                    var error = Assert.Throws<InvalidOperationException>(() => CodeRename.Preview(typeof(CodeRenameNameofFixture), new[] { ("Max", "Maximum") }));
                    Assert.That(error.Message, Does.Contain("Conflicting conditional binding"));
                    Assert.That(File.ReadAllText(path), Is.EqualTo(original));
                    return;
                }
                var plan = CodeRename.Preview(typeof(CodeRenameNameofFixture), new[] { ("Max", "Maximum") });
                Assert.That(plan.Paths, Is.EqualTo(new[] { Path.GetFullPath(path) }));
                Assert.That(plan.TotalReferences, Is.EqualTo(1));
                Assert.That(File.ReadAllText(path), Is.EqualTo(original), "Preview must not write source.");
                CodeRename.Apply(plan);
                Assert.That(File.ReadAllText(path), Is.EqualTo(original.Replace("Keys.Max", "Keys.Maximum")));
            } finally {
                try { guard.Dispose(); }
                finally { AssetDatabase.StopAssetEditing(); EditorApplication.UnlockReloadAssemblies(); }
            }
        }

        [TestCase("modified")]
        [TestCase("added")]
        [TestCase("deleted")]
        public void ApplyRejectsChangesToTheEntireScriptSet(string change) {
            var path = "Assets/RenameSnapshot_" + Guid.NewGuid().ToString("N") + "/Probe.cs";
            using var guard = new FileGuard(path);
            AssetDatabase.StartAssetEditing();
            try {
                File.WriteAllText(path, "internal class SnapshotProbe {}");
                var plan = CodeRename.Preview(typeof(CodeRenameCountFixture), Array.Empty<(string, string)>());
                if (change is "modified") File.AppendAllText(path, "// changed");
                else if (change is "deleted") File.Delete(path);
                else File.WriteAllText(path + ".extra.cs", "internal class AddedProbe {}");
                Assert.That(Assert.Throws<InvalidOperationException>(() => CodeRename.Apply(plan)).Message, Does.Contain("preview is stale"));
            } finally {
                File.Delete(path + ".extra.cs");
                try { guard.Dispose(); } finally { AssetDatabase.StopAssetEditing(); }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PendingInverseRejectsEditsAndRestoresExactSourceBytes(bool failPersistence) {
            var path = "Assets/RenameInverse_" + Guid.NewGuid().ToString("N") + "/Caller.cs";
            var inverse = "Library/RiseOn/CodeRename/inverse-test-" + Guid.NewGuid().ToString("N") + ".json";
            using var guard = new FileGuard(path);
            EditorApplication.LockReloadAssemblies();
            AssetDatabase.StartAssetEditing();
            try {
                var original = new byte[] { 239, 187, 191 }.Concat(System.Text.Encoding.UTF8.GetBytes("using RiseOn.Utility.Tests; internal class InverseCaller { const CodeRenameCountFixture Value = CodeRenameCountFixture.Original; }" )).ToArray();
                File.WriteAllBytes(path, original);
                var plan = CodeRename.Preview(typeof(CodeRenameCountFixture), new[] { ("Original", "Renamed") });
                if (failPersistence) {
                    var blocker = inverse + ".blocker";
                    File.WriteAllText(blocker, "This file blocks inverse persistence.");
                    try {
                        Assert.Throws<AggregateException>(() => CodeRename.Apply(plan, blocker + "/inverse.json"));
                        Assert.That(File.ReadAllBytes(path), Is.EqualTo(original), "Persistence failure must restore source bytes.");
                    } finally { File.Delete(blocker); }
                    return;
                }
                CodeRename.Apply(plan, inverse);
                var after = File.ReadAllBytes(path);
                Assert.That(File.ReadAllText(path), Does.Contain("Fixture.Renamed"));
                Assert.Throws<InvalidOperationException>(() => CodeRename.Apply(plan, inverse));
                File.AppendAllText(path, "// user edit");
                Assert.Throws<InvalidOperationException>(() => CodeRename.Revert(inverse, new[] { ("Renamed", "Original") }));
                Assert.That(File.Exists(inverse), Is.True);
                File.WriteAllBytes(path, after);
                Assert.Throws<InvalidOperationException>(() => CodeRename.Revert(inverse, new[] { ("Wrong", "Original") }));
                CodeRename.Revert(inverse, new[] { ("Renamed", "Original") });
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
                Assert.That(File.Exists(inverse), Is.False);
            } finally {
                File.Delete(inverse);
                try { guard.Dispose(); }
                finally { AssetDatabase.StopAssetEditing(); EditorApplication.UnlockReloadAssemblies(); }
            }
        }
    }
}