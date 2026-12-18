# EditorPauseHandler

[← RiseOn.Core](../../README.md)

Stop the game in Editor at the exact moment Unity stops: when a full-screen ad appears
image, or iOS ATT popup. On the machine, the operating system or SDK stops the entire Unity loop;
In the Editor no one does that, so the packs are called `IEditorPauseHandler` .

## Pack called

 ```csharp
IEditorPauseHandler.Pause();    // the thing that stopped the game just appeared
IEditorPauseHandler.Resume();   // it is closed
``` 

- Each `Pause()` comes with a `Resume()`. Nested calls are counted: the game stops at
   first `Pause()` and run again at last `Resume()`, as when the ATT popup pops up
  while the ad is showing.
- Besides the Editor, the two functions do nothing, because the machine stops automatically. RiseOn packs (see list
  below) is only called in the Editor, so calls that reach outside the Editor are from the game: the function prints a warning, once
  every run.
- Only call from Unity thread.

Pack calling: `com.riseon.ads` (full-screen ad sequence) and `com.riseon.consent` 
(fake ATT popup in Editor).

## The game defines how to stop

If the game doesn't have its own layer, `Pause()` returns `Time.timeScale` to 0 and stops the sound.
( `AudioListener.pause` ), `Resume()` returned as before. A game that "stops" is another matter,
For example, if the clock automatically counts with real time, then write a class that implements `IEditorPauseHandler`:

 ```csharp
public sealed class GameEditorPauseHandler : IEditorPauseHandler {
    void IEditorPauseHandler.OnPause()  => GameClock.Frozen = true;
    void IEditorPauseHandler.OnResume() => GameClock.Frozen = false;
}
``` 

- `OnPause` and `OnResume` are `protected`, so the class installs them explicitly and only
   `IEditorPauseHandler` can call. The class does not need to be `partial` , and should be `class` : generator
  only search for `class` , a `record` or `struct` setting this interface is ignored.
- The source generator of the pack finds this class and generates code to register it when entering Play, only in
  Editor. No need to call anything else.
- The game's class completely replaces the default method: if you want to still have `timeScale` set to 0, do it yourself in
   `OnPause` .
- The class is compiled into the build, but no one creates it on the computer. The class uses API's
   `UnityEditor` should be wrapped in `#if UNITY_EDITOR`, otherwise the player build will fail.
  compile.compile.

Analyzer reports a compile error when:

| Code | When |
|---|---|
|  `RISEONUTILS001` | Classes that install `IEditorPauseHandler` that cannot be created by pack: abstract, generic, nested in another class, or do not have a parameterless constructor accessible from a class in the same assembly: `public` , `internal` or `protected internal` |
|  `RISEONUTILS002` | There is more than one class implementing `IEditorPauseHandler` , in the same assembly or referenced assembly |
|  `RISEONUTILS003` | A legacy interface `IEditorPauseHandler` |

Developers with handlers in independent assemblies must maintain exactly one handler for the project.
If two callbacks register the same Play, `Register` throws error `RISEONUTILS002` first
when overriding factory. Dev fixes duplicate classes; pack doesn't pick a class over dev.
