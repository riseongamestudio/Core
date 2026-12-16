using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RiseOn.Core.Editor.SearchWindow;
using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector.Editor.Drawers;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RiseOn.Core.Editor {
    internal sealed class EnumLabelAttributeDrawer : OdinAttributeDrawer<EnumLabelAttribute> {
        private const string ClearEnumTypeUndoName   = "Clear Enum Type";
        private const string ChangeEnumTypeUndoName  = "Change Enum Type";
        private const string ContextKeyPrefix        = "RiseOn.Core.EnumLabel";
        private const string ElementLabelsContextKey = "RiseOn.Core.EnumLabel.ElementLabels";
        private const string EnumTypeLabel           = "Enum Type";
        private const string MixedValueLabel         = "Mixed";
        private const string NoneLabel               = "None";
        private const string ResetEnumTypeUndoName   = "Reset Enum Type";
        private const string ResetLabel              = "Reset";

        private const float ContextHighlightOffset = 4f;
        private const float ContextHighlightWidth  = 3f;

        private readonly List<LocalPersistentContext<string>> enumTypeNameContexts = new();
        private readonly List<EnumLabelUndoState> enumTypeUndoStates = new();
        private Type[] enumTypes = Type.EmptyTypes;

        protected override bool CanDrawAttributeProperty(InspectorProperty property) {
            var type = property.Info.TypeOfValue;
            return IsOneDimensionalArray(type) || IsArrayElement(property);
        }

        protected override void Initialize() {
            if (IsArrayElement(Property)) return;

            InitializeEnumTypes(this);

            var defaultEnumTypeName = Attribute.DefaultType?.AssemblyQualifiedName ?? string.Empty;

            foreach (var weakTarget in Property.Tree.WeakTargets) {
                if (weakTarget is not Object target) continue;

                var contextKey = GetContextKey(this, target);
                var context = PersistentContext.GetLocal(contextKey, defaultEnumTypeName);

                enumTypeNameContexts.Add(context);
                enumTypeUndoStates.Add(EnumLabelUndoStateRegistry.GetOrCreate(
                    contextKey
                  , target
                  , context.Value));
            }

            if (enumTypeNameContexts.Count is 0) {
                var context = this.GetPersistentValue(ContextKeyPrefix, defaultEnumTypeName);
                var undoStateKey = GetFallbackUndoStateKey(this);

                enumTypeNameContexts.Add(context);
                enumTypeUndoStates.Add(EnumLabelUndoStateRegistry.GetOrCreateFallback(
                    undoStateKey
                  , context.Value));
            }

            static void InitializeEnumTypes(EnumLabelAttributeDrawer context) {
                var enumAssemblies = new HashSet<Assembly>();

                if (context.Attribute.DefaultType != null) {
                    enumAssemblies.Add(context.Attribute.DefaultType.Assembly);
                }

                foreach (var weakTarget in context.Property.Tree.WeakTargets) {
                    if (weakTarget == null) continue;

                    enumAssemblies.Add(weakTarget.GetType().Assembly);
                }

                context.enumTypes = enumAssemblies
                    .SelectMany(GetTypesSafely)
                    .Where(type => type.IsEnum)
                    .OrderBy(type => type.FullName)
                    .ToArray();

                static IEnumerable<Type> GetTypesSafely(Assembly assembly) {
                    try {
                        return assembly.GetTypes();
                    } catch (ReflectionTypeLoadException exception) {
                        return exception.Types.Where(type => type != null);
                    } catch {
                        return Type.EmptyTypes;
                    }
                }
            }

            static string GetContextKey(EnumLabelAttributeDrawer context, Object target) {
                var globalObjectId = GlobalObjectId.GetGlobalObjectIdSlow(target);
                var targetKey = globalObjectId.targetObjectId is 0
#if UNITY_6000_7_OR_NEWER
                    ? target.GetEntityId().ToString()
#else
                    ? target.GetInstanceID().ToString()
#endif
                    : globalObjectId.ToString();

                return $"{ContextKeyPrefix}|{targetKey}|{context.Property.UnityPropertyPath}";
            }

            static string GetFallbackUndoStateKey(EnumLabelAttributeDrawer context) {
                var weakTargetTypeName = context.Property.Tree.WeakTargets
                    .FirstOrDefault(target => target != null)
                    ?.GetType()
                    .AssemblyQualifiedName;

                return $"{ContextKeyPrefix}|{weakTargetTypeName}|{context.Property.UnityPropertyPath}";
            }
        }

        protected override void DrawPropertyLayout(GUIContent label) {
            if (IsArrayElement(Property)) {
                DrawArrayElement(this);
                return;
            }

            var enumType = GetSelectedEnumType(this, out var hasMixedValue);

            DrawEnumTypeField(this, enumType, hasMixedValue);

            enumType = GetSelectedEnumType(this, out hasMixedValue);
            UpdateElementLabels(this, enumType, hasMixedValue);

            DrawValidation(this, enumType, hasMixedValue);

            GUILayout.BeginVertical();
            CallNextDrawer(label);
            GUILayout.EndVertical();

            var collectionPosition = GUILayoutUtility.GetLastRect();
            PropertyContextMenuDrawer.AddRightClickArea(Property, collectionPosition);

            static Type GetSelectedEnumType(EnumLabelAttributeDrawer context, out bool hasMixedValue) {
                SyncPersistentContextsFromUndoStates(context);

                hasMixedValue = false;
                if (context.enumTypeUndoStates.Count is 0) return null;

                var enumTypeName = context.enumTypeUndoStates[0].EnumTypeName;
                for (var i = 1; i < context.enumTypeUndoStates.Count; ++i) {
                    if (string.Equals(
                        context.enumTypeUndoStates[i].EnumTypeName
                      , enumTypeName
                      , StringComparison.Ordinal)) continue;

                    hasMixedValue = true;
                    return null;
                }

                return ResolveEnumType(enumTypeName);

                static void SyncPersistentContextsFromUndoStates(EnumLabelAttributeDrawer context) {
                    for (var i = 0; i < context.enumTypeNameContexts.Count; ++i) {
                        var enumTypeName = context.enumTypeUndoStates[i].EnumTypeName;
                        if (string.Equals(
                            context.enumTypeNameContexts[i].Value
                          , enumTypeName
                          , StringComparison.Ordinal)) continue;

                        context.enumTypeNameContexts[i].Value = enumTypeName;
                    }
                }

                static Type ResolveEnumType(string assemblyQualifiedName) {
                    if (string.IsNullOrEmpty(assemblyQualifiedName)) return null;

                    var type = Type.GetType(assemblyQualifiedName);
                    return type is { IsEnum: true } ? type : null;
                }
            }

            static void DrawEnumTypeField(EnumLabelAttributeDrawer context, Type enumType, bool hasMixedValue) {
                using var mixed = new EditorGUI.MixedValueScope(hasMixedValue);

                var buttonLabel = hasMixedValue
                    ? MixedValueLabel
                    : enumType?.FullName ?? NoneLabel;

                var position = EditorGUILayout.GetControlRect();
                var buttonPosition = EditorGUI.PrefixLabel(
                    position
                  , new GUIContent(EnumTypeLabel));

                DrawEnumTypeContextMenu(context, position, enumType, hasMixedValue);

                if (GUI.Button(buttonPosition, buttonLabel, EditorStyles.popup)) {
                    ChoiceSearchWindow.Open(buttonPosition, "", context.enumTypes.Select(type => new SearchChoice<Type>(type.FullName, type)), (Type picked) => SetSelectedEnumType(context, picked), selected: enumType);
                }

                static void DrawEnumTypeContextMenu(EnumLabelAttributeDrawer context, Rect position
                  , Type enumType
                  , bool hasMixedValue) {
                    var currentEvent = Event.current;
                    var controlId    = GUIUtility.GetControlID(FocusType.Passive);

                    if (currentEvent.type is EventType.MouseDown
                     && currentEvent.button is 1
                     && position.Contains(currentEvent.mousePosition)) {
                        GUIUtility.hotControl = controlId;

                        currentEvent.Use();
                        RepaintUtility.Request();
                        return;
                    }

                    if (currentEvent.type is EventType.Repaint
                     && GUIUtility.hotControl == controlId) {
                        DrawContextHighlight(position);
                    }

                    if (currentEvent.type is not EventType.MouseUp
                     || GUIUtility.hotControl != controlId) return;

                    var shouldOpenMenu = currentEvent.button is 1
                                      && position.Contains(currentEvent.mousePosition);

                    currentEvent.Use();

                    if (shouldOpenMenu) {
                        ShowEnumTypeContextMenu(context, enumType, hasMixedValue);
                        return;
                    }

                    GUIUtility.hotControl = 0;

                    static void DrawContextHighlight(Rect position) {
                        position.x    -= ContextHighlightOffset;
                        position.width = ContextHighlightWidth;

                        SirenixEditorGUI.DrawSolidRect(
                            position
                          , SirenixGUIStyles.HighlightedTextColor
                          , true);
                    }

                    static void ShowEnumTypeContextMenu(EnumLabelAttributeDrawer context, Type enumType, bool hasMixedValue) {
                        var menu = new GenericMenu();

                        var canClear = hasMixedValue || enumType != null;

                        if (canClear) {
                            menu.AddItem(
                                new GUIContent(NoneLabel)
                              , false
                              , () => ClearSelectedEnumType(context));
                        } else {
                            menu.AddDisabledItem(new GUIContent(NoneLabel), true);
                        }

                        if (context.Attribute.DefaultType != null) {
                            var isDefaultType = !hasMixedValue
                                             && ReferenceEquals(enumType, context.Attribute.DefaultType);

                            if (isDefaultType) {
                                menu.AddDisabledItem(new GUIContent(ResetLabel));
                            } else {
                                menu.AddItem(
                                    new GUIContent(ResetLabel)
                                  , false
                                  , () => ResetSelectedEnumType(context));
                            }
                        }

                        menu.ShowAsContext();

                        static void ClearSelectedEnumType(EnumLabelAttributeDrawer context) {
                            if (SetSelectedEnumTypeName(context, string.Empty, ClearEnumTypeUndoName)) {
                                RepaintUtility.Request();
                            }
                        }

                        static void ResetSelectedEnumType(EnumLabelAttributeDrawer context) {
                            var defaultEnumTypeName = context.Attribute.DefaultType?.AssemblyQualifiedName;
                            if (defaultEnumTypeName == null) return;

                            if (SetSelectedEnumTypeName(context, defaultEnumTypeName, ResetEnumTypeUndoName)) {
                                RepaintUtility.Request();
                            }
                        }
                    }
                }

                static void SetSelectedEnumType(EnumLabelAttributeDrawer context, Type selectedType) {
                    if (selectedType == null) return;

                    var selectedTypeName = selectedType.AssemblyQualifiedName;
                    if (SetSelectedEnumTypeName(context, selectedTypeName, ChangeEnumTypeUndoName)) {
                        RepaintUtility.Request();
                    }
                }
            }

            static void UpdateElementLabels(EnumLabelAttributeDrawer context, Type enumType, bool hasMixedValue) {
                var enumNames = hasMixedValue || enumType == null
                    ? Array.Empty<string>()
                    : Enum.GetNames(enumType);

                context.Property.Context
                    .GetGlobal(ElementLabelsContextKey, Array.Empty<string>())
                    .Value = enumNames;
            }

            static void DrawArrayElement(EnumLabelAttributeDrawer context) {
                var enumNames = context.Property.Parent.Context
                    .GetGlobal(ElementLabelsContextKey, Array.Empty<string>())
                    .Value;

                var label = context.Property.Index is >= 0 && context.Property.Index < enumNames.Length
                    ? new GUIContent(enumNames[context.Property.Index])
                    : null;

                context.CallNextDrawer(label);
            }

            static void DrawValidation(EnumLabelAttributeDrawer context, Type enumType, bool hasMixedValue) {
                if (hasMixedValue || enumType == null) return;

                var enumNames = Enum.GetNames(enumType);
                if (context.Property.Children.Count != enumNames.Length) {
                    HelpBoxUtility.Draw($"Array size ({context.Property.Children.Count}) does not match {enumType.Name} value count ({enumNames.Length}).", MessageType.Warning);
                }

                if (!HasSequentialValues(enumType)) {
                    HelpBoxUtility.Draw($"{enumType.Name} values must start at 0 and be sequential to match array indexes.", MessageType.Warning);
                }

                static bool HasSequentialValues(Type enumType) {
                    var values = Enum.GetValues(enumType);

                    for (var i = 0; i < values.Length; ++i) {
                        if (Convert.ToDecimal(values.GetValue(i)) != i) return false;
                    }

                    return true;
                }
            }

            static bool SetSelectedEnumTypeName(EnumLabelAttributeDrawer owner, string enumTypeName, string undoName) {
                return SetEnumTypeName(
            owner,                 Enumerable.Range(0, owner.enumTypeNameContexts.Count)
                  , enumTypeName
                  , undoName);

                static bool SetEnumTypeName(EnumLabelAttributeDrawer context, IEnumerable<int> indices
                  , string enumTypeName
                  , string undoName) {
                    var changedIndices = indices
                        .Where(index =>
                            !string.Equals(
                                context.enumTypeUndoStates[index].EnumTypeName
                              , enumTypeName
                              , StringComparison.Ordinal)
                            || !string.Equals(
                                context.enumTypeNameContexts[index].Value
                              , enumTypeName
                              , StringComparison.Ordinal))
                        .ToArray();

                    if (changedIndices.Length is 0) return false;

                    var changedUndoStates = changedIndices
                        .Select(index => context.enumTypeUndoStates[index])
                        .Where(state => !string.Equals(
                            state.EnumTypeName
                          , enumTypeName
                          , StringComparison.Ordinal))
                        .Distinct()
                        .ToArray();

                    if (changedUndoStates.Length is not 0) {
                        Undo.RecordObjects(changedUndoStates, undoName);
                    }

                    foreach (var index in changedIndices) {
                        var undoState = context.enumTypeUndoStates[index];

                        undoState.EnumTypeName = enumTypeName;
                        context.enumTypeNameContexts[index].Value = enumTypeName;
                        EditorUtility.SetDirty(undoState);
                    }

                    return true;
                }
            }
        }

        private static bool IsArrayElement(InspectorProperty property) {
            var parent = property.Parent;
            return parent != null
                && IsOneDimensionalArray(parent.Info.TypeOfValue)
                && parent.GetAttribute<EnumLabelAttribute>() != null;
        }

        private static bool IsOneDimensionalArray(Type type) {
            return type.IsArray && type.GetArrayRank() is 1;
        }

    }
}