using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor.SearchWindow;
using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector.Editor.ValueResolvers;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RiseOn.Core.Editor {
    /// <summary>Draws <see cref="SectionListAttribute"/>: a <see cref="Section"/> with the items as <see cref="SectionRows"/> rows.</summary>
    internal sealed class SectionListAttributeDrawer<TList, TElement> : OdinAttributeDrawer<SectionListAttribute, TList>, IDisposable where TList : IList<TElement> {
        private readonly SectionRows rows = new();
        private IOrderedCollectionResolver resolver;
        private bool set;

        // Only the declared enum universe is cached. Target membership stays fresh across edits and Undo.
        private static readonly TElement[] enumValues = typeof(TElement).IsEnum
            ? ((TElement[]) Enum.GetValues(typeof(TElement))).Distinct().ToArray()
            : Array.Empty<TElement>();
        private string item;
        private ValueResolver<TElement> newItem;
        private ValueResolver<TElement> dropped;

        // The item a dropped object makes for the object edited at the index, default when the list turns it away; null for a list that takes no drop.
        private Func<Object, int, TElement> take;

        // What + picks: the type, by Pick or the list's own, and what the picker gave after the window drew, added at the next draw:
        // an object, or None for an empty item.
        private ValueResolver<Type> pickType;
        private Type                ownPickType;

        // The parent's members drawn on the bar, as the title's field and in the value column.
        private InspectorProperty titleField;
        private InspectorProperty barField;
        private Vector2 barFieldSize;

        // Objects that take the list's drop are over its bar: the section is lit, and they go to its end once let go.
        private bool isBarLit;

        // As Unity's object fields: an asset holds no scene object, and an object in a prefab only what that prefab holds.
        private bool       allowSceneObjects;
        private GameObject rootPrefab;

        // Values the drop-down picked after the window drew, added at the next draw, where Odin records them for undo.
        private readonly List<Action> picked = new();
        private bool permitted, disposed;
        private int pickRevision;

        private void UpdateInput() {
            var next = !disposed && GUI.enabled && ValueEntry.IsEditable;
            if (next != permitted) pickRevision++;
            permitted = next;
            if (!permitted) picked.Clear();
        }

        private Func<bool> CapturePick() {
            var revision = pickRevision;
            var targets = Property.Tree.WeakTargets.Cast<object>().ToArray();
            var lists = ValueEntry.Values.ToArray();
            return () => !disposed && permitted && revision == pickRevision && ValueEntry.IsEditable
                && targets.Length == Property.Tree.WeakTargets.Count && targets.Where((target, i) => !ReferenceEquals(target, Property.Tree.WeakTargets[i])).Any() == false
                && lists.Length == ValueEntry.ValueCount && lists.Where((list, i) => !EqualityComparer<TList>.Default.Equals(list, ValueEntry.Values[i])).Any() == false;
        }

        public void Dispose() { disposed = true; permitted = false; pickRevision++; picked.Clear(); }

        protected override void Initialize() {
            resolver = (IOrderedCollectionResolver) Property.ChildResolver;
            set      = typeof(TElement).IsEnum;
            item     = Attribute.Item ?? ItemName(typeof(TElement));
            if (Attribute.New != null) newItem = ValueResolver.Get<TElement>(Property, Attribute.New);
            if (Attribute.Drop != null) {
                dropped = ValueResolver.Get<TElement>(Property, Attribute.Drop, new NamedValue("obj", typeof(Object)));
                take = (obj, target) => {
                    dropped.Context.NamedValues.Set("obj", obj);
                    return dropped.GetValue(target);
                };
            } else if (!set && typeof(Object).IsAssignableFrom(typeof(TElement))) take = (obj, _) => TakeObject(obj);

            if (Attribute.Pick != null) pickType = ValueResolver.Get<Type>(Property, Attribute.Pick);
            else if (Attribute.Drop == null && take != null) ownPickType = typeof(TElement);

            var target = Property.Tree.WeakTargets[0] as Object;
            allowSceneObjects = !(target && EditorUtility.IsPersistent(target));
            rootPrefab        = target ? target.GetRootPrefab() : null;
            if (Attribute.TitleField != null) titleField = Property.Parent.Children[Attribute.TitleField];
            if (Attribute.BarField != null) barField = Property.Parent.Children[Attribute.BarField];
            if (Attribute.Foldable || titleField != null) Section.Restore(Property, !Attribute.Closed);

            // As Unity's own list takes an object: one of the type, or a game object's first component of it.
            static TElement TakeObject(Object obj) {
                var type = typeof(TElement);
                if (type.IsInstanceOfType(obj)) return (TElement) (object) obj;

                return obj is GameObject gameObject && typeof(Component).IsAssignableFrom(type) && gameObject.TryGetComponent(type, out var component) ? (TElement) (object) component : default;
            }

            // A wrapper of one type, such as SerRef<IWipeTarget>, by what it wraps; an interface without its I: "wipe target".
            static string ItemName(Type type) {
                if (type.IsGenericType && type.GetGenericArguments().Length == 1) type = type.GetGenericArguments()[0];
                var name = type.IsGenericType ? type.Name[..type.Name.IndexOf('`')] : type.Name;
                if (type.IsInterface && name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1])) name = name[1..];
                return ObjectNames.NicifyVariableName(name).ToLowerInvariant();
            }
        }

        protected override void DrawPropertyLayout(GUIContent label) {
            label ??= Property.Label;
            rows.Shaded = Property.GetAttribute<NoRowShadeAttribute>() == null && Property.Parent?.GetAttribute<NoRowShadeAttribute>() == null;
            if (newItem != null) ValueResolver.DrawErrors(newItem);
            if (dropped != null) ValueResolver.DrawErrors(dropped);
            if (pickType != null) ValueResolver.DrawErrors(pickType);
            UpdateInput();
            var pending = picked.ToArray();
            picked.Clear();
            foreach (var add in pending) add();

            var type = Event.current.type;
            var count = Property.Children.Count;
            Rect bar;
            using (var section = Attribute.Foldable || titleField != null
                       ? Section.Foldout(Property, label.text, label.tooltip, buttons: 1, padded: false, barValue: barField != null, titleField: titleField, showArrow: count > 0)
                       : new Section(label.text, label.tooltip, buttons: 1, padded: false, barValue: barField != null)) {
                bar = section.Bar;
                if (barField != null) DrawBarField(this, section.BarValue);
                DrawSection(this, section, count);
            }

            HandleBarDrop(this, type, bar);

            // The member's own drawer, in an area of the value column's size, so it lays out as on a row of its own.
            // An area keeps the rect of the layout pass, which has no rect for the bar yet: so the area sits at the origin of a group on the bar,
            // and only its size is the last repaint's. A bar that moves, as while a section above unfolds, takes the field along in the same
            // frame; a new size repaints again.
            static void DrawBarField(SectionListAttributeDrawer<TList, TElement> context, Rect rect) {
                var type = Event.current.type;
                var size = type is EventType.Layout ? context.barFieldSize : rect.size;
                if (type is EventType.Repaint && size != context.barFieldSize) {
                    context.barFieldSize = size;
                    RepaintUtility.Request();
                }

                // With its label, whose column is as wide as the label's text, so the value keeps the room.
                var label = context.barField.Label;
                using var layout = InspectorLayoutScope.Capture();
                EditorGUI.indentLevel = 0;
                EditorGUIUtility.labelWidth = EditorStyles.label.CalcSize(label).x + Section.Inset;
                using var group = new GUI.GroupScope(rect);
                using var area = new GUILayout.AreaScope(new Rect(Vector2.zero, size));
                context.barField.Draw(label);
            }

            static void DrawSection(SectionListAttributeDrawer<TList, TElement> context, Section section, int count) {
                var list = context.ValueEntry.SmartValue;
                var pickAs = PickType(context);
                Func<bool> valid = null;
                if (context.set) SectionRows.AddButton(section, 0, context.item, context.HasMissingEnumValue(), () => { valid = context.CapturePick(); return context.EnumChoices(); }, Added);
                else SectionRows.AddButton<TElement>(section, 0, context.item, null, Added);

                void Added(TElement value) {
                    if (!context.permitted || !context.ValueEntry.IsEditable || valid != null && !valid()) return;
                    if (pickAs != null) Pick(context, section.ButtonRect(0), pickAs);
                    else if (context.set) context.picked.Add(() => { if (valid()) Add(context, _ => value); });
                    else Add(context, target => context.newItem == null ? New() : context.newItem.GetValue(target));
                    if ((context.Attribute.Foldable || context.titleField != null) && pickAs == null) context.Property.State.Expanded = true;
                }
                if (!section.Open) return;

                if (context.set) context.rows.Draw(count, i => EditorGUILayout.LabelField(ChoiceFieldUtility.NameOf((Enum) (object) list[i])), "None", remove: context.resolver.QueueRemoveAt, removeTooltip: $"Remove the {context.item}");
                else if (context.take == null || context.dropped is { HasError: true }) context.rows.Draw(count, i => context.Property.Children[i].Draw(null), "None", (argument0, argument1) => Move(context, argument0, argument1), context.resolver.QueueRemoveAt, $"Remove the {context.item}");
                else context.rows.Draw(count, i => context.Property.Children[i].Draw(null), "None", (argument0, argument1) => Move(context, argument0, argument1), context.resolver.QueueRemoveAt, $"Remove the {context.item}", takes: (argument0) => Takes(context, argument0), drop: (argument0, argument1) => Drop(context, argument0, argument1));

                static Type PickType(SectionListAttributeDrawer<TList, TElement> context) {
                    return context.take == null || context.dropped is { HasError: true } ? null : context.pickType is { HasError: false } ? context.pickType.GetValue() : context.ownPickType;
                }

                // The object picker a SerObject field opens; the pick is added at the next draw, where Odin records it for undo.
                static void Pick(SectionListAttributeDrawer<TList, TElement> context, Rect button, Type type) {
                    var window = GUIHelper.CurrentWindow;
                    var valid = context.CapturePick();
                    ObjectSearchWindow.Open(button, ObjectNames.NicifyVariableName(type.Name), node => {
                        if (!valid()) return;
                        var obj = node.Data as Object;
                        var isNone = node.Data is not Object;
                        if (!isNone && !obj) return;
                        context.picked.Add(() => {
                            if (!valid()) return;
                            if (isNone) Add(context, target => context.newItem == null ? New() : context.newItem.GetValue(target));
                            else if (Takes(context, obj)) Add(context, target => context.take(obj, target));
                        });
                        if (context.Attribute.Foldable || context.titleField != null) context.Property.State.Expanded = true;
                        if (window) window.Repaint();
                    }, type, context.rootPrefab, context.allowSceneObjects);
                }

                // Odin's resolver has no move, so the item leaves its place and comes back at the other, in every object edited.
                static void Move(SectionListAttributeDrawer<TList, TElement> context, int from, int to) {
                    var values = Enumerable.Range(0, context.ValueEntry.ValueCount).Select(target => (object) context.ValueEntry.Values[target][from]).ToArray();
                    context.resolver.QueueRemoveAt(from);
                    context.resolver.QueueInsertAt(to, values);
                }
            }

            // As Odin's and Unity's lists take objects let go on their title: at the end, the whole list lit meanwhile.
            // After the section, so a drop over the rows is theirs and the light goes over the content.
            static void HandleBarDrop(SectionListAttributeDrawer<TList, TElement> context, EventType type, Rect bar) {
                if (!GUI.enabled || context.take == null || context.dropped is { HasError: true }) {
                    if (context.isBarLit) {
                        context.isBarLit = false;
                        RepaintUtility.Request();
                    }
                    return;
                }

                var current = Event.current;
                var wasLit  = context.isBarLit;
                if (type is EventType.DragExited || SectionRows.HasDragEnded(type)) context.isBarLit = false;
                else if (type is EventType.DragUpdated or EventType.DragPerform) {
                    var taken = current.type is EventType.Used || !bar.Contains(current.mousePosition) ? null : DragAndDrop.objectReferences.Where((argument0) => Takes(context, argument0)).ToList();
                    context.isBarLit = taken is { Count: > 0 };
                    if (context.isBarLit) {
                        DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                        if (type is EventType.DragPerform) {
                            DragAndDrop.AcceptDrag();
                            context.isBarLit = false;
                            Append(context, taken);
                        }

                        current.Use();
                    }
                }

                if (context.isBarLit) Section.DrawDropLight(GUILayoutUtility.GetLastRect());
                if (context.isBarLit != wasLit) RepaintUtility.Request();

                // Each owner appends to its own end; queued adds preserve the dragged order.
                static void Append(SectionListAttributeDrawer<TList, TElement> context, IReadOnlyList<Object> objects) {
                    foreach (var obj in objects) {
                        for (var target = 0; target < context.ValueEntry.ValueCount; target++) context.resolver.QueueAdd(context.take(obj, target), target);
                    }

                    RepaintUtility.Request();
                }
            }

            static bool Takes(SectionListAttributeDrawer<TList, TElement> context, Object obj) {
                return obj && (context.allowSceneObjects || EditorUtility.IsPersistent(obj)) && !IsNone(context.take(obj, 0));

                static bool IsNone(TElement value) {
                    return EqualityComparer<TElement>.Default.Equals(value, default);
                }
            }

            // Each object one item, in the order dragged, from where they landed; one item each object edited, as + adds.
            static void Drop(SectionListAttributeDrawer<TList, TElement> context, int index, IReadOnlyList<Object> objects) {
                if (!GUI.enabled) return;

                for (var target = 0; target < context.ValueEntry.ValueCount; target++) {
                    var start = Mathf.Clamp(index, 0, context.ValueEntry.Values[target]?.Count ?? 0);
                    for (var i = 0; i < objects.Count; i++) context.resolver.QueueInsertAt(start + i, context.take(objects[i], target), target);
                }

                RepaintUtility.Request();
            }

            // A set's value goes where the enum orders it; any other item at the end.
            static void Add(SectionListAttributeDrawer<TList, TElement> context, Func<int, TElement> make) {
                if (!GUI.enabled) return;

                // Resolve and queue separately; Odin records all targets in the same Undo operation.
                for (var target = 0; target < context.ValueEntry.ValueCount; target++) {
                    var value = make(target);
                    if (!context.set) {
                        context.resolver.QueueAdd(value, target);
                        continue;
                    }

                    var list = context.ValueEntry.Values[target];
                    if (list != null && list.Contains(value)) continue;

                    var index = list?.Count(other => Comparer<TElement>.Default.Compare(other, value) < 0) ?? 0;
                    context.resolver.QueueInsertAt(index, value, target);
                }

                RepaintUtility.Request();
            }

            // What Odin's own list adds: an empty string, a new instance of a class that has a parameterless constructor, else the default.
            static TElement New() {
                var type = typeof(TElement);
                if (type == typeof(string)) return (TElement) (object) string.Empty;
                if (type.IsValueType || typeof(UnityEngine.Object).IsAssignableFrom(type) || type.IsAbstract || type.GetConstructor(Type.EmptyTypes) == null) return default;

                return (TElement) Activator.CreateInstance(type);
            }
        }

        private bool IsMissingEnumValue(TElement value) {
            for (var target = 0; target < ValueEntry.ValueCount; target++) {
                var list = ValueEntry.Values[target];
                if (list == null || !list.Contains(value)) return true;
            }
            return false;
        }

        private bool HasMissingEnumValue() {
            foreach (var value in enumValues) if (IsMissingEnumValue(value)) return true;
            return false;
        }

        // Snapshot on click, before the existing window defers enumeration; no property access from that window.
        private IReadOnlyCollection<SearchChoice<TElement>> EnumChoices() {
            var choices = new List<SearchChoice<TElement>>();
            foreach (var value in enumValues) {
                if (IsMissingEnumValue(value)) choices.Add(new SearchChoice<TElement>(ChoiceFieldUtility.NameOf((Enum) (object) value), value));
            }
            return choices;
        }

    }
}