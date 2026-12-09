using System.Collections.Immutable;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Reports Data Type configuration JSON that synchronization cannot read: the <c>ConfigurationJson</c> of a
/// <c>UCFDataType</c>, or the <c>Json</c> constant of an untyped configuration class. Synchronization reads it as a
/// JSON object with <see cref="JsonSerializer"/>'s default options, so malformed JSON, comments, trailing commas and
/// any root other than an object fail the Data Type.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InvalidConfigurationJsonAnalyzer : DiagnosticAnalyzer {
    private const string _configurationDefinitionMetadataName =
        "Shorthand.UmbracoCodeFirst.Metadata.CodeFirstEditorConfigurationDefinition";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.InvalidConfigurationJson];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
    }

    private static void AnalyzeType(SymbolAnalysisContext context) {
        foreach(var attribute in context.Symbol.GetAttributes()) {
            if(attribute.AttributeClass?.Name != "UCFDataTypeAttribute"
                || attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken) is not AttributeSyntax syntax) {
                continue;
            }

            // A configuration type takes precedence, so ConfigurationJson is ignored when one is set.
            if(GetConfigurationType(attribute) is { } configurationType) {
                if(IsConfigurationDefinition(configurationType)
                    || configurationType.GetMembers("Json").OfType<IFieldSymbol>()
                        .FirstOrDefault(static field => field.IsStatic && field.HasConstantValue)
                        ?.ConstantValue is not string json
                    || GetProblem(json) is not { } problem) {
                    continue;
                }

                context.ReportDiagnostic(Diagnostic.Create(
                    CodeFirstDiagnosticDescriptors.InvalidConfigurationJson,
                    FindArgument(syntax, "configurationType", "ConfigurationType", position: 2) ?? syntax.GetLocation(),
                    $"The 'Json' constant of '{configurationType.ToDisplayString()}'",
                    problem));
                continue;
            }

            var configurationJson = attribute.NamedArguments
                .FirstOrDefault(static argument => argument.Key == "ConfigurationJson");
            if(configurationJson.Value.Value is string value
                && GetProblem(value) is { } jsonProblem) {
                context.ReportDiagnostic(Diagnostic.Create(
                    CodeFirstDiagnosticDescriptors.InvalidConfigurationJson,
                    FindArgument(syntax, null, "ConfigurationJson", position: null) ?? syntax.GetLocation(),
                    "ConfigurationJson",
                    jsonProblem));
            }
        }
    }

    /// <summary>
    /// Returns why synchronization cannot read <paramref name="json"/> as a configuration object, or
    /// <see langword="null"/> when it can. Blank JSON is skipped by synchronization, so it is accepted.
    /// </summary>
    internal static string? GetProblem(string json) {
        if(string.IsNullOrWhiteSpace(json)) {
            return null;
        }

        try {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? null
                : $"has a JSON {document.RootElement.ValueKind.ToString().ToLowerInvariant()} as its root instead of an object";
        } catch(JsonException exception) {
            return "is not valid JSON: " + exception.Message;
        }
    }

    private static INamedTypeSymbol? GetConfigurationType(AttributeData attribute) {
        var named = attribute.NamedArguments.FirstOrDefault(static argument => argument.Key == "ConfigurationType");
        if(named.Key is not null) {
            return named.Value.Value as INamedTypeSymbol;
        }

        return attribute.ConstructorArguments.Length >= 3
            && attribute.ConstructorArguments[1].Kind == TypedConstantKind.Type
            && attribute.ConstructorArguments[2].Kind == TypedConstantKind.Type
                ? attribute.ConstructorArguments[2].Value as INamedTypeSymbol
                : null;
    }

    private static bool IsConfigurationDefinition(INamedTypeSymbol type) {
        for(var current = type.OriginalDefinition.BaseType; current is not null; current = current.BaseType) {
            if(current.ToDisplayString() == _configurationDefinitionMetadataName) {
                return true;
            }
        }

        return false;
    }

    // Finds the argument passed by parameter name (name:), property name (Name =) or position.
    private static Location? FindArgument(AttributeSyntax syntax, string? parameterName, string propertyName, int? position) {
        if(syntax.ArgumentList is not { } argumentList) {
            return null;
        }

        var argument = argumentList.Arguments.FirstOrDefault(candidate =>
                candidate.NameEquals?.Name.Identifier.ValueText == propertyName
                || (parameterName is not null && candidate.NameColon?.Name.Identifier.ValueText == parameterName))
            ?? (position is { } index
                ? argumentList.Arguments
                    .Where(static candidate => candidate.NameEquals is null && candidate.NameColon is null)
                    .ElementAtOrDefault(index)
                : null);
        return argument?.Expression.GetLocation();
    }
}
