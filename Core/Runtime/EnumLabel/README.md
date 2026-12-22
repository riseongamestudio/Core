# EnumLabel

[← RiseOn.Core](../../README.md)

Attribute for Odin: label array elements according to the names of the values ​​of an enum.

```csharp
using RiseOn.Core;
using UnityEngine;

public enum Sfx { Click, Win, Lose }

public sealed class SfxTable : MonoBehaviour {
    [EnumLabel(typeof(Sfx))]
    [SerializeField] private AudioClip[] clips;   // elements 0, 1, 2 show the labels Click, Win, Lose
}
```

- Only applies to one-dimensional arrays.
- Above the array there is an *Enum Type* box to change to another enum right in the Inspector. That choice is remembered separately for each object on the Editor side, not written to the asset; type passed in attribute (can be left blank) is the default value.
- Inspector warns when the array length is different from the number of enum values.
- Attribute only exists in Editor, costs nothing at runtime. Need Odin Inspector for drawing; drawer is located at `Editor/EnumLabel`.
