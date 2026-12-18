using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiseOn.Core.Tests {
    public sealed class SectionListLayoutTests {
        [UnityTest]
        public IEnumerator EmptyListKeepsItsHeaderAndAddSurface([Values(false, true)] bool named, [Values(0, 2)] int indent) {
            var value = new SectionListLayoutValue();
            var window = ScriptableObject.CreateInstance<SectionListLayoutWindow>();
            try {
                window.Initialize(value, named, indent);
                window.position = new Rect(-30000, -30000, 480, 300);
                window.ShowPopup();
                yield return Repaint(window);

                var empty = window.Bounds;
                Assert.That(window.Property.State.Expanded, Is.True, "An empty list exposes its hint and drop surface even when Closed was requested.");
                Assert.That(empty.height, Is.GreaterThan(Section.Height), "The empty list keeps a body to accept a drop.");
                Click(window, new Vector2(empty.x + Section.Inset + 6, empty.y + Section.Height / 2));
                yield return Repaint(window);
                Assert.That(window.Property.State.Expanded, Is.True, "The empty arrow column is not an invisible fold control.");

                Click(window, new Vector2(empty.xMax - 1 - Section.ButtonWidth / 2, empty.y + Section.Height / 2));
                for (var frame = 0; frame < 30 && value.Items(named).Count == 0; frame++) yield return Repaint(window);
                Assert.That(value.Items(named).Count, Is.EqualTo(1), "The + button remains usable on the empty header.");
                Assert.That(window.Property.State.Expanded, Is.True, "The first added row is visible.");
                var populated = window.Bounds;
                Assert.That(populated.x, Is.EqualTo(empty.x).Within(.1f));
                Assert.That(populated.width, Is.EqualTo(empty.width).Within(.1f), "Adding an item does not move or resize the header.");

                Click(window, new Vector2(populated.x + Section.Inset + 6, populated.y + Section.Height / 2));
                yield return Repaint(window);
                Assert.That(window.Property.State.Expanded, Is.False, "A populated list regains its visible fold control.");
            } finally {
                window.Close();
            }
        }

        [UnityTest]
        public IEnumerator EmptyStringSectionCannotFoldButKeepsAddAndValueColumns([Values(false, true)] bool hierarchy, [Values(0, 2)] int indent) {
            var window = ScriptableObject.CreateInstance<SectionStringListLayoutWindow>();
            window.Key = "RiseOn.Core.Tests.EmptySection." + System.Guid.NewGuid().ToString("N");
            window.Hierarchy = hierarchy;
            window.Indent = indent;
            SessionState.SetBool(window.Key, false);
            try {
                window.position = new Rect(-30000, -30000, 480, 300);
                window.ShowPopup();
                yield return RepaintString();
                var empty = window.Bar;
                var value = window.Value;
                Assert.That(window.Open, Is.True, "Empty content/drop surface must remain accessible despite a stored closed state.");
                Assert.That(window.BodyDrawn, Is.True);
                Assert.That(window.Folds, Is.Zero, "Opening empty content is not a user fold callback.");
                Assert.That(window.WidthAfter, Is.EqualTo(150), "The caller label width survives an arrowless section.");
                Assert.That(window.HierarchyAfter, Is.EqualTo(hierarchy));
                Assert.That(window.IndentAfter, Is.EqualTo(indent), "Header drawing restores the caller indent.");
                Click(window, new Vector2(empty.x + Section.Inset + 6, empty.center.y));
                Click(window, new Vector2(empty.x + 50, empty.center.y));
                yield return RepaintString();
                Assert.That(window.Open, Is.True, "Neither the empty arrow column nor title is a hidden fold control.");
                Assert.That(window.Folds, Is.Zero);
                Click(window, new Vector2(empty.xMax - 1 - Section.ButtonWidth / 2, empty.center.y));
                yield return RepaintString();
                Assert.That(window.Count, Is.EqualTo(1), "The + button is independent of the fold control.");
                Assert.That(window.Bar, Is.EqualTo(empty));
                Assert.That(window.Value, Is.EqualTo(value), "Adding the first row does not shift or resize the value column.");
                Click(window, new Vector2(empty.x + Section.Inset + 6, empty.center.y));
                yield return RepaintString();
                Assert.That(SessionState.GetBool(window.Key, true), Is.False, "A populated list regains its fold control.");
                Assert.That(window.Folds, Is.EqualTo(1));
            } finally {
                window.Close();
                SessionState.EraseBool(window.Key);
            }

            IEnumerator RepaintString() {
                var before = window.Repaints;
                for (var frame = 0; frame < 60 && window.Repaints == before; frame++) {
                    window.Repaint();
                    yield return null;
                }
                Assert.That(window.Repaints, Is.GreaterThan(before), "The fixture must repaint.");
            }
        }

        private static IEnumerator Repaint(SectionListLayoutWindow window) {
            var before = window.Repaints;
            for (var frame = 0; frame < 60 && window.Repaints == before; frame++) {
                window.Repaint();
                yield return null;
            }
            Assert.That(window.Repaints, Is.GreaterThan(before), "The fixture must repaint.");
        }

        private static void Click(EditorWindow window, Vector2 point) {
            window.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = point });
            window.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = point });
        }
    }

    internal sealed class SectionListLayoutValue {
        public string title = "Named list";
        public int count;
        [SectionList(Closed = true)] public List<string> plain = new();
        [SectionList(Closed = true, TitleField = nameof(title), BarField = nameof(count))] public List<string> named = new();
        public List<string> Items(bool useName) => useName ? named : plain;
    }

    internal sealed class SectionListLayoutWindow : EditorWindow {
        private PropertyTree tree;
        internal InspectorProperty Property;
        internal Rect Bounds;
        internal int Repaints;
        private int indent;

        internal void Initialize(SectionListLayoutValue value, bool named, int indent) {
            this.indent = indent;
            tree = PropertyTree.Create(value);
            Property = tree.RootProperty.Children[named ? nameof(value.named) : nameof(value.plain)];
        }

        private void OnGUI() {
            if (tree == null) return;
            EditorGUIUtility.hierarchyMode = false;
            EditorGUI.indentLevel = indent;
            tree.BeginDraw(false);
            try {
                Property.Draw(new GUIContent("Items"));
                if (Event.current.type == EventType.Repaint) {
                    Bounds = GUILayoutUtility.GetLastRect();
                    Repaints++;
                }
            } finally {
                tree.EndDraw();
            }
        }

        private void OnDisable() => tree?.Dispose();
    }
    internal sealed class SectionStringListLayoutWindow : EditorWindow {
        internal string Key;
        internal bool Hierarchy, Open, BodyDrawn, HierarchyAfter;
        internal int Count, Folds, Repaints, Indent, IndentAfter;
        internal Rect Bar, Value;
        internal float WidthAfter;

        private void OnGUI() {
            if (Key == null) return;
            EditorGUIUtility.hierarchyMode = Hierarchy;
            EditorGUI.indentLevel = Indent;
            EditorGUIUtility.labelWidth = 150;
            using (var section = Section.Foldout(Key, "Items", open: false, buttons: 1, padded: false, barValue: true,
                       onFold: (_, _) => Folds++, showArrow: Count > 0)) {
                if (section.Button(0, SdfIconType.Plus, "Add an item")) Count++;
                Open = section.Open;
                BodyDrawn = false;
                if (Open) {
                    GUILayout.Label(Count == 0 ? "Drop an item here." : "First item");
                    BodyDrawn = true;
                }
                if (Event.current.type == EventType.Repaint) {
                    Bar = section.Bar;
                    Value = section.BarValue;
                }
            }
            WidthAfter = EditorGUIUtility.labelWidth;
            HierarchyAfter = EditorGUIUtility.hierarchyMode;
            IndentAfter = EditorGUI.indentLevel;
            if (Event.current.type == EventType.Repaint) Repaints++;
        }
    }

}