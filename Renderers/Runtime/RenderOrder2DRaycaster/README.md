# RenderOrder2DRaycaster

[← RiseOn.Utility.Renderers](../../README.md)

Raycaster for EventSystem, used instead of `Physics2DRaycaster`. When multiple Collider2D overlaps under the cursor, the object drawn on top by **** receives the event first, instead of the order that `Physics2DRaycaster` returns.

## Usage

1. Scene has `EventSystem`; The object that needs to receive clicks has `Collider2D` and the installed script `IPointerClickHandler`, `IPointerDownHandler`...
2. Added `RenderOrder2DRaycaster` to the Camera.
3. Remove `Physics2DRaycaster` on that Camera if available, otherwise each hit will be returned two times.

Trigger is calculated or not according to `Physics2D.queriesHitTriggers`, according to Physics2D's ray query. Devs can use Camera perspective or orthographic; Only layers belonging to both Event Mask and Camera Culling Mask will receive hits.

## Comparison order

Two objects are compared in the correct way. Unity decides which one to draw later:

1. String `SortingGroup` from root down (respecting *Sort At Root*), compared at the first level that differs.
2. Sorting layer, then *Order in Layer*, then z position.
3. Even tie: the child object receives before the containing object; object has `SpriteRenderer` pre-received object is not available.
4. Still tied: Unity does not define the drawing order for this case, so the function returns 0. Set different *Order in Layer* to identify.

Reusable comparison function for other purposes:

```csharp
// is negative if a is drawn after b (a is above)
int order = RenderOrder2DRaycaster.Compare(a.transform, b.transform);
```

## Use with other UI or raycaster

Dev uses UI Screen Space Camera or World Space to set Canvas with `GraphicRaycaster` is in a separate hierarchy with the Camera containing `RenderOrder2DRaycaster`, then assign that Camera to `Canvas.worldCamera`. Raycasters still share the same camera. With camera priority and sorting layer/order equally, the closer UI hit is considered before the rear collider; collider order still follows renderer and SortingGroup.

Dev gets error `require separate hierarchy roots` when a raycaster is active shares root with `RenderOrder2DRaycaster`. Take the Canvas outside of the Camera hierarchy (i.e. set both as the scene's root objects) and keep the assigned camera. If an object common parent has raycaster, taking Canvas outside that parent branch. With other raycaster, separation hierarchy similar; Remove the raycaster if it has the same mission as this raycaster. Dev needs to fix the configuration before receiving the event: if the query encounters a conflict, it will report an error before adding hit collider. The test also applies when turning on or changing the raycaster parent while running.

## Subclass is about to hit again

Dev override `Raycast` and rearranges hits later `base.Raycast` must update `RaycastResult.depth` (descending in new priority order) and `index` for the hit section of this raycaster. Just change position in `resultAppendList` or just rewrite `index` is not enough: EventSystem so sorting layer, sorting order, `depth` when together root raycaster, then `distance` and finally `index`.

When moving a hit to another location to change the priority order, the dev brings the `sortingLayer`, `sortingOrder`, `distance` of **target position** with `depth` and New `index`; holds object information, collision point/normal of the transferred hit. If you keep the old object's sorting layer/order, those keys can still prevail `depth` and reverse the order. Base records `depth = hitCount - i`, `distance` as true collision distance; subclass only replaces priority keys when intended overrides interaction orders, does not reinterpret them as physical distance.
