# RiseOn Utils Pause

Independent gameplay and audio pause lifetimes for Unity. Package `com.riseon.core.pause`.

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
- Licensed [Odin Inspector](https://odininspector.com).
- `com.riseon.core` 6.1.3 and `com.unity.modules.audio` 1.0.0.

## Installation

<!-- riseon:self-install -->
```json
{"dependencies":{"com.riseon.core.pause":"1.0.5"}}
```
<!-- /riseon:self-install -->

Git: `https://github.com/riseongamestudio/Core.git?path=/Pause`  
Local: `"com.riseon.core.pause": "file:D:/path/to/Core/Pause"`.

## Overview

`IGameplayPauseHandler` and `IAudioPauseHandler` expose independent `IDisposable` handles. The generator registers one implementation for each seam before scene loading.

## Quick start

Install the dependencies, obtain a handler, keep the returned handle, and dispose it when the pause request ends. Use the child READMEs for adapter and test contracts.

## Components

Runtime handlers, the generator, and test fixtures are documented in the child folders.

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT. See [LICENSE.md](LICENSE.md).
