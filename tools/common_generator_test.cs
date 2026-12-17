using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using RiseOn.Core.Generator;
using RiseOn.Core.Pause.Generator;
using RiseOn.Bootstrap.Generator;
using RiseOn.Debug.Generator;

internal static class CommonGeneratorTest {
    private const string Contracts = @"
public static class Counts { public static int Singleton, EditorPause, Gameplay, Audio, Boot, Stage, Debug; }
namespace UnityEngine {
 public enum RuntimeInitializeLoadType { AfterAssembliesLoaded, SubsystemRegistration }
 public sealed class RuntimeInitializeOnLoadMethodAttribute : System.Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) {} }
 namespace Scripting { [System.AttributeUsage(System.AttributeTargets.Assembly, AllowMultiple=false)] public sealed class AlwaysLinkAssemblyAttribute : System.Attribute {} }
 namespace UIElements { public class VisualElement { public void Add(VisualElement element) {} } public class Label : VisualElement { public Label(string text) {} } }
}
namespace UnityEditor { public sealed class InitializeOnLoadMethodAttribute : System.Attribute {} public static class EditorApplication { public static bool isPlaying; } }
namespace RiseOn.Core {
 public abstract class Singleton {}
 public abstract class Singleton<T> : Singleton, ISingleton<T> where T : class, ISingleton<T> {}
 public interface ISingleton<T> where T : class, ISingleton<T> { public static void RegisterGenerated() { Counts.Singleton++; } }
 public interface IEditorPauseHandler { public static void Register(System.Func<IEditorPauseHandler> factory) { if (factory() == null) throw new System.Exception(); Counts.EditorPause++; } }
}
namespace RiseOn.Core.Pause {
 public interface IGameplayPauseHandler { public static void RegisterGenerated(System.Func<IGameplayPauseHandler> factory) { if (factory() == null) throw new System.Exception(); Counts.Gameplay++; } }
 public interface IAudioPauseHandler { public static void RegisterGenerated(System.Func<IAudioPauseHandler> factory) { if (factory() == null) throw new System.Exception(); Counts.Audio++; } }
}
namespace RiseOn.Bootstrap {
 public abstract class BootStep {}
 public static class BootCatalog {
  public static void Register(string id, System.Func<BootStep> factory, bool editor) { if (factory() == null) throw new System.Exception(); Counts.Boot++; }
  public static void RegisterStages<T>(T[] values, string[] names) where T : struct, System.Enum { if (values.Length != 2 || names.Length != 2) throw new System.Exception(); Counts.Stage++; }
 }
 public class BootDeclaration { public void Stages<T>() where T : struct, System.Enum {} }
}
namespace RiseOn.Debug {
 public sealed class DebugActionAttribute : System.Attribute { public DebugActionAttribute(string label) {} }
 public sealed class DebugOptionAttribute : System.Attribute { public DebugOptionAttribute(string label) {} }
 public sealed class DebugElementAttribute : System.Attribute { public DebugElementAttribute(string label) {} }
 public sealed class DebugParameterAttribute : System.Attribute {}
 public sealed class DebugPreference<T> { public void BindGenerated(string key) {} }
 public struct DebugResult { public static DebugResult Success() => default; }
 public struct DebugChoice<T> {}
 public static class DebugCatalog {
  public static void RegisterGenerated(string key, string label, string assembly, string kind, System.Func<bool,UnityEngine.UIElements.VisualElement> create, System.Func<DebugResult> availability, string availabilityName, string category) { if (create(false) == null) throw new System.Exception(); Counts.Debug++; }
 }
 public static class DebugWidgets {
  public static DebugInput<T> Input<T>(string label, string key, System.Func<System.Collections.Generic.IReadOnlyList<DebugChoice<T>>> choices, bool preview) => new DebugInput<T>();
  public static UnityEngine.UIElements.VisualElement Action(string label, string key, System.Func<System.Threading.Tasks.Task<DebugResult>> action, System.Func<DebugResult> availability, string confirmation, bool preview) { action().GetAwaiter().GetResult(); return new UnityEngine.UIElements.VisualElement(); }
  public static UnityEngine.UIElements.VisualElement Option<T>(string label, System.Func<T> get, System.Action<T> set, System.Func<DebugResult> availability, System.Func<System.Collections.Generic.IReadOnlyList<DebugChoice<T>>> choices, float? min, float? max, bool preview) => new UnityEngine.UIElements.VisualElement();
 }
 public sealed class DebugInput<T> { public UnityEngine.UIElements.VisualElement Element = new UnityEngine.UIElements.VisualElement(); public T Value; }
}
";
    private static readonly string[] consumers = {
        "using Alias = RiseOn.Core.Singleton<GameSingleton>; public sealed class GameSingleton : Alias {} public sealed class EditorPause : RiseOn.Core.IEditorPauseHandler {}",
        "using Gameplay = RiseOn.Core.Pause.IGameplayPauseHandler; using Audio = RiseOn.Core.Pause.IAudioPauseHandler; public sealed class GameplayPause : Gameplay {} public sealed class AudioPause : Audio {}",
        "using Base = RiseOn.Bootstrap.BootStep; using Declaration = RiseOn.Bootstrap.BootDeclaration; public sealed class Step : Base {} public enum Phase { First, Last } public sealed class Setup { public void Add(Declaration declaration) { declaration.Stages<Phase>(); } }",
        "using Action = RiseOn.Debug.DebugActionAttribute; using Result = RiseOn.Debug.DebugResult; public static partial class Dev { [Action(\"Run\")] public static Result Run() => default; }"
    };
    private static readonly MetadataReference[] references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)).ToArray();
    private static int sequence;

    public static int Main() {
        try {
            foreach (var editor in new[] { false, true }) foreach (var linked in new[] { false, true }) {
                for (var mask = 1; mask < 16; ++mask) Verify(mask, editor, linked);
            }
            Reject(() => Verify(15, true, false, omitCore: true), "missing generator registration");
            Reject(() => Verify(15, true, true, duplicateLink: true), "duplicate linker policy");
            Reject(() => Verify(15, true, false, invalidCode: true), "invalid generated compilation");
            Console.WriteLine("PASS: 60 compiled/emitted/executed combinations; 3 negative controls rejected");
            return 0;
        } catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static void Verify(int mask, bool editor, bool linked, bool omitCore = false, bool duplicateLink = false, bool invalidCode = false) {
        var parse = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: editor ? new[] { "UNITY_EDITOR" } : new[] { "DEBUG_TOOLS", "DEBUG_BUILD_TESTER", "DEBUG_REQUEST_ADAPTER" });
        var trees = new[] { CSharpSyntaxTree.ParseText(Contracts, parse) }.Concat(consumers.Where((_, index) => (mask & (1 << index)) != 0).Select(source => CSharpSyntaxTree.ParseText(source, parse))).ToList();
        const string Link = "[assembly: global::UnityEngine.Scripting.AlwaysLinkAssembly]";
        if (linked) trees.Add(CSharpSyntaxTree.ParseText(Link, parse));
        if (duplicateLink) trees.Add(CSharpSyntaxTree.ParseText(Link, parse));
        if (invalidCode) trees.Add(CSharpSyntaxTree.ParseText("class Broken { Missing value; }", parse));
        var input = CSharpCompilation.Create("Consumer" + ++sequence, trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var generators = new ISourceGenerator[] { new RiseOnCoreGenerator(), new PauseGenerator(), new BootGenerator(), new DebugGenerator() };
        GeneratorDriver driver = CSharpGeneratorDriver.Create(omitCore ? generators.Skip(1) : generators, parseOptions: parse);
        driver = driver.RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
        var errors = diagnostics.Concat(output.GetDiagnostics()).Where(error => error.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.Select(error => error.ToString())));
        using var image = new MemoryStream();
        var emitted = output.Emit(image);
        if (!emitted.Success) throw new InvalidOperationException(string.Join("\n", emitted.Diagnostics));
        var assembly = Assembly.Load(image.ToArray());
        var links = assembly.GetCustomAttributesData().Count(attribute => attribute.AttributeType.FullName == "UnityEngine.Scripting.AlwaysLinkAssemblyAttribute");
        // Bootstrap owns an assembly link when a production boot/stage registration
        // is emitted. An existing caller link must be reused, never duplicated.
        var expectedLinks = linked || (mask & 4) != 0 ? 1 : 0;
        if (links != expectedLinks) throw new InvalidOperationException("Unexpected assembly linker attribute: expected " + expectedLinks + ", got " + links);
        foreach (var method in assembly.GetTypes().SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))) {
            if (method.GetCustomAttributesData().Any(attribute => attribute.AttributeType.FullName == "UnityEngine.RuntimeInitializeOnLoadMethodAttribute")) method.Invoke(null, null);
        }
        var fields = new[] { "Singleton", "EditorPause", "Gameplay", "Audio", "Boot", "Stage", "Debug" };
        var expected = new[] { (mask & 1) != 0 ? 1 : 0, (mask & 1) != 0 && editor ? 1 : 0, (mask & 2) != 0 ? 1 : 0, (mask & 2) != 0 ? 1 : 0, (mask & 4) != 0 ? 1 : 0, (mask & 4) != 0 ? 1 : 0, (mask & 8) != 0 ? 1 : 0 };
        for (var index = 0; index < fields.Length; ++index) {
            var actual = (int)assembly.GetType("Counts").GetField(fields[index]).GetValue(null);
            if (actual != expected[index]) throw new InvalidOperationException(fields[index] + ": expected " + expected[index] + ", got " + actual);
        }
        Console.WriteLine("PASS mask=" + mask + " editor=" + editor + " manualLink=" + linked + " registrations=" + string.Join(",", expected));
    }

    private static void Reject(Action operation, string label) {
        try { operation(); } catch (InvalidOperationException) { Console.WriteLine("REJECTED " + label); return; }
        throw new InvalidOperationException("Negative control escaped: " + label);
    }
}