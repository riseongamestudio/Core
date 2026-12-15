using System;
using System.Linq;
using System.Reflection;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.Editor {
    /// <summary>Opt-in reference value field. Allocate one per drawer; it draws into the owner's rect and never discovers types until clicked.</summary>
    /// <remarks>The owner retains its label/fold/fade and draws children normally, preserving their attributes. This is not a global Odin drawer.</remarks>
    public sealed class LazyPolymorphicReferenceField {
        private Type captionType;
        private string typeCaption;
        public string Caption(InspectorProperty property) {
            var entry = property.BaseValueEntry;
            var value = entry.WeakSmartValue;
            for (var i = 1; i < entry.ValueCount; i++)
                if (entry.WeakValues[i]?.GetType() != value?.GetType()) return "Mixed types";
            var type = value?.GetType() ?? entry.BaseValueType;
            if (captionType != type) {
                captionType = type;
                typeCaption = type.GetCustomAttribute<TypeRegistryItemAttribute>()?.Name;
                if (string.IsNullOrEmpty(typeCaption)) typeCaption = type.GetNiceName();
            }
            return value == null ? "None (" + typeCaption + ")" : typeCaption;
        }
        public void Draw(Rect rect, InspectorProperty property, Func<InspectorProperty, bool> applies) {
            var entry = property.BaseValueEntry;
            var caption = Caption(property);
            var mixed = false;
            for (var i = 1; i < entry.ValueCount; i++) mixed |= entry.WeakValues[i]?.GetType() != entry.WeakSmartValue?.GetType();
            var oldMixed = EditorGUI.showMixedValue;
            try {
                EditorGUI.showMixedValue = mixed;
                using var editable = new EditorGUI.DisabledScope(!entry.IsEditable);
                if (!EditorGUI.DropdownButton(rect, new GUIContent(caption), FocusType.Keyboard)) return;
                var selection = new LazyPolymorphicReferenceSelection(property, applies);
                GenericTypePicker.Pick(rect, entry.BaseValueType, property.GetAttribute<AllowGenericsAttribute>(), selected => {
                    property.Tree.DelayActionUntilRepaint(() => selection.Apply(property, selected));
                    UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                });
            } finally { EditorGUI.showMixedValue = oldMixed; }
        }
    }

    /// <summary>A delayed type selection scoped to the exact tree, path, targets, owners and old values that opened it.</summary>
    public sealed class LazyPolymorphicReferenceSelection {
        private readonly object[] targets, owners, values;
        private readonly PropertyTree tree;
        private readonly string path;
        private readonly Type baseType;
        private readonly Func<InspectorProperty, bool> applies;
        public LazyPolymorphicReferenceSelection(InspectorProperty property, Func<InspectorProperty, bool> applies) {
            this.applies = applies ?? throw new ArgumentNullException(nameof(applies));
            property.Update(true);
            tree = property.Tree;
            path = property.Path;
            targets = tree.WeakTargets.Cast<object>().ToArray();
            owners = Owner(property).ValueEntry.WeakValues.Cast<object>().ToArray();
            values = property.BaseValueEntry.WeakValues.Cast<object>().ToArray();
            baseType = property.BaseValueEntry.BaseValueType;
        }
        private static InspectorProperty Owner(InspectorProperty property) {
            for (var parent = property.Parent; parent != null; parent = parent.Parent)
                if (parent.ValueEntry != null) return parent;
            throw new InvalidOperationException("A managed reference requires an owner.");
        }
        public bool Apply(InspectorProperty property, Type selected) {
            if (property == null || !ReferenceEquals(property.Tree, tree) || property.Path != path || !applies(property)) return false;
            // External edits may leave the Odin entry cached until the next GUI frame.
            property.Update(true);
            var entry = property.BaseValueEntry;
            if (entry == null || !entry.IsEditable || entry.BaseValueType != baseType ||
                !Same(targets, property.Tree.WeakTargets.Cast<object>().ToArray()) ||
                targets.Any(target => target is UnityEngine.Object item && item == null) ||
                !Same(owners, Owner(property).ValueEntry.WeakValues.Cast<object>().ToArray()) ||
                !Same(values, entry.WeakValues.Cast<object>().ToArray())) return false;
            if (selected != null && (!baseType.IsAssignableFrom(selected) || selected.IsAbstract || selected.ContainsGenericParameters ||
                property.GetAttribute<AllowGenericsAttribute>()?.GetDisabledReason(selected) != null)) return false;
            if (values.All(value => value?.GetType() == selected)) return false;
            // Preflight every construction before changing any target. Same-type instances retain their fields.
            var replacements = new object[values.Length];
            for (var i = 0; i < replacements.Length; i++)
                replacements[i] = values[i]?.GetType() == selected ? values[i] : selected == null ? null : Activator.CreateInstance(selected);
            // Plain managed Odin trees remain editable, but only Unity targets participate in Unity Undo.
            var undoTargets = targets.OfType<UnityEngine.Object>().ToArray();
            if (undoTargets.Length > 0) Undo.RegisterCompleteObjectUndo(undoTargets, "Change " + property.NiceName);
            for (var i = 0; i < replacements.Length; i++) entry.WeakValues[i] = replacements[i];
            return true;
        }
        private static bool Same(object[] expected, object[] actual) => expected.Length == actual.Length && !expected.Where((value, i) => !ReferenceEquals(value, actual[i])).Any();
    }
}