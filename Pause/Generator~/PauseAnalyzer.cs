using System.Linq;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace RiseOn.Utility.Pause.Generator {
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class PauseAnalyzer : DiagnosticAnalyzer {
        private static readonly DiagnosticDescriptor direct = new("PAUSE004", "Direct pause state write", "Use {0}.Pause() and dispose its handle; a direct write can bypass live requests. For intentional time scaling, suppress PAUSE004 locally", "RiseOn.Utility.Pause", DiagnosticSeverity.Warning, true);
        private static readonly DiagnosticDescriptor register = new("PAUSE005", "Manual pause registration", "Implement {0}; its registration is generated before scene loading", "RiseOn.Utility.Pause", DiagnosticSeverity.Error, true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(direct, register);

        public override void Initialize(AnalysisContext context) {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start => {
                var gameplay = start.Compilation.GetTypeByMetadataName("RiseOn.Utility.Pause.IGameplayPauseHandler");
                var audio = start.Compilation.GetTypeByMetadataName("RiseOn.Utility.Pause.IAudioPauseHandler");
                var time = start.Compilation.GetTypeByMetadataName("UnityEngine.Time");
                var listener = start.Compilation.GetTypeByMetadataName("UnityEngine.AudioListener");
                if (start.Compilation.AssemblyName is "RiseOn.Utility.Pause" || gameplay == null) return;
                start.RegisterSyntaxNodeAction(node => CheckWrite(node, time, listener), SyntaxKind.SimpleAssignmentExpression, SyntaxKind.AddAssignmentExpression, SyntaxKind.SubtractAssignmentExpression,
                    SyntaxKind.MultiplyAssignmentExpression, SyntaxKind.DivideAssignmentExpression, SyntaxKind.ModuloAssignmentExpression, SyntaxKind.AndAssignmentExpression,
                    SyntaxKind.OrAssignmentExpression, SyntaxKind.ExclusiveOrAssignmentExpression, SyntaxKind.LeftShiftAssignmentExpression, SyntaxKind.RightShiftAssignmentExpression,
                    SyntaxKind.PreIncrementExpression, SyntaxKind.PreDecrementExpression, SyntaxKind.PostIncrementExpression, SyntaxKind.PostDecrementExpression);
                start.RegisterSyntaxNodeAction(node => {
                    var call = (InvocationExpressionSyntax)node.Node;
                    if (node.SemanticModel.GetSymbolInfo(call).Symbol is not IMethodSymbol method || method.Name is not "RegisterGenerated") return;
                    var containing = method.ContainingType;
                    if (SymbolEqualityComparer.Default.Equals(containing, gameplay) || SymbolEqualityComparer.Default.Equals(containing, audio)) node.ReportDiagnostic(Diagnostic.Create(register, call.GetLocation(), containing.ToDisplayString()));
                }, SyntaxKind.InvocationExpression);
            });

            static void CheckWrite(SyntaxNodeAnalysisContext context, INamedTypeSymbol time, INamedTypeSymbol listener) {
                ExpressionSyntax target = context.Node switch {
                    AssignmentExpressionSyntax assignment => assignment.Left,
                    PrefixUnaryExpressionSyntax prefix => prefix.Operand,
                    PostfixUnaryExpressionSyntax postfix => postfix.Operand,
                    _ => null
                };
                if (target == null || context.SemanticModel.GetSymbolInfo(target).Symbol is not IPropertySymbol property) return;
                string seam = SymbolEqualityComparer.Default.Equals(property.ContainingType, time) && property.Name is "timeScale" ? "IGameplayPauseHandler"
                    : SymbolEqualityComparer.Default.Equals(property.ContainingType, listener) && property.Name is "pause" ? "IAudioPauseHandler" : null;
                if (seam == null) return;
                // The adapter owns its seam's underlying state; game callers still receive diagnostics.
                var owner = context.ContainingSymbol?.ContainingType;
                var expected = seam is "IGameplayPauseHandler" ? context.SemanticModel.Compilation.GetTypeByMetadataName("RiseOn.Utility.Pause.IGameplayPauseHandler") : context.SemanticModel.Compilation.GetTypeByMetadataName("RiseOn.Utility.Pause.IAudioPauseHandler");
                if (owner != null && expected != null && owner.AllInterfaces.Any(value => SymbolEqualityComparer.Default.Equals(value, expected))) return;
                context.ReportDiagnostic(Diagnostic.Create(direct, target.GetLocation(), seam));
            }
        }
    }
}