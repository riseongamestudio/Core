using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RiseOn.Utility.Editor {
    /// <summary>Previews symbol-bound member renames, then applies only the files reviewed in that preview.</summary>
    public static class CodeRename {
        /// <summary>A frozen preview; Paths lists every file Apply may write.</summary>
        public sealed class Plan {
            private readonly Change[] changes;
            internal readonly Dictionary<string, byte[]> sources;
            /// <summary>The member name pairs reviewed by this preview.</summary>
            public IReadOnlyList<(string From, string To)> Renames { get; }
            public IReadOnlyList<string> Paths { get; }
            /// <summary>Number of symbol-bound reference sites rewritten in each file in Paths.</summary>
            public IReadOnlyDictionary<string, int> ReferenceCounts { get; }
            /// <summary>Total number of rewritten reference sites, including XML cref.</summary>
            public int TotalReferences { get; }
            internal Plan(Change[] changes, IReadOnlyCollection<(string From, string To)> renames, Dictionary<string, byte[]> sources) {
                this.sources = sources;
                Renames = Array.AsReadOnly(renames.ToArray());
                this.changes = changes;
                Paths = Array.AsReadOnly(changes.Select(change => change.Path).ToArray());
                ReferenceCounts = new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(changes.ToDictionary(change => change.Path, change => change.ReferenceCount));
                TotalReferences = changes.Sum(change => change.ReferenceCount);
            }
            internal Change[] Changes => changes;
        }

        [Serializable] internal sealed class Change {
            public string Path;
            public string Before;
            public string After;
            public int ReferenceCount;
        }
        [Serializable] private sealed class Inverse { public Rename[] Renames; public Change[] Sources; }
        [Serializable] private sealed class Response { public Change[] Changes; }
        [Serializable] private sealed class Rename { public string From; public string To; }
        [Serializable] private sealed class Input {
            public string Name;
            public string[] Sources;
            public string[] References;
            public string[] Defines;
        }
        [Serializable] private sealed class Request {
            public string TypeName;
            public string TypeAssembly;
            public Rename[] Renames;
            public Input[] Assemblies;
            public string[] Writable;
        }

        /// <summary>
        /// Finds references by symbol identity, including XML cref; ordinary comments, strings and other types stay untouched.<br/>
        /// A constructed generic type selects the definition and all its constructions.<br/>
        /// Call before regenerating the type, show Paths and ReferenceCounts, then offer Apply as a separate action.<br/>
        /// Uses Unity's bundled Roslyn in a separate process; failure aborts the preview without writing project scripts.
        /// </summary>
        public static Plan Preview(Type type, IReadOnlyCollection<(string From, string To)> renames) {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (renames == null) throw new ArgumentNullException(nameof(renames));
            var snapshots = Scripts().Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(path => path, File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
            if (renames.Count is 0) return new Plan(Array.Empty<Change>(), renames, snapshots);
            var writable = snapshots.Keys.ToArray();
            var assemblies = CompilationPipeline.GetAssemblies(AssembliesType.Editor).Concat(CompilationPipeline.GetAssemblies(AssembliesType.Player)).ToArray();
            var targetAssembly = type.Assembly.GetName().Name;
            var sourceAssembly = assemblies.Any(assembly => assembly.name == targetAssembly);
            var relevant = sourceAssembly ? assemblies.Where(assembly => assembly.name == targetAssembly || assembly.assemblyReferences.Any(reference => reference.name == targetAssembly)) : assemblies;
            var inputs = relevant.Select(assembly => new Input {
                Name = assembly.name,
                Sources = assembly.sourceFiles.Select(Path.GetFullPath).ToArray(),
                References = assembly.allReferences.Select(Path.GetFullPath).Where(File.Exists).Distinct().ToArray(),
                Defines = assembly.defines
            }).ToList();
            var known = assemblies.SelectMany(assembly => assembly.sourceFiles).Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var excluded = writable.Where(path => !known.Contains(path)).ToArray();
            if (excluded.Length > 0) inputs.Add(new Input {
                Name = "CodeRenameExcludedScripts", Sources = excluded,
                References = assemblies.SelectMany(assembly => assembly.allReferences).Concat(assemblies.Select(assembly => assembly.outputPath)).Select(Path.GetFullPath).Where(File.Exists).Distinct().ToArray(),
                Defines = assemblies.SelectMany(assembly => assembly.defines).Distinct().ToArray()
            });
            var request = new Request {
                TypeName = (type.IsGenericType ? type.GetGenericTypeDefinition() : type).FullName,
                TypeAssembly = type.Assembly.GetName().Name,
                Renames = renames.Select(rename => new Rename { From = rename.From, To = rename.To }).ToArray(),
                Writable = writable,
                Assemblies = inputs.ToArray()
            };
            var folder = Path.GetFullPath("Library/RiseOn/CodeRename");
            Directory.CreateDirectory(folder);
            var (dotnet, compiler, framework) = UnityScriptingTools.Resolve();
            var source = Path.Combine(PackageInfo.FindForAssembly(typeof(CodeRename).Assembly).resolvedPath, "CodeRename~/Rename.cs");
            var executable = Path.Combine(folder, "Rename.dll");
            var references = Directory.GetFiles(framework, "*.dll").Where(Managed).Concat(new[] { Path.Combine(compiler, "Microsoft.CodeAnalysis.dll"), Path.Combine(compiler, "Microsoft.CodeAnalysis.CSharp.dll") });
            var response = Path.Combine(folder, "build.rsp");
            File.WriteAllLines(response, new[] { "-nologo", "-nostdlib", "-target:exe", "-out:" + Quote(executable), Quote(source) }.Concat(references.Select(path => "-reference:" + Quote(path))));
            Run(dotnet, "exec " + Quote(Path.Combine(compiler, "csc.dll")) + " @" + Quote(response));
            foreach (var name in new[] { "Microsoft.CodeAnalysis.dll", "Microsoft.CodeAnalysis.CSharp.dll", "System.Collections.Immutable.dll", "System.Reflection.Metadata.dll" }) {
                var dependency = Path.Combine(compiler, name);
                if (File.Exists(dependency)) File.Copy(dependency, Path.Combine(folder, name), true);
            }
            File.Copy(Path.Combine(compiler, "csc.runtimeconfig.json"), Path.Combine(folder, "Rename.runtimeconfig.json"), true);
            var input = Path.Combine(folder, "request.json");
            var output = Path.Combine(folder, "response.json");
            File.WriteAllText(input, JsonUtility.ToJson(request));
            Run(dotnet, Quote(executable) + " " + Quote(input) + " " + Quote(output));
            var result = JsonUtility.FromJson<Response>(File.ReadAllText(output));
            if (result?.Changes == null) throw new InvalidOperationException("CodeRename returned no preview.");
            return new Plan(result.Changes, renames, snapshots);

            // ReadyToRun framework assemblies cannot all be inspected by the Editor's Mono loader.
            static bool Managed(string path) {
                using var stream = File.OpenRead(path);
                using var reader = new BinaryReader(stream);
                stream.Position = 0x3c;
                var pe = reader.ReadUInt32();
                stream.Position = pe;
                if (reader.ReadUInt32() != 0x00004550) return false;
                stream.Position = pe + 24;
                var magic = reader.ReadUInt16();
                if (magic is not (0x10b or 0x20b)) return false;
                stream.Position = pe + 24 + (magic is 0x20b ? 112 : 96) + 14 * 8;
                return reader.ReadUInt32() != 0;
            }

            static string Quote(string value) {
                if (value.Contains('"') || value.Contains('\n') || value.Contains('\r')) throw new ArgumentException("Invalid process path.", nameof(value));
                return "\"" + value + "\"";
            }
        }

        internal static (string Root, string Dotnet) BundledScripting(string contents, RuntimePlatform platform) {
            var root = platform switch {
                RuntimePlatform.WindowsEditor or RuntimePlatform.LinuxEditor => contents,
                RuntimePlatform.OSXEditor => Path.Combine(contents, "Resources/Scripting"),
                _ => throw new PlatformNotSupportedException("CodeRename requires a Unity Editor platform.")
            };
            var executable = platform switch {
                RuntimePlatform.WindowsEditor => "dotnet.exe",
                RuntimePlatform.LinuxEditor or RuntimePlatform.OSXEditor => "dotnet",
                _ => throw new PlatformNotSupportedException($"Unsupported Editor platform: {platform}")
            };
            return (root, Path.Combine(root, "NetCoreRuntime", executable));
        }

        // Inactivity budget, not a deadline: allow four times the observed 72.15s cold read, rounded up.
        internal const int ProcessIdleMilliseconds = 300000;

        internal static void Run(string executable, string arguments, int idleMilliseconds = ProcessIdleMilliseconds, Action<Process> terminate = null, Func<bool> cancel = null) {
            if (idleMilliseconds <= 0) throw new ArgumentOutOfRangeException(nameof(idleMilliseconds));
            using var process = new Process { StartInfo = new ProcessStartInfo(executable, arguments) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                // csc.runtimeconfig.json enables one server GC heap per core for a one-shot tool.
                Environment = { ["DOTNET_gcServer"] = "0" }
            } };
            var output = new StringBuilder();
            var error = new StringBuilder();
            var clock = Stopwatch.StartNew();
            long progress = 0;
            long cpu = 0;
            process.OutputDataReceived += (_, line) => Record(line.Data, output, clock, ref progress);
            process.ErrorDataReceived += (_, line) => Record(line.Data, error, clock, ref progress);
            var showProgress = cancel == null && !Application.isBatchMode;
            var started = false;
            try {
                process.Start();
                started = true;
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                while (!process.WaitForExit(100)) {
                    process.Refresh();
                    if (process.HasExited) break;
                    long currentCpu;
                    try { currentCpu = process.TotalProcessorTime.Ticks; }
                    catch (InvalidOperationException) when (process.HasExited) { break; }
                    if (currentCpu > cpu) {
                        cpu = currentCpu;
                        Interlocked.Exchange(ref progress, clock.ElapsedMilliseconds);
                    }
                    var idle = clock.ElapsedMilliseconds - Interlocked.Read(ref progress);
                    var canceled = cancel?.Invoke() ?? (showProgress && EditorUtility.DisplayCancelableProgressBar(
                        "Code rename", $"Analyzing scripts: {clock.Elapsed.TotalSeconds:0}s; no activity for {idle / 1000d:0}s. Cancel stops the preview.", 0f));
                    if (canceled) {
                        if (Terminate(process, terminate)) throw new OperationCanceledException("CodeRename preview canceled; project scripts were not changed.");
                        break;
                    }
                    if (idle >= idleMilliseconds && Terminate(process, terminate)) {
                        throw new TimeoutException($"CodeRename process stalled: no CPU or stdout/stderr progress for {idleMilliseconds / 1000d:0.###} seconds (PID {process.Id}, elapsed {clock.Elapsed.TotalSeconds:0.###}s). Last output: {output} {error}");
                    }
                }
                // Drain asynchronous output even when exit races with cancellation or stall detection.
                process.WaitForExit();
                if (process.ExitCode is not 0) throw new InvalidOperationException($"CodeRename failed ({process.ExitCode}): {output} {error}");
            } finally {
                try {
                    // A monitor/UI failure must also release the real child. Injected kill failures remain observable in tests.
                    if (started && terminate == null && !process.HasExited) Terminate(process, null);
                } finally {
                    if (showProgress) EditorUtility.ClearProgressBar();
                }
            }

            static void Record(string line, StringBuilder destination, Stopwatch clock, ref long progress) {
                if (line == null) return;
                lock (destination) destination.AppendLine(line);
                Interlocked.Exchange(ref progress, clock.ElapsedMilliseconds);
            }

            static bool Terminate(Process process, Action<Process> terminate) {
                if (process.HasExited) return false;
                try {
                    if (terminate == null) process.Kill();
                    else terminate(process);
                } catch (Exception exception) {
                    // Kill can race with a normal exit on both Mono and Windows.
                    if (process.HasExited) return false;
                    throw new InvalidOperationException("CodeRename process stopped responding or was canceled and could not be terminated.", exception);
                }
                process.WaitForExit();
                return true;
            }
        }

        /// <summary>Validates all project scripts, then writes the reviewed changes with rollback on failure.</summary>
        public static List<string> Apply(Plan plan) {
            return Apply(plan, null);
        }

        /// <summary>Applies a preview and persists its inverse before script reload; refuses an existing pending inverse.</summary>
        public static List<string> Apply(Plan plan, string inversePath) {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (inversePath != null && File.Exists(inversePath)) throw new InvalidOperationException("Resolve the pending refactor before applying another preview.");
            Validate(plan.sources.Select(source => new Change { Path = source.Key, After = Convert.ToBase64String(source.Value) }).ToArray());
            foreach (var change in plan.Changes) {
                if (!plan.sources.TryGetValue(change.Path, out var before) || Convert.ToBase64String(before) != change.Before) throw new InvalidOperationException("CodeRename preview is stale: " + change.Path);
                if ((File.GetAttributes(change.Path) & FileAttributes.ReadOnly) is not 0) throw new IOException("Rename target is read-only: " + change.Path);
                Convert.FromBase64String(change.After);
            }
            Inverse inverse = null;
            if (inversePath != null) {
                inverse = new Inverse {
                    Renames = plan.Renames.Select(pair => new Rename { From = pair.To, To = pair.From }).ToArray(),
                    Sources = plan.sources.Select(source => new Change { Path = source.Key, Before = Convert.ToBase64String(source.Value), After = Convert.ToBase64String(source.Value) }).ToArray()
                };
                var byPath = plan.Changes.ToDictionary(change => change.Path, StringComparer.OrdinalIgnoreCase);
                foreach (var source in inverse.Sources) if (byPath.TryGetValue(source.Path, out var change)) source.After = change.After;
            }
            try {
                foreach (var change in plan.Changes) File.WriteAllBytes(change.Path, Convert.FromBase64String(change.After));
                if (inversePath != null) {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(inversePath)));
                    File.WriteAllText(inversePath, JsonUtility.ToJson(inverse));
                }
            } catch (Exception error) {
                var failures = new List<Exception> { error };
                if (inversePath != null) { try { File.Delete(inversePath); } catch (Exception restore) { failures.Add(restore); } }
                Restore(plan.Changes.Select(change => new Change { Path = change.Path, Before = change.Before }), failures);
                throw new AggregateException("CodeRename failed; original bytes were restored where possible.", failures);
            }
            return plan.Paths.ToList();
        }

        /// <summary>Restores a persisted inverse only while the complete refactored script snapshot still matches.</summary>
        public static void Revert(string inversePath, IReadOnlyCollection<(string From, string To)> renames) {
            if (renames == null) throw new ArgumentNullException(nameof(renames));
            var inverse = JsonUtility.FromJson<Inverse>(File.ReadAllText(inversePath));
            if (inverse?.Sources == null || inverse.Renames == null || !inverse.Renames.Select(pair => (pair.From, pair.To)).ToHashSet().SetEquals(renames)) throw new InvalidOperationException("The pending refactor does not match these member names.");
            Validate(inverse.Sources);
            var changes = inverse.Sources.Where(source => source.Before != source.After).ToArray();
            try {
                foreach (var change in changes) File.WriteAllBytes(change.Path, Convert.FromBase64String(change.Before));
                File.Delete(inversePath);
            } catch (Exception error) {
                var failures = new List<Exception> { error };
                Restore(changes.Select(change => new Change { Path = change.Path, Before = change.After }), failures);
                throw new AggregateException("CodeRename inverse failed; refactored bytes were restored where possible.", failures);
            }
            AssetDatabase.Refresh();
        }

        /// <summary>Accepts a pending refactor after its owning catalog has been applied.</summary>
        public static void Accept(string inversePath) {
            if (File.Exists(inversePath)) File.Delete(inversePath);
        }

        private static void Validate(Change[] snapshot) {
            var allowed = Scripts().Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!allowed.SetEquals(snapshot.Select(source => source.Path))) throw new InvalidOperationException("CodeRename preview is stale: project scripts changed. Preview again.");
            foreach (var source in snapshot) if (Convert.ToBase64String(File.ReadAllBytes(source.Path)) != source.After) throw new InvalidOperationException("CodeRename preview is stale: " + source.Path);
        }

        private static void Restore(IEnumerable<Change> changes, List<Exception> failures) {
            foreach (var change in changes) {
                try { File.WriteAllBytes(change.Path, Convert.FromBase64String(change.Before)); }
                catch (Exception restore) { failures.Add(new IOException("Could not restore " + change.Path, restore)); }
            }
        }

        private static IEnumerable<string> Scripts() {
            var roots = new List<string> { "Assets" };
            roots.AddRange(PackageInfo.GetAllRegisteredPackages().Where(package => package.source is PackageSource.Embedded).Select(package => package.resolvedPath));
            return roots.Where(Directory.Exists).SelectMany(root => Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories));
        }
    }
}