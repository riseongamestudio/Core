# RiseOn setup guide

First run `unity --version`. Use Unity CLI 1.0.x. The project pins `com.unity.pipeline` 1.0.1. If the Unity CLI is missing or incompatible, report the official install command (`irm https://unity.com/install.ps1 | iex` on Windows; `curl -fsSL https://unity.com/install.sh | bash` on macOS). Installation requires an explicit developer action. Recheck the version afterwards.

From the project directory with its Editor open, run `unity status --until-ready`, then discover `unity command riseon actions` and `unity command riseon issues --include-info`. The Core provider ID is `core`. Discover `unity command riseon actions --pack core` and `unity command riseon issues --pack core --include-info`. Preview `unity command riseon run --action core.ai.install --input '{}' --mode preview` to install the guide. See [Core AI migration](CoreMigration.md) for the breaking ID mapping. Use the action schemas; never guess property paths. Run `unity command riseon run --action <id> --input '<json>' --mode preview`. Use `--json --result-only` to capture the preview plan without the response envelope. Preserve the entire returned plan. Apply with that serialized plan as `--input`, its revision as `--expected-revision`, and a stable `--request-id` when the descriptor requires one. `unity command riseon fix --id <issueId>` follows the same preview/apply protocol. Input-bearing issues may instead expose an edit locator.

Collect issues again and compile after a mutation. Retry only exit code 17 while the Editor is settling; other failures need investigation. Never edit package YAML when a command or provider is unavailable. External steps remain explicit and secrets never belong in reports.

Action authors register each DTO with `ProviderRegistry.Register<TInput>`. The descriptor schema is generated from the same serialized fields used by strict Preview/Apply parsing. Unknown members and missing required fields are rejected, including managed-reference payloads. Managed references use `{ "type": "assembly-qualified implementation", "data": { ... } }`; Unity asset references use project-relative paths.

A field marked `[Secret]` is held only in Editor memory. Preview returns `isSet` plus an opaque token, never the raw value. Apply consumes that token; preview again after an Editor reload or ten minutes. Do not put secrets in command transcripts or logs.

Package actions are asynchronous. Await their terminal result; never treat request creation as success. After a domain reload, preview `unity command riseon run --action core.pack.result` and apply that read plan with its revision to inspect the durable outcome. Failed mediation removal restores its saved settings snapshot.

Use `unity command riseon issues --scope settings`, `--scope build`, or `--scope all`. Blocking and target-specific validation issues are build-scoped; informational authoring issues are settings-scoped.
