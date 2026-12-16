# RiseOn Core

This repository contains seven independent Unity Package Manager packages. Each package has its own version, installation path and release tag.

| Folder | Package | Purpose |
|---|---|---|
| [Core](Core/README.md) | `com.riseon.core` | Singleton, Bounds2D, extensions, UI Toolkit control themes, Odin attributes and Editor tools |
| [UI](UI/README.md) | `com.riseon.core.ui` | uGUI utilities |
| [Renderer](Renderer/README.md) | `com.riseon.core.renderer` | SpriteRenderer, SpriteMask and 2D sorting utilities |
| [Network](Network/README.md) | `com.riseon.core.network` | Network time and internet reachability checks |
| [Pause](Pause/README.md) | `com.riseon.core.pause` | Independent gameplay and audio pause handles |
| [PlatformKit](PlatformKit/README.md) | `com.riseon.core.platformkit` | Platform-faithful UI stand-ins and system feedback |
| [LitMotion](LitMotion/README.md) | `com.riseon.core.litmotion` | LitMotion helpers, including `EaseExt` |

## Dependencies

Install a licensed copy of [Odin Inspector](https://odininspector.com) from the Unity Asset Store in the consuming project. Odin cannot be installed through these packages' `package.json` declarations. Each package README describes its Unity version, exact declared dependencies and Odin requirements.

UniTask (`com.cysharp.unitask`) and LitMotion (`com.annulusgames.lit-motion`) are available through OpenUPM. Configure the `com.cysharp` and `com.annulusgames` scopes before installing the packages that depend on them. Unity built-in module dependencies are resolved through Unity's registry.

## Installation

Use the RiseOn registry with scope `com.riseon`, or a Git URL with the package folder suffix, such as `https://github.com/riseongamestudio/Core.git?path=/Core`. A local checkout can be installed with `file:D:/path/to/Core/Core`. Read the selected package's README for the complete manifest and dependency setup.

The repository is now `riseongamestudio/Core` (repository ID `1380851246`), renamed from `riseongamestudio/Utils`. The repository identity is unchanged. Update local Git URLs through the owner's normal integration flow. Package versions still require their own release and consumer verification; the repository rename does not publish them.

## Release

Each package keeps its own version in `package.json`. Monorepo tags use the package name and version, for example `com.riseon.core/7.0.0` or `com.riseon.core.ui/3.0.0`. Use the official release CLI for the exact source, dependency closure, validation and publication flow. A source check alone does not prove Unity, consumer or native acceptance.

## Maintainer checks

Run `python -I tools/test_process.py` to check process supervision with real child processes: heartbeats longer than 60 seconds, silent hangs, descendant CPU activity, large output, progress files and Ctrl+C. Rename and generator scripts share `tools/process_progress.py`; Windows measures descendant CPU through a private Job Object and reclaims its own process tree when cancelled or hung. Logs count as progress only when their bytes or modification time change. The existing process test documentation records the 300-second silence budget and the measured cold-read basis.

## License

MIT; see [LICENSE.md](LICENSE.md). Odin Inspector remains separately licensed.
