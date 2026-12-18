#AllowGenerics

[← RiseOn.Core](../../README.md)

Odin's type selector for field `[SerializeReference]` does not list the generic class when
Parameters cannot be inferred from the field's type. For example, field of type `IShape` is never
see `Tagged<T>` . Attach `[AllowGenerics]`, the check box will have those layers added, and select them
then ask each parameter that the field does not decide.

 ```csharp
public interface IShape { }

[Serializable] public class Circle : IShape { }
[Serializable] public class Tagged<T> : IShape { public T tag; }

public class Board : MonoBehaviour {
    [SerializeReference, AllowGenerics] private IShape shape;
}
``` 

Attached to **class or interface**, any field declared in that type is fine, otherwise it is not used
What to attach:

 ```csharp
[AllowGenerics]
public interface IShape { }
``` 

Applies to normal field `[SerializeReference]`, value in `SerRef<T>` and each element
of `ListSerRef<T>` or of the list with `[SerializeReference]`.

## In Inspector

The field is still drawn by Odin, looks and uses the same as any `[SerializeReference]` field. Only if
Press the open checkbox button, Odin's checkbox is replaced by one
[search window](../../Editor/SearchWindow/README.md) drop-down, same place, same
horizontal:

1. Front page: what Odin still offers, plus generic classes like `Tagged<T>` . Class
   generic derives parameters from the field type (see [below]):
   A complete inference will display the closed type, if a partial inference will display the name with the known part,
   like `Tagged<int, TValue>` .
2. Select a generic class that is missing parameters and the window will switch to the parameter selection page
   The first missing line is the type being built: `Tagged<▢>   ·   T`.
3. If the selected parameter is generic and is open (`List<T>`), then ask for its parameters:
    `Tagged<List<▢>>   ·   T` . The cage can be as deep as possible.
4. If you have enough parameters, create an instance of the closed type and assign it to the field.

The *Change Type* item in the right-click menu is Odin's: it opens the selection outside of the field's drawing, so
still bring up Odin's original selection box (no generic classes) and create a new instance. Change the type but need generic
then use the button to open the selection box, or [Replace Type](../../Editor/Tools/README.md#replace-type) if you want to keep
data: on the field with `AllowGenerics` , the Replace Type check box also has a generic class.

Every page is in the same window, page switching does not open or close again. Type is classified
folder according to `[TypeRegistryItem]` as Odin's checkbox (path and name in it),
Types without this attribute follow namespace; two types with the same name in one directory
with namespace. The parameter page only lists the type that satisfies the parameter's C# constraint ( `class` ,
 `struct`, `new()`, original model). The constraint that connects the parameters together is checked when there are enough parameters
number; If not satisfied, report an error and do not create.

Types hidden in Odin's *Type Selector* settings are still visible, because Odin does not open the settings
put that out there.

## Infer parameters from field

A closed generic field, like `IConverter<string, int>` , determines whether it is partial or complete
parameters of the selected class. On the field with `AllowGenerics` , the check box automatically deduces those parameters,
instead of what Odin does itself:

- **In the correct position in the declaration**, not in parameter order.  `Parse<T, TFormat> :
  IConverter<string, T>` gives field `IConverter<string, int>` output `T = int`, and `TFormat` 
  to ask. Odin pairs in order, so here it will be mistakenly paired with `TFormat = int`.
- **Through variance**: the class can install `IConverter<object, T>` into the field
   `IConverter<string, int>` when the first parameter of the interface is `in` . Odin missed the layers
  hey.
- Class conflicts with field (set `IConverter<int, T>` for field `IConverter<string, int>`)
  not shown.

Field does not have `AllowGenerics`, the list remains the same as Odin's.

## Graying out the style cannot be used

Write `GetDisabledReason` to indicate which type, even if suitable for the field, should not be selected. Pay
reason, that type appears in gray with the reason in brackets, and clicking on it has no effect; pay
 `null` is the choice.

 ```csharp
internal sealed class AllowFormattedAttribute : AllowGenericsAttribute {
    public override string GetDisabledReason(Type type) {
        return Formatter.Has(type) ? null : "no formatter";
    }
}
``` 

The function receives a closed style: the style on the first page, or the style that has just been built after selecting enough parameters
number. If a type is blocked after being built, it will report an error with a reason, it will not be assigned.

## Filter parameters

Inherit `AllowGenericsAttribute` and write `Accepts` to narrow down what is filled in
The generic class parameter selects directly into the field. The generic's parameter is nested inside the index
filter by its own C# binding.

 ```csharp
// Only object types, since the shape is dragged in as an object reference.
internal sealed class AllowObjectTagsAttribute : AllowGenericsAttribute {
    public override bool Accepts(Type parameter, Type argument) {
        return typeof(UnityEngine.Object).IsAssignableFrom(argument);
    }
}

[AllowObjectTags]
public interface IShape { }
``` 

- `parameter` is the type parameter itself (`T`), so you know what class it belongs to and where it is located.
  come on.
- `argument` may be an open generic definition; If you pay `false`, the cage will not be given.
- The function runs in the Editor but the class is in the runtime: use regular reflection, not the API
  by `UnityEditor` .

Need Odin Inspector; drawer and selection box are located at `Editor/AllowGenerics` . Change style for one price
If an existing value holds data, use [Replace Type](../../Editor/Tools/README.md#replace-type).

