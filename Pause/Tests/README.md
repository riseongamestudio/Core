# Check pause lifetime

Reviewer added `com.riseon.core.pause` to `testables` in the project manifest to try and install Odin, then run Unity Test Runner EditMode and PlayMode with the filter `RiseOn.Core.Pause.Tests` .

EditMode checks default, paused values, nested/independent handles, repeated Dispose, reset and old handles, factory/transition errors, fixed registration and reentrancy. The reviewer isolates the default state before each PlayMode test so as not to inherit the handler registered by the Audio package. PlayMode checks the lifetime of frames and resets the session with the static state alive. The separate Roslyn suite in Generator~/Tests tests the built-in registration and analyzer.

Reviewer checks compile player with Unity for Android/iOS; DLL Editor cannot access player results. No Odin, just obvious requirements error. The adapter's native/interrupt runtime belongs to the package that owns the adapter.

[About main README](../README.md).
