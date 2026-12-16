using System;
using System.Collections.Generic;
using System.Collections;
using System.Threading.Tasks;
using System.Text;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiseOn.Core.Tests {
    public sealed class AiRootTests {
        [Test] public void CoreAiIdentityAndGuideMigrationAreCoherent() {
            Assert.That(new CoreProvider().Id, Is.EqualTo("core"));
            Assert.That(new AiInstallAction().Descriptor.id, Is.EqualTo("core.ai.install"));
            Assert.That(new UnityCliInstallAction().Descriptor.id, Is.EqualTo("core.unity.install"));
            Assert.That(PackAdapterActions.ChangeId, Is.EqualTo("core.pack.change"));
            Assert.That(AiInstallAction.GuideContent, Does.Contain("--pack core").And.Contain("core.pack.result"));
            Assert.That(AiInstallAction.GuideContent, Does.Not.Contain("](CoreMigration.md)"));
            var priorGuide = AiInstallAction.Managed(AiInstallAction.GuideContent.Replace(
                "When upgrading from the previous provider, use the `core` prefix for pack filters, action IDs and issue IDs. Finish pending operations first, discard old previews and rediscover actions. Check `complete` and `unavailableProviders` before relying on an empty issue list.",
                "See [Core AI migration](CoreMigration.md) for the breaking ID mapping."));
            var currentGuide = AiInstallAction.Managed(AiInstallAction.GuideContent);
            Assert.That(AiInstallAction.CanReplace(priorGuide, currentGuide), Is.True);
            Assert.That(AiInstallAction.CanReplace(priorGuide + "User edit", currentGuide), Is.False);
            var previous = AiInstallAction.GuideContent.Replace("core.pack.result", "utils" + ".pack.result")
                .Replace("provider ID is `core`", "provider ID remains `" + "utils" + "`");
            var start = previous.IndexOf("Discover `unity command riseon actions --pack core`", StringComparison.Ordinal);
            var end = previous.IndexOf("Use the action schemas; never guess property paths.", start, StringComparison.Ordinal);
            previous = previous.Remove(start, end - start);
            var managed = "<!-- RISEON-AI-MANAGED " + CoreActions.HashText(previous) + " -->\n" + previous;
            Assert.That(AiInstallAction.CanReplace(managed, AiInstallAction.Managed(AiInstallAction.GuideContent)), Is.True);
            Assert.That(AiInstallAction.CanReplace(managed + "User edit", AiInstallAction.Managed(AiInstallAction.GuideContent)), Is.False);
        }
        [TestCase(RuntimePlatform.WindowsEditor, "powershell.exe", "irm https://unity.com/install.ps1 | iex")]
        [TestCase(RuntimePlatform.OSXEditor, "/bin/bash", "curl -fsSL https://unity.com/install.sh | bash")]
        [TestCase(RuntimePlatform.LinuxEditor, "/bin/bash", "curl -fsSL https://unity.com/install.sh | bash")]
        public void UnityInstallerSelectsOnlySupportedEditorPlatforms(RuntimePlatform platform, string executable, string command) {
            Assert.That(UnityCliInstallAction.InstallerCommand(platform), Is.EqualTo(command));
            var start = UnityCliInstallAction.InstallerStart(platform, command);
            Assert.That(start.FileName, Is.EqualTo(executable));
            Assert.That(start.Arguments, Does.Contain(command));
            Assert.Throws<PlatformNotSupportedException>(() => UnityCliInstallAction.InstallerCommand(RuntimePlatform.WindowsPlayer));
            Assert.Throws<PlatformNotSupportedException>(() => UnityCliInstallAction.InstallerStart(RuntimePlatform.WindowsPlayer, command));
        }
        [Serializable] public sealed class Input { public int value; }
        sealed class Provider : IIssueProvider {
            public string Id { get; } = "test." + Guid.NewGuid().ToString("N");
            public string DisplayName => Id;
            public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) => Array.Empty<IssueDescriptor>();
        }
        static ICoreAction Action(string id, Func<Input, ActionResult> apply = null) => new TypedCoreAction<Input>(new ActionDescriptor { id = id, inputSchema = "{\"value\":\"integer\"}" }, _ => null, apply ?? (_ => new ActionResult { status = "noOp" }));
        [Test] public void ProviderRegistrationIsAtomicForDuplicateExecutableIds() {
            var provider = new Provider(); var id = provider.Id + ".set";
            Assert.Throws<InvalidOperationException>(() => ProviderRegistry.Register(provider, Action(id), Action(id.ToUpperInvariant())));
            Assert.That(ProviderRegistry.TryGetProvider(provider.Id, out _), Is.False);
            Assert.That(ProviderRegistry.TryGetAction(id, out _), Is.False);
            ProviderRegistry.Register(provider, Action(id));
            Assert.That(ProviderRegistry.Actions.Count(action => action.Descriptor.id == id), Is.EqualTo(1));
        }
        [Test] public void FingerprintIncludesNamesBoundariesAndAllExtensions() {
            var root = Path.Combine(Path.GetTempPath(), "riseon-revision-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
            try {
                var a = Path.Combine(root, "source.cs"); var b = Path.Combine(root, "assembly.asmdef");
                File.WriteAllText(a, "ab"); File.WriteAllText(b, "c"); var first = Revision.Files(root, new[] { "." });
                File.WriteAllText(a, "a"); File.WriteAllText(b, "bc"); Assert.That(Revision.Files(root, new[] { "." }), Is.Not.EqualTo(first));
                first = Revision.Files(root, new[] { "." }); File.Move(a, a + ".generated"); Assert.That(Revision.Files(root, new[] { "." }), Is.Not.EqualTo(first));
            } finally { Directory.Delete(root, true); }
        }
        [Test] public void PreviewRejectsChangedSourceAndTamperedInputBeforeAnyMutation() {
            var id = "test." + Guid.NewGuid().ToString("N"); var calls = 0;
            ProviderRegistry.Register(Action(id, _ => { calls++; return new ActionResult { status = "applied" }; }));
            var path = "Assets/AiRootDependency_" + Guid.NewGuid().ToString("N") + ".cs";
            try {
                var plan = IssueService.Preview(id, "{\"value\":1}"); plan.inputJson = "{\"value\":2}";
                Assert.That(IssueService.ApplyPlan(plan, plan.revision).status, Is.EqualTo("invalidInput"));
                plan = IssueService.Preview(id, "{\"value\":1}"); File.WriteAllText(path, "// unimported source change");
                Assert.That(IssueService.ApplyPlan(plan, plan.revision).status, Is.EqualTo("stalePlan"));
                Assert.That(calls, Is.Zero);
            } finally { File.Delete(path); }
        }
        [Test] public void MutationLockRejectsReentrantActionsAndAlwaysReleases() {
            var id = "test." + Guid.NewGuid().ToString("N"); var nested = "";
            ProviderRegistry.Register(Action(id, _ => { var plan = IssueService.Preview(id, "{}"); nested = IssueService.ApplyPlan(plan, plan.revision).status; throw new IOException("injected"); }));
            var outer = IssueService.Preview(id, "{}"); Assert.That(IssueService.ApplyPlan(outer, outer.revision).status, Is.EqualTo("partialFailure")); Assert.That(nested, Is.EqualTo("busy"));
            var other = id + ".after"; ProviderRegistry.Register(Action(other)); var next = IssueService.Preview(other, "{}"); Assert.That(IssueService.ApplyPlan(next, next.revision).status, Is.EqualTo("noOp"));
        }
        [Test] public void EditorEntryPointRunsSynchronousActionsAndRejectsFalseAsyncDescriptors() {
            var id = "test.editor." + Guid.NewGuid().ToString("N"); var calls = 0;
            ProviderRegistry.Register(Action(id, _ => { calls++; return new ActionResult { status = "noOp" }; }));
            var pending = IssueService.RunFromEditorAsync(id);
            Assert.That(pending.IsCompleted, Is.True); Assert.That(pending.Result.status, Is.EqualTo("noOp")); Assert.That(calls, Is.EqualTo(1));
            // A typed wrapper implements both modes; use an untyped sync-only implementation for the registration check.
            Assert.Throws<ArgumentException>(() => ProviderRegistry.Register<EmptyActionInput>(new SyncOnlyAction()));
        }
        sealed class SyncOnlyAction : ICoreAction {
            public ActionDescriptor Descriptor { get; } = new() { id = "test.invalid.async", asynchronous = true };
            public ActionPlan Preview(string json) => new();
            public ActionResult Apply(ActionPlan plan, string revision) => new();
        }
        [Test] public void TypedInputsRejectUnknownMembersAndWrongJsonTypes() {
            var action = Action("test.parse");
            Assert.Throws<ArgumentException>(() => action.Preview("{\"arbitraryPropertyPath\":\"x\"}"));
            Assert.Throws<ArgumentException>(() => action.Preview("{\"value\":{}}"));
        }
        [Test] public void EveryRegisteredActionOwnsItsSchemaAndStrictBoundary() {
            foreach (var action in ProviderRegistry.Actions) {
                Assert.That(action, Is.InstanceOf<ITypedCoreAction>(), action.Descriptor.id);
                var typed = (ITypedCoreAction)action;
                Assert.That(action.Descriptor.inputSchema, Is.EqualTo(ActionInput.Schema(typed.InputType)), action.Descriptor.id);
                var schema = Newtonsoft.Json.Linq.JObject.Parse(action.Descriptor.inputSchema);
                foreach (var field in ActionInput.Fields(typed.InputType)) {
                    Assert.That(schema[ActionInput.Name(field)], Is.Not.Null, action.Descriptor.id);
                    if (field.GetCustomAttributes(typeof(Newtonsoft.Json.JsonPropertyAttribute), true).OfType<Newtonsoft.Json.JsonPropertyAttribute>().Any(property => property.Required is Newtonsoft.Json.Required.Always or Newtonsoft.Json.Required.AllowNull))
                        Assert.That((bool?)schema[ActionInput.Name(field)]["required"], Is.True, action.Descriptor.id);
                }
                Assert.Throws<ArgumentException>(() => IssueService.Preview(action.Descriptor.id, "{\"unknownMemberForAudit\":1}"), action.Descriptor.id);
            }
        }
        [Test] public void ScopeFilterSelectsOnlyRequestedIssueScope() {
            var provider = new ScopedProvider(); ProviderRegistry.Register(provider);
            Assert.That(IssueService.Collect(scope: "settings", includeInfo: true).issues.Any(issue => issue.id == provider.settings.id), Is.True);
            Assert.That(IssueService.Collect(scope: "settings", includeInfo: true).issues.Any(issue => issue.id == provider.build.id), Is.False);
            Assert.That(IssueService.Collect(scope: "build", includeInfo: true).issues.Any(issue => issue.id == provider.build.id), Is.True);
            Assert.Throws<ArgumentException>(() => IssueService.Collect(scope: "other"));
            var commandSettings = RiseOnCliCommands.Issues(scope: "settings", includeInfo: true) as IssueSnapshot;
            var commandBuild = RiseOnCliCommands.Issues(scope: "build", includeInfo: true) as IssueSnapshot;
            Assert.That(commandSettings, Is.Not.Null);
            Assert.That(commandBuild, Is.Not.Null);
            Assert.That(commandSettings.issues.Any(issue => issue.id == provider.settings.id), Is.True);
            Assert.That(commandSettings.issues.Any(issue => issue.id == provider.build.id), Is.False);
            Assert.That(commandBuild.issues.Any(issue => issue.id == provider.build.id), Is.True);
            Assert.That(commandBuild.issues.Any(issue => issue.id == provider.settings.id), Is.False);
        }
        sealed class ScopedProvider : IIssueProvider {
            public readonly IssueDescriptor settings = new("test/scope/settings", "scope", IssueSeverity.Info, false, "all", "settings");
            public readonly IssueDescriptor build = new("test/scope/build", "scope", IssueSeverity.Info, false, "all", "build") { scope = "build" };
            readonly string id = "test.scope." + Guid.NewGuid().ToString("N"); public string Id => id; public string DisplayName => Id;
            public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) { yield return settings; yield return build; }
        }
        [Test] public void PlayerFilterKeepsExplicitRuntimeAndExcludesUnrequestedAttributes() {
            var filter = new PipelinePlayerAssemblies();
            var ordinary = new[] { "Game.dll", "Unity.Pipeline.Attributes.dll" };
            CollectionAssert.AreEqual(new[] { "Game.dll" }, filter.OnFilterAssemblies(BuildOptions.None, ordinary));
            var runtime = new[] { "Game.dll", "Unity.Pipeline.dll", "Unity.Pipeline.Attributes.dll" };
            CollectionAssert.AreEqual(runtime, filter.OnFilterAssemblies(BuildOptions.Development, runtime));
        }
        [Test] public void InputSchemaUsesPropertiesRatherThanStringSyntax() {
            Assert.That(IssueDescriptor.HasInput("{\"value\":\"boolean\"}"), Is.True);
            Assert.That(IssueDescriptor.HasInput("{}"), Is.False);
            Assert.That(IssueDescriptor.HasInput("not-json"), Is.True);
        }
        [Test] public void InputBearingFixRequiresConcreteInputOrEditLocator() {
            var id = "test." + Guid.NewGuid().ToString("N"); ProviderRegistry.Register(Action(id));
            Assert.That(IssueDescriptor.CanApplyFix(new IssueFix(id, IssueFixKind.Mutation)), Is.False);
            Assert.That(IssueDescriptor.CanApplyFix(new IssueFix(id, IssueFixKind.Mutation, "{\"value\":1}")), Is.True);
            var issue = new IssueDescriptor("test/rule/guid/all", "rule", IssueSeverity.Error, true, "all", "Display text", new IssueEditLocator("guid", "field", "Project/Test"));
            Assert.That(issue.subject, Is.EqualTo("guid")); Assert.That(JsonUtility.ToJson(issue), Does.Contain("settingsPath"));
        }
        [TestCase(false)]
        [TestCase(true)]
        public void InstallationPreservesUserBytesAndIsIdempotent(bool bom) {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try {
                var text = "User  \nNgười dùng 🐟\r\n  ";
                var path = Path.Combine(root, "AGENTS.md");
                File.WriteAllText(path, text, new UTF8Encoding(bom));
                var prefix = File.ReadAllBytes(path);
                Assert.That(AiInstallAction.IsCurrent(root, out _), Is.False);
                Assert.That(AiInstallAction.Install(root).status, Is.EqualTo("applied"));
                Assert.That(File.ReadAllBytes(path).Take(prefix.Length).ToArray(), Is.EqualTo(prefix));
                Assert.That(AiInstallAction.IsCurrent(root, out _), Is.True);
                foreach (var dir in new[] { ".agents", ".claude" }) {
                    var skill = Path.Combine(root, dir, "skills", "riseon-setup", "SKILL.md");
                    Assert.That(File.ReadAllBytes(skill), Is.EqualTo(Encoding.UTF8.GetBytes(AiInstallAction.Managed(AiInstallAction.SkillContent))));
                }
                Assert.That(AiInstallAction.Install(root).status, Is.EqualTo("noOp"));
            } finally { Directory.Delete(root, true); }
        }
        [TestCase("invalid")]
        [TestCase("utf16")]
        [TestCase("foreign")]
        [TestCase("directory")]
        [TestCase("parent")]
        [TestCase("skill-bom")]
        [TestCase("guide-utf16")]
        [TestCase("fence-bom")]
        public void RefuseIncompatibleDocumentsBeforeWriting(string kind) {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try {
                var path = Path.Combine(root, "AGENTS.md");
                switch (kind) {
                    case "fence-bom": File.WriteAllText(path, "~~~\nUser example\n", new UTF8Encoding(true)); break;
                    case "invalid": File.WriteAllBytes(path, new byte[] { 65, 255, 66 }); break;
                    case "utf16": File.WriteAllText(path, "User", Encoding.Unicode); break;
                    case "foreign": File.WriteAllText(path, CoreActions.MergeMarkedBlock("User", "Changed", "v1")); break;
                    case "directory": Directory.CreateDirectory(path); break;
                    case "parent": File.WriteAllText(Path.Combine(root, ".agents"), "User"); break;
                    case "skill-bom":
                        var folder = Directory.CreateDirectory(Path.Combine(root, ".agents", "skills", "riseon-setup"));
                        File.WriteAllText(Path.Combine(folder.FullName, "SKILL.md"), AiInstallAction.Managed(AiInstallAction.SkillContent), new UTF8Encoding(true));
                        break;
                    case "guide-utf16":
                        var docs = Directory.CreateDirectory(Path.Combine(root, "Docs", "AI"));
                        File.WriteAllText(Path.Combine(docs.FullName, "RiseOnSetup.md"), AiInstallAction.Managed(AiInstallAction.GuideContent), Encoding.Unicode);
                        break;
                }
                string[] Snapshot() => Directory.GetFileSystemEntries(root, "*", SearchOption.AllDirectories)
                    .OrderBy(p => p, StringComparer.Ordinal).Select(p => p + ":" + CoreActions.Hash(p)).ToArray();
                var before = Snapshot();
                Assert.That(AiInstallAction.IsCurrent(root, out _), Is.False);
                Assert.That(AiInstallAction.Install(root).status, Is.EqualTo("needsInput"));
                Assert.That(Snapshot(), Is.EqualTo(before));
            } finally { Directory.Delete(root, true); }
        }
        [TestCase("    ~~~", "legacy")]
        [TestCase("    ~~~", "current")]
        [TestCase("    ~~~", "append")]
        [TestCase("\t~~~", "append")]
        [TestCase("~~~\u00A0", "append")]
        [TestCase("\uFEFF~~~", "append")]
        [TestCase("   ~~~~ \t", "closed")]
        public void InstallationRespectsLiteralFenceLines(string line, string scenario) {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try {
                var path = Path.Combine(root, "AGENTS.md");
                var text = "~~~text\r\n" + line + "\r\n";
                if (scenario is "legacy" or "current") {
                    var body = scenario == "legacy" ? "Use the installed RiseOn setup guide and skills. Discover setup capabilities from the project, preview mutations, apply with the returned revision, and collect issues again." : "Read Docs/AI/RiseOnSetup.md and the riseon-setup skill in this project. Discover registered actions, preview mutations, apply with the returned revision, then collect issues again.";
                    text += CoreActions.MergeMarkedBlock("", body, "v1") + "~~~\n";
                }
                File.WriteAllText(path, text, new UTF8Encoding(false));
                var before = File.ReadAllBytes(path);
                var allowed = scenario == "closed";
                Assert.That(AiInstallAction.Install(root).status, Is.EqualTo(allowed ? "applied" : "needsInput"));
                Assert.That(AiInstallAction.IsCurrent(root, out _), Is.EqualTo(allowed));
                if (allowed) {
                    Assert.That(File.ReadAllBytes(path).Take(before.Length).ToArray(), Is.EqualTo(before));
                    Assert.That(AiInstallAction.Install(root).status, Is.EqualTo("noOp"));
                } else {
                    Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
                    Assert.That(Directory.GetFileSystemEntries(root), Is.EquivalentTo(new[] { path }));
                }
            } finally { Directory.Delete(root, true); }
        }
        [Test] public void ManagedSkillsExposeYamlAndProtectEditedFiles() {
            var source = AiInstallAction.SkillContent;
            var text = AiInstallAction.Managed(source);
            Assert.That(text, Does.StartWith("---\nname: riseon-setup\n").And.Contain("\n---\n\n"));
            Assert.That(AiInstallAction.CanReplace(text, text), Is.True);
            foreach (var newline in new[] { "\n", "\r\n" }) {
                var previous = "<!-- RISEON-AI-MANAGED " + CoreActions.HashText(source) + " -->" + newline + source;
                Assert.That(AiInstallAction.CanReplace(previous, text), Is.True);
                Assert.That(AiInstallAction.CanReplace(previous + "edit", text), Is.False);
            }
            Assert.That(AiInstallAction.CanReplace(text.Replace("Discover", "Custom"), text), Is.False);
            var block = CoreActions.MergeMarkedBlock("User-owned instructions  ", "Old guide", "v1");
            Assert.That(block, Does.StartWith("User-owned instructions  "));
            Assert.That(CoreActions.MarkedBlockDrift(block + block), Is.True);
            Assert.That(CoreActions.MarkedBlockDrift(block.Replace("Old guide", "Old guide ")), Is.True);
            Assert.That(CoreActions.MergeMarkedBlock(block + block, "Next", "v1"), Is.EqualTo(block + block));
        }
        [Test] public void ManagedBlockUpdatesByIdentityWithoutDuplicatingAndPreservesEdits() {
            var first = CoreActions.MergeMarkedBlock("User text", "Old guide", "v1");
            var next = CoreActions.MergeMarkedBlock(first, "New guide", "v1");
            Assert.That(next.Split(new[] { "RISEON-AI-BEGIN" }, StringSplitOptions.None).Length, Is.EqualTo(2)); Assert.That(next, Does.Contain("User text").And.Contain("New guide"));
            var edited = first.Replace("Old guide", "User edit"); Assert.That(CoreActions.MarkedBlockDrift(edited), Is.True); Assert.That(CoreActions.MergeMarkedBlock(edited, "New", "v1"), Is.EqualTo(edited));
        }
        [Test] public void CliVersionProbeIgnoresImplicitAndRelativeDirectories() {
            var path = string.Join(Path.PathSeparator.ToString(), "", ".", "..", "bin", "C:bin", "\\relative", "~", "");
            Assert.That(CoreActions.CliVersionStart(path, EditorApplication.applicationPath), Is.Null);
            Assert.That(CoreActions.CliVersionStart(null, EditorApplication.applicationPath), Is.Null);
        }
        [Test] public void CliVersionProbeSkipsEditorAndUsesFirstAbsoluteInstallation() {
            Assert.That(CoreActions.IsMacEditorImage("/Applications/Unity.app/Contents/MacOS/unity"), Is.True);
            Assert.That(CoreActions.IsMacEditorImage("/Users/dev/Unity/bin/unity"), Is.False);
            var windows = Path.DirectorySeparatorChar == '\\';
            var root = Path.Combine(Path.GetTempPath(), "RiseOn CLI " + Guid.NewGuid().ToString("N"));
            var editor = Path.Combine(root, "Unity Editor", windows ? "Unity.exe" : "unity");
            var first = Path.Combine(root, "User tools", windows ? "unity.exe" : "unity");
            var second = Path.Combine(root, "Other", windows ? "unity.exe" : "unity");
            try {
                foreach (var file in new[] { editor, first, second }) {
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllBytes(file, Array.Empty<byte>());
                }
                var editorDir = Path.GetDirectoryName(editor);
                Assert.That(CoreActions.CliVersionStart(editorDir, editor), Is.Null);
                if (!windows) {
                    // Empty files do not have an execute bit. They must not shadow a future CLI installation.
                    Assert.That(CoreActions.CliVersionStart(Path.GetDirectoryName(first) + ":" + Path.GetDirectoryName(second), editor), Is.Null);
                    return;
                }
                var search = editorDir + ";.;;C:bin;\\tools;\"" + Path.GetDirectoryName(first) + "\";" + Path.GetDirectoryName(second);
                var start = CoreActions.CliVersionStart(search, editor);
                Assert.That(start.FileName, Is.EqualTo(first));
                Assert.That(start.Arguments, Is.EqualTo("--version"));
                Assert.That(start.UseShellExecute, Is.False);
                Assert.That(start.CreateNoWindow && start.RedirectStandardError && start.RedirectStandardOutput, Is.True);
            } finally {
                foreach (var file in new[] { editor, first, second }) {
                    if (File.Exists(file)) File.Delete(file);
                    if (Directory.Exists(Path.GetDirectoryName(file))) Directory.Delete(Path.GetDirectoryName(file));
                }
                if (Directory.Exists(root)) Directory.Delete(root);
            }
        }
        [Test] public void CliCompatibilityUsesCliVersionRatherThanEditorVersion() { Assert.That(CoreActions.IsSupportedCliVersion("1.0.0"), Is.True); Assert.That(CoreActions.IsSupportedCliVersion("1.1.0"), Is.False); Assert.That(CoreActions.IsSupportedCliVersion("6000.3.19"), Is.False); }
        [Test] public void PackageReconciliationRequiresRequestedVersionAndIdentity() {
            Assert.That(PackageJobs.MatchesVersion("com.test@999.0.0", "com.test", "1.0.0", "com.test@1.0.0"), Is.False);
            Assert.That(PackageJobs.MatchesVersion("com.test@1.0.0", "com.test", "1.0.0", "com.test@1.0.0"), Is.True);
            Assert.That(PackageJobs.MatchesVersion("com.test", "com.test", "1.0.0", "com.test@1.0.0"), Is.True);
            Assert.That(PackageJobs.MatchesVersion("com.test@1.0.0", "com.other", "1.0.0", "com.other@1.0.0"), Is.False);
        }
        sealed class AsyncAction : IAsyncCoreAction {
            internal readonly TaskCompletionSource<ActionResult> completion = new();
            public ActionDescriptor Descriptor { get; } = new() { id = "test.async." + Guid.NewGuid().ToString("N"), asynchronous = true };
            public ActionPlan Preview(string json) => new();
            public ActionResult Apply(ActionPlan plan, string revision) => throw new NotSupportedException();
            public Task<ActionResult> ApplyAsync(ActionPlan plan, string revision) => completion.Task;
        }
        [UnityTest] public IEnumerator AsyncMutationKeepsTheSharedLockUntilCompletion() {
            var action = new AsyncAction(); ProviderRegistry.Register<EmptyActionInput>(action); var plan = IssueService.Preview(action.Descriptor.id, "{}");
            var pending = IssueService.RunFromEditorAsync(action.Descriptor.id);
            Assert.That(pending.IsCompleted, Is.False); Assert.That(IssueService.ApplyPlan(plan, plan.revision).status, Is.EqualTo("busy"));
            action.completion.SetResult(new ActionResult { status = "applied", changed = true });
            while (!pending.IsCompleted) yield return null;
            Assert.That(pending.Result.status, Is.EqualTo("applied"));
        }
        [UnityTest] public IEnumerator ReloadReconcilerTerminatesAnExpiredUnresolvedJobAndUnlocks() {
            var job = "Library/RiseOn/package-job.json"; var failure = "Library/RiseOn/package-job-failure.json";
            var beforeJob = File.Exists(job) ? File.ReadAllBytes(job) : null; var beforeFailure = File.Exists(failure) ? File.ReadAllBytes(failure) : null;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(job));
                File.WriteAllText(job, "{\"id\":\"test\",\"operation\":\"Reload failure probe\",\"add\":[\"com.riseon.nonexistent-test@999.0.0\"],\"remove\":[],\"startedUtc\":1,\"timeoutSeconds\":1}");
                LogAssert.Expect(LogType.Error, new Regex("Reload failure probe failed after reload"));
                PackageJobs.ReconcilePersisted();
                Assert.That(PackageJobs.IsRunning, Is.False); Assert.That(File.Exists(job), Is.False); Assert.That(File.ReadAllText(failure), Does.Contain("Reload failure probe"));
                yield return null;
            } finally {
                PackageJobs.End(); if (beforeJob == null) File.Delete(job); else File.WriteAllBytes(job, beforeJob); if (beforeFailure == null) File.Delete(failure); else File.WriteAllBytes(failure, beforeFailure);
            }
        }
        [Test] public void ReloadReconcilerIsIdempotentForTheSameDurableJob() {
            var job = "Library/RiseOn/package-job.json"; var before = File.Exists(job) ? File.ReadAllBytes(job) : null;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(job));
                File.WriteAllText(job, "{\"id\":\"idempotent\",\"operation\":\"Idempotent reload probe\",\"add\":[\"com.riseon.nonexistent-test@999.0.0\"],\"remove\":[],\"startedUtc\":" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + ",\"timeoutSeconds\":120}");
                PackageJobs.ReconcilePersisted(); PackageJobs.ReconcilePersisted();
                Assert.That(PackageJobs.IsRunning, Is.True); Assert.That(File.Exists(job), Is.True);
                File.Delete(job); PackageJobs.ReconcilePersisted();
                Assert.That(PackageJobs.IsRunning, Is.True);
            } finally { PackageJobs.End(); if (before == null) File.Delete(job); else File.WriteAllBytes(job, before); }
        }
        [Test] public void PackagePersistenceFailsClosedAndHandoffRequiresExactOwner() {
            var writer = PackageJobs.WriteDurable; var start = PackageJobs.StartRequest; var starts = 0; bool? done = null;
            try {
                PackageJobs.WriteDurable = (_, _) => throw new IOException("injected disk failure");
                PackageJobs.StartRequest = (_, _) => { starts++; throw new InvalidOperationException("injected request failure"); };
                LogAssert.Expect(LogType.Error, new Regex("did not start: durable job could not be saved"));
                PackageJobs.Change("Persist probe", new[] { "com.test@1.0.0" }, null, result => done = result);
                Assert.That(done, Is.False); Assert.That(starts, Is.Zero); Assert.That(PackageJobs.IsRunning, Is.False);
                PackageJobs.WriteDurable = (_, _) => { };
                var owner = PackageJobs.Begin("MAX handoff");
                PackageJobs.Change("wrong owner", null, null, owner: new object()); Assert.That(starts, Is.Zero);
                LogAssert.Expect(LogType.Error, new Regex("failed before Package Manager started"));
                PackageJobs.Change("MAX handoff", null, null, owner: owner); Assert.That(starts, Is.EqualTo(1));
            } finally { PackageJobs.End(); PackageJobs.WriteDurable = writer; PackageJobs.StartRequest = start; }
        }
        [UnityTest] public IEnumerator PackageActionPropagatesFailureInsteadOfReportingApplied() {
            var writer = PackageJobs.WriteDurable;
            var local = Path.Combine(Path.GetTempPath(), "riseon-persist-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(local);
            File.WriteAllText(Path.Combine(local, "package.json"), "{\"name\":\"com.riseon.test.adapter\",\"version\":\"1.0.0\"}");
            try {
                PackageJobs.WriteDurable = (_, _) => throw new IOException("injected package persistence failure");
                var plan = IssueService.Preview("core.pack.change", ActionInput.Serialize(new PackageChangeInput { add = new[] { "file:" + local } }));
                LogAssert.Expect(LogType.Error, new Regex("did not start: durable job could not be saved"));
                var pending = IssueService.ApplyPlanAsync(plan, plan.revision);
                while (!pending.IsCompleted) yield return null;
                Assert.That(pending.Result.status, Is.EqualTo("partialFailure"));
                Assert.That(pending.Result.errorCode, Is.EqualTo("packageJobFailed"));
            } finally { PackageJobs.End(); PackageJobs.WriteDurable = writer; Directory.Delete(local, true); }
        }
    }
}