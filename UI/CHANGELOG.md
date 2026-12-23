# Change log

Any significant changes to `com.riseon.core.ui` are noted here. Format according [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), numbered according to [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [3.0.6] - 2026-12-23

- Fixed: the package compiles in a project that does not have uGUI; it is now a declared dependency.

## [3.0.5] - 2026-12-19

- Fix the invalid JSON trailing comma in the Core UI package metadata.

## [3.0.1] - 2026-12-19

- Require Odin Inspector through the single `ODIN_INSPECTOR_4_1` define.



- **Breaking:** Unity 6000.7.0f1 is now the minimum supported Editor version.
- **Breaking:** Remove `RiseOn.Core.UI.SafeArea` and its script GUID. Replace custom scene/prefab components with `UnityEngine.UI.SafeArea` from uGUI 2.7.0 before updating. Serialized field names and nested/animated-parent behavior differ; follow the SafeArea migration guide. The removed synthetic tests do not validate the native component.

## [3.0.0] - 2026-12-16

- Resolve the renamed Core UI test assemblies in both Edit Mode and Play Mode.

- Rename the package family and repository from Utility to Core: use `com.riseon.core` package IDs and `RiseOn.Core` namespaces/assemblies, including subpackages. Update manifests, Git URLs and assembly references. No old-identity compatibility aliases are provided.

### Added

- A dedicated ancestor-mask registration for animated or pooled surfaces. Owner alpha and interaction state stay separate from the global visibility gate; unsupported ancestry and ignore-parent paths are rejected before registration.

### Changed

- Breaking migration: replace `com.riseon.core.ui` with `com.riseon.core.ui@3.0.0`, change `RiseOn.Core.UI` namespace and assembly references to `RiseOn.Core.UI`, and upgrade the Core dependency to `com.riseon.core@7.0.0`. Rename `ImageUtils` calls to `ImageUtility`; register animated surfaces through the dedicated ancestor-mask ownership API so global visibility does not overwrite owner alpha or interaction state. No compatibility aliases are provided.

## [2.1.2] - 2026-12-09

- Dev installs Utility at least 5.1.3 for extensions used in the module.

## [2.1.1] - 2026-12-07

### Dependency

- Dev installs Utility 5.1.1 from the registry to use the same integration that was compiled and tested in this round.

## [2.1.0] - 2026-12-05

### Added

- Dev needs uGUI icon using `IconGraphic` with `IconShape`, `color` and `DiskColor`; shader reads Core paths, pixel-wise anti-aliasing and supports Mask/RectMask2D.
- Dev installs Core **4.2.0** from registry to use common icon set; UI adds compatible API, so the release uses minor version **2.1.0**.

### Check

- Maintainer runs PlayMode test with graphics to compare alpha at intersection and the middle of the UI Toolkit/uGUI icon branch on a light/dark background.

## [2.0.0] - 2026-12-04

### Added

- Dev places `SafeArea` on stretchable content container to avoid safe area in each edge, Reference Orientation and Alignment correspond to uGUI 2.6 component. Poll `UnityEngine.Device.Screen` each frame receives both 180° rotation and resizing; proportional anchors are available with CanvasScaler modes.
- SafeArea consumes inset that has been applied, including Alignment; remaining edges calculated according to the parent's screen portion. There is an EditMode/PlayMode test that simulates the device, lifecycle, nesting, driver, serialization and CanvasScaler.
- README clearly states the temporary component for Unity 6000.3 and how to replace it with `UnityEngine.UI.SafeArea` when upgrading to Unity 6.7, including prefab override and nesting notes.

### Fix

- SafeArea keeps the disabled edge according to the parent panel boundary when the panel slides, even when Edges and Alignment is all 0. Only effective edges that have not been consumed by the parent are converted from screen to parent rect; The edge reflected by Alignment is still applied.
- Test EditMode/PlayMode to check the sliding panel in two horizontal/vertical directions, Top and not selected edge, Alignment, motion bridge and Unity find custom editor of RaycastBlocker.

### Change

- `RaycastBlockerEditor` is an internal part (`internal`). This is a recommended API change upgraded major version; Unity still chooses its own Inspector for `RaycastBlocker`. Dev does private editor needs to inherit `UnityEditor.UI.GraphicEditor` and register CustomEditor for your component, instead of referencing or inheriting the package's internal editor.

- Depends on `com.riseon.core` to 4.0.2, latest Utility 4 on RiseOn registry at 2026-12-04. Devs using projects installed locally/git need to allow resolve Utility 4; Other packs using Utility also need to be compatible with API Utility 4.

## [1.1.0] - 2026-12-03

### General synchronization

- Maintainers use the launcher, checklist and lint/release workflow along with UPM revisions with SHA/digest checks. Dev runs `python tools/riseon.py check` according to CONTRIBUTING; The source repo holds tooling outside the archive package.

- The user looks up the source repository from the metadata package and installs the correct version of the manifest in the README example. Maintainers check C# bytes in worktree, Git blob and archive before release; version remains the same until release.

### Maintenance

- Maintainers exporting tarballs from subfolders retain source format thanks to each package's attributes; Document links between packages use independent URLs.

- Maintainer receives metadata repository in correct directory and C# source has BOM, CRLF, no last newline; The installation documentation uses the version in the manifest.

### Added

- Dev inheriting RebuildLayoutFixer can override Update; Call base.Update to keep the layout editing operation.

### Change

- Helper waits for layout in the next frame in Start; The child document holds instructions for choosing when to rebuild.

## [1.0.6] - 2026-11-20

### Change

- Need Unity 6000.3, the version being used for development: `package.json` records `unity` , so Package Manager does not install the package into the older Unity project.
- RiseOn dependency on sister release: `com.riseon.core` 1.0.18.

## [1.0.5] - 2026-10-21

### Change

- Inspector of `RaycastBlocker` removed the Script box, leaving only *Raycast Target* and *Raycast Padding*.

## [1.0.4] - 2026-10-21

### Fix

- `RaycastBlocker` required `CanvasRenderer`. UGUI 2.0 only adds this component when Graphics is needed, so the disabled blocker is in a prefab that doesn't have it, and Prefab Mode doesn't consider that prefab a UI.

### Added

- Inspector of `RaycastBlocker` only shows *Raycast Target* and *Raycast Padding*, omitting Color and Material because the blocker doesn't draw anything. Located in new assembly `RiseOn.Core.UI.Editor`.

## [1.0.3] - 2026-10-14

### Added

- `RaycastBlocker`: transparent area receives raycast but does not draw anything, to block click-down of elements behind.

### Change

- Display name in Package Manager to `RiseOn Core UI`.

## [1.0.2] - 2026-09-25

### Fix

- Pack uses Odin itself so it has its own assembly `RiseOn.Core.UI.Requirements`: missing Odin Inspector, or missing define `ODIN_INSPECTOR_4_1` on the selected platform, an error is reported stating that this pack requires Odin.

## [1.0.1] - 2026-09-25

### Fix

- Assemblies using Odin add `defineConstraints: ODIN_INSPECTOR_4_1`: without Odin, they is ignored, and the error interpretation lies at `RiseOn.Core.Requirements`.
- Minimum dependencies `com.riseon.core` 1.0.1.

## [1.0.0] - 2026-09-23

### Added

- `AspectRatioFitterElement`: layout element keeps aspect ratio in layout group.
- `RebuildLayoutFixer`: force layout to rebuild when enabled.
- `ImageUtility` (`SetColorR/G/B/A`, `SetColor(index, value)`).
- UniTask dependency (`com.cysharp.unitask` 2.5.11), used to wait for frames in `AspectRatioFitterElement`.
