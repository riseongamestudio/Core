using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using RiseOn.Core.Editor;
using RiseOn.Core.TestSupport;
using UnityEditor;

namespace RiseOn.Core.Tests {
    public class CodeRenameProcessTests {
        private string folder;
        private string dotnet;
        private string child;
        private string release;

        [OneTimeSetUp]
        public void CompileChild() {
            folder = Path.Combine(Path.GetTempPath(), "RiseOn.CodeRename.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var scripting = UnityScriptingTools.Resolve();
            dotnet = scripting.Dotnet;
            var compiler = scripting.Compiler;
            var framework = scripting.Framework;
            child = Path.Combine(folder, "Child.dll");
            var source = Path.Combine(folder, "Child.cs");
            File.WriteAllText(source, "using System;\n" +
                "using System.IO;\n" +
                "using System.Threading;\n" +
                "internal static class Child {\n" +
                "    private static int Main(string[] args) {\n" +
                "        try {\n" +
                "            if (args[1] == \"gc\") return System.Runtime.GCSettings.IsServerGC ? 1 : 0;\n" +
                "            if (args[1] == \"heartbeat\") {\n" +
                "                for (int i = 0; i < 650; i++) { Console.WriteLine(\"step \" + i); Thread.Sleep(100); }\n" +
                "                return 0;\n" +
                "            }\n" +
                "            if (args[1] == \"cpu\") {\n" +
                "                var clock = System.Diagnostics.Stopwatch.StartNew();\n" +
                "                while (clock.Elapsed.TotalSeconds < 2) { }\n" +
                "                return 0;\n" +
                "            }\n" +
                "            if (args[1] == \"hang\") {\n" +
                "                File.WriteAllText(args[0] + \".ready\", \"ready\");\n" +
                "                Thread.Sleep(Timeout.Infinite);\n" +
                "            }\n" +
                "            Console.WriteLine(\"child output\");\n" +
                "            Console.Error.WriteLine(\"child error\");\n" +
                "            File.WriteAllText(args[0] + \".ready\", \"ready\");\n" +
                "            while (!File.Exists(args[0])) Thread.Sleep(10);\n" +
                "            return int.Parse(args[1]);\n" +
                "        } catch (Exception exception) {\n" +
                "            Console.Error.WriteLine(exception);\n" +
                "            return 99;\n" +
                "        }\n" +
                "    }\n" +
                "}");
            var response = Path.Combine(folder, "build.rsp");
            File.WriteAllLines(response, new[] { "-nologo", "-nostdlib", "-target:exe", "-out:" + Quote(child), Quote(source) }
                .Concat(new[] { "System.Private.CoreLib.dll", "System.Runtime.dll", "System.Console.dll", "System.Threading.Thread.dll", "System.Diagnostics.Process.dll", "System.ComponentModel.Primitives.dll" }
                    .Select(name => "-reference:" + Quote(Path.Combine(framework, name)))));
            CodeRename.Run(dotnet, "exec " + Quote(Path.Combine(compiler, "csc.dll")) + " @" + Quote(response));
            File.Copy(Path.Combine(compiler, "csc.runtimeconfig.json"), Path.Combine(folder, "Child.runtimeconfig.json"));
        }

        [SetUp]
        public void PrepareChild() {
            release = Path.Combine(folder, Guid.NewGuid().ToString("N"));
        }

        [OneTimeTearDown]
        public void DeleteChild() {
            if (folder != null && Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [TestCase(0)]
        [TestCase(7)]
        public void NormalExitReadsTheActualResult(int exitCode) {
            File.WriteAllText(release, "exit");
            AssertResult(exitCode, () => CodeRename.Run(dotnet, Arguments(exitCode), 10000));
        }

        [TestCase(0)]
        [TestCase(7)]
        public void ExitBetweenStallAndRealKillReadsTheActualResult(int exitCode) {
            bool attempted = false;
            AssertResult(exitCode, () => CodeRename.Run(dotnet, Arguments(exitCode), 1, process => {
                attempted = true;
                Release(process);
                process.Kill();
            }));
            Assert.That(attempted, Is.True, "Stall detection must reach Kill while the child is alive.");
        }

        [TestCase(false, 0)]
        [TestCase(true, 0)]
        [TestCase(false, 7)]
        [TestCase(true, 7)]
        public void ExitRacingWithEitherTerminationErrorReadsTheActualResult(bool win32, int exitCode) {
            bool attempted = false;
            AssertResult(exitCode, () => CodeRename.Run(dotnet, Arguments(exitCode), 1, process => {
                attempted = true;
                Release(process);
                throw TerminationError(win32);
            }));
            Assert.That(attempted, Is.True);
        }

        [Test]
        public void ChildRunsWithWorkstationGcDespiteServerGcConfig() {
            Assert.DoesNotThrow(() => CodeRename.Run(dotnet, Quote(child) + " " + Quote(release) + " gc", 10000));
        }

        [Test]
        public void HangingChildIsKilledAndReapedBeforeError() {
            int pid = 0;
            var exception = Assert.Throws<TimeoutException>(() => CodeRename.Run(dotnet, Arguments(0), 1, process => {
                pid = process.Id;
                Assert.That(SpinWait.SpinUntil(() => File.Exists(release + ".ready"), 10000), Is.True);
                process.Kill();
            }));
            Assert.That(exception.InnerException, Is.Null);
            Assert.That(pid, Is.Not.EqualTo(0));
            try {
                using var childProcess = Process.GetProcessById(pid);
                Assert.That(childProcess.HasExited, Is.True, "The child must be reaped before Run reports its timeout.");
            } catch (ArgumentException) { }
        }

        [Test]
        public void HangingChildUsesDefaultTerminationWithClearDiagnostic() {
            var error = Assert.Throws<TimeoutException>(() => CodeRename.Run(dotnet, Quote(child) + " " + Quote(release) + " hang", 1000));
            Assert.That(error.Message, Does.Contain("stalled: no CPU or stdout/stderr progress for 1 seconds"));
            Assert.That(error.Message, Does.Contain("PID"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedKillKeepsTheTerminationError(bool win32) {
            var failure = TerminationError(win32);
            int pid = 0;
            try {
                var exception = Assert.Throws<InvalidOperationException>(() => CodeRename.Run(dotnet, Arguments(0), 1, process => {
                    pid = process.Id;
                    throw failure;
                }));
                Assert.That(pid, Is.Not.EqualTo(0));
                Assert.That(exception.InnerException, Is.SameAs(failure));
                using var childProcess = Process.GetProcessById(pid);
                Assert.That(childProcess.HasExited, Is.False);
            } finally {
                // The simulated permission failure leaves cleanup to the test owner.
                if (pid is not 0) {
                    using var childProcess = Process.GetProcessById(pid);
                    if (!childProcess.HasExited) childProcess.Kill();
                    childProcess.WaitForExit();
                }
            }
        }

        [Test]
        public void HeartbeatChildCompletesAfterMoreThanSixtySeconds() {
            var clock = Stopwatch.StartNew();
            CodeRename.Run(dotnet, Quote(child) + " " + Quote(release) + " heartbeat");
            Assert.That(clock.Elapsed.TotalSeconds, Is.GreaterThan(60));
            TestContext.WriteLine("Heartbeat child completed in " + clock.Elapsed.TotalSeconds + " seconds.");
        }

        [Test]
        public void CpuProgressKeepsSilentChildAlive() {
            CodeRename.Run(dotnet, Quote(child) + " " + Quote(release) + " cpu", 1000);
        }

        [Test]
        public void HeartbeatsRenewTheInactivityBudget() {
            // Cancel after several renewals; a total deadline would report a stall first.
            var clock = Stopwatch.StartNew();
            Assert.Throws<OperationCanceledException>(() => CodeRename.Run(dotnet,
                Quote(child) + " " + Quote(release) + " heartbeat", 2000,
                cancel: () => clock.Elapsed.TotalSeconds >= 5));
        }

        [Test]
        public void CancelKillsAndReapsChildWithoutChangingProjectScripts() {
            int pid = 0;
            var error = Assert.Throws<OperationCanceledException>(() => CodeRename.Run(dotnet,
                Quote(child) + " " + Quote(release) + " hang", terminate: process => {
                    pid = process.Id;
                    process.Kill();
                }, cancel: () => File.Exists(release + ".ready")));
            Assert.That(error.Message, Does.Contain("preview canceled"));
            Assert.That(File.Exists(release), Is.False);
            try {
                using var process = Process.GetProcessById(pid);
                Assert.That(process.HasExited, Is.True);
            } catch (ArgumentException) { }
        }

        private string Arguments(int exitCode) {
            return Quote(child) + " " + Quote(release) + " " + exitCode;
        }

        private void Release(Process process) {
            File.WriteAllText(release, "exit");
            Assert.That(process.WaitForExit(10000), Is.True, "The child must exit between the expired wait and Kill.");
        }

        private static Exception TerminationError(bool win32) {
            return win32 ? new Win32Exception(5, "Termination denied by test.") : new InvalidOperationException("Child exit raced with Kill.");
        }

        private static void AssertResult(int exitCode, TestDelegate run) {
            if (exitCode is 0) Assert.DoesNotThrow(run);
            else {
                var exception = Assert.Throws<InvalidOperationException>(run);
                Assert.That(exception.Message, Does.Contain("CodeRename failed (" + exitCode + ")"));
                Assert.That(exception.Message, Does.Contain("child output"));
                Assert.That(exception.Message, Does.Contain("child error"));
            }
        }

        private static string Quote(string value) {
            return "\"" + value + "\"";
        }
    }

    public enum CodeRenameCountFixture { Original = 1 }

    public sealed class CodeRenameCountTests {
        [TestCase(false)]
        [TestCase(true)]
        public void CountsMatchEveryRewrittenSiteIncludingCref(bool cref) {
            var folder = "Assets/CodeRenameCounts_" + Guid.NewGuid().ToString("N");
            var first = folder + "/First.cs";
            var second = folder + "/Second.cs";
            using var guard = new FileGuard(first, second);
            EditorApplication.LockReloadAssemblies();
            AssetDatabase.StartAssetEditing();
            try {
                var documentation = cref ? "/// <summary><see cref=\"CodeRenameCountFixture.Original\"/> <see cref=\"CodeRenameCountFixture.Original\"/></summary>\n" : "";
                var source = "using RiseOn.Core.Tests;\n" + documentation + "internal static class First { const CodeRenameCountFixture A = CodeRenameCountFixture.Original; const CodeRenameCountFixture B = CodeRenameCountFixture.Original; const string Comment = \"CodeRenameCountFixture.Original\"; }";
                File.WriteAllText(first, source);
                File.WriteAllText(second, "using RiseOn.Core.Tests; internal static class Second { const CodeRenameCountFixture A = CodeRenameCountFixture.Original; }");
                foreach (var path in new[] { first, second }) File.WriteAllText(path + ".meta", "fileFormatVersion: 2\nguid: " + Guid.NewGuid().ToString("N") + "\n");
                var paths = new[] { first, second }.Select(Path.GetFullPath).ToArray();
                var before = paths.ToDictionary(path => path, File.ReadAllBytes);
                var metas = paths.ToDictionary(path => path, path => File.ReadAllBytes(path + ".meta"));
                var plan = CodeRename.Preview(typeof(CodeRenameCountFixture), new[] { ("Original", "Renamed") });
                Assert.That(plan.Paths, Is.EquivalentTo(paths));
                Assert.That(plan.ReferenceCounts[paths[0]], Is.EqualTo(cref ? 4 : 2));
                Assert.That(plan.ReferenceCounts[paths[1]], Is.EqualTo(1));
                Assert.That(plan.TotalReferences, Is.EqualTo(cref ? 5 : 3));
                foreach (var path in paths) Assert.That(File.ReadAllBytes(path), Is.EqualTo(before[path]), "Preview writes no script");
                Assert.That(CodeRename.Apply(plan), Is.EquivalentTo(paths));
                Assert.That(File.ReadAllText(first), Is.EqualTo(source.Replace("Fixture.Original", "Fixture.Renamed").Replace("const string Comment = \"CodeRenameCountFixture.Renamed\"", "const string Comment = \"CodeRenameCountFixture.Original\"")));
                Assert.That(File.ReadAllText(second), Does.Contain("Fixture.Renamed"));
                foreach (var path in paths) Assert.That(File.ReadAllBytes(path + ".meta"), Is.EqualTo(metas[path]));
            } finally {
                try { guard.Dispose(); }
                finally { AssetDatabase.StopAssetEditing(); EditorApplication.UnlockReloadAssemblies(); }
            }
        }

        [Test]
        public void EmptyPreviewHasZeroCounts() {
            var plan = CodeRename.Preview(typeof(CodeRenameCountFixture), Array.Empty<(string, string)>());
            Assert.That(plan.Paths, Is.Empty);
            Assert.That(plan.ReferenceCounts, Is.Empty);
            Assert.That(plan.TotalReferences, Is.Zero);
        }
    }
}