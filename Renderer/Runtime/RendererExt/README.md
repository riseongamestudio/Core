# RendererExt

[← RiseOn.Core.Renderer](../../README.md)

Change the sprite's pivot right on the object, without having to edit the pivot in the Sprite Editor, and adjust the renderer through a component in the parent object.

Two specific versions: `SpriteRendererExt` and `SpriteMaskExt`.

## Usage

1. Add `SpriteRendererExt` (or `SpriteMaskExt`) to a GameObject. Component creates a child GameObject named `Renderer` containing the renderer; If you already have a child named `Renderer` can be used with the right type of renderer.
2. Adjust the renderer right in the component's Inspector: the top part is redrawn Inspector of child renderer (sprite, color, sorting...).
3. Select *Pivot*.

Pivot includes when the sprite is flipped. In the Editor, change the original sprite, pivot or pixels-per-unit of sprite, the position is automatically updated. At runtime, change to property of component (`Sprite`, `FlipX`...) so that the position is aligned accordingly.

From code:

```csharp
using RiseOn.Core.Renderer;
using UnityEngine;

public sealed class PivotExample : MonoBehaviour {
    [SerializeField] private Sprite newSprite;

    private void Start() {
        var ext = GetComponent<SpriteRendererExt>();
        ext.Sprite = newSprite;               // updates the position for the pivot at once
        ext.Pivot  = PivotOverrideMode.Bottom;
        ext.FlipX  = true;
        ext.Size   = new Vector2(2, 1);       // size when Draw Mode is Sliced or Tiled
        ext.Rdr.color = Color.red;            // the child renderer
    }
}
```

## Note

- Transform of child object locked in Inspector: rotation always 0, scale changes in the child is placed on the parent, the position is set by the component. Rotate or scale the parent object to transform the group.
- `SpriteMask` does not have a flip, so `SpriteMaskExt` stores itself `FlipX` / `FlipY` and flips equals the negative scale of the child object.
- Inspector reports error when missing child renderer (with create button) and warns when rendering is not a direct child (with edit button).

Dev inherits `RendererExt` and overwrites `Reset`, `OnEnable`, `LateUpdate`, `OnDisable` must call base function to maintain position and revoke Inspector state. Dev can writes the same subclass for Editor and Player; Handles tracking and Inspector in the base only runs in Editor.


Unity 6000.7.0f1 or newer is required. Core.Renderer declares `com.unity.modules.spritemask` as a required dependency, resolved by Package Manager for every installation route. Both renderer adapters belong to the supported installation; repair unresolved dependencies before using them. Earlier Editors and missing-module configurations are unsupported.
