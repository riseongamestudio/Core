using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using RiseOn.Core.Pause.Generator;

internal static class Program {
    private static int checks;
    private static readonly CSharpParseOptions parse = new(LanguageVersion.CSharp9);
    private static readonly MetadataReference[] framework = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)).ToArray();
    private const string Stub = "\n" +
        "namespace UnityEngine {\n" +
        " public enum RuntimeInitializeLoadType { AfterAssembliesLoaded }\n" +
        " public sealed class RuntimeInitializeOnLoadMethodAttribute : System.Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) {} }\n" +
        " public static class Time { public static float timeScale {get;set;} }\n" +
        " public static class AudioListener { public static bool pause {get;set;} }\n" +
        " namespace Scripting { public sealed class AlwaysLinkAssemblyAttribute : System.Attribute {} }\n" +
        "}\n" +
        "namespace UnityEditor {\n" +
        " public sealed class InitializeOnLoadMethodAttribute : System.Attribute {}\n" +
        " public static class EditorApplication { public static bool isPlaying {get;set;} }\n" +
        "}\n" +
        "namespace RiseOn.Core.Pause {\n" +
        " public interface IGameplayPauseHandler { protected void OnPause(); protected void OnResume(); public static void RegisterGenerated(System.Func<IGameplayPauseHandler> f) {} }\n" +
        " public interface IAudioPauseHandler { protected void OnPause(); protected void OnResume(); public static void RegisterGenerated(System.Func<IAudioPauseHandler> f) {} }\n" +
        "}";
    private static MetadataReference contract;

    private static int Main() {
        try {
            contract = Emit(Compile("RiseOn.Core.Pause", Stub));
            foreach (string seam in new[] { "IGameplayPauseHandler", "IAudioPauseHandler" }) {
                var good = Run(Handler("PauseManager", seam));
                Check(!good.Errors.Any(), "valid handler compiles: " + string.Join(";", good.Errors.Select(d => d.ToString())));
                Check(good.Sources.Contains("AfterAssembliesLoaded") && good.Sources.Contains("new global::PauseManager()"), "generated registration precedes scene callers");
                Check(!good.Sources.Contains("AlwaysLinkAssembly"), "handler assembly does not add a duplicate linker attribute");
                var editor = Generate(parse.WithPreprocessorSymbols("UNITY_EDITOR"), Handler("PauseManager", seam), "EditorConsumer");
                Check(!editor.Errors.Any(), "Editor reload registration compiles: " + string.Join(";", editor.Errors.Select(d => d.ToString())));
                Check(editor.Sources.Contains("InitializeOnLoadMethod") && editor.Sources.Contains("EditorApplication.isPlaying) Register();"), "generated factory returns during Play script reload");
                Check(Run(Handler("PauseManager", seam, "private PauseManager() {}" )).Errors.Any(d => d.Id is "PAUSE001"), "private constructor rejected");
                Check(Run(Handler("PauseManager<T>", seam)).Errors.Any(d => d.Id is "PAUSE001"), "generic handler rejected");
                Check(Run("abstract " + Handler("PauseManager", seam)).Errors.Any(d => d.Id is "PAUSE001"), "abstract handler rejected");
                Check(Run("class Outer {" + Handler("PauseManager", seam) + "}").Errors.Any(d => d.Id is "PAUSE001"), "nested handler rejected");
                Check(Run(Handler("First", seam) + Handler("Second", seam)).Errors.Any(d => d.Id is "PAUSE002"), "same assembly duplicates rejected");
                Check(Run("interface IDerived : RiseOn.Core.Pause." + seam + " {}").Errors.Any(d => d.Id is "PAUSE003"), "derived interface rejected");
                var other = Emit(Run(Handler("Other", seam), "OtherAssembly").Compilation);
                Check(Run(Handler("Local", seam), "Consumer", other).Errors.Any(d => d.Id is "PAUSE002"), "referenced assembly duplicate rejected");
                Check(!Run("[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]" + Handler("Linked", seam)).Errors.Any(), "existing link attribute retained once");
                Check(!Run("using PauseAlias = RiseOn.Core.Pause." + seam + "; class AliasHandler : PauseAlias { void RiseOn.Core.Pause." + seam + ".OnPause() {} void RiseOn.Core.Pause." + seam + ".OnResume() {} }").Errors.Any(), "type aliases preserve pause semantics");
                string prop = seam is "IGameplayPauseHandler" ? "UnityEngine.Time.timeScale = 0;" : "UnityEngine.AudioListener.pause = true;";
                Check(Analyze("class Caller { void Run() { " + prop + " } }").Any(d => d.Id is "PAUSE004"), "direct write diagnosed by symbol");
                Check(!Analyze(Handler("Adapter", seam, "public void Write() {" + prop + "}")).Any(), "adapter owns underlying seam");
                Check(!Analyze("#pragma warning disable PAUSE004\nclass Caller { void Run() { " + prop + " } }").Any(), "local suppression honored");
                Check(Analyze("class Caller { void Run() { RiseOn.Core.Pause." + seam + ".RegisterGenerated(null); } }").Any(d => d.Id is "PAUSE005"), "manual registration rejected");
            }
            Check(!Run(Handler("Gameplay", "IGameplayPauseHandler") + Handler("Audio", "IAudioPauseHandler")).Errors.Any(), "independent seams coexist");
            Check(Run("class NoHandler {}").Sources.Length is 0, "no handler uses runtime defaults");
            Check(!Analyze("class Time { public static float timeScale; } class Caller { void Run() { Time.timeScale=0; } }").Any(), "unrelated symbols ignored");
            Check(Analyze("class Caller { void Run() { UnityEngine.Time.timeScale++; } }").Any(d => d.Id is "PAUSE004"), "increment diagnosed");
            Check(Analyze("class Caller { void Run() { UnityEngine.Time.timeScale *= 0; } }").Any(d => d.Id is "PAUSE004"), "compound write diagnosed");
            Console.WriteLine("PASS: " + checks + " generator/analyzer checks");
            return 0;
        } catch (Exception error) { Console.Error.WriteLine(error); return 1; }

        static string Handler(string name, string seam, string members = "") {
            return "class " + name + " : RiseOn.Core.Pause." + seam + " { void RiseOn.Core.Pause." + seam + ".OnPause() {} void RiseOn.Core.Pause." + seam + ".OnResume() {} " + members + " }";
        }

        static (Compilation Compilation, Diagnostic[] Errors, string Sources) Run(string code, string name = "Consumer", params MetadataReference[] extra) {
            return Generate(parse, code, name, extra);
        }

        static ImmutableArray<Diagnostic> Analyze(string code) {
            return Compile("Caller", code, contract).WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new PauseAnalyzer())).GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
        }

        static CSharpCompilation Compile(string name, string code, params MetadataReference[] extra) {
            return CSharpCompilation.Create(name, new[] { CSharpSyntaxTree.ParseText(code, parse) }, framework.Concat(extra), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        }

        static (Compilation Compilation, Diagnostic[] Errors, string Sources) Generate(CSharpParseOptions options, string code, string name, params MetadataReference[] extra) {
            var input = CSharpCompilation.Create(name, new[] { CSharpSyntaxTree.ParseText(code, options) }, framework.Concat(new[] { contract }).Concat(extra), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new PauseGenerator() }, parseOptions: options);
            driver = driver.RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
            return (output, diagnostics.Concat(output.GetDiagnostics()).Where(d => d.Severity is DiagnosticSeverity.Error).ToArray(), string.Join("\n", driver.GetRunResult().GeneratedTrees.Select(t => t.ToString())));
        }

        static MetadataReference Emit(Compilation compilation) {
            using var stream = new MemoryStream();
            var result = compilation.Emit(stream);
            Check(result.Success, "fixture emission: " + string.Join(";", result.Diagnostics));
            return MetadataReference.CreateFromImage(stream.ToArray());
        }

        static void Check(bool success, string message) {
            if (!success) throw new InvalidOperationException(message);
            ++checks;
        }
    }

}