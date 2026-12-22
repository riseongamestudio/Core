# DirectionExt

[← RiseOn.Core](../../README.md)

A serializable direction: `Left`, `Right`, `Up`, `Down`, or `Custom` with an angle in degrees.

```csharp
using RiseOn.Core;
using UnityEngine;

public sealed class Shadow : MonoBehaviour {
    [SerializeField] private DirectionExt shadow = new(Direction.Down);

    private void Start() {
        var vector = shadow.ToVector2();   // length 1
    }
}
```

- Angle by mathematical convention and Unity: 0° is right, increasing counterclockwise.
- `ToVector2()` returns a length vector of 1: 45° output (0.71, 0.71).
- In Inspector (Odin), the entire field is on one line. `Custom` shows an additional arrow: press or drag the mouse over it to rotate according to the mouse, the corner is rounded to integer degrees; Next to it is the number input box degrees. Changing from the existing direction to `Custom`, the angle starts from the old direction. Drawer located `Editor/DirectionExt`.
