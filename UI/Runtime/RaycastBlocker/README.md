# RaycastBlocker

[← RiseOn.Utility.UI](../../README.md)

Transparent area receives raycast but does not draw anything. Used to block down clicks back element (popup background, wait blocking layer) without a `Image` is transparent, because `Image` still meshes the Canvas and `RaycastBlocker` does not.

## Usage

Add a component to RectTransform that covers the area to be blocked, usually a closed stretch its parent.

- No need for Sprite or Material: component doesn't create a mesh, so there's nothing to draw.
- *Raycast Target* is blocked when turned on, but not blocked if turned off. Default is on. Inspector just shows up this part and *Raycast Padding*, because Color and Material have no effect.
- Included with `CanvasRenderer`. This component does not draw anything, but gives the blocker depth `GraphicRaycaster` is used to know whether it is above or below other elements.
- Block only what lies ** behind** it in the hierarchy. The element is in front still receives the previous click.
