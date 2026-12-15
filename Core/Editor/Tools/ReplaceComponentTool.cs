using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Utility.Editor.SearchWindow;
using Sirenix.OdinInspector.Editor;
using UnityEngine;
using UnityEditor;
using Object = UnityEngine.Object;

namespace RiseOn.Utility.Editor {
    internal static class ReplaceComponentTool {
        private static bool isHandlingCommand;
        private static int totalCommandAmount;

        private static readonly List<Component> handlingComponents = new();

        private static readonly HashSet<string> ignoredProperties = new() {
            "m_Script"
          , "m_GameObject"
          , "m_ObjectHideFlags"
          , "m_CorrespondingSourceObject"
          , "m_PrefabInstance"
          , "m_PrefabAsset"
        };

        /// <summary>
        /// Caution: References to the old component are only replaced within the currently active scene.
        /// </summary>
        [MenuItem("CONTEXT/Component/Replace Component")]
        private static void ReplaceComponent(MenuCommand command) {
            if (!isHandlingCommand) {
                isHandlingCommand  = true;
                totalCommandAmount = Selection.gameObjects.Length;
            }

            handlingComponents.Add(command.context as Component);

            if (handlingComponents.Count < totalCommandAmount) return;

            var storedHandlingComponents = new List<Component>(handlingComponents);
            ComponentSearchWindow.Open(
                new(EditorWindow.focusedWindow?.position.center ?? new Vector2(Screen.width, Screen.height) / 2, default)
              , newCpnType => ReplaceComponent(storedHandlingComponents, newCpnType)
              , searchText: handlingComponents[0].GetType().Name);

            isHandlingCommand = false;
            handlingComponents.Clear();

            static void ReplaceComponent(List<Component> components, Type newCpnType) {
                if (components[0].GetType() == newCpnType) {
                    Debug.LogWarning($"RiseOn {nameof(ReplaceComponentTool)}: You are replacing {newCpnType.Name} with the same type (Action skipped)!");
                    return;
                }

                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName("Replace Component");
                var undoGroup = Undo.GetCurrentGroup();

                var refHolders = Object.FindObjectsByType<Component>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToHashSet();
                foreach (var oldCpn in components) {
                    if (!oldCpn.TryGetRootPrefab(out var rootPrefab)) continue;
                    refHolders.UnionWith(rootPrefab.GetComponentsInChildren<Component>(includeInactive: true));
                }

                var refLocs     = new List<(Component holder, string path)>();
                var selfRefLocs = new List<string>();
                foreach (var oldCpn in components) {
                    // Scan all refs
                    refLocs.Clear();
                    selfRefLocs.Clear();
                    foreach (var holder in refHolders) {
                        if (holder == null) continue;
                        using var so   = new SerializedObject(holder);
                        var       prop = so.GetIterator();
                        while (prop.Next(true)) {
                            if (prop.propertyType is not SerializedPropertyType.ObjectReference) continue;
                            if (prop.objectReferenceValue != oldCpn) continue;
                            if (holder == oldCpn) selfRefLocs.Add(prop.propertyPath);
                            else refLocs.Add((holder, prop.propertyPath));
                        }
                    }

                    var tmpGO = new GameObject { hideFlags = HideFlags.HideAndDontSave };
                    try {
                        var tmpCpn = tmpGO.AddComponent(newCpnType);
                        if (tmpCpn == null) throw new InvalidOperationException($"Cannot create {newCpnType.FullName}.");
                        using var tmpSO = new SerializedObject(tmpCpn);
                        using var oldSO = new SerializedObject(oldCpn);
                        CopySerializedObject(oldSO, tmpSO);
                        tmpSO.ApplyModifiedPropertiesWithoutUndo();

                        // Validate destination fields before destroying anything.
                        using (var tree = PropertyTree.Create(tmpCpn)) {
                            tree.UpdateTree();
                            selfRefLocs.RemoveAll(path => tmpSO.FindProperty(path) is not { propertyType: SerializedPropertyType.ObjectReference }
                                || tree.GetPropertyAtUnityPath(path)?.Info.TypeOfValue.IsAssignableFrom(newCpnType) != true);
                        }

                        var go = oldCpn.gameObject;
                        var oldIndex = Array.IndexOf(go.GetComponents<Component>(), oldCpn);
                        Undo.DestroyObjectImmediate(oldCpn);
                        if (oldCpn != null) throw new InvalidOperationException("The old component could not be removed.");
                        var newCpn = Undo.AddComponent(go, newCpnType);
                        if (newCpn == null) throw new InvalidOperationException($"Cannot add {newCpnType.FullName} to {go.name}.");
                        refHolders.Remove(oldCpn);
                        refHolders.Add(newCpn);
                        for (var i = go.GetComponents<Component>().Length - 1; i > oldIndex; --i) {
                            if (!UnityEditorInternal.ComponentUtility.MoveComponentUp(newCpn)) break;
                        }

                        using var newSO = new SerializedObject(newCpn);
                        CopySerializedObject(tmpSO, newSO);
                        foreach (var path in selfRefLocs) newSO.FindProperty(path).objectReferenceValue = newCpn;
                        newSO.ApplyModifiedProperties();
                        foreach (var (holder, path) in refLocs) {
                            if (holder == null) continue;
                            using var tree = PropertyTree.Create(holder);
                            tree.UpdateTree();
                            if (tree.GetPropertyAtUnityPath(path)?.Info.TypeOfValue.IsAssignableFrom(newCpnType) != true) continue;
                            using var so = new SerializedObject(holder);
                            if (so.FindProperty(path) is not { propertyType: SerializedPropertyType.ObjectReference } prop) continue;
                            prop.objectReferenceValue = newCpn;
                            so.ApplyModifiedProperties();
                        }
                        go.MarkDirty();
                    } catch {
                        Undo.RevertAllDownToGroup(undoGroup);
                        throw;
                    } finally {
                        Object.DestroyImmediate(tmpGO);
                    }
                }

                Undo.CollapseUndoOperations(undoGroup);

                static void CopySerializedObject(SerializedObject source, SerializedObject target) {
                    var srcProp = source.GetIterator();

                    if (!srcProp.Next(true)) return;

                    do {
                        if (ignoredProperties.Contains(srcProp.name)) continue;

                        if (target.FindProperty(srcProp.name) is not { } targetProp) continue;

                        if (targetProp.propertyType != srcProp.propertyType) continue;

                        target.CopyFromSerializedProperty(srcProp);
                    } while (srcProp.Next(false));
                }
            }
        }

    }
}