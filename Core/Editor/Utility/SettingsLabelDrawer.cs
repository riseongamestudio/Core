using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.Editor {
    // Run after label attributes and before terminal drawers, including ValueDropdown (2003).
    [DrawerPriority(0, 0, 2004)]
    internal sealed class SettingsLabelDrawer : OdinDrawer {
        protected override void DrawPropertyLayout(GUIContent label) {
            var width = EditorGUIUtility.labelWidth - EditorGUI.indentLevel * Section.Indent - Section.LabelGap;
            CallNextDrawer(SettingsLabels.Applies(Property.Tree) ? SettingsLabels.Fit(label, width) : label);
        }
    }
}