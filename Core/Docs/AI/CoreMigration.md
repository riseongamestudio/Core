# Core AI command migration

The coordinated Core 8.0.0 update uses the AI command IDs listed below.
These source changes do not claim that a prior installed package was upgraded.
Discover the installed version's actions before sending commands.

| Old identity | New identity |
|---|---|
| provider/filter `utils`, `--pack utils` | `core`, `--pack core` |
| `utils.pack.change` | `core.pack.change` |
| `utils.pack.result` | `core.pack.result` |
| `utils.ai.install` | `core.ai.install` |
| `utils.unity.install` | `core.unity.install` |
| `utils/ai-guide/missing/all` | `core/ai-guide/missing/all` |
| `utils/unity-cli/unavailable/all` | `core/unity-cli/unavailable/all` |

No old AI aliases are provided. Update scripts, issue bookmarks, saved action
IDs, pack filters and Data/Data.Cloud Debug installers together with Core.
Run `unity command riseon actions --pack core` and
`unity command riseon issues --pack core --include-info` to rediscover IDs.
Check `complete` before treating an empty issue list as successful setup.
A missing provider filter sets `complete` to false and lists its ID in
`unavailableProviders`. A provider that fails during collection contributes no
partial issues or fixes. Other providers still return their own results.

Preview `unity command riseon run --action core.ai.install --input '{}' --mode preview`.
Apply the complete returned serialized plan with its expected revision. Do the
same for `core.pack.change` using the discovered input schema and stable request
ID where required. Package changes are asynchronous: wait for the terminal
outcome and use `core.pack.result` after reload. The official CLI installer stays
an explicit external action, now `core.unity.install`; the OS install commands
and consent requirement do not change.

For source callers of `PackageChangeAction`, the optional constructor parameter is now named `prepareDependencies` (previously `prepareBuiltIns`). Update named arguments. The prepared plan now records the exact RiseOn dependency closure; built-in modules are declared by package metadata and resolved by UPM, without synthetic automatic requests.

Finish pending package operations before upgrading. Discard pre-upgrade preview
plans and preview again: action IDs are included in input hashes, and rewriting
an old serialized plan is invalid. Durable package job/result paths and request
identity are unchanged; do not rename or delete Library receipts.

The AI installer recognizes the exact prior generated guide by its sealed
whole-file hash and updates it through the existing managed writer. User edits,
unknown bodies, and altered markers stay protected. Regenerate project Docs/AI
through the preview/apply command; do not search-replace marker-protected files.

This migration does not rename utility types/directories, generator diagnostic
IDs, released changelogs, package asset GUIDs, pinned UPM metadata, or the
Serialization owner's `--utils` test-runner option. See the offline audit for
exact owner sites. Run `python -B tools/check_ai_names.py --project <project>
--core-source <repo>` before accepting an upgrade. Exit 2 means a resolved
source root is outside the supplied input boundaries and remains unverified.

## Coordinated source release

The repository rename to `riseongamestudio/Core` preserves repository ID
`1380851246`. The seven source package identities and proposed versions are:

| Prior package | Core package | Version | Repository folder |
|---|---|---|---|
| `com.riseon.utils` | `com.riseon.core` | `8.0.0` | `Core` |
| `com.riseon.utils.litmotion` | `com.riseon.core.litmotion` | `4.0.0` | `LitMotion` |
| `com.riseon.utils.network` | `com.riseon.core.network` | `5.0.0` | `Network` |
| `com.riseon.utils.pause` | `com.riseon.core.pause` | `3.0.0` | `Pause` |
| Unpublished `com.riseon.utility.platformkit` | `com.riseon.core.platformkit` | `3.0.0` | `PlatformKit` |
| `com.riseon.utils.renderers` | `com.riseon.core.renderer` | `3.0.0` | `Renderer` |
| `com.riseon.utils.ui` | `com.riseon.core.ui` | `4.0.0` | `UI` |

Intermediate unpublished `com.riseon.utility` identities also become
`com.riseon.core`, including the singular `renderer` suffix. Replace namespace
and assembly references with `RiseOn.Core` and the corresponding subpackage
namespace. Preserve the existing migrated asset GUIDs. Historical Utils GUIDs
must not replace Core GUIDs. The AI protocol migration above is narrower than
this package and namespace migration.

For Git dependencies use `https://github.com/riseongamestudio/Core.git` with the
selected folder and its package/version tag. Discover available versions before
editing a consumer manifest. Retain historical changelogs, generator diagnostic
IDs and serialized receipts. Finish pending operations and regenerate managed
AI guides using preview/apply after upgrading.

Release Core before its five declared dependents; Network is independent.
Integrate the coordinated Data and Data.Cloud action consumers before accepting
the AI migration. Validate the complete source, generator suites and the actual
consumer graph. A source check does not establish native Unity behavior or that
the new package/version is served by the registry.
