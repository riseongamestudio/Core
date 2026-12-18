# Check script reload in Play

The lifecycle maintenance developer runs this fixture in a separate test project using Unity batchmode with timeout. The `Tests~` folder is not automatically imported by Unity into the project using package.

1. Install Pause local, Utils and Odin into the project. Copy `PauseReloadChecks.cs` into `Assets/Editor` .
2. This document records the current behavior and integration contract.
3. Create runtime assembly `PauseReloadFixture` referencing `RiseOn.Core.Pause` , enable autoReferenced, gate `ODIN_INSPECTOR` and `PAUSE_RELOAD_FIXTURE` ; Copy `ReloadManagers.cs` into that assembly. Add define `PAUSE_RELOAD_FIXTURE` to the project and try again with the same entry point with separate log.
4. Check `r1-reload-default.txt` and `r1-reload-custom.txt` in the parent project directory: all three phases must be PASS, the Unity log has no Pause exception. Turn off define fixture when running the default suite again.

Fixture holds both seams through the actual reload request in Play. Before the domain disappears, the cleanup check fixture restores 0.4/false and the old Dispose handle does not drop new requests. The first callback after reload checks the registered custom factory, is still lazy, receives exactly one pause/resume pair and restores the state after the new acquire/dispose. Probe uses two separate sessions for default and custom, does not register handlers with reflection.
