#if UNITY_EDITOR

using System.Collections.Generic;
using Sirenix.OdinInspector;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RiseOn.Core.Renderer {
    public partial class RendererExt<TRenderer> where TRenderer : UnityEngine.Renderer {
        private UnityEditor.Editor rdrEditor;
        private TRenderer blockedRenderer;
        private HideFlags addedTransformFlags;
        private HideFlags addedRendererFlags;

        private void RestoreRdrFlags() {
            if (blockedRenderer != null) {
                blockedRenderer.transform.hideFlags &= ~addedTransformFlags;
                blockedRenderer.hideFlags &= ~addedRendererFlags;
            }
            blockedRenderer = null;
            addedTransformFlags = addedRendererFlags = HideFlags.None;
        }
        private Object[] rdrTargets = new Object[1];

        private static readonly List<RendererExt<TRenderer>> validTargets = new(1);
        private static readonly List<RendererExt<TRenderer>> invalidTargets = new(1);
        private static readonly List<RendererExt<TRenderer>> indirectTargets = new(1);

        [OnInspectorGUI, PropertyOrder(-1)]
        private void DrawRendererProps(InspectorProperty property) {
            var targets  = property.Tree.WeakTargets;
            var isSingle = targets.Count == 1;

            validTargets.Clear();
            invalidTargets.Clear();
            indirectTargets.Clear();
            foreach (var target in targets) {
                var castedTarget = (RendererExt<TRenderer>)target;
                if (castedTarget.Rdr != null) {
                    validTargets.Add(castedTarget);
                    if (castedTarget.Rdr.transform.parent != castedTarget.transform) indirectTargets.Add(castedTarget);
                } else invalidTargets.Add(castedTarget);
            }

            if (invalidTargets.Count > 0) {
                var message = isSingle ? $"No {nameof(UnityEngine.Renderer)} is set." : $"{invalidTargets.Count} objects have no {nameof(UnityEngine.Renderer)}.";
                if (HelpBoxUtility.Draw(message, MessageType.Error, new GUIContent(isSingle ? "Create" : $"Create {invalidTargets.Count}"))) {
                    foreach (var invalidTarget in invalidTargets) invalidTarget.CreateRenderer();
                }
            }

            if (indirectTargets.Count > 0) {
                var message = isSingle
                    ? $"The {nameof(UnityEngine.Renderer)} is not a direct child of this object, which it needs to be to work."
                    : $"{indirectTargets.Count} {nameof(UnityEngine.Renderer)}s are not direct children of their objects, which they need to be to work.";
                if (HelpBoxUtility.Draw(message, MessageType.Warning, new GUIContent(isSingle ? "Make it a child" : $"Fix {indirectTargets.Count}"))) {
                    foreach (var indirectTarget in indirectTargets) indirectTarget.SetParentRdrThenUpdate(resetScale: false);
                }
            }

            if (validTargets.Count > 0) {
                if (validTargets.Count != rdrTargets.Length) {
                    rdrTargets = new Object[validTargets.Count];
                }

                for (int i = 0; i < validTargets.Count; ++i) {
                    rdrTargets[i] = validTargets[i].Rdr;
                }

                UnityEditor.Editor.CreateCachedEditor(rdrTargets, null, ref rdrEditor);
                rdrEditor.serializedObject.Update();

                EditorGUILayout.BeginVertical();
                rdrEditor.DrawHeader();
                EditorGUILayout.EndVertical();

                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(rdrEditor.serializedObject.FindProperty("m_Enabled"), new GUIContent("Enabled"));
                if (EditorGUI.EndChangeCheck()) {
                    rdrEditor.serializedObject.ApplyModifiedProperties();
                    rdrEditor.serializedObject.Update();
                }

                EditorGUI.BeginChangeCheck();
                rdrEditor.OnInspectorGUI();
                if (EditorGUI.EndChangeCheck()) {
                    rdrEditor.serializedObject.ApplyModifiedProperties();
                    UpdateRdrPosFromPivot();
                }
            }
        }
    }
}

#endif