# Check Utility.UI

Maintainer installs Odin, Unity Test Framework 1.6 and more `"testables": ["com.riseon.utility.ui"]` try in the project manifest. Turn on `ODIN_INSPECTOR` for the platform under test. Run Test Runner in EditMode and PlayMode, filter `RiseOn.Utility.UI.Tests`, or use Unity batchmode:

```text
Unity.exe -batchmode -nographics -projectPath <project-copy> -runTests -testPlatform EditMode -testFilter RiseOn.Utility.UI.Tests -testResults <edit.xml> -logFile <edit.log>
Unity.exe -batchmode -nographics -projectPath <project-copy> -runTests -testPlatform PlayMode -testFilter RiseOn.Utility.UI.Tests -testResults <play.xml> -logFile <play.log>
```

Notch, Dynamic Island and punch-hole simulation test using synthetic rect, both vertical/horizontal, all edge combinations, remap orientation, rotate 180° same size, resize and safe rect, Alignment, Undo/serialize, yield driver, enable/disable, change parent and parent-child chain. Test that both edges are turned off when the parent panel slides horizontally/vertically, Alignment reflects, inset was consumed by the parent via the motion bridge and Unity found the internal custom editor. PlayMode checks polling via frame, bounds Canvas Camera and CanvasScaler modes (both Match Width Or Height, Expand, Shrink). Do not use reflection to simulate Screen.

Real device, Device Simulator UI and partial viewport camera are not certified is received by these tests. When upgrading uGUI, see the migration instructions in the SafeArea README.

The maintainer checked the icon with graphics enabled (unchecked `-nographics`) in PlayMode. `IconRenderingTests` render UI Toolkit/uGUI to texture, check alpha 0.5 at the intersection and middle of the branch of Close, Clock, ArrowUp/Down/Right, MoveVertical on light/dark background. This test is marked Ignore when using graphics device Null; the maintainer must run a graphics pass to verify pixels.
