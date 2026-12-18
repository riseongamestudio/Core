#RaycastBlocker

[← RiseOn.Core.UI](../../README.md)

The transparent area receives the raycast but does not draw anything. Used to block down clicks
background element (popup background, wait block) without a `Image` 
transparent, because `Image` still meshes the Canvas and `RaycastBlocker` does not.

## How to use

Add a component to RectTransform that covers the area that needs to be blocked, usually with a closed stretch
its father.

- No need for Sprite or Material: the component doesn't create a mesh, so there's nothing to draw.
- *Raycast Target* is blocked when turned on, but not blocked if turned off. Default is on. Inspector just shows up
  this and *Raycast Padding*, because Color and Material have no effect.
- Comes with `CanvasRenderer`. This component does not draw anything, but gives the blocker depth
   `GraphicRaycaster` is used to know whether it is above or below other elements.
- Only block what lies **behind** it in the hierarchy. The element is in front
  still receive the previous click.
