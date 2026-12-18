using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RiseOn.Core.Editor {
    public static class CoreActions {
        static string ProjectRoot => Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory();
        public static bool HasAiGuide() => AiInstallAction.IsCurrent(ProjectRoot, out _);
        public static bool HasAiGuideDrift() {
            AiInstallAction.IsCurrent(ProjectRoot, out var drift);
            return drift;
        }
        static bool? cliAvailable;
        static string cliVersion;
        public static bool IsUnityCliAvailable { get { EnsureCli(); return cliAvailable == true; } }
        public static IssueDescriptor UnityCliIssue {
            get {
                if (IsUnityCliAvailable) return null;
                var text = string.IsNullOrEmpty(cliVersion) ? "Unity CLI is unavailable on PATH. Install it with the official installer, then rerun RiseOn commands." : "Unity CLI " + cliVersion + " is outside the CLI 1.0.x range supported by com.unity.pipeline 1.0.1.";
                return new IssueDescriptor("core/unity-cli/unavailable/all", "unity-cli.available", IssueSeverity.Info, false, "all", text, fixes: new[] { new IssueFix("core.unity.install", IssueFixKind.ExternalStep) });
            }
        }
        internal static bool IsSupportedCliVersion(string value) => Version.TryParse(value?.Trim(), out var version) && version.Major == 1 && version.Minor == 0;
        // A bare "unity" can relaunch the Editor before Windows considers PATH.
        internal static ProcessStartInfo CliVersionStart(string searchPath, string editorPath) {
            bool windows = Path.DirectorySeparatorChar == '\\';
            foreach (var raw in (searchPath ?? "").Split(Path.PathSeparator)) {
                var folder = windows ? raw.Trim() : raw;
                if (windows && folder.Length >= 2 && folder[0] == '"' && folder[folder.Length - 1] == '"')
                    folder = folder.Substring(1, folder.Length - 2);
                if (windows ? !LocalDrivePath(folder) : !folder.StartsWith("/", StringComparison.Ordinal)) continue;
                try {
                    var candidate = Path.GetFullPath(Path.Combine(folder, windows ? "unity.exe" : "unity"));
                    if (!File.Exists(candidate)) continue;
                    if (windows) {
                        if (string.Equals(candidate, Path.GetFullPath(editorPath), StringComparison.OrdinalIgnoreCase)) continue;
                        // Reject other Editor versions, including aliases to the Editor image.
                        if (string.Equals(FileVersionInfo.GetVersionInfo(candidate).FileDescription, "Unity Editor", StringComparison.OrdinalIgnoreCase)) continue;
                    } else {
                        // Standard Unix installs may expose the CLI through a symlink.
                        candidate = PhysicalPath(candidate);
                        if (candidate == null || candidate == PhysicalPath(editorPath) || Access(candidate, 1) != 0) continue;
                        if (IsMacEditorImage(candidate) ||
                            Directory.Exists(Path.Combine(Path.GetDirectoryName(candidate), "Data", "Managed", "UnityEngine"))) continue;
                    }
                    return new ProcessStartInfo(candidate, "--version") {
                        UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
                    };
                } catch (Exception error) when (error is IOException || error is ArgumentException ||
                    error is UnauthorizedAccessException || error is NotSupportedException || error is System.ComponentModel.Win32Exception) {
                    // A malformed or inaccessible entry must not hide a later installation.
                }
            }
            return null;
        }
        internal static bool IsMacEditorImage(string path) => path.EndsWith(".app/Contents/MacOS/Unity", StringComparison.OrdinalIgnoreCase);
        static bool LocalDrivePath(string value) => value.Length >= 3 && value[1] == ':' &&
            (value[2] == '\\' || value[2] == '/') &&
            (value[0] >= 'A' && value[0] <= 'Z' || value[0] >= 'a' && value[0] <= 'z');
        static string PhysicalPath(string path) {
            var result = RealPath(path, IntPtr.Zero);
            if (result == IntPtr.Zero) return null;
            try { return System.Runtime.InteropServices.Marshal.PtrToStringUTF8(result); }
            finally { Free(result); }
        }
        [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "realpath")]
        static extern IntPtr RealPath(string path, IntPtr buffer);
        [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "free")]
        static extern void Free(IntPtr memory);
        [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "access")]
        static extern int Access(string path, int mode);
        static void EnsureCli() {
            if (cliAvailable.HasValue) return;
            try {
                var start = CliVersionStart(Environment.GetEnvironmentVariable("PATH"), EditorApplication.applicationPath);
                if (start == null) { cliAvailable = false; return; }
                using var process = Process.Start(start);
                if (process == null || !process.WaitForExit(2000)) { try { process?.Kill(); } catch { } cliAvailable = false; return; }
                cliVersion = (process.StandardOutput.ReadToEnd() + " " + process.StandardError.ReadToEnd()).Trim().Split('\n').FirstOrDefault()?.Trim();
                cliAvailable = process.ExitCode == 0 && cliVersion != null && IsSupportedCliVersion(cliVersion);
            } catch { cliAvailable = false; }
        }
        internal static void RefreshCliAvailability() { cliAvailable = null; cliVersion = null; EnsureCli(); }
        [MenuItem("RiseOn/AI/Install Guide and Skills", priority = 2000)]
        public static void InstallAiGuide() {
            var plan = IssueService.Preview("core.ai.install", "{}");
            var result = IssueService.ApplyPlan(plan, plan.revision);
            if (result.status != "applied" && result.status != "noOp") Debug.LogError(result.message);
        }

        internal static string Hash(string path) {
            if (!File.Exists(path)) return "missing";
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
        internal static string MergeMarkedBlock(string existing, string block, string marker) {
            const string beginPrefix = "<!-- RISEON-AI-BEGIN ";
            const string end = "<!-- RISEON-AI-END -->";
            var begin = beginPrefix + marker + " hash=" + HashText(block.Trim()) + " -->";
            var start = existing.IndexOf(beginPrefix + marker + " hash=", StringComparison.Ordinal);
            if (MarkedBlockDrift(existing)) return existing;
            if (start < 0) return existing + Environment.NewLine + Environment.NewLine + begin + Environment.NewLine + block.Trim() + Environment.NewLine + end + Environment.NewLine;
            var finish = existing.IndexOf(end, start + begin.Length, StringComparison.Ordinal);
            if (finish < 0) return existing;
            return existing.Substring(0, start) + begin + Environment.NewLine + block.Trim() + Environment.NewLine + existing.Substring(finish);
        }
        internal static string HashText(string value) {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }
        internal static bool MarkedBlockDrift(string existing) {
            const string prefix = "<!-- RISEON-AI-BEGIN ";
            var start = existing.IndexOf(prefix, StringComparison.Ordinal);
            const string close = "<!-- RISEON-AI-END -->";
            if (start < 0) return existing.Contains(close);
            if (start != existing.LastIndexOf(prefix, StringComparison.Ordinal) ||
                existing.IndexOf(close, StringComparison.Ordinal) != existing.LastIndexOf(close, StringComparison.Ordinal) ||
                !existing.Substring(start).StartsWith(prefix + "v1 hash=", StringComparison.Ordinal)) return true;
            var headerEnd = existing.IndexOf(" -->", start, StringComparison.Ordinal);
            var end = existing.IndexOf("<!-- RISEON-AI-END -->", headerEnd < 0 ? start : headerEnd, StringComparison.Ordinal);
            if (headerEnd < 0 || end < 0) return true;
            var header = existing.Substring(start, headerEnd - start);
            var marker = header.IndexOf(" hash=", StringComparison.Ordinal);
            if (marker < 0) return true;
            var contentStart = existing.IndexOf('\n', headerEnd) + 1;
            if (contentStart <= headerEnd || contentStart > end || existing.IndexOf(close, StringComparison.Ordinal) != end) return true;
            var lineBreak = existing.Substring(headerEnd + 4, contentStart - headerEnd - 4);
            if (lineBreak != "\n" && lineBreak != "\r\n") return true;
            var body = existing.Substring(contentStart, end - contentStart);
            if (!body.EndsWith(lineBreak, StringComparison.Ordinal)) return true;
            return !string.Equals(HashText(body.Substring(0, body.Length - lineBreak.Length)), header.Substring(marker + 6), StringComparison.OrdinalIgnoreCase);
        }
    }

    sealed class UnityCliInstallAction : ICoreAction {
        internal static string InstallerCommand(RuntimePlatform platform) => platform switch {
            RuntimePlatform.WindowsEditor => "irm https://unity.com/install.ps1 | iex",
            RuntimePlatform.OSXEditor or RuntimePlatform.LinuxEditor => "curl -fsSL https://unity.com/install.sh | bash",
            _ => throw new PlatformNotSupportedException($"Unsupported Editor platform: {platform}")
        };
        internal static ProcessStartInfo InstallerStart(RuntimePlatform platform, string command) => platform switch {
            RuntimePlatform.WindowsEditor => new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + command + "\""),
            RuntimePlatform.OSXEditor or RuntimePlatform.LinuxEditor => new ProcessStartInfo("/bin/bash", "-lc \"" + command.Replace("\\\"", "\\\\\\\"") + "\""),
            _ => throw new PlatformNotSupportedException($"Unsupported Editor platform: {platform}")
        };
        public ActionDescriptor Descriptor { get; } = new() { id = "core.unity.install", description = "Run the official Unity CLI installer", kind = ActionKind.ExternalStep, sideEffects = "Starts the official Unity installer after explicit user action", headless = false };
        public ActionPlan Preview(string inputJson) => new() { actionId = Descriptor.id, inputJson = inputJson ?? "{}", revision = Revision.Current(), warnings = new[] { "The installer is an explicit external step." } };
        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            if (!string.Equals(plan?.revision, expectedRevision, StringComparison.Ordinal)) return new ActionResult { status = "stalePlan", errorCode = "stalePlan" };
            if (Application.isBatchMode) return new ActionResult { status = "externalStepRequired", errorCode = "externalStepRequired", message = "Install Unity CLI from an interactive Editor session." };
            var command = InstallerCommand(Application.platform);
            try {
                var start = InstallerStart(Application.platform, command);
                start.UseShellExecute = false; start.CreateNoWindow = false;
                using var process = Process.Start(start);
                if (process == null) return new ActionResult { status = "partialFailure", errorCode = "installerStartFailed", message = "Could not start the official Unity CLI installer.", warnings = new[] { command } };
                if (!process.WaitForExit(120000)) { try { process.Kill(); } catch { } return new ActionResult { status = "partialFailure", errorCode = "installerTimeout", message = "The official Unity CLI installer did not finish within two minutes.", warnings = new[] { command } }; }
                CoreActions.RefreshCliAvailability();
                return CoreActions.IsUnityCliAvailable
                    ? new ActionResult { status = "applied", changed = true, message = "Unity CLI is available at " + command }
                    : new ActionResult { status = "externalStepRequired", errorCode = "externalStepRequired", message = "The installer finished, but Unity CLI is still unavailable. Run the command again after checking its output.", warnings = new[] { command } };
            } catch (Exception error) {
                return new ActionResult { status = "partialFailure", errorCode = "installerFailed", message = error.Message, warnings = new[] { command } };
            }
        }
    }

    sealed class AiInstallAction : ICoreAction {
        public ActionDescriptor Descriptor { get; } = new() { id = "core.ai.install", description = "Install the RiseOn AI guide and skills", kind = ActionKind.Mutation, sideEffects = "Writes Docs/AI, .claude and .agents plus marked instruction blocks", headless = true };
        static string Root => Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory();
        internal static readonly string SkillContent = "---\nname: riseon-setup\ndescription: Discover and operate RiseOn pack setup through the installed Unity CLI.\n---\n\nRead `Docs/AI/RiseOnSetup.md`. Start with `unity --version` and `unity status --until-ready`. With the project Editor open, discover registered actions and issues through `unity command riseon actions` and `unity command riseon issues`. Preview before applying; preserve the returned plan and expected revision. Collect again and compile. Retry only exit code 17. Request missing capabilities instead of editing package YAML.\n";
        internal static readonly string GuideContent = "# RiseOn setup guide\n\nFirst run `unity --version`. Use Unity CLI 1.0.x. The project pins `com.unity.pipeline` 1.0.1. If the Unity CLI is missing or incompatible, report the official install command (`irm https://unity.com/install.ps1 | iex` on Windows; `curl -fsSL https://unity.com/install.sh | bash` on macOS). Installation requires an explicit developer action. Recheck the version afterwards.\n\nFrom the project directory with its Editor open, run `unity status --until-ready`, then discover `unity command riseon actions` and `unity command riseon issues --include-info`. The Core provider ID is `core`. Discover `unity command riseon actions --pack core` and `unity command riseon issues --pack core --include-info`. Preview `unity command riseon run --action core.ai.install --input '{}' --mode preview` to install the guide. When upgrading from the previous provider, use the `core` prefix for pack filters, action IDs and issue IDs. Finish pending operations first, discard old previews and rediscover actions. Check `complete` and `unavailableProviders` before relying on an empty issue list. Use the action schemas; never guess property paths. Run `unity command riseon run --action <id> --input '<json>' --mode preview`. Use `--json --result-only` to capture the preview plan without the response envelope. Preserve the entire returned plan. Apply with that serialized plan as `--input`, its revision as `--expected-revision`, and a stable `--request-id` when the descriptor requires one. `unity command riseon fix --id <issueId>` follows the same preview/apply protocol. Input-bearing issues may instead expose an edit locator.\n\nCollect issues again and compile after a mutation. Retry only exit code 17 while the Editor is settling; other failures need investigation. Never edit package YAML when a command or provider is unavailable. External steps remain explicit and secrets never belong in reports.\n\nAction authors register each DTO with `ProviderRegistry.Register<TInput>`. The descriptor schema is generated from the same serialized fields used by strict Preview/Apply parsing. Unknown members and missing required fields are rejected, including managed-reference payloads. Managed references use `{ \"type\": \"assembly-qualified implementation\", \"data\": { ... } }`; Unity asset references use project-relative paths.\n\nA field marked `[Secret]` is held only in Editor memory. Preview returns `isSet` plus an opaque token, never the raw value. Apply consumes that token; preview again after an Editor reload or ten minutes. Do not put secrets in command transcripts or logs.\n\nPackage actions are asynchronous. Await their terminal result; never treat request creation as success. After a domain reload, preview `unity command riseon run --action core.pack.result` and apply that read plan with its revision to inspect the durable outcome. Failed mediation removal restores its saved settings snapshot.\n\nUse `unity command riseon issues --scope settings`, `--scope build`, or `--scope all`. Blocking and target-specific validation issues are build-scoped; informational authoring issues are settings-scoped.\n";
        const string Instruction = "Read Docs/AI/RiseOnSetup.md and the riseon-setup skill in this project. Discover registered actions, preview mutations, apply with the returned revision, then collect issues again.";
        static readonly UTF8Encoding StrictUtf8 = new(false, true);
        const string LegacyInstruction = "Use the installed RiseOn setup guide and skills. Discover setup capabilities from the project, preview mutations, apply with the returned revision, and collect issues again.";
        static (string path, string managed)[] Targets(string root) => new[] {
            (Path.Combine(root, "Docs", "AI", "RiseOnSetup.md"), Managed(GuideContent)),
            (Path.Combine(root, ".claude", "skills", "riseon-setup", "SKILL.md"), Managed(SkillContent)),
            (Path.Combine(root, ".agents", "skills", "riseon-setup", "SKILL.md"), Managed(SkillContent)),
            (Path.Combine(root, "CLAUDE.md"), (string)null),
            (Path.Combine(root, "AGENTS.md"), (string)null)
        };

        // File.Exists alone conflates a missing file, a directory and an inaccessible path.
        static bool Exists(string root, string path) {
            return Check(path, false);

            bool Check(string item, bool directory) {
                if (string.IsNullOrEmpty(item)) throw new IOException("Invalid project path.");
                if (item != root && !Check(Path.GetDirectoryName(item), true)) return false;
                FileAttributes attributes;
                try { attributes = File.GetAttributes(item); }
                catch (Exception error) when (item != root && (error is FileNotFoundException or DirectoryNotFoundException)) { return false; }
                if ((attributes & FileAttributes.ReparsePoint) != 0 || ((attributes & FileAttributes.Directory) != 0) != directory)
                    throw new IOException("Unexpected path type: " + item);
                return true;
            }
        }

        static string MergeInstruction(string text) {
            const string begin = "<!-- RISEON-AI-BEGIN";
            const string end = "<!-- RISEON-AI-END";
            var start = text.IndexOf(begin, StringComparison.Ordinal);
            var finish = text.IndexOf(end, StringComparison.Ordinal);
            if (start < 0 && finish < 0) return OpenFence(text) ? null : CoreActions.MergeMarkedBlock(text, Instruction, "v1");
            if (start < 0 || finish < start || start != text.LastIndexOf(begin, StringComparison.Ordinal) ||
                finish != text.LastIndexOf(end, StringComparison.Ordinal) || CoreActions.MarkedBlockDrift(text)) return null;
            var after = finish + "<!-- RISEON-AI-END -->".Length;
            if (after > text.Length || !text.Substring(start).StartsWith(begin + " v1 hash=", StringComparison.Ordinal) ||
                !text.Substring(finish).StartsWith(end + " -->", StringComparison.Ordinal)) return null;
            if (start != 0 && text[start - 1] != '\n' && !(start == 1 && text[0] == '\uFEFF')) return null;
            if (after < text.Length && text[after] != '\n' && !(text[after] == '\r' && after + 1 < text.Length && text[after + 1] == '\n')) return null;
            if (OpenFence(text.Substring(0, start))) return null;
            // Match an actual writer payload, not merely a self-consistent hash of arbitrary text.
            var eol = text[text.IndexOf('\n', start) - 1] == '\r' ? "\r\n" : "\n";
            string Block(string body) => begin + " v1 hash=" + CoreActions.HashText(body) + " -->" + eol + body + eol + end + " -->";
            var existing = text.Substring(start, after - start);
            if (existing == Block(Instruction)) return text;
            if (existing != Block(LegacyInstruction)) return null;
            return text.Substring(0, start) + Block(Instruction) + text.Substring(after);

            // A delimiter indented to column four is literal code, even when it looks like a closing fence.
            static bool OpenFence(string value) {
                var delimiter = '\0';
                var length = 0;
                using var reader = new StringReader(value.Length > 0 && value[0] == '\uFEFF' ? value.Substring(1) : value);
                while (reader.ReadLine() is string line) {
                    var start = 0;
                    while (start < line.Length && line[start] == ' ') start++;
                    if (start > 3 || start == line.Length) continue;
                    var symbol = line[start];
                    if (symbol != '~' && symbol != '`') continue;
                    var at = start + 1;
                    while (at < line.Length && line[at] == symbol) at++;
                    var count = at - start;
                    if (length == 0) {
                        if (count < 3 || symbol == '`' && line.IndexOf(symbol, at) >= 0) continue;
                        delimiter = symbol;
                        length = count;
                    } else if (symbol == delimiter && count >= length) {
                        while (at < line.Length && (line[at] == ' ' || line[at] == '\t')) at++;
                        if (at == line.Length) length = 0;
                    }
                }
                return length != 0;
            }
        }

        static List<(string path, byte[] before, byte[] after)> Collect(string root) {
            var changes = new List<(string, byte[], byte[])>();
            foreach (var (path, managed) in Targets(root)) {
                var before = Exists(root, path) ? File.ReadAllBytes(path) : null;
                // Decode bytes directly. A user BOM round-trips as U+FEFF. A generated file must be BOM-free.
                var text = before == null ? "" : StrictUtf8.GetString(before);
                var next = managed == null ? MergeInstruction(text) : (before == null || CanReplace(text, managed) ? managed : null);
                if (text.IndexOf('\0') >= 0 || next == null) throw new IOException("Review edited or incompatible AI document: " + path);
                if (next != text) changes.Add((path, before, StrictUtf8.GetBytes(next)));
            }
            return changes;
        }
        internal static bool IsCurrent(string root, out bool drift) {
            try {
                var changes = Collect(root);
                drift = changes.Any(item => item.before != null);
                return changes.Count == 0;
            } catch (Exception error) when (error is IOException or UnauthorizedAccessException or DecoderFallbackException) {
                drift = true;
                return false;
            }
        }
        public ActionPlan Preview(string inputJson) {
            var plan = new ActionPlan { actionId = Descriptor.id, inputJson = inputJson ?? "{}", revision = Revision.Current() };
            foreach (var (path, _) in Targets(Root)) plan.changes.Add(new FileChange(path, CoreActions.Hash(path), "planned", "write-or-merge"));
            return plan;
        }
        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            if (!string.Equals(plan.revision, expectedRevision, StringComparison.Ordinal)) return new ActionResult { status = "stalePlan", errorCode = "stalePlan", message = "The project changed after preview; collect and preview again." };
            return Install(Root);
        }
        internal static ActionResult Install(string root) {
            var changes = new List<FileChange>();
            var opened = new Dictionary<string, FileStream>(StringComparer.Ordinal);
            var started = false;
            try {
                var pending = Collect(root);
                // Keep existing files open across preflight and writes. Preserve their identity and permissions.
                foreach (var (path, before, _) in pending) {
                    if (before == null) continue;
                    if (!Exists(root, path) || (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) throw new IOException("Cannot update: " + path);
                    var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
                    opened.Add(path, stream);
                    using var buffer = new MemoryStream();
                    stream.CopyTo(buffer);
                    if (!before.SequenceEqual(buffer.ToArray())) throw new IOException("Document changed: " + path);
                }
                // Check create access with a unique, automatically removed sibling before opening any final target for creation.
                foreach (var (path, before, _) in pending) {
                    if (before != null) continue;
                    if (Exists(root, path)) throw new IOException("Document appeared: " + path);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (Exists(root, path)) throw new IOException("Document appeared: " + path);
                    var probe = Path.Combine(Path.GetDirectoryName(path), ".riseon-" + Guid.NewGuid().ToString("N") + ".tmp");
                    using var handle = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.DeleteOnClose);
                }
                started = true;
                foreach (var (path, before, after) in pending) {
                    if (before == null) {
                        if (Exists(root, path)) throw new IOException("Document appeared: " + path);
                        opened.Add(path, new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
                    }
                    var stream = opened[path];
                    stream.Position = 0;
                    stream.Write(after, 0, after.Length);
                    stream.SetLength(after.Length);
                    stream.Flush();
                    changes.Add(new FileChange(path, before == null ? "missing" : CoreActions.HashText(StrictUtf8.GetString(before)), CoreActions.HashText(StrictUtf8.GetString(after)), "write"));
                }
                return new ActionResult { status = changes.Count == 0 ? "noOp" : "applied", changed = changes.Count > 0, changes = changes, undo = false };
            } catch (Exception error) when (!started && (error is IOException or UnauthorizedAccessException or DecoderFallbackException)) {
                return new ActionResult { status = "needsInput", errorCode = "needsInput", message = error.Message };
            } finally {
                foreach (var stream in opened.Values) stream.Dispose();
            }
        }
        internal static string Managed(string value) {
            var marker = "<!-- RISEON-AI-MANAGED " + CoreActions.HashText(value) + " -->";
            // A skill must start with YAML. Keep the ownership marker in the Markdown body.
            return value == SkillContent ? value + "\n" + marker + "\n" : marker + "\n" + value;
        }
        internal static bool CanReplace(string existing, string expected) {
            if (existing == expected) return true;
            // Recognize the exact current generated body in the original marker-first layout.
            // A matching marker alone is insufficient: any body/footer edit must remain user-owned.
            if (expected == Managed(SkillContent)) {
                var legacyMarker = "<!-- RISEON-AI-MANAGED " + CoreActions.HashText(SkillContent) + " -->";
                if (existing == legacyMarker + "\n" + SkillContent || existing == legacyMarker + "\r\n" + SkillContent) return true;
            }
            // Only known, unmodified outputs of the original writer are eligible for migration.
            var hash = CoreActions.HashText(existing);
            if (expected == Managed(GuideContent)) return hash == "0d1c2989bd8f5346cb154acdc483bd6c63b1a8051a272015319542e0ff1d5008" || hash == "288d460205eca8e9068d00b983ec3d5025423c41bbc70b7a7cd0acf391f3399b" || hash == "f2e11a7197b68395a7f0d1db1e6c23d1533f67be57ef21fa574910988aae94f0" || hash == "a8b666a6fcf44875c7547185114fd6746e1d87e53ce6987f19799fa7f9f20ccc" || hash == "b945e9f9a0cc40e561be498fbe81059632c0c6c0849cfde19b522b56ff71c15d";
            return expected == Managed(SkillContent) && (hash == "62e0bd0848af47ade9112f82fa205b0d4b74e4acdf2f8febe4299cb0e0dc0146" || hash == "f1f97e50644212a363ee9554d0e921450e1fbcb4e5e726025ee4e29cc61f6a7d" || hash == "4cc4649798e24ab6dbd5a48689e6b1d919305ddda6fab18382e9a4757fd726d1");
        }
    }
}