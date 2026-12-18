# IAudioPauseHandler

Dev writes an adapter to read this contract with [main README](../../README.md).

`Pause()` and `EditorPause()` share the same seam lifetime in the Editor; In addition to Editor, only `Pause()` affects the status. Each caller holds and Dispose its own handle. The value `AudioListener.pause` is saved on the first request and restored on the last request when using the default, even if the original value is paused.

Dev installs RiseOn Audio using the handler provided by Audio, without adding a second implementation; caller holds `IAudioPauseHandler.Pause()` and Dispose when finished. Dev only writes adapters when Audio is not installed.

Adapter completely replaces the default behavior of seam; The adapter keeps the system state by itself, does not create an additional pause counter. `IsPaused` indicates a live request, including the late start party. The audio adapter is responsible for freezing playback/fade/delay; This pack only manages lifetime and default listeners.

Dev explicitly implements `OnPause`/`OnResume`, keeps callbacks synchronous on the main thread, does not get/drop handles during transitions. Reset the resume session to the state it held before dropping the instance and disable the old handle. Constructor/callback exception is thrown; Do not switch to default to cover errors.
