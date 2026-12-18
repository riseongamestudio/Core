# SafeArea (temporarily)

Dev UI uses `RiseOn.Core.UI.SafeArea` to keep content away from notches, Dynamic Island,
punch-hole and system bar follow Unity's safe area rectangle. This component
is a **temporary solution for Unity 6000.3**; When the project is upgraded to Unity 6.7, switch to it
 `UnityEngine.UI.SafeArea` of uGUI 2.6. [README package](../../README.md).

## Place container

Place the component on the child RectTransform of Canvas Screen Space, stretching it to cover the parent.
Keep the background and layer dark in the full-screen sibling. Use Canvas Overlay or Canvas Camera
Covers the entire window. The parent chain does not rotate or flip the axis; World Space and viewport camera
part is not within the scope of support. Don't place the component directly above the parent Canvas or
on the element where another layout group/ContentSizeFitter is controlling the RectTransform.
SafeArea cedes rights to another driver; it regains rights when that driver is removed.
The muted edge holds the parent boundary when the panel slides; Only the edge applying the safe area will follow
screen border. With Widget, only select Top, the content remains the same width according to the panel
in horizontal transition.

Select **Reference Orientation**, then enable edges in **Edges**. The directions are worked
Set according to Reference Orientation and rotate automatically according to the screen. For example, the Top edge of
Portrait to Left in Landscape Left, Bottom in Portrait Upside Down and Right in
Landscape Right. If you want to always avoid all four edges, select all.

 By default `Edges` does not select any edges, `Alignment` does not select any axis,
 `ReferenceOrientation` is Portrait, corresponding to the initial value in the Unity source.
With the Widget bar, keep the background to full screen; attach SafeArea to the content container and
select Top only (following the design's reference direction).

**Alignment** reflects the larger inset to the opposite edge to center it. Shaft also
rotate according to Reference Orientation. Component writes proportional anchors and removes offsets;
CanvasScaler can use Constant Pixel Size, Scale With Screen Size or Constant
Physical Size. Do not use the offsets of the SafeArea container itself to add distance
design; add one inside to keep that padding.

## Nested containers

Edges that have been consumed by the active parent SafeArea will not be applied to children, including edges
reflection by Alignment. Intermediate stretch RectTransform can be set. When dad pointed
select Top and the child selects all four edges, the child keeps the parent's Top and applies the remaining safe area
for other edges according to the parent dimension. Turn on/off edges, components or change parent
Updated in the next frame. Turning off the component releases control, keeping rect
currently as Unity component; If you want a layout without inset, set `Edges = 0` and
 `Alignment = 0` when the component is on.

Component reads `UnityEngine.Device.Screen` every frame so Device Simulator can
Provide safe area. It accepts safe rectangle changes, size and orientation, incl
Rotate 180° keeping the same size. With Unknown/AutoRotation (desktop example), direction
is determined by the window ratio: horizontal is Landscape Left, the rest is Portrait. Value
Reference Orientation must be one of four fixed directions.

## Switch to Unity 6.7 / uGUI 2.6

Dev raises Unity to check if the project has `UnityEngine.UI.SafeArea` , then:

1. Record Edges, Alignment, Reference Orientation on prefab/scene and prefabs
   variant has override. Change the reference type in the script to `UnityEngine.UI.SafeArea` 
   (or use alias when both namespaces are imported).
2. Remove the RiseOn component and add the Unity component on the same container. Reassign three prices
   value above; The enums keep the same name and bit value. Field serialize by RiseOn used
   lowerCamelCase; Unity uses `m_Edges` , `m_Alignment` , `m_ReferenceOrientation` .
   Don't just replace the script's GUID in YAML: there's no automatic migration serialization.
3. Search each nested SafeArea string: Unity **does not consume the parent's inset**. Combine the
   containers use the same policy; If you need multiple components, turn off each edge in each child
   pressure, including the edge reflected by Alignment. The case of dividing edges between many
   The floor needs to check its bounds because Unity's calculation considers the parent as full screen.
4. Check the layout under Device Simulator and the real device, both horizontally and vertically
   two vertical, CanvasScaler and scene/prefab override; remove the RiseOn style reference
   SafeArea remaining. Other utilities of Utils.UI can still be used.

Reference [component Unity]( https://docs.unity3d.com/Packages/com.unity.ugui@2.6/manual/script-SafeArea.html )
and [source Unity]( https://github.com/Unity-Technologies/uGUI/blob/main/com.unity.ugui/Runtime/UGUI/UI/Core/SafeArea.cs ).
The simulation tests check the rectangle and lifecycle, but do not verify the inset number of
each phone model or replace and try on a real device.
