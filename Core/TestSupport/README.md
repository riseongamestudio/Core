# Supports test Editor

The test writer of the reference pack `RiseOn.Utility.TestSupport` in the asmdef Editor has gate `ODIN_INSPECTOR`. This assembly is external to `Tests`, does not reference NUnit and is not referenced itself; Consumers do not need to enable `com.riseon.utility` in `manifest.testables` to use the helper.

Test writers use `using var guard = new FileGuard(path1, path2);` before creating or editing files under Assets. Helper creates missing folders using AssetDatabase; At Dispose, the helper restores the correct bytes of the file and `.meta`, or deletes them if they weren't there originally. Helper deletes created folders in order from inside to outside; The folder already exists and the files outside the scope are preserved. Nested scopes restore the state they were in when each scope started. Helper does not refresh/compile script; test decides when to refresh after Dispose.

| Scenario | Results for test writer |
|---|---|
| Path outside Assets or null | Report an error before creating folder |
| Folder is on disk but AssetDatabase doesn't know yet | Report IOException so test writer can fix fixture |
| Test body throws error | `using` still restores files/meta |
| Unable to restore bytes or folder with files out of scope | AggregateException specifies error; Do not delete content outside the scope |

Maintainer runs EditMode `RiseOn.Utility.Tests.FileGuardTests` to check cleanup on body errors, nested scope, GUID/meta and path validation. The test catalog IAP, Analytics, RemoteConfig and rename Data/Achievement test helper from the assembly consumer.
