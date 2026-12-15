using System;
using NUnit.Framework;
using RiseOn.Utility.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.Tests {
    public sealed class LazyPolymorphicReferenceTests {
        public interface IValue { }
        [Serializable] public sealed class A : IValue { [UnityEngine.Range(0, 100)] public int number = 17; }
        [Serializable] public sealed class B : IValue { public string text; }
        [Serializable] public sealed class Generic<T> : IValue { public T value; }
        [Serializable] public sealed class Broken : IValue { public Broken() => throw new InvalidOperationException("Construction failed"); }
        public sealed class Fixture : ScriptableObject {
            [ShowInInspector, SerializeReference, AllowGenerics] public IValue first = new A();
            [ShowInInspector, SerializeReference] public IValue second = new A();
            [ShowInInspector, SerializeReference, ReadOnly] public IValue disabled = new A();
        }
        private static bool Applies(InspectorProperty property) => property.GetAttribute<SerializeReference>() != null && property.BaseValueEntry.BaseValueType == typeof(IValue);
        private Fixture asset;
        [SetUp] public void SetUp() => asset = ScriptableObject.CreateInstance<Fixture>();
        [TearDown] public void TearDown() { Undo.ClearUndo(asset); UnityEngine.Object.DestroyImmediate(asset); }

        [Test] public void CaptionDoesNotReplaceValueAndNormalChildrenKeepAttributes() {
            using var tree = PropertyTree.Create(asset); tree.UpdateTree(); var p = tree.GetPropertyAtPath("first"); p.Update(true);
            var old = asset.first; var field = new LazyPolymorphicReferenceField();
            Assert.That(field.Caption(p), Is.Not.Empty); Assert.That(asset.first, Is.SameAs(old));
            Assert.That(p.Children["number"].GetAttribute<UnityEngine.RangeAttribute>(), Is.Not.Null);
            Assert.That(p.GetAttribute<AllowGenericsAttribute>(), Is.Not.Null);
        }
        [Test] public void ClosedGenericCanBeAssignedButOpenGenericAndWrongTypeCannot() {
            using var tree = PropertyTree.Create(asset); tree.UpdateTree(); var p = tree.GetPropertyAtPath("first");
            Assert.That(new LazyPolymorphicReferenceSelection(p, Applies).Apply(p, typeof(Generic<>)), Is.False);
            Assert.That(new LazyPolymorphicReferenceSelection(p, Applies).Apply(p, typeof(string)), Is.False);
            Assert.That(new LazyPolymorphicReferenceSelection(p, Applies).Apply(p, typeof(Generic<int>)), Is.True);
            tree.ApplyChanges(); Assert.That(asset.first, Is.TypeOf<Generic<int>>());
        }
        [Test] public void ExistingTypePreservesFieldsAndNoneClears() {
            using var tree = PropertyTree.Create(asset); tree.UpdateTree(); var p = tree.GetPropertyAtPath("first"); var old = asset.first;
            Assert.That(new LazyPolymorphicReferenceSelection(p, Applies).Apply(p, typeof(A)), Is.False);
            Assert.That(asset.first, Is.SameAs(old));
            Assert.That(new LazyPolymorphicReferenceSelection(p, Applies).Apply(p, null), Is.True);
            tree.ApplyChanges(); Assert.That(asset.first, Is.Null);
        }
        [Test] public void StalePickerRejectsDifferentFieldEvenWhenBothValuesAreNull() {
            asset.first = asset.second = null;
            using var tree = PropertyTree.Create(asset); tree.UpdateTree(); var p = tree.GetPropertyAtPath("first");
            Assert.That(new LazyPolymorphicReferenceSelection(p, Applies).Apply(tree.GetPropertyAtPath("second"), typeof(B)), Is.False);
        }
        [Test] public void StalePickerRejectsAnotherTreeAndInterveningEdit() {
            using var tree = PropertyTree.Create(asset); tree.UpdateTree(); var p = tree.GetPropertyAtPath("first");
            var old = new LazyPolymorphicReferenceSelection(p, Applies);
            using var other = PropertyTree.Create(asset); other.UpdateTree();
            Assert.That(old.Apply(other.GetPropertyAtPath("first"), typeof(B)), Is.False);
            asset.first = new A(); tree.UpdateTree(); Assert.That(old.Apply(p, typeof(B)), Is.False);
        }
        [Test] public void MultiTargetChangeCreatesSeparateInstances() {
            var second = ScriptableObject.CreateInstance<Fixture>();
            try {
                using var tree = PropertyTree.Create(new object[] { asset, second }); tree.UpdateTree(); var p = tree.GetPropertyAtPath("first");
                Assert.That(new LazyPolymorphicReferenceSelection(p, Applies).Apply(p, typeof(B)), Is.True);
                tree.ApplyChanges(); Assert.That(asset.first, Is.TypeOf<B>()); Assert.That(second.first, Is.TypeOf<B>()); Assert.That(asset.first, Is.Not.SameAs(second.first));
            } finally { Undo.ClearUndo(second); UnityEngine.Object.DestroyImmediate(second); }
        }
        [Test] public void FailedConstructionDoesNotChangeAnyTarget() {
            using var tree = PropertyTree.Create(asset); tree.UpdateTree(); var p = tree.GetPropertyAtPath("first"); var old = asset.first;
            var selection = new LazyPolymorphicReferenceSelection(p, Applies);
            Assert.Throws<System.Reflection.TargetInvocationException>(() => selection.Apply(p, typeof(Broken)));
            tree.ApplyChanges(); Assert.That(asset.first, Is.SameAs(old));
        }
        [Test] public void ScopePredicateIsRecheckedAtCommit() {
            using var tree = PropertyTree.Create(asset); tree.UpdateTree(); var p = tree.GetPropertyAtPath("first"); var allowed = true;
            var selection = new LazyPolymorphicReferenceSelection(p, _ => allowed); allowed = false;
            Assert.That(selection.Apply(p, typeof(B)), Is.False);
        }
        [Test] public void TypeChangeSupportsCompleteObjectUndoRedo() {
            using var tree = PropertyTree.Create(asset); tree.UpdateTree(); var p = tree.GetPropertyAtPath("first");
            Undo.IncrementCurrentGroup(); Assert.That(new LazyPolymorphicReferenceSelection(p, Applies).Apply(p, typeof(B)), Is.True);
            tree.ApplyChanges(); Undo.FlushUndoRecordObjects(); Undo.PerformUndo(); tree.UpdateTree();
            Assert.That(asset.first, Is.TypeOf<A>()); Assert.That(((A)asset.first).number, Is.EqualTo(17));
            Undo.PerformRedo(); tree.UpdateTree(); Assert.That(asset.first, Is.TypeOf<B>());
        }
    }
}