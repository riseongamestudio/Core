#RendererAnchorer

[← RiseOn.Core.Renderer](../../README.md)

Set the object's Transform to an anchor point on the other renderer's frame, and hold
stays at that point when the renderer moves, changes sprites or flips. Used to attach icons,
effect or collider on the corner/edge of a sprite.

Two specific versions: `SpriteRendererAnchorer` (following `SpriteRenderer`, including
 `flipX` / `flipY` ) and `SpriteMaskAnchorer` (following `SpriteMask` ).

## How to use

1. Add `SpriteRendererAnchorer` (or `SpriteMaskAnchorer` ) to the object you want to stick to.
2. Drag the target renderer to *Target*.
3. Select *Anchor*: one of the 9 points of `SpriteAlignment` , or `Custom` and enter
   *Custom Anchor* follows the 0–1 scale of the frame (0, 0 is the bottom left corner).

The component runs in Edit mode, so the object follows immediately when edited
Scene view.

The *Update Pos From Anchor* button realigns immediately. From code:

 ```csharp
anchorer.Target = iconRenderer;
anchorer.Anchor = SpriteAlignment.TopRight;   // setter repositions itself
anchorer.UpdatePosFromAnchor();               // realign as needed
``` 

## Note

- Only set the position, not touching the rotation or scale of the attached object.
- Every time you change position in Edit mode, it says Undo.
- Make your own copy for another renderer: inherit `RendererAnchorer<TRenderer>`, install
   `GetTargetL2WMatrix()` (matrix from the bottom left corner of the frame to world) and
   `GetTargetSize()` .

Devs that inherit and override `OnEnable` or `LateUpdate` must call the base function to keep the anchor point updated.
