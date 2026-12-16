# Core AI command migration

This is a breaking AI protocol change, staged for the next coordinated Core
update. It does not claim that an already installed Core 7.0.0 has these IDs.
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
An old filter can return an empty list; an empty list is not successful setup.

Preview `unity command riseon run --action core.ai.install --input '{}' --mode preview`.
Apply the complete returned serialized plan with its expected revision. Do the
same for `core.pack.change` using the discovered input schema and stable request
ID where required. Package changes are asynchronous: wait for the terminal
outcome and use `core.pack.result` after reload. The official CLI installer stays
an explicit external action, now `core.unity.install`; the OS install commands
and consent requirement do not change.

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
