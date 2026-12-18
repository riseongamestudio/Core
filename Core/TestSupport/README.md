# Test Editor support

The test writer of the reference pack `RiseOn.Core.TestSupport` in the asmdef Editor has gate `ODIN_INSPECTOR` . This assembly is external to `Tests` , does not reference NUnit, and is not referenced itself; Consumers do not need to enable `com.riseon.core` in `manifest.testables` to use the helper.

Test writers use `using var guard = new FileGuard(path1, path2);` before creating or editing files under Assets. Helper creates missing folders using AssetDatabase; At Dispose, the helper restores the correct bytes of the file and `.meta` , or deletes them if they weren't there originally. Helper deletes created folders in order from inside to outside; The folder already exists and the files outside the scope are preserved. Nested scopes restore the state they were in when each scope started. Helper does not refresh/compile script; test decides when to refresh after Dispose.

| Situation | Results for test writers |
|---|---|
| Path outside Assets or null | Report an error before creating folder |
| The folder is on disk but the AssetDatabase is unknown | Report IOException so the test writer can fix the fixture |
| Test body throws error |  `using` still restores files/meta |
| Cannot restore bytes or folders with files outside scope | AggregateException specifies the error; Do not delete content outside scope |

The maintainer runs EditMode `RiseOn.Core.Tests.FileGuardTests` to check cleanup on body errors, nested scope, GUID/meta, and path validation. The test catalog IAP, Analytics, RemoteConfig and rename Data/Achievement test helper from the assembly consumer.
