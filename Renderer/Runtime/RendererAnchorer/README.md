# RendererAnchorer

[← RiseOn.Core.Renderer](../../README.md)

Set the object's Transform to an anchor point on another renderer's frame, and hold stays at that point when the renderer moves, changes sprites or flips. Used to attach icons, effect or collider on the corner/edge of a sprite.

Two specific versions: `SpriteRendererAnchorer` (following `SpriteRenderer`, including `flipX` / `flipY`) and `SpriteMaskAnchorer` (following `SpriteMask`).

## Usage

1. Add `SpriteRendererAnchorer` (or `SpriteMaskAnchorer`) to the object to be attached.
2. Drag the target renderer to *Target*.
3. Select *Anchor*: one of the 9 points of `SpriteAlignment`, or `Custom` and enter *Custom Anchor* according to the 0–1 scale of the frame (0, 0 is the lower left corner).

Component runs in Edit mode, so the object follows even when edited Scene view.

In Play mode *Disable On First Enable* (on by default) makes the component place the object once and then disable itself. Turn it off for an object that must keep following, such as an icon on a moving sprite.

*Update Pos From Anchor* button realigns now. From code:

```csharp
using RiseOn.Core.Renderer;
using UnityEngine;

public sealed class AnchorExample : MonoBehaviour {
    [SerializeField] private SpriteRendererAnchorer anchorer;
    [SerializeField] private SpriteRenderer iconRenderer;

    private void Start() {
        anchorer.Target = iconRenderer;
        anchorer.Anchor = SpriteAlignment.TopRight;   // the setter repositions
        anchorer.UpdatePosFromAnchor();               // realign when needed
    }
}
```

## Note

- Only sets the position, does not touch the rotation or scale of the attached object.
- Every time you change the position in Edit mode, it says Undo.
- Make your own copy for another renderer: inherit `RendererAnchorer<TRenderer>`, install `GetTargetL2WMatrix()` (matrix from bottom left corner of frame to world) and `GetTargetSize()`.

Devs that inherit and override `OnEnable` or `LateUpdate` must call the base function to keep the anchor point updated.


Unity 6000.7.0f1 or newer is required. Core.Renderer declares `com.unity.modules.spritemask` as a required dependency, resolved by Package Manager for every installation route. Both renderer adapters belong to the supported installation; repair unresolved dependencies before using them. Earlier Editors and missing-module configurations are unsupported.
