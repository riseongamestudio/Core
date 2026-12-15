# Change log

Any significant changes to `com.riseon.utility.renderers` are noted here. Format according to [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), numbered according to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed

- Breaking rename for `com.riseon.utility.renderers@2.0.0`: use `com.riseon.utility.renderers`, `RiseOn.Utility.Renderers`, and the package-segment Sdk name (`UtilityRenderersSdk` when the pack exposes Boot). Replace XxxUtility with XxxUtility; update assembly references and singular RiseOn settings/resource paths together. No compatibility aliases are provided.




## [1.1.3] - 2026-12-09

- Dev installs Utility at least 5.1.3 for extensions used in the module. Dev inherits RenderOrder2DRaycaster to read depth/index update rules and priority key sets when reordering hits.

## [1.1.2] - 2026-12-07

### Dependency

- Dev installs Utility 5.1.1 from the registry to use the same integration that was compiled and tested in this round.

## [1.1.1] - 2026-12-03

### Fix

- Dev uses RenderOrder2DRaycaster with UI Screen Space Camera or World Space to get actual hit distance and sorting layer/order of original SortingGroup in effect; With raycasters having their own root hierarchy, the closer UI beats the back collider when the camera priority and sorting metadata are equal; depth holds collider/SortingGroup order. Devs with a Canvas or other raycaster in the same root hierarchy will receive an error before adding a hit collider: move that Canvas/raycaster out of the common hierarchy and keep the assigned camera intact.

## [1.1.0] - 2026-12-03

### General synchronization

- Maintainers use the launcher, checklist and lint/release workflow along with UPM revisions with SHA/digest checks. Dev runs `python tools/riseon.py check` according to CONTRIBUTING; The source repo holds tooling outside the archive package.

- The user looks up the source repository from the metadata package and installs the correct version of the manifest in the README example. Maintainers check C# bytes in worktree, Git blob and archive before release; version remains the same until release.

### Maintenance

- The helper read maintainer has only one owner right at the end of that function in raycaster, RendererExt, RendererAnchorer and SpriteRendererExt; static local receives context/data via parameter and keeps guard editor when compiling Player.

- Maintainers exporting tarballs from subfolders retain source format thanks to each package's attributes; Document links between packages use independent URLs.

- Maintainer receives metadata repository in correct directory and C# source has BOM, CRLF, no last newline; The installation documentation uses the version in the manifest.

### Added

- Dev inherits RendererExt/RendererAnchorer with protected virtual hook for lifecycle; override must call base.

### Fix

- Dev override LateUpdate/OnDisable of RendererExt has same hook in Editor and Player; Editor processing only runs in the Editor.

- SpriteMaskExt flips the child renderer and only scales the user to the parent once.
- SpriteRendererAnchorer uses bounds that have reflected the flip, keeping the anchor true to the eccentric pivot.
- RendererExt returns the hideFlags bits it adds when the renderer is changed, disabled, or removed.
- Raycaster uses rays for Camera perspective/orthographic and assigns Event Mask to Camera Culling Mask.
- Package declares direct dependencies on uGUI and physics2d; The project is installed separately and receives the full assembly.

## [1.0.5] - 2026-11-20

### Change

- Need Unity 6000.3, the version being used for development: `package.json` records `unity` , so Package Manager does not install the package into the older Unity project.
- RiseOn dependency on sister release: `com.riseon.utility` 1.0.18.

## [1.0.4] - 2026-11-20

### Change

- Inspector of `RendererExt`: its field is the *Renderer* section like the RiseOn settings page; missing report child renderer and non-child renderer are directly equal to `HelpBoxUtility`, the edit button is in the box. Needs `com.riseon.utility` 1.0.15.

## [1.0.3] - 2026-10-14

### Change

- The name displayed in Package Manager is `RiseOn Utility Renderers`, to avoid confusion with another package also named `Utility`.

## [1.0.2] - 2026-09-25

### Fix

- Pack uses Odin itself so it has its own assembly `RiseOn.Utility.Renderers.Requirements`: missing Odin Inspector, or missing define `ODIN_INSPECTOR` on the selected platform, an error is reported stating that this pack requires Odin.

## [1.0.1] - 2026-09-25

### Fix

- Assemblies using Odin add `defineConstraints: ODIN_INSPECTOR`: without Odin, they is ignored, and the error interpretation lies at `RiseOn.Utility.Requirements`.
- Minimum dependencies `com.riseon.utility` 1.0.1.

## [1.0.0] - 2026-09-23

### Added

- `SpriteRendererAnchorer`, `SpriteMaskAnchorer`: snap anchor point on another renderer frame.
- `SpriteRendererExt`, `SpriteMaskExt`: override pivot, adjust child renderer from parent object.
- `RenderOrder2DRaycaster`: 2D raycaster for EventSystem in drawing order.
- `SpriteRendererUtility` (`SetColorR/G/B/A`, `SetColor(index, value)`).
