# RiseOn Utils Core

Shared Unity utilities for `Singleton`, `Bounds2D`, direction and collection extensions, editor-safe helpers, Odin attributes, UI Toolkit themes, and editor tools. Package `com.riseon.core`, namespace `RiseOn.Core`.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

- Unity 6000.3.
- Licensed [Odin Inspector](https://odininspector.com), installed separately before this package.
- `com.unity.modules.uielements`, `com.unity.modules.physics2d`, and `com.unity.modules.audio` are resolved from `package.json`.

## Installation

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon"]}],
  "dependencies": {"com.riseon.core":"6.1.3"}
}
```
<!-- /riseon:self-install -->

Git: `https://github.com/riseongamestudio/Core.git?path=/Core`  
Local: `"com.riseon.core": "file:D:/path/to/Core/Core"`.

## Overview

The runtime assembly is usable in Player and Editor. The editor assembly contains drawers, tools, and search windows. Editor-only helpers remain safe to call from components and are removed or inert in a Player build.

## Quick start

Install Odin and the package, then use `Singleton<T>`, `Bounds2D`, the extension methods, and the editor tools from the `RiseOn.Core` namespace.

## Components

See the child README files under `Runtime`, `Editor`, `Generator~`, and `TestSupport` for component contracts, generated registration, and test helpers.

## Change log

See [CHANGELOG.md](CHANGELOG.md) for the current release and migration notes.

## License

MIT. See [LICENSE.md](LICENSE.md).
