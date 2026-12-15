using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;

namespace RiseOn.Utility.Tests {
    public sealed class ImportedDependencySnapshotTests {
        [Test] public void StableVersionAndExactPathsAvoidRepeatedNativeCalls() {
            var cache = new RiseOn.Utility.Editor.ImportedDependencySnapshot(); int calls = 0;
            string Read(string path) { calls++; return path + ":hash"; }
            Assert.That(cache.Get("root|target|1|2", new[] { "A", "B" }, Read), Is.EqualTo("A:hash\nB:hash"));
            Assert.That(cache.Get("root|target|1|2", new[] { "A", "B" }, Read), Is.EqualTo("A:hash\nB:hash"));
            Assert.That(calls, Is.EqualTo(2));
        }
        [TestCase("otherRoot|target|1|2")][TestCase("root|otherTarget|1|2")]
        [TestCase("root|target|2|2")][TestCase("root|target|1|3")]
        public void EveryGenerationComponentInvalidates(string stamp) {
            var cache = new RiseOn.Utility.Editor.ImportedDependencySnapshot(); int calls = 0;
            string Read(string path) { calls++; return path; }
            cache.Get("root|target|1|2", new[] { "A" }, Read); cache.Get(stamp, new[] { "A" }, Read);
            Assert.That(calls, Is.EqualTo(2));
        }
        [Test] public void AddedRenamedDeletedAndReorderedPathsInvalidateEvenWithoutCounterChange() {
            var cache = new RiseOn.Utility.Editor.ImportedDependencySnapshot(); int calls = 0;
            string Read(string path) { calls++; return path; }
            foreach (var paths in new[] { new[] { "A" }, new[] { "A", "B" }, new[] { "B", "A" }, new[] { "B" }, new[] { "C" } }) cache.Get("x", paths, Read);
            Assert.That(calls, Is.EqualTo(7));
        }
        [Test] public void CallerCannotMutateTheCachedPathIdentity() {
            var cache = new RiseOn.Utility.Editor.ImportedDependencySnapshot(); var paths = new[] { "A" }; int calls = 0;
            string Read(string path) { calls++; return path; }
            cache.Get("x", paths, Read); paths[0] = "B"; cache.Get("x", paths, Read);
            Assert.That(calls, Is.EqualTo(2));
        }
        [Test] public void FailedCollectionDoesNotPublishPartialOrWrongGeneration() {
            var cache = new RiseOn.Utility.Editor.ImportedDependencySnapshot();
            cache.Get("old", new[] { "A" }, path => "old");
            Assert.Throws<IOException>(() => cache.Get("new", new[] { "A" }, path => throw new IOException("injected")));
            Assert.That(cache.Get("new", new[] { "A" }, path => "new"), Is.EqualTo("new"));
        }
        [Test] public void RawUnimportedSameLengthSameTimestampWritesStillInvalidate() {
            string path = "Assets/RevisionCacheUnimported_" + Guid.NewGuid().ToString("N") + ".txt";
            try {
                File.WriteAllText(path, "first"); var stamp = File.GetLastWriteTimeUtc(path);
                var first = RiseOn.Utility.Editor.Revision.Current();
                File.WriteAllText(path, "other"); File.SetLastWriteTimeUtc(path, stamp);
                Assert.That(RiseOn.Utility.Editor.Revision.Current(), Is.Not.EqualTo(first));
            } finally { File.Delete(path); File.Delete(path + ".meta"); }
        }
        [Test] public void FilesDigestStillDetectsUnimportedAddRenameAndRemoval() {
            string root = Path.Combine(Path.GetTempPath(), "revision-cache-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
            try {
                var empty = RiseOn.Utility.Editor.Revision.Files(root, new[] { "." }); var path = Path.Combine(root, "x"); File.WriteAllText(path, "a");
                var added = RiseOn.Utility.Editor.Revision.Files(root, new[] { "." }); Assert.That(added, Is.Not.EqualTo(empty));
                File.Move(path, path + "2"); var renamed = RiseOn.Utility.Editor.Revision.Files(root, new[] { "." }); Assert.That(renamed, Is.Not.EqualTo(added));
                File.Delete(path + "2"); Assert.That(RiseOn.Utility.Editor.Revision.Files(root, new[] { "." }), Is.EqualTo(empty));
            } finally { Directory.Delete(root, true); }
        }
    }
}