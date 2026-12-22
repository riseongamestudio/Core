using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Tests {
    public sealed class RootSettingsOverviewUnityTests {
        // Compiled offline but executed only by Root after authorizing the frozen isolated Unity projection.
        [Test] public void EveryPackSettingsPageIsListedOnce() {
            var registered = RootOverviewRegistry.Store.Registered();
            Assert.That(registered.Select(owner => owner.SettingsPath), Is.Unique);
            Assert.That(registered.Select(owner => owner.Id), Is.Unique);
            Assert.That(registered.Select(owner => owner.SettingsPath), Is.SupersetOf(RootSettingsPages.All.Select(page => page.SettingsPath)));
            foreach (var page in RootSettingsPages.All) Assert.DoesNotThrow(() => page.Read(), page.SettingsPath);
        }
        [Test] public void SortingCallbackEditsTheActualAssetWithUndoAndDirty() {
            var path = AssetDatabase.GenerateUniqueAssetPath("Assets/RootOverviewOwnerFixture.asset");
            var owner = ScriptableObject.CreateInstance<RootOverviewTestOwner>();
            RootOverviewSession session = null;
            IDisposable registration = null;
            try {
                AssetDatabase.CreateAsset(owner, path);
                AssetDatabase.SaveAssetIfDirty(owner);
                var store = new RootOverviewStore(); var queue = new List<Action>();
                registration = store.Register(new RootOverviewContribution("test.owner", "Test owner", "Project/RiseOn/Test", false,
                    () => new RootOverviewContributionSnapshot(sorting: new[] {
                        new RootOverviewSortingDescriptor("order", "Order", owner, "order", 15000, -32768, 32767, "Test overlay 10000..19999",
                            () => owner.order, (expected, next) => {
                                if (!ReferenceEquals(AssetDatabase.LoadAssetAtPath<RootOverviewTestOwner>(path), owner) || owner.order != expected)
                                    throw new InvalidOperationException("Owner changed");
                                Undo.RecordObject(owner, "Edit fixture order");
                                owner.order = next;
                                EditorUtility.SetDirty(owner);
                            })
                    })));
                session = new RootOverviewSession(store, queue.Add, run => queue.Remove(run), () => Array.Empty<RootPackageRow>());
                session.Activate(); Drain(queue);
                session.EditSorting(session.Snapshot.Sorting.Single(), 15001); Drain(queue);
                Assert.That(owner.order, Is.EqualTo(15001));
                Assert.That(EditorUtility.IsDirty(owner), Is.True);
                Assert.That(ReferenceEquals(AssetDatabase.LoadAssetAtPath<RootOverviewTestOwner>(path), owner), Is.True);
                Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
                Assert.That(owner.order, Is.EqualTo(15000));
            } finally {
                session?.Dispose(); registration?.Dispose();
                if (owner != null) Undo.ClearUndo(owner);
                AssetDatabase.DeleteAsset(path); // Only this test-created asset in Root's isolated projection.
                if (owner != null) UnityEngine.Object.DestroyImmediate(owner);
            }
        }
        static void Drain(List<Action> queue) { var pending = queue.ToArray(); queue.Clear(); foreach (var run in pending) run(); }
    }
}