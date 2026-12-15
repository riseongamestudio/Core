using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace RiseOn.Utility.Generator {
    /// <summary>
    /// Compiles into the game's assembly, for the one class implementing IEditorPauseHandler, the registration that makes it the Editor's pause handler.<br/>
    /// A second handler or an interface extending IEditorPauseHandler is an error.<br/>
    /// The handler must be a nonabstract, nongeneric, top-level class with an accessible parameterless constructor.<br/>
    /// Registers singleton keys using typed predicates instead of runtime interface discovery.<br/>
    /// Nothing is written to disk, so nobody can edit it.
    /// </summary>
    [Generator]
    public sealed class RiseOnUtilityGenerator : ISourceGenerator {
        private const string PackAssembly = "RiseOn.Utility";
        private const string HandlerType  = "RiseOn.Utility.IEditorPauseHandler";

        private static readonly DiagnosticDescriptor cannotMake = new(
            "RISEONUTILS001", "Editor pause handler the pack cannot make", "{0} implements IEditorPauseHandler, so it must be a class the Utility pack can make: neither abstract, generic nor nested, with a constructor taking no parameters accessible to a top-level class in the same assembly (public, internal or protected internal)",
            "RiseOn.Utility", DiagnosticSeverity.Error, true);

        private static readonly DiagnosticDescriptor notAlone = new(
            "RISEONUTILS002", "Several Editor pause handlers", "{0} implements IEditorPauseHandler, and so does {1}; the Editor pauses the game one way, so only one class may",
            "RiseOn.Utility", DiagnosticSeverity.Error, true);

        private static readonly DiagnosticDescriptor subInterface = new(
            "RISEONUTILS003", "Interface extends IEditorPauseHandler", "{0} extends IEditorPauseHandler; the handler class implements IEditorPauseHandler itself, so no interface may extend it",
            "RiseOn.Utility", DiagnosticSeverity.Error, true);

        private static readonly DiagnosticDescriptor invalidSingleton = new(
            "RISEONUTILS004", "Singleton cannot be assigned to its key", "{0} implements ISingleton<{1}> but is not assignable to {1}",
            "RiseOn.Utility", DiagnosticSeverity.Error, true);

        private static readonly DiagnosticDescriptor inaccessibleSingleton = new(
            "RISEONUTILS005", "Singleton key cannot be registered", "{0} uses singleton key {1}; generated registration needs a closed key accessible to a top-level class in the same assembly (make the key and its containing types internal or public, and use a concrete nongeneric component)",
            "RiseOn.Utility", DiagnosticSeverity.Error, true);

        public void Initialize(GeneratorInitializationContext context) {
            context.RegisterForSyntaxNotifications(() => new Receiver());
        }

        public void Execute(GeneratorExecutionContext context) {
            if (context.Compilation.AssemblyName is PackAssembly) return;

            RegisterSingletons(context);

            var handler = context.Compilation.GetTypeByMetadataName(HandlerType);
            if (handler == null || context.SyntaxReceiver is not Receiver receiver) return;

            foreach (var declaration in receiver.Interfaces) {
                var model = context.Compilation.GetSemanticModel(declaration.SyntaxTree);
                if (model.GetDeclaredSymbol(declaration) is INamedTypeSymbol type && Implements(type, handler)) {
                    context.ReportDiagnostic(Diagnostic.Create(subInterface, declaration.Identifier.GetLocation(), type.ToDisplayString()));
                }
            }

            // Every class of this assembly implementing it, with the declaration that names it first.
            var found = new Dictionary<INamedTypeSymbol, ClassDeclarationSyntax>(SymbolEqualityComparer.Default);
            var mine  = new List<INamedTypeSymbol>();
            foreach (var declaration in receiver.Classes) {
                var model = context.Compilation.GetSemanticModel(declaration.SyntaxTree);
                if (model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol type || !Implements(type, handler) || found.ContainsKey(type)) continue;

                found.Add(type, declaration);
                mine.Add(type);
            }

            // Assemblies this one references can hold one too; sibling registrations reject a second factory.
            var all = mine.Concat(Referenced(context.Compilation, handler)).ToList();
            foreach (var type in mine) {
                var declaration = found[type];
                if (!CanMake(type)) {
                    context.ReportDiagnostic(Diagnostic.Create(cannotMake, declaration.Identifier.GetLocation(), type.ToDisplayString()));
                    continue;
                }

                var other = all.FirstOrDefault(each => !SymbolEqualityComparer.Default.Equals(each, type));
                if (other != null) {
                    context.ReportDiagnostic(Diagnostic.Create(notAlone, declaration.Identifier.GetLocation(), type.ToDisplayString(), other.ToDisplayString()));
                    continue;
                }

                var identifier = Identifier(type);
                context.AddSource($"{identifier}.IEditorPauseHandler.g.cs", SourceText.From(Registration(type, identifier), Encoding.UTF8));
            }

            static string Identifier(INamedTypeSymbol type) {
                var names = new Stack<string>();
                names.Push(type.MetadataName);
                for (var space = type.ContainingNamespace; !space.IsGlobalNamespace; space = space.ContainingNamespace) names.Push(space.MetadataName);
                // Fixed-width UTF-16 encoding preserves every metadata character without identifier or path punctuation.
                return string.Concat(string.Join(".", names).Select(character => ((int) character).ToString("X4", System.Globalization.CultureInfo.InvariantCulture)));
            }

            // Editor only, as the Editor alone pauses through it; a class of its own, so the game's class needs no partial.
            static string Registration(INamedTypeSymbol type, string identifier) {
                var name = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                var code = new StringBuilder();
                code.Append("// <auto-generated/>\n");
                code.Append("#if UNITY_EDITOR\n");
                code.Append($"internal static class RiseOnEditorPauseHandler_{identifier} {{\n");
                code.Append("    [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.AfterAssembliesLoaded)]\n");
                code.Append($"    private static void Register() => global::RiseOn.Utility.IEditorPauseHandler.Register(() => new {name}());\n");
                code.Append("}\n");
                code.Append("#endif\n");
                return code.ToString();
            }

            static bool CanMake(INamedTypeSymbol type) {
                return !type.IsAbstract && !type.IsGenericType && type.ContainingType == null
                    && type.InstanceConstructors.Any(constructor => constructor.Parameters.Length == 0 && constructor.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal);
            }

            // Only assemblies that reference the pack can hold a handler, which keeps the search off the engine's own.
            static IEnumerable<INamedTypeSymbol> Referenced(Compilation compilation, INamedTypeSymbol handler) {
                foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols) {
                    if (assembly.Name is PackAssembly || !assembly.Modules.Any(module => module.ReferencedAssemblySymbols.Any(each => each.Name is PackAssembly))) continue;

                    foreach (var type in Types(assembly.GlobalNamespace)) {
                        if (type.TypeKind is TypeKind.Class && CanMake(type) && Implements(type, handler)) yield return type;
                    }
                }

                static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space) {
                    foreach (var type in space.GetTypeMembers()) yield return type;
                    foreach (var child in space.GetNamespaceMembers()) {
                        foreach (var type in Types(child)) yield return type;
                    }
                }
            }

            static bool Implements(INamedTypeSymbol type, INamedTypeSymbol root) {
                return type.AllInterfaces.Contains(root, SymbolEqualityComparer.Default);
            }


            static void RegisterSingletons(GeneratorExecutionContext context) {
                var root = context.Compilation.GetTypeByMetadataName("RiseOn.Utility.ISingleton`1");
                var singleton = context.Compilation.GetTypeByMetadataName("RiseOn.Utility.Singleton");
                if (root == null || singleton == null || context.SyntaxReceiver is not Receiver receiver) return;

                var keys = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
                var visited = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
                foreach (var declaration in receiver.Classes) {
                    var model = context.Compilation.GetSemanticModel(declaration.SyntaxTree);
                    if (model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol type || !visited.Add(type)) continue;
                    if (!DerivesFrom(type, singleton)) continue;

                    foreach (var contract in type.AllInterfaces) {
                        if (!SymbolEqualityComparer.Default.Equals(contract.OriginalDefinition, root)) continue;
                        var key = contract.TypeArguments[0];
                        if (!type.IsAbstract && !context.Compilation.ClassifyConversion(type, key).IsImplicit) {
                            context.ReportDiagnostic(Diagnostic.Create(invalidSingleton, declaration.Identifier.GetLocation(), type.ToDisplayString(), key.ToDisplayString()));
                            continue;
                        }

                        if (!AccessibleKey(context.Compilation, key)) {
                            if ((type.IsAbstract && OpenKey(key)) || (type.BaseType != null
                                && !SymbolEqualityComparer.Default.Equals(type.BaseType.ContainingAssembly, context.Compilation.Assembly)
                                && type.BaseType.OriginalDefinition.AllInterfaces.Contains(contract, SymbolEqualityComparer.Default))) continue;
                            context.ReportDiagnostic(Diagnostic.Create(inaccessibleSingleton, declaration.Identifier.GetLocation(), type.ToDisplayString(), key.ToDisplayString()));
                            continue;
                        }

                        keys.Add(key);
                    }
                }

                if (keys.Count is 0) return;
                var identifier = string.Concat(context.Compilation.AssemblyName.Select(character => ((int) character).ToString("X4", System.Globalization.CultureInfo.InvariantCulture)));
                var code = new StringBuilder("// <auto-generated/>\n");
                code.Append($"internal static class RiseOnSingletonKeys_{identifier} {{\n");
                code.Append("    [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]\n");
                code.Append("#if UNITY_EDITOR\n");
                code.Append("    [global::UnityEditor.InitializeOnLoadMethod]\n");
                code.Append("#endif\n");
                code.Append("    internal static void Register() {\n");
                foreach (var key in keys.Select(key => key.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).OrderBy(name => name, System.StringComparer.Ordinal)) {
                    code.Append($"        global::RiseOn.Utility.ISingleton<{key}>.RegisterGenerated();\n");
                }
                code.Append("    }\n}\n");
                context.AddSource("SingletonKeys.g.cs", SourceText.From(code.ToString(), Encoding.UTF8));

                static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol rootType) {
                    for (var current = type.BaseType; current != null; current = current.BaseType) {
                        if (SymbolEqualityComparer.Default.Equals(current, rootType)) return true;
                    }
                    return false;
                }

                static bool OpenKey(ITypeSymbol key) {
                    if (key is ITypeParameterSymbol) return true;
                    if (key is IArrayTypeSymbol array) return OpenKey(array.ElementType);
                    if (key is not INamedTypeSymbol named) return false;
                    for (var current = named; current != null; current = current.ContainingType) {
                        if (current.TypeArguments.Any(OpenKey)) return true;
                    }
                    return false;
                }

                static bool AccessibleKey(Compilation compilation, ITypeSymbol key) {
                    if (key is IArrayTypeSymbol array) return AccessibleKey(compilation, array.ElementType);
                    if (key is not INamedTypeSymbol named || !compilation.IsSymbolAccessibleWithin(named, compilation.Assembly)) return false;
                    for (var current = named; current != null; current = current.ContainingType) {
                        if (current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal)) return false;
                        if (current.TypeArguments.Any(argument => !AccessibleKey(compilation, argument))) return false;
                    }
                    return true;
                }
            }
        }

        private sealed class Receiver : ISyntaxReceiver {
            public readonly List<ClassDeclarationSyntax> Classes = new();
            public readonly List<InterfaceDeclarationSyntax> Interfaces = new();

            public void OnVisitSyntaxNode(SyntaxNode node) {
                switch (node) {
                    case ClassDeclarationSyntax { BaseList: not null } declaration:
                        Classes.Add(declaration);
                        break;
                    case InterfaceDeclarationSyntax { BaseList: not null } declaration:
                        Interfaces.Add(declaration);
                        break;
                }
            }
        }
    }
}