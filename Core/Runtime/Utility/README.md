# Utility

[← RiseOn.Utility](../../README.md)

Static class `Utility`, all in namespace `RiseOn.Utility`. Mostly extension method, called directly on the object; The rest are called by class name.

- [Vector and Transform](#vector-and-transform)
- [Polygon](#polygon)
- [Collection and Random](#collection-and-random)
- [Undo](#undo)
- [UnityEvent](#unityevent)
- [HandleUtility](#handleutility)
- [GizmoUtility](#gizmoutility)
- [MathUtility, ValueUtility and StructUtility](#mathutility-valueutility-and-structutility)
- [Rich text](#rich-text)
- [Log](#log)

## Vector and Transform

`VectorUtility`, `TransformUtility`. Axis functions receive indexes as indexers vector: `0` is x, `1` is y, `2` is z, `3` is w. To read or write an axis of a variable is used straight `v[i]`.

`With`, `Mul`, `Div` are available for both `Vector2`, `Vector3`, `Vector4`, `Vector2Int`, `Vector3Int`, including the type for which Unity already has an operator, so that the calling is the same on all types. `Div` of type `Int` divided integer, rounded to 0; If you want to keep the odd part, pass the vector Real (`cell.Div(new Vector2(2, 2))` returns `Vector2`). `SwapXY` is available for `Vector2` and `Vector2Int`.

Swizzle: any ordering of different components, returns new vector. Two ingredients come out `Vector2`, three output `Vector3`, four output `Vector4` (model `Int` output model `Int`). No repeater as `XX`:

```csharp
Vector2 ground = position.XZ();      // leave y
Vector3 flipped = position.ZYX();
Vector4 reversed = tangent.WZYX();  // tangent is a Vector4
```

`TransformUtility` corrects one or two components of `position`, `localPosition`, `localScale`, `eulerAngles`, `localEulerAngles`, leave the rest as is:

If there are three axes, use the properties directly: `transform.position = v`, `transform.position += v`.

```csharp
transform.SetPositionXY(target);            // set x, y, leave z unchanged
transform.SetLocalPositionXY(Vector2.zero);
transform.AddPosition(1, 0.5f);             // moves with y
transform.SetLocalEulerAnglesZ(90);         // xoay 2D
transform.AddLocalScaleX(-0.1f);
child.ResetLocalValues();                   // localPosition 0, localRotation identity, localScale 1

var flat   = transform.position.With(2, 0);    // copy changes z, can be used in expressions
var ratio  = size.Div(baseSize);               // breaks down each component
var area   = cell.Mul(gridSize);               // multiplies each component
var turned = gridSize.YX();                    // Vector2 / Vector2Int inverts x and y
```

`SwapXY()` directly edits the variable (extension `ref`), so it can only be called on the variable, not on a property.

## Polygon

`PolygonUtility`. Relax closed polygons, e.g. for `PolygonCollider2D`:

```csharp
var path = new List<Vector2> { a, b, c, d };   // top clockwise
path.Inflate(0.1f);                            // each edge moves 0.1, parallel to the old edge; Negative numbers are collected
polygon.SetPath(0, path);
```

If the vertices are stacked counterclockwise, the polygon will be collapsed.

## Collection and Random

`CollectionUtility`, `RandomUtility`.

```csharp
var clip  = clips.RandomInside();                     // random element of array/list
var delay = new Vector2(0.5f, 1.5f).RandomInside();   // random number in range
var spawn = spawnArea.RandomInside();                 // random point in BoxCollider2D (world coordinates)
var point = center.RandomInCircle(2f);                // random point in circle
var speed = 3f.RandomSign();                          // 3 or -3

if (items.IsEmpty()) { /* ... */ }                    // all collections, including variables of type IList / ICollection
if (items.TryIndexOf(item, out var index)) { /* ... */ } // IndexOf form Try: not found, then false instead of -1

foreach (var cell in grid.IEIndex2D())                // browses all cells of the 2-dimensional array, does not allocate
    grid.ElementAt(cell) = null;                      // ElementAt returns refs, can be assigned directly

foreach (var cell in CollectionUtility.IEIndex2D(0, width, 0, height)) { /* ... */ }
```

Use `IList<T>` as an end-to-end queue:

With `List<T>`, the leading functions (`PushFront`, `PopFront`) must move all remaining elements should cost O(n); the functions at the end are O(1).

## Undo

`UndoUtility`. Used when code (Odin button, `OnValidate`, Editor tool) edits internal objects Edit mode:

```csharp
target.RecordForUndo();              // before repair
target.name = "Renamed";
target.MarkDirty();                  // after repair

transform.EditUndo(t => t.SetPositionX(1));   // records Undo, edit, mark dirty in one call
var go = UndoUtility.CreateGameObjectUndo("Anchor");
go.transform.SetParentUndo(transform);          // as SetParent
var col = go.AddComponentUndo<BoxCollider2D>();
```

- `RecordForUndo` / `MarkDirty` ignored during Play and removed from the build with parameters.
- uGUI has public extension `MarkDirty(this Object)` available in namespace `TMPro`, so any file with `using TMPro;` called `obj.MarkDirty()` will have an ambiguous call error. In that file write: `UndoUtility.MarkDirty(obj)`.

## UnityEvent

`UnityEventUtility`. Add persistent listener (saved to asset and visible in Inspector like when dragging and releasing), has Undo. The first parameter is the object that owns the event:

```csharp
[SerializeField] private UnityEvent<bool> onToggle;
[SerializeField] private UnityEvent onOpened, onClosed;

[Sirenix.OdinInspector.Button]
private void Wire() {
    onToggle.AddEvent(this, panel.SetActive);            // receives event parameters
    onOpened.AddBoolEvent(this, panel.SetActive, true);  // fixed parameter
    onClosed.AddVoidEvent(this, Close);                  // function without parameters
}
```

- `unique` (default `true`) remove listener with function before adding, avoid duplication.
- The target function must belong to a `UnityEngine.Object`, like all persistent listeners.
- Only runs in Editor; The build ignores the call.

## HandleUtility

Draw gizmo with `Handles` right in the runtime code, no need for `#if UNITY_EDITOR`:

```csharp
private void OnDrawGizmos() {
    var size = HandleUtility.GetSize(transform.position); // handle size according to zoom level
    HandleUtility.Label(transform.position + Vector3.up * size, name, Color.yellow); // centered text

    var old = HandleUtility.matrix;
    HandleUtility.matrix = transform.localToWorldMatrix;
    HandleUtility.DrawRect(new(0, 0), new(1, 0), new(1, 1), new(0, 1),
        new Color(1, 0, 0, .25f), Color.red);
    HandleUtility.matrix = old;
}
```

In addition to Editor, `GetSize` returns `1`, `matrix` returns `identity`, drawing functions do nothing.

`DrawRect` also receives four-cornered `Vector3[]` or one `Rect` in the XY plane.

### Road

Anti-aliasing line, thickness according to screen pixels:

```csharp
HandleUtility.DrawLine(a, b, Color.white);                           // 3 units thick
HandleUtility.DrawPath(points, Color.cyan, 2, closed: true);         // closes to the starting point
HandleUtility.DrawWireCircle(center, radius, Color.yellow, cross: true); // comes with two horizontal and vertical diameters
HandleUtility.DrawWireCapsule(from, to, radius, Color.green);        // two semicircles connecting two straight edges
```

- `width` default `3`, in screen pixels.
- Circle and capsule are in the XY plane; capsule has a length of 0, then draw it into a circle. The capsule's
- `cross` draws a vertical line from one end to the other and a horizontal line at each end of the segment. Unity's
- `DrawAAPolyLine` automatically reduces alpha to 75%; The functions here have compensated so the color output is correct color transmitted.

### Line with border

The line overlaps a line wider than the border color, clearly visible on any background:

```csharp
HandleUtility.DrawOutlinedLine(a, b, Color.white, Color.black);                    // thickness 3, border 3 on each side
HandleUtility.DrawOutlinedPath(points, Color.cyan, Color.black, 2, 1, closed: true); // closes to the starting point
HandleUtility.DrawOutlinedWireCircle(center, radius, Color.yellow, Color.black);   // in the XY plane
```

- `width` and `outlineWidth` default `3`, in screen pixels; Plus trim on each side.
- Open seam with wrap around both ends.

All line drawing functions:

- Follows `HandleUtility.matrix`, not `Gizmos.matrix`.
- `points` receives all `IReadOnlyList<Vector3>`, below two points do not draw.
- No allocation: buffer borrowed from `ArrayPool`.

## GizmoUtility

Same set of contour functions but drawn with `Gizmos`, so follow `Gizmos.matrix` and node enable/disable Scene view Gizmos:

```csharp
private void OnDrawGizmos() {
    Gizmos.matrix = transform.localToWorldMatrix;
    GizmoUtility.DrawOutlinedPath(localPoints, Color.green, Color.black, closed: true);
    GizmoUtility.DrawOutlinedWireCircle(Vector3.zero, 0.5f, Color.yellow, Color.black);
}
```

- The gizmo line is always 1 pixel thick, so there is no thickness parameter: the border is two 1 pixel lines two sides, folded at an angle at each joint.
- When the joint is tighter than 120°, the outside surface is beveled (turning it becomes a cap), the inside side keeps the angle, not points out of focus.
- If you need thicker lines, use `HandleUtility`.
- Build ignores calls.

## MathUtility, ValueUtility and StructUtility

```csharp
float a = MathUtility.EaseInPower(t, 3);    // t^3: slow then fast (InCubic), t from 0 to 1
float b = MathUtility.EaseOutPower(t, 3);   // 1 - (1 - t)^3: fast then slow (OutCubic)
float c = MathUtility.EaseInOutPower(t, 3); // slow at both ends, fast in the middle (InOutCubic)
```

`ValueUtility` includes a static function that receives variables via `ref`, used for all types. `StructUtility` includes extension calls directly on struct variable; Only structs can do it, because C# doesn't allow extensions receives `ref` on reference model.

```csharp
ValueUtility.Swap(ref a, ref b);
var previous = ValueUtility.Exchange(ref currentPanel, next);   // any type: currentPanel = next, return old value
var oldState = state.Exchange(State.Hidden);                  // struct, enum: as above, call on variable

if (bestScore.RaiseTo(score)) SaveRecord();   // bestScore = max(bestScore, score), true if changed
cooldown.LowerTo(0.5f);                        // cooldown = min(cooldown, 0.5f)
unlocked.RaiseTo(Stage.Forest);               // enum is also fine
```

The above functions directly edit variables, so they can only pass variables (fields, local variables), not is property. `RaiseTo` / `LowerTo` can be used with numbers, enums and structs installed `IComparable`.

## Rich text

`StringUtility`: `TagXX()` functions wrap text in rich text tags.

```csharp
Debug.Log($"Connection lost: {error}".TagColor(Color.red).TagBold());
label.text = $"Score {score.ToString().TagSize(48).TagColor("#FFD700")}";
title.text = name.TagNoParse();              // player names with < signs also appear intact
```

Console and uGUI Text print TextMeshPro's own tags as lower case. Number recorded is culturally immutable, so `1.5em` does not become `1,5em` on the machine with Vietnamese locale.

## Log

`LogUtility`. The `Debug.Log` function set is written as an extension on the value to be returned: log and then returned returns the same value, so that the early exit of the function has a return value in one line:

```csharp
if (panel.IsOpen) return UniTask.CompletedTask.WithLogWarning($"{name} is already open.", this);
if (!loaded) return false.WithLogError("Config is not loaded.");
if (count < 0) return 0.WithLogAssertionFormat(this, "Count is {0}.", count);
catch (Exception e) { return default(Reward).WithLogException(e, this); }
```

Name is the function name of `Debug` prefixed by `With`, the parameters are identical, and the return value comes first dot. Read in sentences: return `false` with an error log.

- `context` is not required. Writing `this.WithLog("...")` in a `MonoBehaviour` then the value returns `this`, **no** right context: if you want to click log to jump to the object, pass `this` as `context`.
- `result` is `null`, it must be typed: `((GameObject)null).WithLogWarning(...)`.
- `WithLogAssertion` and `WithLogAssertionFormat` directly call the function of `Debug`, so they are also removed from the version. build does not have `UNITY_ASSERTIONS`. The value is still returned.
- Extension on all types, so all variables see these functions in code suggestions when available `using RiseOn.Utility`.
- Function `void` cannot be used: C# does not allow `return` to include an expression in function `void`. Write `if (cond) { Debug.LogWarning(...); return; }`.
- Functions marked `[HideInCallstack]`: enable **Strip logging callstack** in menu Console , the call stack does not show `LogUtility` anymore.
