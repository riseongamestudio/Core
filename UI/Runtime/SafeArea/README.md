# Safe area migration

## Switch to UnityEngine.UI.SafeArea

Core.UI 4 removes the temporary RiseOn component. Unity 6000.7.0f1 includes the native component in uGUI 2.7.0. The UI package root and its samples already use it.

Before upgrading a custom prefab, record its Reference Orientation, Edges, Alignment and enabled state. Replace the old component with **Safe Area** from Unity UI, reapply those values and update serialized fields and script references to `UnityEngine.UI.SafeArea`. Remove the old component and verify that no scripts are missing.

Use one stretched, full-screen content container per branch. Native Safe Area does not consume an ancestor's insets or clamp an animated parent to the screen. Keep full-bleed backgrounds outside the container. Animate a child inside it when the safe bounds must stay stationary. Check portrait and landscape layouts with simulated cutouts.
