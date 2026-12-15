# SafeArea (temporary)

Dev UI uses `RiseOn.Utility.UI.SafeArea` to keep content away from notches, Dynamic Island, punch-hole and system bar follow Unity's safe area rectangle. This component is the temporary ** solution for Unity 6000.3**; When the project is upgraded to Unity 6.7, switch to it `UnityEngine.UI.SafeArea` of uGUI 2.6. [README package](../../README.md).

## Set container

Place the component on the child RectTransform of the Canvas Screen Space, stretching it to cover the parent. Keep the background and layer dark in the sibling to full screen. Use Canvas Overlay or Canvas Camera covers the entire window. The parent chain does not rotate or flip the axis; World Space and viewport camera is partly out of support scope. Don't place the component directly above the parent Canvas or on element where another layout group/ContentSizeFitter is controlling RectTransform. SafeArea gives permission to another driver; it regains rights when that driver is removed. Disabled edge holds parent boundary when panel slides; Only the edge applying the safe area will follow screen edge. With Widget, only select Top, the content remains the same width relative to the panel during a horizontal transition.

Select **Reference Orientation**, then enable edges in **Edges**. The directions are worked is set according to Reference Orientation and rotates according to the screen. For example, the Top edge of Portrait to Left in Landscape Left, Bottom in Portrait Upside Down and Right in Landscape Right. If you want to always avoid all four edges, select all.

`Edges` does not select any edges by default, `Alignment` does not select any axis, `ReferenceOrientation` is Portrait, corresponding to the initial value in the Unity source. With Widget bar, keep background full screen; attach SafeArea to the content container and only selects Top (according to the design reference direction).

**Alignment** reflects the larger inset to the opposite edge to center it. Shaft also rotates according to Reference Orientation. Component writes proportional anchors and removes offsets; CanvasScaler can use Constant Pixel Size, Scale With Screen Size or Constant Physical Size. Do not use the offsets of the SafeArea container itself to add distance design; add one inside to keep that padding.

## Nested Container

Edges that have been consumed by the active parent SafeArea will not be applied to children, including edges mirrored by Alignment. Intermediate stretch RectTransform can be set. When dad pointed selects Top and the child selects all four edges, the child keeps the parent's Top and applies the remaining safe area for other edges according to the parent dimension. Turn on/off edges, components or change parent updates in the next frame. Turning off the component releases control, keeping rect is currently available as a Unity component; If you want a layout without inset, set `Edges = 0` and `Alignment = 0` when the component is on.

Component reads `UnityEngine.Device.Screen` every frame so Device Simulator can provides safe area. It accepts safe rectangle changes, size and orientation, incl rotates 180° keeping the same size. With Unknown/AutoRotation (desktop example), direction is determined by the window ratio: horizontal is Landscape Left, the rest is Portrait. Value Reference Orientation must be one of four fixed directions.

## Switch to Unity 6.7 / uGUI 2.6

Dev upgraded Unity to check the project has `UnityEngine.UI.SafeArea`, then:

1. Record Edges, Alignment, Reference Orientation on prefab/scene and prefabs variant has override. Change the reference type in the script to `UnityEngine.UI.SafeArea` (or use alias when both namespaces are imported).
2. Remove the RiseOn component and add the Unity component on the same container. Reassign three prices value above; The enums keep the same name and bit value. Field serialize by RiseOn used lowerCamelCase; Unity uses `m_Edges`, `m_Alignment`, `m_ReferenceOrientation`. Don't just change script GUID in YAML: no automatic migration serialize.
3. Check each nested SafeArea string: Unity ** does not consume inset of parent**. Combine the containers use the same policy; If you need multiple components, turn off each edge in each child is applied, including the edge reflected by Alignment. The case of dividing edges between many the floor needs to check its bounds because Unity's calculation considers the parent as full screen.
4. Check the layout under Device Simulator and the real device, both horizontally and vertically. two vertical, CanvasScaler and scene/prefab override; remove the RiseOn style reference SafeArea remaining. Other utilities of Utility.UI can still be used.

Reference [component Unity](https://docs.unity3d.com/Packages/com.unity.ugui@2.6/manual/script-SafeArea.html) and [source Unity](https://github.com/Unity-Technologies/uGUI/blob/main/com.unity.ugui/Runtime/UGUI/UI/Core/SafeArea.cs). Simulation tests that check rectangle and lifecycle, do not verify the inset number of for each phone model or try replacing on a real device.
