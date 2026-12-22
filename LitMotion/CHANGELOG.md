# Change log

Any significant changes to `com.riseon.core.litmotion` are noted here. Format according [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), numbered according to [Semantic Versioning](https://semver.org/).

## [4.1.0] - 2026-12-23

- `EaseExt.Evaluate` throws `ArgumentException` for NaN or infinite progress.

## [4.0.4] - 2026-12-19

- Require Odin Inspector 4.1 through `ODIN_INSPECTOR_4_1`.

## [4.0.0] - 2026-12-17

- **Breaking:** Unity 6000.7.0f1 is now the minimum supported Editor version.

## [3.0.0] - 2026-12-16

- Rename the package family and repository from Utility to Core: use `com.riseon.core` package IDs and `RiseOn.Core` namespaces/assemblies, including subpackages. Update manifests, Git URLs and assembly references. No old-identity compatibility aliases are provided.

### Changed

- Breaking migration: replace `com.riseon.core.litmotion` with `com.riseon.core.litmotion@3.0.0`, change `RiseOn.Core.LitMotion` namespace and assembly references to `RiseOn.Core.LitMotion`, and upgrade the Core dependency to `com.riseon.core@7.0.0`. `EaseExt` remains the module entry point; no Boot SDK or compatibility alias is added.

### Fix

- Dev tweaked `EaseExt` in the Inspector to see that the following rows keep the correct indentation when the Ease or Curve field exits the GUI prematurely.

### Dependency

- Install `com.riseon.core@7.0.0` when using this module.

## [2.0.2] - 2026-12-09

- Dev installs Utility at least 5.1.3 for extensions used in the module.

## [2.0.1] - 2026-12-07

### Dependency

- Dev installs Utility 5.1.1 from the registry to use the same integration that was compiled and tested in this round.

## [2.0.0] - 2026-12-03

### API changes and upgrades

- Dev upgrade to next LitMotion major does not reference EaseExtDrawer changed to internal; Declare the EaseExt field so that Odin can choose the drawer itself. The EaseExt API and serialize data remain the same.

## [1.1.1] - 2026-12-03

### General synchronization

- Maintainers use the launcher, checklist and lint/release workflow along with UPM revisions with SHA/digest checks. Dev runs `python tools/riseon.py check` according to CONTRIBUTING; The source repo holds tooling outside the archive package.

- The user looks up the source repository from the metadata package and installs the correct version of the manifest in the README example. Maintainers check C# bytes in worktree, Git blob and archive before release; version remains the same until release.

### Maintenance

- Maintainers exporting tarballs from subfolders retain source format thanks to each package's attributes; Document links between packages use independent URLs.

- Maintainer receives metadata repository in correct directory and C# source has BOM, CRLF, no last newline; The installation documentation uses the version in the manifest.

### Fix

- Dev reading IntelliSense receives full curve description of EaseExt; The API and serialize data remain the same.

## [1.1.0] - 2026-12-01

### Added

- `new EaseExt(ease, curve)`: set the curve used when easing to `CustomAnimationCurve`, replace gives curve `EaseInOut` that `new EaseExt(ease)` pre-assigned.

## [1.0.2] - 2026-11-26

### Change

- RiseOn dependency on sister release: `com.riseon.core` 2.0.0.

### Fix

- The `EaseExt` field label truncates to one line with "..." in narrow windows instead of overflowing.

## [1.0.1] - 2026-11-20

### Change

- Need Unity 6000.3, the version being used for development: `package.json` records `unity` , so Package Manager does not install the package into the older Unity project.
- RiseOn dependency on sister release: `com.riseon.core` 1.0.18.

## [1.0.0] - 2026-10-29

### Added

- `EaseExt`: a LitMotion `Ease`, or a self-drawn `AnimationCurve` when selected `CustomAnimationCurve`. Odin's Inspector draws on one line; The curve box only shows the same row, splits the value column in half, when selecting `CustomAnimationCurve`.
