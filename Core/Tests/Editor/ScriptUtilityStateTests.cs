using NUnit.Framework;
using RiseOn.Utility.Editor;
using RiseOn.Utility.Editor.SearchWindow;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.Tests {
    public sealed class ScriptUtilityStateTests {
        [TestCase(0, 0)]
        [TestCase(23, 37)]
        public void ScriptFieldRepaintRestoresCallerIconSize(float width, float height) {
            var before = EditorGUIUtility.GetIconSize();
            var window = ScriptableObject.CreateInstance<ScriptUtilityStateWindow>();
            try {
                window.expected = new Vector2(width, height);
                window.ShowPopup();
                window.position = new Rect(-30000, -30000, 360, 120);
                SearchWindow.repaintNow(window);
                Assert.That(window.repainted, Is.True);
                Assert.That(window.actual, Is.EqualTo(window.expected));
            } finally {
                window.Close();
                EditorGUIUtility.SetIconSize(before);
            }
        }
    }

    internal sealed class ScriptUtilityStateWindow : EditorWindow {
        internal Vector2 expected, actual;
        internal bool repainted;

        private void OnGUI() {
            EditorGUIUtility.SetIconSize(expected);
            ScriptUtility.Field(new Rect(0, 0, 340, 20), new GUIContent("Script"), typeof(ScriptUtility));
            if (Event.current.type is not EventType.Repaint) return;
            actual = EditorGUIUtility.GetIconSize();
            repainted = true;
        }
    }
}