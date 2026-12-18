# Check Utils.UI

Maintainer installs Odin, Unity Test Framework 1.6 and more
 Try `"testables": ["com.riseon.core.ui"]` in the project manifest. Turn on
 `ODIN_INSPECTOR` for the platform under test. Run Test Runner in EditMode and PlayMode,
filter `RiseOn.Core.UI.Tests` , or use Unity batchmode:

 ```text
Unity.exe -batchmode -nographics -projectPath <project-copy> -runTests -testPlatform EditMode -testFilter RiseOn.Core.UI.Tests -testResults <edit.xml> -logFile <edit.log>
Unity.exe -batchmode -nographics -projectPath <project-copy> -runTests -testPlatform PlayMode -testFilter RiseOn.Core.UI.Tests -testResults <play.xml> -logFile <play.log>
``` 

Notch, Dynamic Island and punch-hole simulation testing using synthetic rect, both vertical/horizontal,
any combination of edges, remap orientation, rotate 180° same size, resize and safe rect,
Alignment, Undo/serialize, yield driver, enable/disable, change parent and parent-child chain.
Test that both edges are turned off when the parent panel slides horizontally/vertical, Alignment reflects,
inset was consumed by the father via the motion bridge and Unity found the internal custom editor.
PlayMode controls polling via frame, Canvas Camera bounds and CanvasScaler modes
(also Match Width Or Height, Expand, Shrink). Do not use reflection to simulate Screen.

Real device, Device Simulator UI and partial camera viewport are not certified
received by these tests. When upgrading uGUI, see the migration instructions in the SafeArea README.

The maintainer checked the icon with graphics enabled (unchecked `-nographics` ) in PlayMode.
 `IconRenderingTests` renders UI Toolkit/uGUI onto the texture, checking alpha tint 0.5
at the intersection and between the branches of Close, Clock, ArrowUp/Down/Right, MoveVertical
on light/dark background. This test is marked Ignore when using graphics device Null;
The maintainer must run a graphics pass to verify pixels.
