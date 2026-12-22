# Change log

Any significant changes to `com.riseon.core.renderer` are noted here. Format according to [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), numbered according to [Semantic Versioning](https://semver.org/).

## [2.1.0] - 2026-12-23

- Document that anchorers place once in Play mode unless *Disable On First Enable* is off.

## [2.0.2] - 2026-12-19

- Require Odin Inspector through the single `ODIN_INSPECTOR_4_1` define.



- **Breaking:** Unity 6000.7.0f1 is now the minimum supported Editor version. UPM resolves the Sprite Mask module directly.

## [2.0.0] - 2026-12-16

- On Unity 6000.7 and newer, compile the two SpriteMask adapters only when the Sprite Mask module is enabled. Unity 6000.3 keeps both adapters without an extra package.

- Rename the package family and repository from Utility to Core: use `com.riseon.core` package IDs and `RiseOn.Core` namespaces/assemblies, including subpackages. Update manifests, Git URLs and assembly references. No old-identity compatibility aliases are provided.

### Changed

- The package folder, package ID, namespace and assemblies use the singular `Renderer`: `Renderer`, `com.riseon.core.renderer`, and `RiseOn.Core.Renderer`. Update manifests, Git subfolder URLs and assembly references; no plural compatibility package or namespace is provided.

- Breaking migration: replace `com.riseon.core.renderer` with `com.riseon.core.renderer@2.0.0`, change `RiseOn.Core.Renderer` namespace and assembly references to `RiseOn.Core.Renderer`, and upgrade the Core dependency to `com.riseon.core@7.0.0`. Rename `SpriteRendererUtils` calls to `SpriteRendererUtility`; no compatibility aliases are provided.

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
- RiseOn dependency on sister release: `com.riseon.core` 1.0.18.

## [1.0.4] - 2026-11-20

### Change

- Inspector of `RendererExt`: its field is the *Renderer* section like the RiseOn settings page; missing report child renderer and non-child renderer are directly equal to `HelpBoxUtility`, the edit button is in the box. Needs `com.riseon.core` 1.0.15.

## [1.0.3] - 2026-10-14

### Change

- The name displayed in Package Manager is `RiseOn Core Renderer`, to avoid confusion with another package also named `Utility`.

## [1.0.2] - 2026-09-25

### Fix

- Pack uses Odin itself so it has its own assembly `RiseOn.Core.Renderer.Requirements`: missing Odin Inspector, or missing define `ODIN_INSPECTOR_4_1` on the selected platform, an error is reported stating that this pack requires Odin.

## [1.0.1] - 2026-09-25

### Fix

- Assemblies using Odin add `defineConstraints: ODIN_INSPECTOR_4_1`: without Odin, they is ignored, and the error interpretation lies at `RiseOn.Core.Requirements`.
- Minimum dependencies `com.riseon.core` 1.0.1.

## [1.0.0] - 2026-09-23

### Added

- `SpriteRendererAnchorer`, `SpriteMaskAnchorer`: snap anchor point on another renderer frame.
- `SpriteRendererExt`, `SpriteMaskExt`: override pivot, adjust child renderer from parent object.
- `RenderOrder2DRaycaster`: 2D raycaster for EventSystem in drawing order.
- `SpriteRendererUtility` (`SetColorR/G/B/A`, `SetColor(index, value)`).
