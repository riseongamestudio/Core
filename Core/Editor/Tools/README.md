# Tools in Editor

[← RiseOn.Core](../../README.md)

## Capture Game View

Capture Game view to PNG file, at the correct resolution set for Game view in Unity Editor.

1. Open Game view.
2. Press `Alt+Shift+C` , or select *RiseOn → Utils → Capture Game View*.
3. Choose where to save (default Downloads folder).

## Find References In Scene BETTER

Find all components that are referencing an object.

1. Right-click a component's header in the Inspector, or right-click GameObject
   in Hierarchy.
2. Select *Find References In Scene BETTER*.

- Search scope: prefab is open if the object belongs to that prefab, otherwise
  scene is open.
- Console logs each found component with property path. Hierarchy selects and
  ping those GameObjects.

## Replace Component

Convert a component to another type without losing data and references.

1. Select one or more GameObjects.
2. Right-click the header component that needs to be changed, select *Replace Component*.
3. Select the new style in the search window (the search box is filled with the old style name).

Results:

- The new component is in the correct position of the old component in the list.
- Fields with the same name and type are copied.
- Refers to the old component in the open scene, and in the prefab containing it,
  is pointed to the new component. References from scenes or other prefabs are not.
- Once `Ctrl+Z` undoes the entire operation.
- If you choose the correct old style then skip it, there is a warning.

## Replace Type

Convert the value of a field `[SerializeReference]` to another type without losing data
whether the two types have anything in common? Selecting the type via Odin's regular menu will create a new instance and lose it
clean old data.

1. Select one or more objects.
2. Right-click the field to be changed, select *Replace Type*. Available in field `[SerializeReference]` 
   Normally, the value in `SerRef<T>` , each element of `ListSerRef<T>` or of the list has
    `[SerializeReference]` , including fields nested within another value. Field is
   *None* (every object is selected), this item is dimmed because there is nothing to replace; choose style
   First with the field's check box.
3. Select the new style in the [search window](../SearchWindow/README.md) drop-down, open right below
   field's value cell and its width. Name
   The list includes the exact checkbox types Odin provides for that field; field has
   [AllowGenerics](../../Runtime/AllowGenerics/README.md) has a generic class and applies the rules
   its filter. Select *None* to delete the value.

A field or type cannot be changed by copying the field (a generic class that another field holds the value of
its type parameter, for example) attach `[HideReplaceType]` to remove this item from the menu: in field it applies
for that field, in the class or interface, it applies to all fields declaring that type.

Results:

- The serialized field of the new type has the same name as the serialized field of the old value,
  and get that value, converted to **as is**. Value
   The child `[SerializeReference]` follows the correct instance and is not recreated: change to a Parallel
  to Stagger still retains the child list.
- Other fields in the same object that are sharing the old value are pointed to the new value.
   `[SerializeReference]` cannot be shared between two objects, so there is no reference
  Which one is outside?
- Once `Ctrl+Z` undoes the entire operation.
- If you choose the correct type, you can skip it, there will be a warning.
