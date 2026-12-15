# Tool in the Editor

[← RiseOn.Utility](../../README.md)

## Capture Game View

Capture Game view to PNG file, at the correct resolution set for Game view in Unity Editor.

1. Open Game view.
2. Press `Alt+Shift+C`, or select *RiseOn → Utility → Capture Game View*.
3. Choose where to save (default Downloads folder).

## Find References In Scene BETTER

Find all components that are referencing an object.

1. Right-click a component's header in the Inspector, or right-click GameObject in the Hierarchy.
2. Select *Find References In Scene BETTER*.

- Find scope: prefab is open if the object belongs to that prefab, otherwise the scene is open.
- Console logs each found component with property path. Hierarchy selects and pings those GameObjects.

## Replace Component

Convert a component to another type without losing data and references.

1. Select one or more GameObjects.
2. Right-click the header component to be changed, select *Replace Component*.
3. Select the new style in the search window (the search box is pre-filled with the old style name).

Result:

- The new component is in the exact position of the old component in the list.
- Fields with the same name and type are copied.
- Reference to old component in the open scene, and in the prefab containing it, is pointed to the new component. References from scenes or other prefabs are not.
- Once `Ctrl+Z` undoes the entire operation.
- If you choose the correct old model then skip it, there is a warning.

## Replace Type

Change the value of a field `[SerializeReference]` to another type without losing data whether the two types have something in common. Selecting the type via Odin's regular menu will create a new instance and lose it clean old data.

1. Select one or more objects.
2. Right-click the field to be changed, select *Replace Type*. Available in field `[SerializeReference]` Normal , the value in `SerRef<T>`, each element of `ListSerRef<T>` or of the list has `[SerializeReference]`, including fields nested within another value. Field is *None* (all objects are selected), this item is dimmed because there is nothing to replace; choose style The first equals the field's selection box.
3. Select the new type in the [](../SearchWindow/README.md) drop-down search window, open below cells the value of the field and is as wide as it is. Name The list includes the correct checkbox types Odin provides for that field; field has [AllowGenerics](../../Runtime/AllowGenerics/README.md) has an additional generic class and applies the rules Its filter . Select *None* to delete the value.

Field or type cannot be changed by copying the field (a generic class in which another field retains its value). its type parameter, for example) attach `[HideReplaceType]` to remove this item from the menu: in field it applies for that field, in class or interface, applies to all fields declaring that type.

Result:

- The serialized field of the new type has the same name as the serialized field of the old value, and get that value, converted to ** as is **. Value `[SerializeReference]` child follows the correct instance, not recreated: change a Parallel to Stagger retains the child list.
- Another field in the same object that is sharing the old value is pointed to the new value. `[SerializeReference]` cannot be shared between two objects, so there is no reference Which is outside?
- Once `Ctrl+Z` undoes the entire operation.
- If you select the correct type, skip it, there will be a warning.
