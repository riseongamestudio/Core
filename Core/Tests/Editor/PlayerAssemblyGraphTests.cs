using System;
using System.Collections;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEditor.Compilation;
using UnityEngine.TestTools;
namespace RiseOn.Core.Tests {
    public sealed class PlayerAssemblyGraphTests {
        [TearDown] public void Clear() => PlayerAssemblyGraph.Invalidate();
        [Test] public void ColdPageReadDoesNotSynchronouslyPopulateEitherGraph() {
            PlayerAssemblyGraph.Invalidate();
            Assert.That(PlayerAssemblyGraph.TryGet(AssembliesType.Player, out var graph, out var error), Is.False);
            Assert.That(graph, Is.Null); Assert.That(error, Is.Null);
            Assert.That(PlayerAssemblyGraph.HasSnapshot(AssembliesType.Player), Is.False);
            Assert.That(PlayerAssemblyGraph.HasSnapshot(AssembliesType.PlayerWithoutTestAssemblies), Is.False);
        }
        [Test] public void EditorGraphCannotAccidentallyReplaceAPlayerGraph() {
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayerAssemblyGraph.ReadFresh(AssembliesType.Editor));
        }
        [UnityTest] public IEnumerator FreshValidationDoesNotReuseOrPopulateThePageCache() {
            PlayerAssemblyGraph.Invalidate();
            var first = PlayerAssemblyGraph.ReadFresh(AssembliesType.PlayerWithoutTestAssemblies);
            var second = PlayerAssemblyGraph.ReadFresh(AssembliesType.PlayerWithoutTestAssemblies);
            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(PlayerAssemblyGraph.HasSnapshot(AssembliesType.PlayerWithoutTestAssemblies), Is.False);
            PlayerAssemblyGraph.TryGet(AssembliesType.PlayerWithoutTestAssemblies, out _, out _);
            for (int i = 0; i < 120 && !PlayerAssemblyGraph.HasSnapshot(AssembliesType.PlayerWithoutTestAssemblies); i++) yield return null;
            Assert.That(PlayerAssemblyGraph.TryGet(AssembliesType.PlayerWithoutTestAssemblies, out var cached, out var error), Is.True, error);
            Assert.That(PlayerAssemblyGraph.ReadFresh(AssembliesType.PlayerWithoutTestAssemblies), Is.Not.SameAs(cached));
            PlayerAssemblyGraph.Invalidate();
            Assert.That(PlayerAssemblyGraph.HasSnapshot(AssembliesType.PlayerWithoutTestAssemblies), Is.False);
        }
    }
}