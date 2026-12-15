using System;
using Sirenix.Utilities.Editor;
using UnityEditor;

namespace RiseOn.Utility.Editor {
    // Isolate a child layout even while an ExitGUI exception unwinds the event.
    internal readonly struct InspectorLayoutScope : IDisposable {
        private readonly float labelWidth;
        private readonly bool hierarchyMode;
        private readonly int indentLevel;

        private InspectorLayoutScope(float labelWidth, bool hierarchyMode, int indentLevel) {
            this.labelWidth = labelWidth;
            this.hierarchyMode = hierarchyMode;
            this.indentLevel = indentLevel;
        }

        internal static InspectorLayoutScope Capture() {
            return new InspectorLayoutScope(GUIHelper.ActualLabelWidth, EditorGUIUtility.hierarchyMode, EditorGUI.indentLevel);
        }

        internal static InspectorLayoutScope Narrow(float inset) {
            var layout = Capture();
            // Resolve automatic width in the parent's context before changing hierarchy.
            var width = EditorGUIUtility.labelWidth - inset;
            EditorGUIUtility.hierarchyMode = false;
            EditorGUIUtility.labelWidth = width;
            return layout;
        }

        public void Dispose() {
            EditorGUIUtility.hierarchyMode = hierarchyMode;
            GUIHelper.ActualLabelWidth = labelWidth;
            EditorGUI.indentLevel = indentLevel;
        }
    }
}