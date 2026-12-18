# DirectionExt

[← RiseOn.Core](../../README.md)

A serializable direction: `Left` , `Right` , `Up` , `Down` , or `Custom` with an angle in degrees.

 ```csharp
[SerializeField] private DirectionExt shadow = new(Direction.Down);

var vector = shadow.ToVector2();   // length 1
``` 

- Angle according to mathematical convention and Unity: 0° is right, increasing counterclockwise.
- `ToVector2()` returns vector length 1: 45° output (0.71, 0.71).
- In Inspector (Odin), the entire field is on one line.  `Custom` shows an additional arrow: press
  Or drag the mouse over it to rotate with the mouse, the corner is rounded to integer degrees; Next to it is the number input box
  degree. Changing from the existing direction to `Custom`, the angle starts from the old direction. Drawer located
   `Editor/DirectionExt` .
