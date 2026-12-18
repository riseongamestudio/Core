# Contribute to Utils

Author and reviewer read [RiseOn rule revision 1]( https://github.com/riseongamestudio/upm/blob/c4475601e87beb0143206e290fda1cf3bd292650/CONTRIBUTING.md ). Launcher, lint and release battery maintainer at same SHA `03ec0b0559f2f6798a8b960cd391ce519b5f9226` ; Only update SHA and digest after reviewing diff tooling.

The author uses Python 3.11+, calls `python tools/riseon.py bootstrap` , then installs requirements in the returned command path. Launcher checks SHA/digest before running; People who have a UPM clone with the correct revision can use `--tooling-root <clone-upm>`. The integrator checks the bootstrap from the new cache-free copy and checks the battery is present on the remote before accepting the CI.

```text
python tools/riseon.py check --all --worktree --repository riseongamestudio/Core
python tools/riseon.py check --all --ref HEAD --repository riseongamestudio/Core
```

The author records the behavior and migration in `[Unreleased]` , checking links, dependencies, C# bytes BOM/CRLF/no last newline and keeping the existing GUID. Reviewer checks Unity log without Odin and with Odin Editor/Android/iOS on [new sandbox]( https://github.com/riseongamestudio/upm/blob/c4475601e87beb0143206e290fda1cf3bd292650/docs/sandbox.md ); UI/native editors add targeted images, actions, or builds/devices. Lint does not replace these tests.

The releaser follows [release procedure]( https://github.com/riseongamestudio/upm/blob/c4475601e87beb0143206e290fda1cf3bd292650/docs/standards/release.md ); Commit code first, check closure dependencies and use dry-run before remote operations are allowed by the project owner. Workflow lint only reads the repo, does not receive secrets. Archive launcher type, workflow and tooling configuration using export-ignore.
