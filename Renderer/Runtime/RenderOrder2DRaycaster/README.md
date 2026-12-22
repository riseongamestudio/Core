# RenderOrder2DRaycaster

[Back to RiseOn.Core.Renderer](../../README.md)

An EventSystem raycaster that replaces `Physics2DRaycaster`. It orders overlapping `Collider2D` hits using the SortingGroup, SpriteRenderer and transform keys below, rather than relying on the physics query's hit order.

## Usage

1. Add an `EventSystem` to the scene. Each clickable object needs a `Collider2D` and an event handler such as `IPointerClickHandler` or `IPointerDownHandler`.
2. Add `RenderOrder2DRaycaster` to the Camera.
3. Remove `Physics2DRaycaster` from that Camera to avoid duplicate hits.

Both perspective and orthographic cameras are supported. Hits must belong to both the Event Mask and the Camera Culling Mask. Trigger inclusion follows `Physics2D.queriesHitTriggers`. Queries outside the camera's pixel rectangle return no hits.

## Comparison order

`Compare(a, b)` returns a negative value when `a` has higher interaction priority than `b`, a positive value when `b` has higher priority, and zero for an unresolved tie. The raycaster uses the same comparison for its collider hits.

1. Build each target's chain of enabled `SortingGroup` components, including the target itself. Walk up the parents until the root or a group with **Sort At Root**, then compare the resulting chains from the outermost group inward. Shared groups are skipped. Ancestor groups above **Sort At Root** do not participate.
2. At the first level that differs, use that level's group as the key. If a target has no remaining group, use the `SpriteRenderer` on the target itself. Without either, use a virtual renderer with sorting-layer value 0, order 0 and the target's world z.
3. Compare sorting-layer **value** first (higher first), then **Order in Layer** (higher first), then world z (lower first). A group supplies its own layer, order and world z; a sprite supplies its renderer's layer, order and world z. The z comparison is exact, not approximate and not camera distance.
4. If those keys tie, a descendant target precedes its ancestor. Next, a target with a `SpriteRenderer` precedes one without a `SpriteRenderer`.
5. If neither rule resolves the tie, return zero. Set distinct sorting keys, such as **Order in Layer**, when interaction needs a unique priority; do not depend on a tie's query order.

For reuse outside the raycaster:

```csharp
using RiseOn.Core.Renderer;
using UnityEngine;

public sealed class Priority  {
    // Negative means a has a higher interaction priority than b.
    public static int Order(Component a, Component b) => RenderOrder2DRaycaster.Compare(a.transform, b.transform);
}
```

## Use with other UI or raycaster

Other active raycasters must have a different `rootRaycaster`: the topmost `BaseRaycaster` in their parent chain. A Screen Space Camera or World Space Canvas with `GraphicRaycaster` can share this raycaster's event camera. A simple setup places the Canvas and Camera in separate scene-root branches and assigns the Camera to `Canvas.worldCamera`.

If an active raycaster shares this raycaster's root, the query throws an error containing `require separate hierarchy roots` before adding collider hits. Move the Canvas or other raycaster outside the shared raycaster ancestor, or remove a redundant raycaster. An ordinary common parent without a raycaster does not by itself create this conflict. The check runs on queries, so fix conflicts introduced by enabling or reparenting raycasters at runtime too.

EventSystem compares different modules' camera depth and module priorities before renderer sorting layer and order. It compares `depth` only when the results share a `rootRaycaster`; with separate roots and equal earlier keys, the nearer hit precedes the farther one. This keeps the collider rank separate from UI graphic depth while permitting a shared camera.

## Reordering hits in a subclass

When overriding `Raycast`, record `resultAppendList.Count` before calling `base.Raycast` and restrict changes to this raycaster's appended range. EventSystem sorts the results again, so changing list positions or rewriting only `index` does not establish a new priority.

For an intentional priority override, move each hit's identity and geometry to its desired slot, then copy that destination slot's `sortingLayer`, `sortingOrder`, `distance` and `depth`, and assign its new `index`. Keep the moved hit's `gameObject`, `module`, world position and normal. Assign descending `depth` values within the new order. Keeping the moved object's old layer/order can override the new depth; retaining its old distance can also affect ordering against other raycasters.

The base implementation writes `depth = hitCount - i`, the actual ray-hit `distance`, and the append position as `index`. Its `sortingGroupID` is the invalid sentinel, so uGUI's optional sorting-group comparison does not participate for these hits. Replacing `distance` for an explicit priority override makes it an ordering key; use the preserved world position and normal for the moved hit's physical geometry.
