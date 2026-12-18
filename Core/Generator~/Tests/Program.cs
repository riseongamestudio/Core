using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using RiseOn.Core.Generator;

internal static class Program {
    private static int checks;
    private static readonly CSharpParseOptions parse = new(LanguageVersion.CSharp9);
    private static readonly MetadataReference[] framework = ((string) AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)).ToArray();
    private static MetadataReference contract;
    private const string Stub = "\n" +
        "namespace UnityEngine {\n" +
        " public enum RuntimeInitializeLoadType { AfterAssembliesLoaded, SubsystemRegistration }\n" +
        " public sealed class RuntimeInitializeOnLoadMethodAttribute : System.Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) {} }\n" +
        " namespace Scripting { public sealed class AlwaysLinkAssemblyAttribute : System.Attribute {} }\n" +
        "}\n" +
        "namespace UnityEditor { public sealed class InitializeOnLoadMethodAttribute : System.Attribute {} }\n" +
        "namespace RiseOn.Core {\n" +
        " public abstract class Singleton {}\n" +
        " public abstract class Singleton<T> : Singleton, ISingleton<T> where T : class, ISingleton<T> {}\n" +
        " public interface ISingleton<T> where T : class, ISingleton<T> { public static void RegisterGenerated() {} }\n" +
        " public interface IEditorPauseHandler { public static void Register(System.Func<IEditorPauseHandler> factory) {} }\n" +
        "}";

    private static int Main() {
        try {
            contract = Emit(CSharpCompilation.Create("RiseOn.Core", new[] { CSharpSyntaxTree.ParseText(Stub, parse) }, framework, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)));
            var simple = Run("class Game : RiseOn.Core.Singleton<Game> {}");
            Good(simple);
            Check(simple.Sources.Contains("ISingleton<global::Game>.RegisterGenerated()"), "class key generated");
            Check(simple.Sources.Contains("SubsystemRegistration") && simple.Sources.Contains("InitializeOnLoadMethod"), "Player and Editor lifecycle registrations");
            Check(!simple.Sources.Contains("AlwaysLinkAssembly"), "consumer assembly does not add a duplicate linker attribute");
            Good(Run("class Game : RiseOn.Core.Singleton<Game> {}", editor: true));

            const string Multi = "interface IFirst : RiseOn.Core.ISingleton<IFirst> {} interface ISecond : RiseOn.Core.ISingleton<ISecond> {} interface IInherited : IFirst {} abstract class Base<T> : RiseOn.Core.Singleton<T> where T:class,RiseOn.Core.ISingleton<T> {} class Game : Base<Game>, IInherited, ISecond {}";
            var multi = Run(Multi);
            Good(multi);
            Check(Count(multi.Sources, "RegisterGenerated();") is 3, "all inherited keys once");
            Check(multi.Sources.IndexOf("global::Game>", StringComparison.Ordinal) < multi.Sources.IndexOf("global::IFirst>", StringComparison.Ordinal), "stable ordinal key order");
            var partial = Run("partial class Game : RiseOn.Core.Singleton<Game> {} partial class Game : IExtra {} interface IExtra : RiseOn.Core.ISingleton<IExtra> {}");
            Good(partial);
            Check(Count(partial.Sources, "RegisterGenerated();") is 2, "partial declarations deduplicated");
            Good(Run("class Outer { internal class Game : RiseOn.Core.Singleton<Game> {} }"));
            Good(Run("class @event : RiseOn.Core.Singleton<@event> {}"));
            Good(Run("namespace A.B { class Game : RiseOn.Core.Singleton<Game> {} } namespace A_B { class Game : RiseOn.Core.Singleton<Game> {} }"));
            Good(Run("interface IKey<T> : RiseOn.Core.ISingleton<IKey<T>> {} abstract class Generic<T> : RiseOn.Core.Singleton<IKey<T>>, IKey<T> {} class Game : Generic<int> {}"));
            Good(Run("interface IKey : RiseOn.Core.ISingleton<IKey> {} class Outer { private class Hidden : RiseOn.Core.Singleton<IKey>, IKey {} }"));
            Check(Run("abstract class Base<T> : RiseOn.Core.Singleton<T> where T : class,RiseOn.Core.ISingleton<T> {}").Sources.Length is 0, "open abstract base waits for concrete subclass");
            Check(Run("class Other : RiseOn.Core.Singleton<Other> {} class Bad : RiseOn.Core.Singleton<Other> {}").Errors.Any(error => error.Id is "RISEONUTILS004"), "invalid assignability diagnosed at compile time");
            Check(Run("class Outer { private class Hidden : RiseOn.Core.Singleton<Hidden> {} }").Errors.Any(error => error.Id is "RISEONUTILS005"), "inaccessible key gets explicit diagnostic");
            Check(Run("class Outer { private interface IKey : RiseOn.Core.ISingleton<IKey> {} public abstract class Base : RiseOn.Core.Singleton<IKey> {} }").Errors.Any(error => error.Id is "RISEONUTILS005"), "closed inaccessible key cannot be deferred to external subclasses");
            Check(Run("class Game<T> : RiseOn.Core.Singleton<Game<T>> {}").Errors.Any(error => error.Id is "RISEONUTILS005"), "open concrete key gets explicit diagnostic");

            var referenced = Emit(Run("public interface IShared : RiseOn.Core.ISingleton<IShared> {} public abstract class Base : RiseOn.Core.Singleton<IShared>, IShared {}", "Shared").Compilation);
            var derived = Run("class Game : Base {}", "Consumer", referenced);
            Good(derived);
            Check(derived.Sources.Contains("ISingleton<global::IShared>.RegisterGenerated()"), "referenced abstract base supplies keys");
            var hiddenBase = Emit(Run("internal interface IHidden : RiseOn.Core.ISingleton<IHidden> {} public abstract class HiddenBase : RiseOn.Core.Singleton<HiddenBase>, IHidden {}", "HiddenLibrary").Compilation);
            var hiddenDerived = Run("class Game : HiddenBase {}", "DerivedConsumer", hiddenBase);
            Good(hiddenDerived);
            Check(!hiddenDerived.Sources.Contains("IHidden"), "referenced base owns inaccessible inherited keys");
            var abstractKey = Run("interface IKey : RiseOn.Core.ISingleton<IKey> {} abstract class Base : RiseOn.Core.Singleton<IKey> {}");
            Good(abstractKey);
            Check(abstractKey.Sources.Contains("ISingleton<global::IKey>.RegisterGenerated()"), "abstract base registers closed keys for external subclasses");
            var two = Run(Multi, "ConsumerTwo");
            Good(two);
            Check(multi.Sources != two.Sources, "assembly-specific helper names");
            var alreadyLinked = Run("[assembly:UnityEngine.Scripting.AlwaysLinkAssembly] class Game : RiseOn.Core.Singleton<Game> {}");
            Good(alreadyLinked);
            Check(!alreadyLinked.Sources.Contains("[assembly:"), "existing link attribute preserved once");
            Check(Run("class NotSingleton : RiseOn.Core.ISingleton<NotSingleton> {}").Sources.Length is 0, "unrelated implementations ignored");
            Check(Run("class Empty {}").Sources.Length is 0, "empty consumer emits nothing");

            var pause = Run("class Handler : RiseOn.Core.IEditorPauseHandler {}", editor: true);
            Good(pause);
            Check(pause.Sources.Contains("new global::Handler()"), "existing Editor pause generator retained");
            Check(Run("abstract class Handler : RiseOn.Core.IEditorPauseHandler {}", editor: true).Errors.Any(error => error.Id is "RISEONUTILS001"), "pause construction diagnostic retained");
            Check(Run("class First : RiseOn.Core.IEditorPauseHandler {} class Second : RiseOn.Core.IEditorPauseHandler {}", editor: true).Errors.Any(error => error.Id is "RISEONUTILS002"), "pause duplicate diagnostic retained");
            Check(Run("interface IDerived : RiseOn.Core.IEditorPauseHandler {}", editor: true).Errors.Any(error => error.Id is "RISEONUTILS003"), "pause interface diagnostic retained");
            Console.WriteLine("PASS: " + checks + " generator checks against packaged DLL");
            return 0;
        } catch (Exception exception) {
            Console.Error.WriteLine(exception);
            return 1;
        }

        static int Count(string source, string value) {
            return source.Split(new[] { value }, StringSplitOptions.None).Length - 1;
        }

        static (Compilation Compilation, Diagnostic[] Errors, string Sources) Run(string code, string name = "Consumer", MetadataReference extra = null, bool editor = false) {
            var options = editor ? parse.WithPreprocessorSymbols("UNITY_EDITOR") : parse;
            var input = CSharpCompilation.Create(name, new[] { CSharpSyntaxTree.ParseText(code, options) }, framework.Concat(new[] { contract }).Concat(extra == null ? Array.Empty<MetadataReference>() : new[] { extra }), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new RiseOnCoreGenerator() }, parseOptions: options);
            driver = driver.RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
            return (output, diagnostics.Concat(output.GetDiagnostics()).Where(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error).ToArray(), string.Join("\n", driver.GetRunResult().GeneratedTrees.Select(tree => tree.ToString())));
        }

        static void Good((Compilation Compilation, Diagnostic[] Errors, string Sources) result) {
            Check(result.Errors.Length is 0, "generated compilation: " + string.Join(";", result.Errors.Select(error => error.ToString())));
            using var stream = new MemoryStream();
            Check(result.Compilation.Emit(stream).Success, "generated assembly emits");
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