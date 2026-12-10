using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Reports a <c>UCFValidation</c> expression, or the expression a derived validation attribute passes on, that .NET
/// cannot parse as a regular expression. Umbraco's <c>RegexValidator</c> constructs the expression when content is
/// validated and does not catch the parse error, so saving content with such a property fails with an exception.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InvalidValidationExpressionAnalyzer : DiagnosticAnalyzer {
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.InvalidValidationExpression];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeProperty, SymbolKind.Property);
    }

    private static void AnalyzeProperty(SymbolAnalysisContext context) {
        foreach(var attribute in context.Symbol.GetAttributes()) {
            if(!CodeFirstAttributeParser.TryGetValidation(attribute, context.Symbol, context.Compilation, out var validation)
                || GetProblem(validation.Expression) is not { } problem) {
                continue;
            }

            var syntax = attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken) as AttributeSyntax;
            var location = (validation.IsDerived
                    ? syntax?.GetLocation()
                    : syntax?.ArgumentList?.Arguments
                        .FirstOrDefault(static argument => argument.NameEquals is null
                            && (argument.NameColon is null || argument.NameColon.Name.Identifier.ValueText == "expression"))
                        ?.Expression.GetLocation())
                ?? syntax?.GetLocation()
                ?? context.Symbol.Locations.FirstOrDefault();
            context.ReportDiagnostic(Diagnostic.Create(
                CodeFirstDiagnosticDescriptors.InvalidValidationExpression,
                location,
                validation.Expression,
                context.Symbol.Name,
                problem));
        }
    }

    /// <summary>Returns the parser's message when <paramref name="expression"/> is not a valid regular expression.</summary>
    internal static string? GetProblem(string expression) {
        try {
            _ = new Regex(expression, RegexOptions.None, TimeSpan.FromSeconds(1));
            return null;
        } catch(ArgumentException exception) {
            return exception.Message;
        }
    }
}
