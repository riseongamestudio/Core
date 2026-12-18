#RenderOrder2DRaycaster

[← RiseOn.Core.Renderer](../../README.md)

Raycaster for EventSystem, used instead of `Physics2DRaycaster` . When multiple Collider2D
overlap under the cursor, the object that is **drawn on top** receives the event first,
instead of the order that `Physics2DRaycaster` returns.

## How to use

1. Scene has `EventSystem` ; The object that needs to receive clicks has `Collider2D` and the installed script
    `IPointerClickHandler` , `IPointerDownHandler` ...
2. Add `RenderOrder2DRaycaster` to Camera.
3. Remove `Physics2DRaycaster` on that Camera if any, otherwise each hit will be returned two
   times.

Whether or not the trigger is calculated according to `Physics2D.queriesHitTriggers` , according to Physics2D's rails query. Devs can use Camera perspective or orthographic;
Only layers belonging to both Event Mask and Camera Culling Mask will receive hits.

## Comparison order

The two objects are compared in the correct way. Unity decides which one to draw later:

1. String `SortingGroup` from root down (respecting *Sort At Root*), compared at first level
   different fairies.
2. Sorting layer, then *Order in Layer*, then z position.
3. Tied all: the child object receives before the containing object; object has
    `SpriteRenderer` pre-received object is not available.
4. Still tied: Unity does not define the drawing order for this case, so the function returns 0.
   Set different *Order in Layer* to identify.

The comparison function can be reused for other purposes:

 ```csharp
// negative if a is drawn after b (a is on top)
int order = RenderOrder2DRaycaster.Compare(a.transform, b.transform);
``` 

## Use with other UI or raycaster

Dev uses UI Screen Space Camera or World Space to set Canvas with `GraphicRaycaster` 
In a separate hierarchy with Camera containing `RenderOrder2DRaycaster` , then assign that Camera
 `Canvas.worldCamera` . Raycasters still share the same camera. With camera priority and
sorting layer/order equally, the closer UI hit is considered before the rear collider;
The order of colliders still follows the renderer and SortingGroup.

Dev gets error `require separate hierarchy roots` when a raycaster is active
share root with `RenderOrder2DRaycaster`. Take the Canvas outside of the Camera hierarchy
(i.e. set both as the scene's root objects) and keep the assigned camera. If an object
The common parent has raycaster, taking Canvas outside that parent branch. With other raycaster,
separation of similar hierarchy; Remove the raycaster if it has the same mission as this raycaster.
Dev needs to fix the configuration before receiving the event: if the query encounters a conflict, it will report an error
before adding hit collider. The test also applies when turning on or changing the raycaster parent
while running.

## Subclass is about to hit again

Dev overrides `Raycast` and rearranges hits after `base.Raycast` must update
 `RaycastResult.depth` (descending in new priority order) and `index` for hits
of this raycaster. Just reposition in `resultAppendList` or just record
 `index` is not enough: EventSystem compared sorting layer, sorting order, `depth` when together
root raycaster, then `distance` and finally `index` .

When moving a hit to another position to change the priority order, the dev takes the set with him
 `sortingLayer` , `sortingOrder` , `distance` of **target position** and `depth` and
 New `index`; holds object information, collision point/normal of the transferred hit.
If you keep the old object's sorting layer/order, those keys can still overcome `depth` 
and reverse the order you just sorted. Base records `depth = hitCount - i` , `distance` as
actual collision distance; subclass only replaces priority keys when intended
override the order of interactions, do not reinterpret them as physical distance.
