# RendererExt

[← RiseOn.Core.Renderer](../../README.md)

Change the sprite's pivot right on the object, without having to edit the pivot in the Sprite Editor,
and adjust the renderer through a component in the parent object.

Two specific versions: `SpriteRendererExt` and `SpriteMaskExt`.

## How to use

1. Add `SpriteRendererExt` (or `SpriteMaskExt` ) to a GameObject. Component
   Create a child GameObject named `Renderer` containing the renderer; If you already have a child named
    If `Renderer` has the right type of renderer, you can use it.
2. Adjust the renderer right in the component's Inspector: the top part is redrawn
   Inspector of child renderer (sprite, color, sorting...).
3. Select *Pivot*.

Pivot counts when the sprite is flipped. In the Editor, change the original sprite, pivot or
pixels-per-unit of the sprite then the position updates automatically. At runtime, change to property of
component ( `Sprite` , `FlipX` ...) so that the position is aligned accordingly.

From code:

 ```csharp
var ext = GetComponent<SpriteRendererExt>();
ext.Sprite = newSprite;               // update position according to pivot now
ext.Pivot  = PivotOverrideMode.Bottom;
ext.FlipX  = true;
ext.Size = new Vector2(2, 1);       // SpriteRendererExt: size when Draw Mode is Sliced ​​/ Tiled
ext.Rdr.color = Color.red;            // renderer con
``` 

## Note

- Transform of child object is locked in Inspector: rotation is always 0, scale changes
  The child is placed on the parent, the position is set by the component. If you want to rotate or zoom in
  do it on the parent object.
- `SpriteMask` does not have a flip, so the `SpriteMaskExt` automatically stores the `FlipX` / `FlipY` and flips
  equal to the negative scale of the child object.
- Inspector reports error when missing child renderer (with create button) and warns when rendering
  not a direct child (with edit button).

Dev inherits `RendererExt` and overrides `Reset` , `OnEnable` , `LateUpdate` , `OnDisable` 
must call the base function to maintain the position and revoke the Inspector state. Dev can
write the same subclass for Editor and Player; Handles tracking and Inspector in the base
only run in Editor.
