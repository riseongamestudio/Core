using System;
using System.Collections;
using NUnit.Framework;
using RiseOn.Utility.Editor;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RiseOn.Utility.Tests {
    public sealed class SectionLayoutTests {
        private static readonly int[] widths = { 340, 700 };

        [UnityTest]
        public IEnumerator InspectorKeepsTheLabelColumn([ValueSource(nameof(widths))] int width) => Check(width, false);

        [UnityTest]
        public IEnumerator SettingsPageKeepsTheLabelColumn([ValueSource(nameof(widths))] int width) => Check(width, true);

        private static IEnumerator Check(int width, bool settings) {
            var asset = ScriptableObject.CreateInstance<SectionLayoutTestAsset>();
            var window = ScriptableObject.CreateInstance<SectionLayoutTestWindow>();
            var expected = width is 340 ? 120 : 275;
            try {
                window.Initialize(asset, settings);
                window.position = new Rect(-30000, -30000, width, 440);
                window.ShowPopup();
                window.position = new Rect(-30000, -30000, width, 440);
                for (var frame = 0; frame < 120 && asset.layout == null; frame++) {
                    window.Repaint();
                    yield return null;
                }

                Assert.That(asset.layout, Is.Not.Null, "The host must repaint the fixture.");
                var layout = asset.layout;
                Assert.That(layout.viewWidth, Is.EqualTo(width).Within(1), "Host width");
                CheckRows(layout.rows, expected);
                Assert.That(layout.rows.hierarchyAfter, Is.EqualTo(!settings), "Caller hierarchy after the sections");
                Assert.That(layout.rows.widthInOtherMode, Is.EqualTo(settings ? expected : 150), "Page width stays explicit; Inspector width follows hierarchy");
                CheckContext(layout.automaticContext, expected, 0, "Section in child context, automatic");
                CheckContext(layout.explicitContext, 150, 150, "Section in child context, explicit");
                if (settings) {
                    CheckContext(layout.automaticPageContext, expected, 0, "SettingsPage in child context, automatic");
                    CheckContext(layout.explicitPageContext, 150, 150, "SettingsPage in child context, explicit");
                    CheckRows(layout.automaticRows, 150);
                    Assert.That(layout.automaticRows.hierarchyAfter, Is.False, "Settings caller hierarchy after the sections");
                    Assert.That(layout.automaticRows.widthInOtherMode, Is.EqualTo(expected), "Automatic settings width survives the sections");
                    Assert.That(layout.widthAfterPageInHierarchy, Is.EqualTo(expected), "SettingsPage restores its automatic caller");
                } else {
                    CheckRows(layout.explicitRows, 150);
                    Assert.That(layout.explicitRows.widthInOtherMode, Is.EqualTo(150), "An explicit 150 stays explicit");
                }
            } finally {
                window.Close();
                Object.DestroyImmediate(asset);
            }

            static void CheckContext(SectionLayoutTestAsset.ContextWidths context, float effective, float raw, string scope) {
                Assert.That(context.before, Is.EqualTo(effective), scope + " before entering");
                Assert.That(context.inside, Is.EqualTo(150), scope + " in the 421 pt context");
                Assert.That(context.after, Is.EqualTo(effective), scope + " after leaving on the same Repaint");
                Assert.That(context.restored, Is.EqualTo(raw), scope + " raw label width");
            }

            static void CheckRows(SectionLayoutTestAsset.Rows rows, float width) {
                Assert.That(rows.secondBar, Is.EqualTo(rows.firstBar).Within(0.1f), "Second foldout's value column");
                Assert.That(rows.widthBefore, Is.EqualTo(width), "Width before the sections");
                Assert.That(rows.widthAfter, Is.EqualTo(width), "Width after the sections");
                Assert.That(rows.valueAfter, Is.EqualTo(rows.valueBefore).Within(0.1f), "Ordinary rows on either side");
                Assert.That(rows.thirdBar, Is.EqualTo(rows.firstBar).Within(0.1f), "Third foldout's value column");
                Assert.That(rows.plainBar, Is.EqualTo(rows.firstBar).Within(0.1f), "Non-folding section's value column");
                Assert.That(rows.bodyWidth, Is.EqualTo(width - Section.Inset), "Padded body uses the caller's effective width");
                Assert.That(rows.bodyHierarchy, Is.False, "Foldouts inside the box keep their arrows inside");
                Assert.That(rows.indentAfter, Is.EqualTo(1), "Caller indent after the sections");
            }
        }
    }

    internal sealed class SectionLayoutTestAsset : ScriptableObject {
        public int first;
        public int second;
        public int third;
        [NonSerialized] internal Frame layout;

        internal sealed class Frame {
            internal float viewWidth;
            internal Rows rows;
            internal Rows automaticRows;
            internal Rows explicitRows;
            internal float widthAfterPageInHierarchy;
            internal ContextWidths automaticContext, explicitContext;
            internal ContextWidths automaticPageContext, explicitPageContext;
        }

        internal struct Rows {
            internal float widthBefore, widthAfter, widthInOtherMode, bodyWidth;
            internal float valueBefore, valueAfter, firstBar, secondBar, thirdBar, plainBar;
            internal bool bodyHierarchy, hierarchyAfter;
            internal int indentAfter;
        }

        internal readonly struct ContextWidths {
            internal readonly float before, inside, after, restored;

            internal ContextWidths(float before, float inside, float after, float restored) {
                this.before = before;
                this.inside = inside;
                this.after = after;
                this.restored = restored;
            }
        }

        internal static ContextWidths DrawInChildContext(float rawWidth, bool settingsPage = false) {
            var previousWidth = GUIHelper.ActualLabelWidth;
            var hierarchy = EditorGUIUtility.hierarchyMode;
            EditorGUIUtility.hierarchyMode = true;
            EditorGUIUtility.labelWidth = rawWidth;
            try {
                var before = EditorGUIUtility.labelWidth;
                float inside;
                // Both automatic and explicit widths read as 150 pt at this context width.
                GUIHelper.PushContextWidth(421);
                try {
                    inside = EditorGUIUtility.labelWidth;
                    if (settingsPage) {
                        using var page = SettingsPage.Begin();
                        GUILayout.Label("Nested settings");
                    } else {
                        using var section = new Section("Nested section");
                        GUILayout.Label("Body");
                    }
                } finally {
                    GUIHelper.PopContextWidth();
                }

                return new ContextWidths(before, inside, EditorGUIUtility.labelWidth, GUIHelper.ActualLabelWidth);
            } finally {
                EditorGUIUtility.hierarchyMode = hierarchy;
                GUIHelper.ActualLabelWidth = previousWidth;
            }
        }

        internal static Rows DrawRows(InspectorProperty root) {
            using var indent = new EditorGUI.IndentLevelScope(1);
            var rows = new Rows { widthBefore = EditorGUIUtility.labelWidth, valueBefore = DrawField("Before") };
            rows.firstBar = DrawFoldout(root.Children[nameof(first)]);
            rows.secondBar = DrawFoldout(root.Children[nameof(second)]);
            rows.thirdBar = DrawFoldout(root.Children[nameof(third)]);
            using (var section = new Section("Plain", barValue: true)) {
                rows.plainBar = DrawValue(section.BarValue);
                rows.bodyWidth = EditorGUIUtility.labelWidth;
                rows.bodyHierarchy = EditorGUIUtility.hierarchyMode;
                DrawField("Body");
            }
            rows.valueAfter = DrawField("After");
            rows.widthAfter = EditorGUIUtility.labelWidth;
            rows.hierarchyAfter = EditorGUIUtility.hierarchyMode;
            rows.widthInOtherMode = ReadInHierarchy(!rows.hierarchyAfter);
            rows.indentAfter = EditorGUI.indentLevel;
            return rows;

            static float DrawFoldout(InspectorProperty property) {
                property.State.Expanded = false;
                using var section = Section.Foldout(property, property.NiceName, barValue: true);
                return DrawValue(section.BarValue);
            }

            static float DrawField(string label) {
                var row = EditorGUILayout.GetControlRect();
                var field = EditorGUI.PrefixLabel(row, GUIUtility.GetControlID(FocusType.Passive), new GUIContent(label));
                return DrawValue(field);
            }

            static float DrawValue(Rect rect) {
                GUI.Label(rect, "Value", EditorStyles.popup);
                return GUIUtility.GUIToScreenPoint(rect.position).x;
            }
        }

        internal static float ReadInHierarchy(bool hierarchy) {
            var before = EditorGUIUtility.hierarchyMode;
            EditorGUIUtility.hierarchyMode = hierarchy;
            var width = EditorGUIUtility.labelWidth;
            EditorGUIUtility.hierarchyMode = before;
            return width;
        }
    }

    internal sealed class SectionLayoutTestInspector : UnityEditor.Editor {
        private PropertyTree tree;

        public override void OnInspectorGUI() {
            tree ??= PropertyTree.Create(target);
            var asset = (SectionLayoutTestAsset)target;
            EditorGUIUtility.hierarchyMode = true;
            EditorGUIUtility.labelWidth = 0;
            tree.BeginDraw(false);
            try {
                var rows = SectionLayoutTestAsset.DrawRows(tree.RootProperty);
                EditorGUIUtility.labelWidth = 150;
                var explicitRows = SectionLayoutTestAsset.DrawRows(tree.RootProperty);
                var automaticContext = SectionLayoutTestAsset.DrawInChildContext(0);
                var explicitContext = SectionLayoutTestAsset.DrawInChildContext(150);
                if (Event.current.type is EventType.Repaint)
                    asset.layout = new SectionLayoutTestAsset.Frame {
                        viewWidth = EditorGUIUtility.currentViewWidth, rows = rows, explicitRows = explicitRows,
                        automaticContext = automaticContext, explicitContext = explicitContext
                    };
            } finally {
                tree.EndDraw();
            }
        }

        private void OnDisable() => tree?.Dispose();
    }

    internal sealed class SectionLayoutTestWindow : EditorWindow {
        private readonly SettingsTree tree = new();
        private UnityEditor.Editor inspector;
        private SettingsProvider provider;
        private SectionLayoutTestAsset asset;

        internal void Initialize(SectionLayoutTestAsset asset, bool settings) {
            this.asset = asset;
            if (settings) {
                provider = new SettingsProvider("Project/RiseOn/SectionLayoutTest", SettingsScope.Project) {
                    guiHandler = search => DrawSettings(this, search)
                };
            } else {
                inspector = UnityEditor.Editor.CreateEditor(asset, typeof(SectionLayoutTestInspector));
                rootVisualElement.Add(new InspectorElement(inspector));
            }

            static void DrawSettings(SectionLayoutTestWindow context, string search) {
                EditorGUIUtility.hierarchyMode = false;
                EditorGUIUtility.labelWidth = 0;
                SectionLayoutTestAsset.Rows rows;
                SectionLayoutTestAsset.Rows automaticRows;
                using (SettingsPage.Begin()) {
                    var root = context.tree.Begin(context.asset);
                    try {
                        rows = SectionLayoutTestAsset.DrawRows(root);
                        var pageWidth = SettingsPage.LabelWidth;
                        EditorGUIUtility.labelWidth = 0;
                        automaticRows = SectionLayoutTestAsset.DrawRows(root);
                        EditorGUIUtility.labelWidth = pageWidth;
                    } finally {
                        context.tree.End();
                    }
                }
                var widthAfterPageInHierarchy = SectionLayoutTestAsset.ReadInHierarchy(true);
                var automaticContext = SectionLayoutTestAsset.DrawInChildContext(0);
                var explicitContext = SectionLayoutTestAsset.DrawInChildContext(150);
                var automaticPageContext = SectionLayoutTestAsset.DrawInChildContext(0, settingsPage: true);
                var explicitPageContext = SectionLayoutTestAsset.DrawInChildContext(150, settingsPage: true);
                if (Event.current.type is EventType.Repaint)
                    context.asset.layout = new SectionLayoutTestAsset.Frame {
                        viewWidth = EditorGUIUtility.currentViewWidth, rows = rows, automaticRows = automaticRows,
                        widthAfterPageInHierarchy = widthAfterPageInHierarchy,
                        automaticContext = automaticContext, explicitContext = explicitContext,
                        automaticPageContext = automaticPageContext, explicitPageContext = explicitPageContext
                    };
            }
        }

        private void OnGUI() {
            provider?.OnGUI(string.Empty);
        }

        private void OnDisable() {
            tree.Dispose();
            if (inspector) DestroyImmediate(inspector);
        }
    }
}