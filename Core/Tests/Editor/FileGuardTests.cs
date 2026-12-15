using System;
using System.IO;
using NUnit.Framework;
using RiseOn.Utility.TestSupport;
using UnityEditor;

namespace RiseOn.Utility.Tests {
    public sealed class FileGuardTests {
        [Test]
        public void MissingFilesFoldersAndMetasAreRemovedAfterFailure() {
            var root = "Assets/Guard_" + Guid.NewGuid().ToString("N");
            var first = root + "/Nested/a.txt";
            var second = root + "/b.txt";
            Assert.Throws<InvalidOperationException>(() => {
                using var guard = new FileGuard(first, second);
                File.WriteAllBytes(first, new byte[] { 1, 2, 3 });
                File.WriteAllText(second, "second");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                throw new InvalidOperationException("Test body failed.");
            });
            Assert.That(Directory.Exists(root), Is.False);
            Assert.That(File.Exists(root + ".meta"), Is.False);
            Assert.That(AssetDatabase.IsValidFolder(root), Is.False);
        }

        [Test]
        public void ExistingBytesAndMetaGuidSurviveNestedScopes() {
            var root = "Assets/Guard_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(root));
            var path = root + "/existing.txt";
            try {
                var original = new byte[] { 0, 255, 13, 10, 1 };
                File.WriteAllBytes(path, original);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var meta = File.ReadAllBytes(path + ".meta");
                var guid = AssetDatabase.AssetPathToGUID(path);
                using (var outer = new FileGuard(path)) {
                    File.WriteAllText(path, "outer");
                    using (var inner = new FileGuard(path)) { File.Delete(path); File.Delete(path + ".meta"); }
                    Assert.That(File.ReadAllText(path), Is.EqualTo("outer"));
                }
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
                Assert.That(File.ReadAllBytes(path + ".meta"), Is.EqualTo(meta));
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid));
            } finally { AssetDatabase.DeleteAsset(root); }
        }

        [Test]
        public void NewAssetIsRemovedWhileAnExistingFolderKeepsItsGuid() {
            var root = "Assets/Guard_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(root));
            var folderGuid = AssetDatabase.AssetPathToGUID(root);
            var path = root + "/temporary.txt";
            try {
                using (var guard = new FileGuard(path)) {
                    File.WriteAllText(path, "temporary");
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    Assert.That(AssetDatabase.LoadAssetAtPath<UnityEngine.TextAsset>(path), Is.Not.Null);
                }
                Assert.That(File.Exists(path), Is.False);
                Assert.That(File.Exists(path + ".meta"), Is.False);
                Assert.That(AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets), Is.Empty);
                Assert.That(AssetDatabase.AssetPathToGUID(root), Is.EqualTo(folderGuid));
            } finally { AssetDatabase.DeleteAsset(root); }
        }

        [Test]
        public void InvalidPathIsRejectedBeforeCreatingAnyFolders() {
            var path = "Assets/Guard_" + Guid.NewGuid().ToString("N") + "/a.txt";
            Assert.Throws<ArgumentException>(() => new FileGuard(path, "Assets/../outside.txt"));
            Assert.That(Directory.Exists(Path.GetDirectoryName(path)), Is.False);
        }
    }
}