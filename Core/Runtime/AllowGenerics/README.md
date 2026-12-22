# AllowGenerics

[← RiseOn.Core](../../README.md)

Odin style selector for field `[SerializeReference]` does not list generic class when Cannot infer parameter from field type. For example, field type `IShape` is never sees `Tagged<T>`. Attach `[AllowGenerics]`, the check box will have those layers added, and select them asks for each parameter that the field does not determine.

```csharp
using System;
using RiseOn.Core;
using UnityEngine;

public interface IShape { }

[Serializable] public class Circle : IShape { }
[Serializable] public class Tagged<T> : IShape { public T tag; }

public class Board : MonoBehaviour {
    [SerializeReference, AllowGenerics] private IShape shape;
}
```

Mounted in **class or interface**, any field declared in that type is fine, it cannot be used. What should be mounted on:

```csharp
using RiseOn.Core;

[AllowGenerics]
public interface IShape { }
```

Applies to normal field `[SerializeReference]`, value in `SerRef<T>` and each element of `ListSerRef<T>` or of the list with `[SerializeReference]`.

## In the Inspector

Field is still drawn by Odin, looks and uses the same as any `[SerializeReference]` field. Only if press the button to open the checkbox, Odin's checkbox is replaced by one [search window](../../Editor/SearchWindow/README.md) drop-down, same place, same horizontal:

1. Home page: what Odin still offers, plus generic classes like `Tagged<T>`. Class The generic derives parameters from the field type (see [below](#infer-parameters-from-field)): fully deduced will display the closed type, partially deduced will display the name with the known part, as `Tagged<int, TValue>`.
2. Select a generic class that is missing parameters, the window will switch to the parameter selection page is missing first, the title line says the type being built: `Tagged<▢>   ·   T`.
3. The selected parameter is generic and is open (`List<T>`), then ask for its parameters: `Tagged<List<▢>>   ·   T`. The cage can be as deep as possible.
4. If you have enough parameters, create an instance of the closed type and assign it to the field.

The *Change Type* item in the right-click menu is Odin's: it opens the selection in addition to the field drawing, so still outputs the original Odin select box (no generic class) and creates a new instance. Change the type but need generic , use the button to open the selection box, or [Replace Type](../../Editor/Tools/README.md#replace-type) if you want to keep data: on the field with `AllowGenerics`, the Replace Type check box also has a generic class.

All pages are in the same window, switching pages does not open and close again. Type is classified folder according to `[TypeRegistryItem]` as selected by Odin (path and name in it), types without this attribute follow namespace; two types with the same name in one directory with namespace. The parameter page only lists the type that satisfies the C# constraint of the parameter (`class`, `struct`, `new()`, original model). The constraint that connects the parameters together is checked when there are enough parameters number; If not satisfied, report an error and do not create.

Types hidden in Odin's *Type Selector* settings are still visible, because Odin does not open the way to read the settings put that out there.

## Infer parameters from field

Closed generic field, like `IConverter<string, int>`, partially or fully determined parameters of the selected class. On the field with `AllowGenerics`, the check box automatically deduces those parameters, instead of how Odin does it itself:

- **In the correct position in the declaration**, not in parameter order. `Parse<T, TFormat> : IConverter<string, T>` in an `IConverter<string, int>` field infers `T = int` and asks for `TFormat`. Odin pairs in order so here it will be mistakenly paired with `TFormat = int`.
- **Through variance**: the class that installed `IConverter<object, T>` can enter the field `IConverter<string, int>` when the first parameter of the interface is `in`. Odin misses these classes.
- Class conflicts with field (set `IConverter<int, T>` for field `IConverter<string, int>`) does not appear.

Field without `AllowGenerics`, the list remains the same as Odin's.

## Unusable grayscale mode

Write `GetDisabledReason` to indicate which type, even if suitable for the field, should not be selected. Pay reason is shown in gray with the reason in brackets, and clicking on it has no effect; pay `null` is selectable.

```csharp
using System;
using RiseOn.Core;

internal sealed class AllowFormattedAttribute : AllowGenericsAttribute {
    public override string GetDisabledReason(Type type) {
        return typeof(IFormattable).IsAssignableFrom(type) ? null : "no formatter";
    }
}
```

Function to receive closed styles: styles on the first page, or styles that have just been built after selecting enough parameters no. If a type is blocked after being built, it will report an error with a reason, it will not be assigned.

## Filter parameters

Inherit `AllowGenericsAttribute` and write `Accepts` to narrow down what is filled in generic class parameter selects directly into field. The generic's parameter is nested inside the index filters by its own C# binding.

```csharp
using System;
using RiseOn.Core;

// Only object types, since the shape is dragged in as an object reference.
internal sealed class AllowObjectTagsAttribute : AllowGenericsAttribute {
    public override bool Accepts(Type parameter, Type argument) {
        return typeof(UnityEngine.Object).IsAssignableFrom(argument);
    }
}

[AllowObjectTags]
public interface IShape { }
```

- `parameter` is the type parameter itself (`T`), so you know which class it belongs to and its position.
- `argument` may be an open generic definition; If you pay `false`, the cage will not be given.
- Function runs in Editor but class is in runtime: use regular reflection, not API by `UnityEditor`.

Need Odin Inspector; drawer and selection box are located at `Editor/AllowGenerics`. Change style for one price already exists and retains data, use [Replace Type](../../Editor/Tools/README.md#replace-type).
