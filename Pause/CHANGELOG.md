# Changelog

Installer and upgrader log, according to Keep a Changelog.

## [3.1.0] - 2026-12-23

- A wrong pause handler setup no longer stops Play Mode: it logs a warning that names the settings page.

## [3.0.2] - 2026-12-19

- Require Odin Inspector 4.1 with the `ODIN_INSPECTOR_4_1` define.

## [3.0.0] - 2026-12-18

- **Breaking:** Unity 6000.7.0f1 is now the minimum supported Editor version.
- **Breaking:** Core Pause now requires Core 8.0.0; no compatibility aliases are provided.

## [2.0.0] - 2026-12-16

- Expose existing pause handler checks as read-only setup issues without constructing handlers.

- Rename the package family and repository from Utility to Core: use `com.riseon.core` package IDs and `RiseOn.Core` namespaces/assemblies, including subpackages. Update manifests, Git URLs and assembly references. No old-identity compatibility aliases are provided.

### Changed

- Show the unique custom pause handler as a script field supporting ping and open; retain default and ambiguous-handler diagnostics.

- Breaking migration: replace `com.riseon.core.pause` with `com.riseon.core.pause@2.0.0`, change `RiseOn.Core.Pause` namespace and assembly references to `RiseOn.Core.Pause`, and upgrade the Core dependency to `com.riseon.core@7.0.0`. Regenerate pause-handler registration after updating handler references; no compatibility aliases are provided.

## [1.0.5] - 2026-12-11

- The pause-handler generator no longer inserts a linker assembly attribute, so multiple RiseOn generators can run in one assembly without duplicates.
- Consumers do not need to declare `AlwaysLinkAssembly`; remove any temporary consumer declaration after upgrading to this version.
- Pause generator and analyzer contracts now use Roslyn symbol identity for seams, framework types, and required members instead of rendered type names.



## [1.0.3] - 2026-12-09

- Dev installs Utility at least 5.1.3 for extensions used in the module.

## [1.0.2] - 2026-12-06

### Fix

- Dev installs with Audio using existing AudioPauseHandler and handler template, does not add second handler causing PAUSE002; Developers only use Utility.Pause to write their own audio adapter.
- Reviewer runs the default PlayMode test with isolated state, even if the project has Audio installed and an audio adapter is registered.
- Installer using Utility 5.1.1 has been tested with the same package; The pause and PAUSE004 APIs remain the same.

## [1.0.1] - 2026-12-05

### Fix

- Maintainer running fixture ScriptReload checks both default and custom output paths with deprecated getter `#else`; File names and gameplay/audio recovery checks remain the same.

## [1.0.0] - 2026-12-04

### Added

- Provides two independent seam pauses for gameplay and audio; Pause works on all platforms, EditorPause only takes effect in Editor.
- Hold request with IDisposable, restore after last handle and disable old Play session handle, even when disabling domain reload.
- Register one realization per seam using source generator; Block invalid or duplicate implementations before Play/build, warn about direct recording of timeScale/listener.
- Provide Project Settings > RiseOn > Pause page to see implementation and try pausing in Play.


### Fix

- Dev fixes script in Play to restore gameplay/audio state before assembly reload and reuse pre-generated handler registration after reload; The owner needs to pause to get a new handle.
- Dev catches OnResume error can safely take new request: Disposing consumed handle does not drop new request. Error checking status before release can still be corrected and then try Dispose again.
- Dev browsing the repo found Pause with dependencies and separate tags in the original README.
