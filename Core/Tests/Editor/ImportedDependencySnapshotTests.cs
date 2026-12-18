using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace RiseOn.Core.Tests {
    public sealed class ImportedDependencySnapshotTests {
        sealed class View {
            internal readonly Editor.ImportedDependencySnapshot cache = new();
            internal string scope = "root|target";
            internal int generation, processing, reads, lists;
            internal string[] paths = { "A", "B" };
            internal readonly Dictionary<string, string> hashes = new() { ["A"] = "1", ["B"] = "2", ["C"] = "3" };
            internal Action<string> onRead;
            internal Action onList;
            internal string Get() => cache.Get(() => scope, () => generation.ToString(), () => processing.ToString(), () => {
                lists++; onList?.Invoke(); return paths;
            }, path => { reads++; var result = path + ":" + hashes[path]; onRead?.Invoke(path); return result; });
        }
        [Test] public void StableGenerationAndPathsUseCachedNativeView() {
            var view = new View(); Assert.That(view.Get(), Is.EqualTo("A:1\nB:2"));
            Assert.That(view.Get(), Is.EqualTo("A:1\nB:2")); Assert.That(view.reads, Is.EqualTo(2));
        }
        [Test] public void AGenerationChangeAlwaysInvalidatesCachedView() {
            var view = new View(); view.Get(); view.hashes["A"] = "new"; view.generation++;
            Assert.That(view.Get(), Is.EqualTo("A:new\nB:2")); Assert.That(view.reads, Is.EqualTo(4));
        }
        [Test] public void ExactPathsInvalidateWithoutGenerationChange() {
            var view = new View(); view.Get(); view.paths = new[] { "B", "C" };
            Assert.That(view.Get(), Is.EqualTo("B:2\nC:3")); Assert.That(view.reads, Is.EqualTo(4));
        }
        [Test] public void CacheOwnsItsPathIdentity() {
            var view = new View(); view.Get(); view.paths[0] = "C";
            Assert.That(view.Get(), Is.EqualTo("C:3\nB:2")); Assert.That(view.reads, Is.EqualTo(4));
        }
        [Test] public void LazyHashProcessingCanAdvanceGenerationAndThenSettle() {
            var view = new View(); var seen = new HashSet<string>();
            view.onRead = path => { if (seen.Add(path)) view.processing++; };
            Assert.That(view.Get(), Is.EqualTo("A:1\nB:2")); Assert.That(view.reads, Is.EqualTo(4));
            view.Get(); Assert.That(view.reads, Is.EqualTo(4));
        }
        [Test] public void UnrelatedProcessingChurnRequiresTwoEqualFullViews() {
            var view = new View(); view.onRead = _ => view.processing++;
            Assert.That(view.Get(), Is.EqualTo("A:1\nB:2")); Assert.That(view.reads, Is.EqualTo(4));
        }
        [Test] public void AConvergedButProcessingUnstableViewIsNeverCached() {
            var view = new View(); view.onRead = _ => view.processing++; view.Get();
            view.onRead = null; view.hashes["A"] = "changed";
            Assert.That(view.Get(), Is.EqualTo("A:changed\nB:2")); Assert.That(view.reads, Is.EqualTo(6));
        }
        [Test] public void DependencyInvalidationsCannotBeIgnoredEvenIfEveryReadReturnsEqualRows() {
            var view = new View(); view.onRead = _ => view.generation++;
            Assert.Throws<InvalidOperationException>(() => view.Get()); Assert.That(view.reads, Is.EqualTo(8));
        }
        [Test] public void AProcessingCounterChangeBetweenCallsInvalidatesCache() {
            var view = new View(); view.Get(); view.processing++; view.Get(); Assert.That(view.reads, Is.EqualTo(4));
        }
        [Test] public void RelevantChangeToAnAlreadyReadAssetIsNotReturnedAsMixedView() {
            var view = new View(); bool changed = false;
            view.onRead = path => { if (path == "B" && !changed) { changed = true; view.hashes["A"] = "new"; view.generation++; } };
            Assert.That(view.Get(), Is.EqualTo("A:new\nB:2")); Assert.That(view.reads, Is.EqualTo(4));
        }
        [Test] public void HashChangesDuringEveryCollectionFailClosed() {
            var view = new View(); view.onRead = path => { view.hashes[path] = view.reads.ToString(); view.generation++; };
            Assert.Throws<InvalidOperationException>(() => view.Get()); Assert.That(view.reads, Is.EqualTo(8));
        }
        [Test] public void FailedCollectionCannotReuseAnOlderCachedRevision() {
            var view = new View(); view.Get(); view.generation++;
            view.onRead = _ => throw new IOException("injected"); Assert.Throws<IOException>(() => view.Get());
            view.onRead = null; view.hashes["A"] = "new";
            Assert.That(view.Get(), Is.EqualTo("A:new\nB:2"));
        }
        [Test] public void AddedPathDuringReadRequiresACompleteNewPathSet() {
            var view = new View(); bool changed = false;
            view.onRead = _ => { if (!changed) { changed = true; view.paths = new[] { "A", "B", "C" }; view.generation++; } };
            Assert.That(view.Get(), Is.EqualTo("A:1\nB:2\nC:3")); Assert.That(view.reads, Is.EqualTo(5));
        }
        [Test] public void ReorderingAndDeletingPathsInvalidateCacheIdentity() {
            var view = new View(); view.Get(); view.paths = new[] { "B", "A" }; Assert.That(view.Get(), Is.EqualTo("B:2\nA:1"));
            view.paths = new[] { "B" }; Assert.That(view.Get(), Is.EqualTo("B:2"));
        }
        [Test] public void ScopeChangeDuringReadCannotPublishThePreviousTarget() {
            var view = new View(); bool changed = false;
            view.onRead = _ => { if (!changed) { changed = true; view.scope = "root|otherTarget"; view.hashes["A"] = "other"; } };
            Assert.That(view.Get(), Is.EqualTo("A:other\nB:2")); Assert.That(view.reads, Is.EqualTo(4));
        }
        [Test] public void ScopeChangeBetweenCallsInvalidatesEvenIdenticalCounters() {
            var view = new View(); view.Get(); view.scope = "otherRoot|target"; view.hashes["A"] = "other";
            Assert.That(view.Get(), Is.EqualTo("A:other\nB:2")); Assert.That(view.reads, Is.EqualTo(4));
        }
        [Test] public void GenerationChangeDuringPathDiscoveryPreventsACacheHit() {
            var view = new View(); view.Get(); bool changed = false;
            view.onList = () => { if (!changed) { changed = true; view.generation++; view.hashes["A"] = "new"; } };
            Assert.That(view.Get(), Is.EqualTo("A:new\nB:2")); Assert.That(view.reads, Is.EqualTo(4));
        }
        [Test] public void UnstableProcessingDoesNotAcceptTwoDifferentViews() {
            var view = new View();
            view.onRead = path => { view.hashes[path] = "next" + view.reads; view.processing++; };
            Assert.Throws<InvalidOperationException>(() => view.Get());
        }
        [Test] public void ContinuousPathChurnFailsClosed() {
            var view = new View();
            // Flip once per collection, after its last original item.
            view.onRead = path => { if (path == "B" || view.paths.Length == 1) view.paths = view.paths.Length == 2 ? new[] { "A" } : new[] { "A", "B" }; };
            Assert.Throws<InvalidOperationException>(() => view.Get());
        }
        [Test] public void RawUnimportedSameLengthSameTimestampWritesStillInvalidate() {
            string path = "Assets/RevisionCacheUnimported_" + Guid.NewGuid().ToString("N") + ".txt";
            try {
                File.WriteAllText(path, "first"); var stamp = File.GetLastWriteTimeUtc(path);
                var first = Editor.Revision.Current(); File.WriteAllText(path, "other"); File.SetLastWriteTimeUtc(path, stamp);
                Assert.That(Editor.Revision.Current(), Is.Not.EqualTo(first));
            } finally { File.Delete(path); File.Delete(path + ".meta"); }
        }
        [Test] public void FilesDigestStillDetectsUnimportedAddRenameAndRemoval() {
            string root = Path.Combine(Path.GetTempPath(), "revision-cache-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
            try {
                var empty = Editor.Revision.Files(root, new[] { "." }); var path = Path.Combine(root, "x"); File.WriteAllText(path, "a");
                var added = Editor.Revision.Files(root, new[] { "." }); Assert.That(added, Is.Not.EqualTo(empty));
                File.Move(path, path + "2"); var renamed = Editor.Revision.Files(root, new[] { "." }); Assert.That(renamed, Is.Not.EqualTo(added));
                File.Delete(path + "2"); Assert.That(Editor.Revision.Files(root, new[] { "." }), Is.EqualTo(empty));
            } finally { Directory.Delete(root, true); }
        }
    }
}