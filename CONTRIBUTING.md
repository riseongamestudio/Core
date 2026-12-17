# Contributing to Core

Authors and reviewers follow the [RiseOn contribution rules](https://github.com/riseongamestudio/upm/blob/3e7b6ad00d5cec42a6cc8aeae0413d229fa3d0d1/CONTRIBUTING.md). The launcher, lint workflow and release workflow are pinned to `3e7b6ad00d5cec42a6cc8aeae0413d229fa3d0d1`. Update the SHA and bundle digest together through the official `update-tooling` command after reviewing the tooling diff.

Use Python 3.11 or newer. Run `python tools/riseon.py bootstrap`, then install the requirements at the path it reports. The launcher verifies its tooling SHA and bundle digest before delegation. A matching verified UPM checkout can be supplied with the launcher's `--tooling-root` option. Integration acceptance includes a fresh bootstrap without a pre-existing cache and a public tooling-pin check.

```text
python tools/riseon.py check --all --worktree --repository riseongamestudio/Core
python tools/riseon.py check --all --ref HEAD --repository riseongamestudio/Core
```

Record behavior and migration changes under `[Unreleased]`. Check links, dependencies and C# source bytes: UTF-8 BOM, CRLF and no final newline. Preserve existing asset GUIDs. Reviewers inspect actual no-Odin and with-Odin Editor, Android and iOS results from the [sandbox](https://github.com/riseongamestudio/upm/blob/3e7b6ad00d5cec42a6cc8aeae0413d229fa3d0d1/docs/sandbox.md). UI and native changes require the relevant rendered images, interaction or build/device proof. Static lint does not replace those checks.

Follow the [release process](https://github.com/riseongamestudio/upm/blob/3e7b6ad00d5cec42a6cc8aeae0413d229fa3d0d1/docs/standards/release.md): commit the source, verify dependency closure and perform a dry-run before authorized remote operations. Lint reads the repository without publication secrets. The release archive excludes launcher, workflows and tooling configuration through export-ignore; source reconciliation must preserve these files even though they are absent from that archive.

Before accepting AI identity changes, run the read-only offline gate:
`python -B tools/check_ai_names.py --project <project> --core-source .`.
Exit 2 withholds full closure when a resolved owner source is unavailable.
