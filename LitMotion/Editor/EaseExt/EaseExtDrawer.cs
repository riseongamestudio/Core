using LitMotion;
using RiseOn.Utility.Editor;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.LitMotion.Editor {
    /// <summary>
    /// Draws an <see cref="EaseExt"/> on one row after its label, in rects worked out here rather than by the layout, so both fields line up to the pixel.<br/>
    /// The curve shares the row only while the ease is <see cref="Ease.CustomAnimationCurve"/>: the value column split in two halves, as a block holding one field splits it.
    /// </summary>
    internal sealed class EaseExtDrawer : OdinValueDrawer<EaseExt> {
        private InspectorProperty ease;
        private InspectorProperty curve;

        protected override void Initialize() {
            ease = Property.Children[nameof(EaseExt.ease)];
            curve = Property.Children[nameof(EaseExt.curve)];
        }

        protected override void DrawPropertyLayout(GUIContent label) {
            var row = EditorGUILayout.GetControlRect();
            var value = SirenixEditorGUI.PrefixRect(row, label, out var prefix);
            if (label != null) GUI.Label(prefix, label, Section.CutLabel);

            GUIHelper.PushIndentLevel(0);
            try {
                if (ValueEntry.SmartValue.IsCustom) {
                    RectFieldUtility.Split(value, out var left, out var right);
                    RectFieldUtility.Draw(ease, left);
                    RectFieldUtility.Draw(curve, right);
                } else {
                    RectFieldUtility.Draw(ease, value);
                }
            } finally {
                GUIHelper.PopIndentLevel();
            }
        }
    }
}