# Core.UI verification

Use Unity 6000.7.0f1 or newer, Odin Inspector and Unity Test Framework. Include `com.riseon.core.ui` in the project's `testables` and enable `ODIN_INSPECTOR_4_1` for the test platform. Run the `RiseOn.Core.UI.Tests` EditMode and PlayMode assemblies through the official package tooling in an isolated project.

Core.UI 4 removed its temporary SafeArea implementation and its synthetic EditMode/PlayMode suite. Those removed tests do not certify the native `UnityEngine.UI.SafeArea` implementation. See the [migration guide](../Runtime/SafeArea/README.md) for nested layout and animation constraints. UI's `NativeSafeAreaPrefabTests` checks shipped serialized policies and full-screen ancestry; those assertions do not prove device cutout behavior.

`IconRenderingTests` renders UI Toolkit/uGUI icons into textures. It requires a graphics device and is ignored with the Null device. Source checks or a successful compile do not establish pixel acceptance.

Source-only verification has not executed Unity runtime, Device Simulator, Android/iOS cutout layouts, partial camera viewports or rendered pixel checks. Validate the required runtime and visual cells on the adopted candidate before claiming those acceptance results.
