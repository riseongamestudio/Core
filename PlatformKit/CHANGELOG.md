# Changelog

## [4.1.0] - 2026-12-23

- Add `PlatformAlert.ShowAsync`, which can be canceled, and `PlatformAlert.Dismiss`.
- Alerts can offer more than three actions, listed one under another, and an action can be disabled.
- Add `PlatformAppearance.IsDark`.
- iOS: an alert opened over another alert or an SDK screen is no longer lost; it opens on top, as on Android. It waits for a screen that is still opening or closing, and shows again when a screen under it closes before the player answers.
- Requires UniTask.

## [4.0.0] - 2026-12-23

- **Breaking:** the settings field "Customization prefab" is now "Custom Sheet View" (`customSheetView`); assign it again.
- The sheet labels are player text: set them on the settings page, or assign `PlatformSheet.BackText` / `CloseText` and `PlatformListSheet.ScopeText` / `AllText` / `FriendsText` / `LoadingText` / `EmptyText` / `ErrorText`.
- A default alert action, an undefined action style and an undefined feedback cue throw `ArgumentException`.

## [3.0.3] - 2026-12-20

- Add headless typed settings create, validate, preview and apply actions with revision, ownership, stale-plan, no-op and readback guards.
- Keep PlatformKit settings creation scoped to the canonical project-owned Resources asset.

## [3.0.2] - 2026-12-19

- Require Odin Inspector through the single `ODIN_INSPECTOR_4_1` define.



- **Breaking:** Unity 6000.7.0f1 is now the minimum supported Editor version.

## [2.0.0] - 2026-12-16

- Report optional settings and invalid custom document prefabs through the shared issue service without changing build requirements.

- Rename the package family and repository from Utility to Core: use `com.riseon.core` package IDs and `RiseOn.Core` namespaces/assemblies, including subpackages. Update manifests, Git URLs and assembly references. No old-identity compatibility aliases are provided.

### Changed

- Use `com.riseon.core.platformkit@2.0.0` and the `RiseOn.Core.PlatformKit` namespace and assembly references. The public entry points are `PlatformAlert`, `PlatformBanner`, `PlatformMaterial`, `PlatformMotion` and `PlatformFeedback`; there is no Boot SDK. Create settings explicitly at `Assets/RiseOn/PlatformKit/Resources/PlatformKitSettings.asset`; older locations are not discovered or migrated.



- Document Android device validation for native-owned alert phases and separate pack-owned feedback, including Redmi service observations and their output limitations.

### Added

- Initial PlatformKit alerts, sheets, banners, scoped lists, approximate material, motion, feedback, Editor settings and native Android/iOS bridges.
- Regression tests for navigation-entry ownership, list snapshot/selection transitions, runtime settings and UI completion.

### Fixed

- Keep Android dark alert actions text-only by limiting filled dark buttons to sheet toolbars; preserve the selected list scope color.
- Keep the initial sheet content as a real root and retain separate content for repeated page names. Closed sheets remain terminal.
- Publish immutable list snapshots and synchronize both selected and empty selection states with UI Toolkit.
- Create settings only by explicit action at `Assets/RiseOn/PlatformKit/Resources/PlatformKitSettings.asset`; do not discover or migrate older locations.
