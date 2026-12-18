#Utils

[← RiseOn.Core](../../README.md)

Static class ending in `Utils` , all in namespace `RiseOn.Core` . Mostly
extension method, called directly on the object; The rest are called by class name.

- [Vector and Transform](#vector-and-transform)
- [Polygon](#polygon)
- [Collection and Random](#collection-and-random)
- [Undo](#undo)
- [UnityEvent](#unityevent)
- [HandleUtils](#handleutils)
- [GizmoUtils](#gizmoutils)
- [MathUtils, ValueUtils and StructUtils]
- [Rich text](#rich-text)
- [Log](#log)

## Vector and Transform

 `VectorUtils` , `TransformUtils` . Axis functions receive indexes as indexers
vector: `0` is x, `1` is y, `2` is z, `3` is w. To read or write an axis of a variable is used
straight `v[i]` .

 `With` , `Mul` , `Div` are available for `Vector2` , `Vector3` , `Vector4` , `Vector2Int` ,
 `Vector3Int` , including the type for which Unity already has an operator, so that the call is the same on all types.
 `Div` of model `Int` divided integer, rounded to 0; If you want to keep the odd part, pass the vector
real ( `cell.Div(new Vector2(2, 2))` pays `Vector2` ).  `SwapXY` is available for `Vector2` and `Vector2Int`.

Swizzle: any order of different components, returns new vector. Two ingredients come out
 `Vector2`, three out of `Vector3`, four out of `Vector4` (model `Int` out of model `Int`). No repeater
like `XX` :

 ```csharp
Vector2 ground = position.XZ();      // remove y
Vector3 flipped = position.ZYX();
Vector4 reversed = tangent.WZYX();  // tangent là Vector4
``` 

 `TransformUtils` fixes one or two components of `position`, `localPosition`,
 `localScale` , `eulerAngles` , `localEulerAngles` , leave the rest unchanged:

If you have three axes, use the properties directly: `transform.position = v` , `transform.position += v` .

 ```csharp
transform.SetPositionXY(target);            // set x, y, keep z unchanged
transform.SetLocalPositionXY(Vector2.zero);
transform.AddPosition(1, 0.5f);             // move by y
transform.SetLocalEulerAnglesZ(90);         // xoay 2D
transform.AddLocalScaleX(-0.1f);
child.ResetLocalValues();                   // localPosition 0, localRotation identity, localScale 1

var flat = transform.position.With(2, 0);    // copy changes z, can be used in expressions
var ratio = size.Div(baseSize);               // divide each component
var area = cell.Mul(gridSize);               // multiply each component
var turned = gridSize.YX();                    // Vector2 / Vector2Int inverts x and y
``` 

 `SwapXY()` directly edits the variable (extension `ref` ), so it can only be called on the variable, not
on property.

## Polygon

 `PolygonUtils` . Relax closed polygons, e.g. for `PolygonCollider2D` :

 ```csharp
var path = new List <Vector2> { a, b, c, d };   // top clockwise
path.Inflate(0.1f);                            // each edge moves 0.1, parallel to the old edge; Negative numbers are collected
polygon.SetPath(0, path);
``` 

If the vertices are arranged counterclockwise, the polygon will be collapsed.

## Collection and Random

 `CollectionUtils` , `RandomUtils` .

 ```csharp
var clip = clips.RandomInside();                     // random element of array / list
var delay = new Vector2(0.5f, 1.5f).RandomInside();   // random number in range
var spawn = spawnArea.RandomInside();                 // random point in BoxCollider2D (world coordinates)
var point = center.RandomInCircle(2f);                // random point in circle
var speed = 3f.RandomSign();                          // 3 or -3

if (items.IsEmpty()) { /* ... */ } // any collection, including variables of type IList / ICollection
if (items.TryIndexOf(item, out var index)) { /* ... */ } // IndexOf in Try form: if not found, then false instead of -1

foreach (var cell in grid.IEIndex2D()) // browse all cells of the 2-dimensional array, do not allocate
    grid.ElementAt(cell) = null;                      // ElementAt returns ref, can be assigned directly

foreach (var cell in CollectionUtils.IEIndex2D(0, width, 0, height)) { /* ... */ }
``` 

Use `IList<T>` as a double-ended queue:

With `List<T>` , the functions at the beginning ( `PushFront` , `PopFront` ) must move all remaining elements.
should cost O(n); the functions at the end are O(1).

## Undo

 `UndoUtils` . Used when code (Odin button, `OnValidate`, Editor tool) edits internal objects
Edit mode:

 ```csharp
target.RecordForUndo();              // before editing
target.name = "Renamed";
target.MarkDirty();                  // after editing

transform.EditUndo(t => t.SetPositionX(1));   // record Undo, edit, mark dirty in one call
var go = UndoUtils.CreateGameObjectUndo("Anchor");
go.transform.SetParentUndo(transform);          // like SetParent
var col = go.AddComponentUndo<BoxCollider2D>();
``` 

- `RecordForUndo` / `MarkDirty` ignored during Play and removed from the build
  same parameters.
- uGUI has public extension `MarkDirty(this Object)` available in namespace `TMPro` , so
  Any file with `using TMPro;` called `obj.MarkDirty()` will have an ambiguous call error. In that file write:
   `UndoUtils.MarkDirty(obj)` .

## UnityEvent

 `UnityEventUtils` . Add persistent listener (saved to asset and visible in
Inspector as when dragging and releasing), there is Undo. The first parameter is the object that owns the event:

 ```csharp
[SerializeField] private UnityEvent<bool> onToggle;
[SerializeField] private UnityEvent onOpened, onClosed;

[Sirenix.OdinInspector.Button]
private void Wire() {
    onToggle.AddEvent(this, panel.SetActive);            // get parameters of event
    onOpened.AddBoolEvent(this, panel.SetActive, true);  // fixed parameters
    onClosed.AddVoidEvent(this, Close);                  // function without parameters
}
``` 

- `unique` (default `true` ) removes the listener with the same function before adding it, avoiding duplication.
- The target function must belong to a `UnityEngine.Object` , like all persistent listeners.
- Only runs in Editor; The build ignores the call.

## HandleUtils

Draw the gizmo with `Handles` right in the runtime code, no need for `#if UNITY_EDITOR` :

 ```csharp
private void OnDrawGizmos() {
    var size = HandleUtils.GetSize(transform.position); // handle size according to zoom level
    HandleUtils.Label(transform.position + Vector3.up * size, name, Color.yellow); // text centered on point

    var old = HandleUtils.matrix;
    HandleUtils.matrix = transform.localToWorldMatrix;
    HandleUtils.DrawRect(new(0, 0), new(1, 0), new(1, 1), new(0, 1),
        new Color(1, 0, 0, .25f), Color.red);
    HandleUtils.matrix = old;
}
``` 

Besides Editor, `GetSize` returns `1` , `matrix` returns `identity` , drawing functions do not
what to do?

 The `DrawRect` also receives a four-corner `Vector3[]` or a `Rect` in the XY plane.

### Sugar

Anti-aliased lines, thickness according to screen pixels:

 ```csharp
HandleUtils.DrawLine(a, b, Color.white);                           // dày 3
HandleUtils.DrawPath(points, Color.cyan, 2, closed: true);         // close to the starting point
HandleUtils.DrawWireCircle(center, radius, Color.yellow, cross: true); // includes two horizontal and vertical diameters
HandleUtils.DrawWireCapsule(from, to, radius, Color.green);        // two semi-circles connecting two straight edges
``` 

- `width` defaults to `3`, in screen pixels.
- Circle and capsule are in the XY plane; capsule has a length of 0, then draw it into a circle.
- The capsule's `cross` draws a vertical line from one end to the other and a horizontal line at each end of the segment.
- Unity's `DrawAAPolyLine` automatically reduces alpha to 75%; The functions here have compensated so the color output is correct
  color transmitted.

### Bordered lines

The drawing line overlaps a line wider than the border color, clearly visible on all backgrounds:

 ```csharp
HandleUtils.DrawOutlinedLine(a, b, Color.white, Color.black);                    // thick 3, border 3 on each side
HandleUtils.DrawOutlinedPath(points, Color.cyan, Color.black, 2, 1, closed: true); // close to the starting point
HandleUtils.DrawOutlinedWireCircle(center, radius, Color.yellow, Color.black);   // in the XY plane
``` 

- `width` and `outlineWidth` default `3` , in screen pixels; Plus trim on each side.
- The opening has a hem that covers both ends.

All line drawing functions:

- Follow `HandleUtils.matrix`, not `Gizmos.matrix`.
- `points` accepts all `IReadOnlyList<Vector3>`, below two points do not draw.
- No allocation: buffer borrowed from `ArrayPool` .

## GizmoUtils

Same set of contoured line functions but drawn with `Gizmos` , so according to `Gizmos.matrix` and node
Turn on/off Scene view Gizmos:

 ```csharp
private void OnDrawGizmos() {
    Gizmos.matrix = transform.localToWorldMatrix;
    GizmoUtils.DrawOutlinedPath(localPoints, Color.green, Color.black, closed: true);
    GizmoUtils.DrawOutlinedWireCircle(Vector3.zero, 0.5f, Color.yellow, Color.black);
}
``` 

- The gizmo line is always 1 pixel thick, so there is no thickness parameter: the border is two 1 pixel lines
  both sides, folding at an angle at each joint.
- When the joint is tighter than 120°, the outside surface is beveled (turning around it becomes a cap), the inside side keeps the angle, not
  sharp point away from the sharp edge.
- If you need thicker lines, use `HandleUtils`.
- The build ignores the call.

## MathUtils, ValueUtils and StructureUtils

 ```csharp
float a = MathUtils.EaseInPower(t, 3);    // t^3: slow then fast (InCubic), t from 0 to 1
float b = MathUtils.EaseOutPower(t, 3);   // 1 - (1 - t)^3: fast then slow (OutCubic)
float c = MathUtils.EaseInOutPower(t, 3); // slow at both ends, fast in the middle (InOutCubic)
``` 

 `ValueUtils` includes a static function that receives variables via `ref` , used for all types.  `StructUtils` includes
extension calls directly on the struct variable; Only structs can do it, because C# doesn't allow extensions
get `ref` on reference type.

 ```csharp
ValueUtils.Swap(ref a, ref b);
var previous = ValueUtils.Exchange(ref currentPanel, next);   // any type: currentPanel = next, return old value
var oldState = state.Exchange(State.Hidden);                  // struct, enum: as above, call on variable

if (bestScore.RaiseTo(score)) SaveRecord();   // bestScore = max(bestScore, score), true if changed
cooldown.LowerTo(0.5f);                        // cooldown = min(cooldown, 0.5f)
unlocked.RaiseTo(Stage.Forest);               // enum is also fine
``` 

The above functions directly edit variables, so they can only pass variables (fields, local variables), not transfer
get property.  `RaiseTo` / `LowerTo` can be used with numbers, enums and structs installed in `IComparable`.

## Rich text

 `StringUtils` : `TagXX()` functions wrap text in rich text tags.

 ```csharp
Debug.Log($"Connection lost: {error}".TagColor(Color.red).TagBold());
label.text = $"Score {score.ToString().TagSize(48).TagColor("#FFD700")}";
title.text = name.TagNoParse();              // player's name with < also appears intact
``` 

Console and uGUI Text print TextMeshPro's own tags as lower case. Number recorded
According to cultural invariance, `1.5em` does not become `1,5em` on the device with Vietnamese locale.

## Log

 `LogUtils` . The `Debug.Log` function set is written as an extension on the value to be returned: log and then return
return that value, so that the early exit of the function has a return value in one line:

 ```csharp
if (panel.IsOpen) return UniTask.CompletedTask.WithLogWarning($"{name} is already open.", this);
if (!loaded) return false.WithLogError("Config is not loaded.");
if (count < 0) return 0.WithLogAssertionFormat(this, "Count is {0}.", count);
catch (Exception e) { return default(Reward).WithLogException(e, this); }
``` 

The name is the function name of `Debug` prefixed by `With` , the parameters are identical, and the return value comes first.
dot. Read in sentences: return `false` with an error log.

- `context` is not required. Write `this.WithLog("...")` in a `MonoBehaviour` then value
  returned is `this` , **not** the context: if you want to click log to jump to the object, pass `this` 
  make `context` .
- If `result` is `null`, the type must be written: `((GameObject)null).WithLogWarning(...)`.
- `WithLogAssertion` and `WithLogAssertionFormat` directly call the function of `Debug`, so they are also removed from the version.
  build does not have `UNITY_ASSERTIONS` . The value is still returned.
- Extension on all types, so all variables will see these functions in code suggestions when available
   `using RiseOn.Core` .
- Function `void` cannot be used: C# does not allow `return` to include expressions in function `void`.
  Write `if (cond) { Debug.LogWarning(...); return; }` .
- Functions marked `[HideInCallstack]`: enable **Strip logging callstack** in the menu
  of the Console, the call stack does not show `LogUtils` anymore.

