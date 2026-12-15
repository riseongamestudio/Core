using UnityEditor;
using UnityEditor.UI;

namespace RiseOn.Utility.UI.Editor {
    /// <summary>
    /// Shows only the raycast settings of a RaycastBlocker.<br/>
    /// Color and material are hidden, since the blocker draws nothing.
    /// </summary>
    [CustomEditor(typeof(RaycastBlocker)), CanEditMultipleObjects]
    internal class RaycastBlockerEditor : GraphicEditor {
        public override void OnInspectorGUI() {
            serializedObject.Update();
            RaycastControlsGUI();
            serializedObject.ApplyModifiedProperties();
        }
    }
}