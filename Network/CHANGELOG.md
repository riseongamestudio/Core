# Change log

Any significant changes to `com.riseon.core.network` are noted here. Format according to [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), numbered according to [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [4.0.1] - 2026-12-19

- Require Odin Inspector through the single `ODIN_INSPECTOR_4_1` define.



- **Breaking:** Unity 6000.7.0f1 is now the minimum supported Editor version.

- Keep network-time and reachability behavior unchanged while migrating to the Core package identity and Unity 6000.7-only baseline. No legacy identity aliases are provided.

## [4.0.0] - 2026-12-16

- Rename the package family and repository from Utility to Core: use `com.riseon.core` package IDs and `RiseOn.Core` namespaces/assemblies, including subpackages. Update manifests, Git URLs and assembly references. No old-identity compatibility aliases are provided.

### Changed

- Breaking migration: replace `com.riseon.core.network` with `com.riseon.core.network@4.0.0`, change `RiseOn.Core.Network` namespace and assembly references to `RiseOn.Core.Network`. Keep the existing connectivity and network-time APIs; no Boot SDK or compatibility alias is added.

## [2.0.3] - 2026-12-03

### Maintenance

- Maintainer uses local const `TransmitTimestampOffset` according to PascalCase; values, NTP protocol and API remain the same.

## [2.0.2] - 2026-12-03

### General synchronization

- Maintainers use the launcher, checklist and lint/release workflow along with UPM revisions with SHA/digest checks. Dev runs `python tools/riseon.py check` according to CONTRIBUTING; The source repo holds tooling outside the archive package.

- The user looks up the source repository from the metadata package and installs the correct version of the manifest in the README example. Maintainers check C# bytes in worktree, Git blob and archive before release; version remains the same until release.

### Maintenance

- Maintainers exporting tarballs from subfolders retain source format thanks to each package's attributes; Document links between packages use independent URLs.

- Maintainer receives metadata repository in correct directory and C# source has BOM, CRLF, no last newline; The installation documentation uses the version in the manifest.

### Fix

- Caller canceling NetworkTime in DNS/socket will receive OperationCanceledException; socket is waiting to be closed.
- Caller only receives NTP hours from stratum 1–15; error attempt to keep stratum intact was rejected.
- Caller is correctly directed to exception when Connectivity timeout is invalid.

## [2.0.1] - 2026-11-20

### Change

- Need Unity 6000.3, the version being used for development: `package.json` records `unity` , so Package Manager does not install the package into the older Unity project.

## [2.0.0] - 2026-11-20

### Change

- Needs Odin Inspector like all RiseOn packs: all assemblies only compile when available `ODIN_INSPECTOR_4_1`, without Odin, the project reports an error from `RiseOn.Core.Network.Requirements`. Pack does not use Odin; general law to all pack installs the same.

## [1.0.2] - 2026-10-14

### Change

- The name displayed in Package Manager is `RiseOn Core Network`, to avoid confusion with another package also named `Utility`.

## [1.0.1] - 2026-09-23

### Added

- WebGL support for `NetworkTime.NowAsync` and `Connectivity.HasNetworkAsync`: passing `UnityWebRequest` to endpoints that allow the browser to read (`cdn-cgi/trace` of Cloudflare, `timeapi.io`). Additional dependency on module `com.unity.modules.unitywebrequest`.

### Change

- Rename `Connectivity.HasNetwork` to `IsNetworkReachable`, `HasInternetAsync` to `HasNetworkAsync`.
- Check the platform at runtime instead of `#if UNITY_WEBGL`, so that Editor compiles all branches.

## [1.0.0] - 2026-09-23

### Added

- `NetworkTime.NowAsync`: UTC time from NTP, fallback with HTTPS header `Date`. Replace `SerMoment.NowNetwork` of `com.riseon.serialization`, add milli part seconds, surpassing NTP's 2036 overflow milestone, cancelable by `CancellationToken`, and overdue HTTP requests are canceled instead of continuing in the background.
- `Connectivity.HasNetwork`: Does the machine have any network connection? No request sent.
- `Connectivity.HasInternetAsync`: can I really access the internet? Can I recognize it? wifi forced login.
