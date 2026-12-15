using System;
using System.Collections;
using NUnit.Framework;
using RiseOn.Utility.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RiseOn.Utility.Tests {
    public sealed class InspectorLayoutScopeTests {
        private static readonly (float width, string exit)[] cases = {
            (0, "return"), (0, "exception"), (0, "ExitGUI"),
            (150, "return"), (150, "exception"), (150, "ExitGUI")
        };
        private static readonly (bool expanded, bool exit, bool destroy)[] inlineCases = {
            (false, false, false), (false, true, false), (true, true, false), (false, true, true)
        };
        private static readonly bool[] serializedFields = { false, true };

        [UnityTest]
        public IEnumerator NestedScopesRestoreCaller([ValueSource(nameof(cases))] (float width, string exit) scenario) {
            var window = ScriptableObject.CreateInstance<InspectorLayoutTestWindow>();
            var completed = false;
            (float width, float rawWidth, bool hierarchy, int indent, bool settings, int depth) inner = default, outer = default, caller = default, page = default;
            var sectionWidth = 0f;
            var narrowedWidth = 0f;
            Exception observed = null;
            var expected = new InvalidOperationException("Drawer aborted");

            try {
                window.draw = Draw;
                window.position = new Rect(-30000, -30000, 700, 300);
                window.ShowPopup();
                window.position = new Rect(-30000, -30000, 700, 300);
                for (var frame = 0; frame < 120 && !completed; frame++) {
                    window.Repaint();
                    yield return null;
                }

                Assert.That(completed, Is.True, "The host must repaint the fixture.");
                if (scenario.exit is "ExitGUI") Assert.That(observed, Is.TypeOf<ExitGUIException>());
                else if (scenario.exit is "exception") Assert.That(observed, Is.SameAs(expected));
                else Assert.That(observed, Is.Null);
                Assert.That(narrowedWidth, Is.EqualTo(sectionWidth - Section.Inset), "Child width before it edits layout");
                Assert.That(inner, Is.EqualTo(page), "The page's layout and stacks immediately after the section");
                Assert.That(outer, Is.EqualTo(caller), "The host's layout and stacks after popping the child context");
            } finally {
                window.Close();
            }

            void Draw() {
                var repaint = Event.current.type is EventType.Repaint;
                if (completed) return;
                EditorGUI.indentLevel = 2;
                EditorGUIUtility.hierarchyMode = true;
                EditorGUIUtility.labelWidth = scenario.width;
                caller = ReadLayout();
                GUIHelper.PushContextWidth(421);
                try {
                    using var settings = SettingsPage.Begin();
                    page = ReadLayout();
                    sectionWidth = EditorGUIUtility.labelWidth;
                    try {
                        using var section = new Section("Nested section");
                        narrowedWidth = EditorGUIUtility.labelWidth;
                        GUILayout.Label("Child drawer");
                        if (!repaint) return;

                        EditorGUI.indentLevel = 7;
                        EditorGUIUtility.hierarchyMode = true;
                        EditorGUIUtility.labelWidth = 91;
                        if (scenario.exit is "exception") throw expected;
                        if (scenario.exit is "ExitGUI") GUIUtility.ExitGUI();
                    } finally {
                        inner = ReadLayout();
                        // State leaked by the page itself must also be restored.
                        EditorGUI.indentLevel = 4;
                        EditorGUIUtility.hierarchyMode = false;
                        EditorGUIUtility.labelWidth = 73;
                    }
                } catch (InvalidOperationException error) when (ReferenceEquals(error, expected)) {
                    observed = error;
                } catch (ExitGUIException error) {
                    observed = error;
                    throw;
                } finally {
                    GUIHelper.PopContextWidth();
                    outer = ReadLayout();
                    completed = repaint;
                }
            }

            static (float width, float rawWidth, bool hierarchy, int indent, bool settings, int depth) ReadLayout() {
                return (EditorGUIUtility.labelWidth, GUIHelper.ActualLabelWidth, EditorGUIUtility.hierarchyMode,
                        EditorGUI.indentLevel, SettingsLabels.Active, Section.Depth);
            }
        }

        [UnityTest]
        public IEnumerator RectFieldPreservesMixedValue([ValueSource(nameof(serializedFields))] bool serialized) {
            var window = ScriptableObject.CreateInstance<InspectorLayoutTestWindow>();
            var asset = ScriptableObject.CreateInstance<SectionLayoutTestAsset>();
            try {
                using var tree = serialized ? PropertyTree.Create(asset) : PropertyTree.Create(new FieldTarget());
                var field = tree.RootProperty.Children[serialized ? nameof(SectionLayoutTestAsset.first) : nameof(FieldTarget.value)];
                bool? after = null;
                window.draw = () => {
                    using var mixed = new EditorGUI.MixedValueScope(true);
                    RectFieldUtility.Draw(field, EditorGUILayout.GetControlRect());
                    if (Event.current.type is EventType.Repaint) after = EditorGUI.showMixedValue;
                };
                window.position = new Rect(-30000, -30000, 340, 180);
                window.ShowPopup();
                window.position = new Rect(-30000, -30000, 340, 180);
                for (var frame = 0; frame < 120 && !after.HasValue; frame++) {
                    window.Repaint();
                    yield return null;
                }

                Assert.That(after, Is.True, "A rect field must preserve its caller's mixed value");
            } finally {
                window.Close();
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [UnityTest]
        public IEnumerator InlineInspectorRestoresFoldState([ValueSource(nameof(inlineCases))] (bool expanded, bool exit, bool destroy) scenario) {
            var asset = ScriptableObject.CreateInstance<InlineFoldStateTestAsset>();
            var window = ScriptableObject.CreateInstance<InspectorLayoutTestWindow>();
            using var tree = PropertyTree.Create(new InlineTarget { asset = asset });
            using var inline = new InlineEditorImitator(false, value => (Object)value);
            var property = tree.RootProperty.Children[nameof(InlineTarget.asset)];
            var attr = new InlineEditorAttribute(InlineEditorModes.GUIOnly, InlineEditorObjectFieldModes.CompletelyHidden);
            var completed = false;
            var observedExit = false;
            bool? expandedDuring = null, expandedAfter = null;

            try {
                window.draw = Draw;
                window.position = new Rect(-30000, -30000, 340, 180);
                window.ShowPopup();
                window.position = new Rect(-30000, -30000, 340, 180);
                for (var frame = 0; frame < 120 && !completed; frame++) {
                    window.Repaint();
                    yield return null;
                }

                Assert.That(completed, Is.True, "The host must repaint the inline inspector.");
                Assert.That(expandedDuring, Is.True, "The child inspector must draw expanded.");
                Assert.That(observedExit, Is.EqualTo(scenario.exit));
                if (scenario.destroy) Assert.That(asset == null, Is.True, "The child must destroy its target.");
                else Assert.That(expandedAfter, Is.EqualTo(scenario.expanded), "Restore the target's original Inspector fold state.");
            } finally {
                window.Close();
                if (asset != null) Object.DestroyImmediate(asset);
            }

            void Draw() {
                if (completed) return;
                var repaint = Event.current.type is EventType.Repaint;
                InternalEditorUtility.SetIsInspectorExpanded(asset, scenario.expanded);
                asset.draw = () => {
                    GUILayout.Label("Inline property");
                    if (!repaint) return;
                    expandedDuring = InternalEditorUtility.GetIsInspectorExpanded(asset);
                    if (scenario.destroy) Object.DestroyImmediate(asset);
                    if (scenario.exit) GUIUtility.ExitGUI();
                };
                try {
                    inline.DrawLayout(property, property.ValueEntry, attr, GUIContent.none, (_, _) => { });
                } catch (ExitGUIException) {
                    observedExit = true;
                    throw;
                } finally {
                    if (asset != null) expandedAfter = InternalEditorUtility.GetIsInspectorExpanded(asset);
                    completed = repaint;
                }
            }
        }

        private sealed class InlineTarget {
            public InlineFoldStateTestAsset asset;
        }

        private sealed class FieldTarget {
            public int value = 1;
        }
    }

    internal sealed class InspectorLayoutTestWindow : EditorWindow {
        internal Action draw;

        private void OnGUI() {
            draw();
        }
    }

    internal sealed class InlineFoldStateTestAsset : ScriptableObject {
        internal Action draw;
    }

    [CustomEditor(typeof(InlineFoldStateTestAsset))]
    internal sealed class InlineFoldStateTestEditor : UnityEditor.Editor {
        public override void OnInspectorGUI() {
            ((InlineFoldStateTestAsset)target).draw();
        }
    }
}