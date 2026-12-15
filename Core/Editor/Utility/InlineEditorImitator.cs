using System;
using System.Linq;
using System.Reflection;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RiseOn.Utility.Editor {
    public class InlineEditorImitator : IDisposable {
        private static readonly PropertyInfo materialForceVisibleProperty = typeof(MaterialEditor).GetProperty(
            "forceVisible", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.FlattenHierarchy);

        private static readonly Type animationClipEditorType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AnimationClipEditor");
        private static readonly GUIContent hiddenLabel = new GUIContent(" ");

        private readonly bool isGameObjectType;
        private readonly Func<object, Object> extractUnderlyingObject;

        private UnityEditor.Editor cachedEditor;
        private UnityEditor.Editor previewEditor;
        private Object currentEditorTarget;

        private Vector2 scrollPos;
        private bool targetIsOpenForEdit;
        private bool alwaysVisible;

        public InlineEditorImitator(bool isGameObjectType, Func<object, Object> extractUnderlyingObject) {
            this.isGameObjectType = isGameObjectType;
            this.extractUnderlyingObject = extractUnderlyingObject;
        }

        public void DrawLayout(InspectorProperty property, IPropertyValueEntry valueEntry, InlineEditorAttribute attr, GUIContent label, Action<Rect, GUIContent> drawBaseFieldAction) {
            var obj = extractUnderlyingObject(valueEntry.WeakValues[0]);
            switch (attr.ObjectFieldMode) {
                case InlineEditorObjectFieldModes.Boxed:
                    alwaysVisible = false;
                    SirenixEditorGUI.BeginToolbarBox();
                    SirenixEditorGUI.BeginToolbarBoxHeader();
                    var boxedHeaderRect = EditorGUILayout.GetControlRect();
                    if (obj != null) {
                        drawBaseFieldAction(boxedHeaderRect, hiddenLabel);
                        property.State.Expanded = SirenixEditorGUI.Foldout(boxedHeaderRect, property.State.Expanded, label);
                    } else {
                        drawBaseFieldAction(boxedHeaderRect, label);
                    }
                    SirenixEditorGUI.EndToolbarBoxHeader();

                    GUIHelper.PushHierarchyMode(false);
                    try {
                        DrawEditor(this, property, valueEntry, attr, obj);
                    } finally {
                        GUIHelper.PopHierarchyMode();
                    }

                    SirenixEditorGUI.EndToolbarBox();
                    break;

                case InlineEditorObjectFieldModes.Foldout:
                    alwaysVisible = false;
                    var foldoutHeaderRect = EditorGUILayout.GetControlRect();
                    if (obj != null) {
                        drawBaseFieldAction(foldoutHeaderRect, hiddenLabel);
                        property.State.Expanded = SirenixEditorGUI.Foldout(foldoutHeaderRect, property.State.Expanded, label);
                    } else {
                        drawBaseFieldAction(foldoutHeaderRect, label);
                    }

                    GUIHelper.PushIndentLevel(EditorGUI.indentLevel + 1);
                    try {
                        DrawEditor(this, property, valueEntry, attr, obj);
                    } finally {
                        GUIHelper.PopIndentLevel();
                    }
                    break;

                case InlineEditorObjectFieldModes.Hidden:
                    alwaysVisible = true;
                    if (obj == null) drawBaseFieldAction(EditorGUILayout.GetControlRect(), label);
                    DrawEditor(this, property, valueEntry, attr, obj);
                    break;

                case InlineEditorObjectFieldModes.CompletelyHidden:
                    alwaysVisible = true;
                    DrawEditor(this, property, valueEntry, attr, obj);
                    break;

                default:
                    Debug.LogError($"Unknown {nameof(InlineEditorObjectFieldModes)}: {attr.ObjectFieldMode.ToString()}");
                    break;
            }

            static void DrawEditor(InlineEditorImitator context, InspectorProperty property, IPropertyValueEntry valueEntry, InlineEditorAttribute attr, Object targetObject) {
                if (valueEntry.ValueState is PropertyValueState.ReferencePathConflict) {
                    SirenixEditorGUI.InfoMessageBox("Reference path conflict detected.");
                    return;
                }

                if (context.alwaysVisible || SirenixEditorGUI.BeginFadeGroup(context, property.State.Expanded)) {
                    UpdateEditors(context, valueEntry, targetObject, attr);

                    if (context.cachedEditor == null) {
                        if (!context.alwaysVisible) SirenixEditorGUI.EndFadeGroup();
                        return;
                    }

                    if (attr.MaxHeight > 0f) {
                        context.scrollPos = EditorGUILayout.BeginScrollView(context.scrollPos, GUILayout.MaxHeight(attr.MaxHeight));
                    }

                    using var change = new EditorGUI.ChangeCheckScope();
                    using (new EditorGUI.MixedValueScope(false)) {
                        DoTheDrawing(context, attr);
                    }

                    if (change.changed) {
                        property.RecordForUndo();
                        valueEntry.ApplyChanges();

                        GUI.changed = true;
                        property.Tree.DelayActionUntilRepaint(() => {
                            property.RefreshSetup();
                            property.Tree.UpdateTree();
                        });
                    }

                    if (attr.MaxHeight > 0f) EditorGUILayout.EndScrollView();

                } else if (context.cachedEditor != null) {
                    context.DestroyEditors();
                }

                if (!context.alwaysVisible) SirenixEditorGUI.EndFadeGroup();

                static void DoTheDrawing(InlineEditorImitator context, InlineEditorAttribute attr) {
                    if (context.isGameObjectType && !attr.DrawPreview) {
                        SirenixEditorGUI.MessageBox("Odin does not currently have a full GameObject inspector window substitute implemented. Choose an InlineEditorMode that includes a preview.");
                        DrawGameObjectFallbackButtons(context);
                        return;
                    }

                    if (context.cachedEditor == null) return;

                    using var layout = InspectorLayoutScope.Capture();
                    var skin = GUI.skin;
                    var color = GUI.color;
                    var contentColor = GUI.contentColor;
                    var backgroundColor = GUI.backgroundColor;
                    var enabled = GUI.enabled;
                    var fieldWidth = EditorGUIUtility.fieldWidth;
                    var wideMode = EditorGUIUtility.wideMode;
                    GUI.enabled = enabled && context.targetIsOpenForEdit;

                    try {
                        bool drawHeader = attr.DrawHeader;
                        bool drawGui = !context.isGameObjectType && attr.DrawGUI;
                        bool drawPreview = attr.DrawPreview || (context.isGameObjectType && attr.DrawGUI);

                        PreviewAlignment alignment = attr.PreviewAlignment;
                        bool isHorizontal = drawPreview && (alignment is PreviewAlignment.Left || alignment is PreviewAlignment.Right);
                        bool isVertical = drawPreview && (alignment is PreviewAlignment.Top || alignment is PreviewAlignment.Bottom);

                        if (!drawGui && isHorizontal) {
                            isHorizontal = false;
                            isVertical = true;
                            alignment = alignment is PreviewAlignment.Left ? PreviewAlignment.Top : PreviewAlignment.Bottom;
                        }

                        if (isHorizontal) {
                            GUILayout.BeginHorizontal();
                            if (alignment is PreviewAlignment.Left) {
                                GUILayout.BeginVertical();
                                DrawPreview(context, attr, alignment);
                                GUILayout.EndVertical();
                            }
                            GUILayout.BeginVertical();
                        }
                        else if (isVertical && alignment is PreviewAlignment.Top) {
                            DrawPreview(context, attr, alignment);
                        }

                        DrawHeaderLogic(context, drawHeader);
                        if (drawGui) DrawGuiLogic(context, drawHeader);

                        if (isHorizontal) {
                            GUILayout.EndVertical();
                            if (alignment is PreviewAlignment.Right) {
                                GUILayout.BeginVertical();
                                DrawPreview(context, attr, alignment);
                                GUILayout.EndVertical();
                            }
                            GUILayout.EndHorizontal();
                        }
                        else if (isVertical && alignment is PreviewAlignment.Bottom) {
                            DrawPreview(context, attr, alignment);
                        }
                    }
                    catch (Exception ex) when (ex.IsExitGUIException()) { throw ex.AsExitGUIException(); }
                    catch (Exception ex) { Debug.LogException(ex); }
                    finally {
                        GUI.skin = skin;
                        GUI.color = color;
                        GUI.contentColor = contentColor;
                        GUI.backgroundColor = backgroundColor;
                        GUI.enabled = enabled;
                        EditorGUIUtility.fieldWidth = fieldWidth;
                        EditorGUIUtility.wideMode = wideMode;
                    }

                    static void DrawGameObjectFallbackButtons(InlineEditorImitator context) {
                        GUILayout.BeginHorizontal();
                        GUIHelper.PushGUIEnabled(context.currentEditorTarget != null);

                        if (GUILayout.Button(context.currentEditorTarget != null ? $"Open Inspector window for {context.currentEditorTarget.name}" : "Open Inspector window (null)")) {
                            GUIHelper.OpenInspectorWindow(context.currentEditorTarget);
                            GUIHelper.ExitGUI(true);
                        }
                        if (GUILayout.Button(context.currentEditorTarget != null ? $"Select {context.currentEditorTarget.name}" : "Select GO (null)")) {
                            Selection.activeObject = context.currentEditorTarget;
                            GUIHelper.ExitGUI(true);
                        }

                        GUIHelper.PopGUIEnabled();
                        GUILayout.EndHorizontal();
                    }

                    static void DrawHeaderLogic(InlineEditorImitator context, bool drawHeader) {
                        if (drawHeader) {
                            var rawType = Event.current.rawType;
                            EditorGUILayout.BeginFadeGroup(0.9999f);
                            Event.current.type = rawType;
                            GUILayout.Space(0f);
                            context.cachedEditor.DrawHeader();
                            GUILayout.Space(1f);
                            EditorGUILayout.EndFadeGroup();
                        } else {
                            GUIHelper.BeginDrawToNothing();
                            context.cachedEditor.DrawHeader();
                            GUIHelper.EndDrawToNothing();
                        }
                    }

                    static void DrawGuiLogic(InlineEditorImitator context, bool drawHeader) {
                        var config = GlobalConfig<GeneralDrawerConfig>.Instance;
                        bool prevShowScript = config.ShowMonoScriptInEditor;
                        try {
                            config.ShowMonoScriptInEditor = false;
                            using var vertical = new EditorGUILayout.VerticalScope();
                            var target = drawHeader ? null : context.cachedEditor.target;
                            bool inspectorExpanded = target != null && InternalEditorUtility.GetIsInspectorExpanded(target);
                            try {
                                if (target != null) InternalEditorUtility.SetIsInspectorExpanded(target, true);
                                context.cachedEditor.OnInspectorGUI();
                            } finally {
                                if (target != null) InternalEditorUtility.SetIsInspectorExpanded(target, inspectorExpanded);
                            }
                        } finally {
                            config.ShowMonoScriptInEditor = prevShowScript;
                        }
                    }

                    static void DrawPreview(InlineEditorImitator context, InlineEditorAttribute attr, PreviewAlignment alignment) {
                        bool isHorizontal = alignment is PreviewAlignment.Left || alignment is PreviewAlignment.Right;

                        if (!attr.DrawPreview && !(context.isGameObjectType && attr.DrawGUI)) return;
                        if (!context.previewEditor.HasPreviewGUI() && !(context.previewEditor.target is GameObject)) return;

                        bool isAnimationClip = context.currentEditorTarget is AnimationClip;
                        float size = isHorizontal ? attr.PreviewWidth : attr.PreviewHeight;

                        if (isAnimationClip) size = isHorizontal ? Mathf.Max(size, 200f) : Mathf.Max(size, 90f);
                        else if (size <= 0f) size = 100f;

                        GUILayoutOption[] options = isHorizontal
                            ? new[] { GUILayout.Width(size), GUILayout.ExpandHeight(true) }
                            : new[] { GUILayout.Height(size), GUILayout.ExpandWidth(true) };

                        Rect previewRect = EditorGUILayout.GetControlRect(false, size, options);

                        bool enabledState = GUI.enabled;
                        GUI.enabled = true;

                        if (isAnimationClip && context.previewEditor.GetType() == animationClipEditorType) {
                            DrawAnimationClipEditorPreview(context, previewRect, attr);
                        } else {
                            context.previewEditor.DrawPreview(previewRect);
                        }

                        GUI.enabled = enabledState;

                        static void DrawAnimationClipEditorPreview(InlineEditorImitator context, Rect rect, InlineEditorAttribute attr) {
                            if (!attr.DrawGUI) {
                                GUIHelper.BeginDrawToNothing();
                                context.previewEditor.OnInspectorGUI();
                                GUIHelper.EndDrawToNothing();
                            }

                            var evt = Event.current;
                            if ((evt.type is EventType.ScrollWheel || evt.type is EventType.DragPerform) && !evt.IsMouseOver(rect)) {
                                GUI.enabled = false;
                            }

                            context.previewEditor.DrawPreview(rect);
                        }
                    }
                }

                static void UpdateEditors(InlineEditorImitator context, IPropertyValueEntry valueEntry, Object targetObject, InlineEditorAttribute attr) {
                    context.targetIsOpenForEdit = true;

                    if (targetObject == null) {
                        if (context.cachedEditor != null) context.DestroyEditors();
                        return;
                    }

                    if (HasConflict(context, valueEntry)) {
                        context.DestroyEditors();
                        SirenixEditorGUI.InfoMessageBox("Cannot perform multi-editing on objects of different types.");
                        return;
                    }

                    var targets = valueEntry.WeakValues.Cast<object>().Select(context.extractUnderlyingObject).Where(x => x != null).ToArray();
                    if (context.cachedEditor == null || !context.cachedEditor.targets.SequenceEqual(targets)) {
                        context.DestroyEditors();

                        if (targets.Length == 0) return;

                        context.currentEditorTarget = targetObject;
                        context.cachedEditor = UnityEditor.Editor.CreateEditor(targets);

                        var comp = targetObject as Component;
                        context.previewEditor = comp != null ? UnityEditor.Editor.CreateEditor(targets.Cast<Component>().Select(component => (Object)component.gameObject).ToArray()) : context.cachedEditor;

                        if (context.cachedEditor is MaterialEditor matEditor && materialForceVisibleProperty != null) {
                            materialForceVisibleProperty.SetValue(matEditor, true, null);
                        }
                    }

                    if (attr.DisableGUIForVCSLockedAssets && AssetDatabase.Contains(targetObject)) {
                        context.targetIsOpenForEdit = AssetDatabase.IsOpenForEdit(targetObject);
                    }

                    static bool HasConflict(InlineEditorImitator context, IPropertyValueEntry valueEntry) {
                        if (valueEntry.ValueState is not PropertyValueState.ReferenceValueConflict) return false;

                        var underlyingObjects = valueEntry.WeakValues
                            .Cast<object>()
                            .Select(context.extractUnderlyingObject)
                            .Where(x => x != null)
                            .ToArray();

                        if (underlyingObjects.Length == 0) return false;

                        Type expectedType = underlyingObjects[0].GetType();
                        return !underlyingObjects.All(v => v.GetType() == expectedType);
                    }
                }
            }
        }

        private void DestroyEditors() {
            targetIsOpenForEdit = true;
            if (previewEditor != null && previewEditor != cachedEditor) {
                try { Object.DestroyImmediate(previewEditor); } catch { }
            }
            if (cachedEditor != null) {
                try { Object.DestroyImmediate(cachedEditor); } catch { }
            }
            previewEditor = null;
            cachedEditor = null;
            currentEditorTarget = null;
        }

        public void Dispose() {
            DestroyEditors();
        }
    }
}