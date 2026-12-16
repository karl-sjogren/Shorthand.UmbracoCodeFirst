using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Reports UCF156 when the <c>Key</c> of a type or Data Type attribute is not a GUID, and UCF157 when two
/// declarations use the same key. Umbraco keeps all of them in one table, so a key may only be used once.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeclaredKeyAnalyzer : DiagnosticAnalyzer {
    private const string _keyName = "Key";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.InvalidKey, CodeFirstDiagnosticDescriptors.DuplicateKey];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext => {
            var keys = new ConcurrentBag<KeyOccurrence>();
            compilationContext.RegisterSymbolAction(
                symbolContext => AnalyzeType(symbolContext, keys),
                SymbolKind.NamedType);
            compilationContext.RegisterCompilationEndAction(endContext => ReportDuplicates(endContext, keys));
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context, ConcurrentBag<KeyOccurrence> keys) {
        foreach(var attribute in context.Symbol.GetAttributes()) {
            if(attribute.AttributeClass?.Name is not (
                "UCFDocumentAttribute"
                or "UCFElementTypeAttribute"
                or "UCFMediaAttribute"
                or "UCFMemberAttribute"
                or "UCFDataTypeAttribute")) {
                continue;
            }

            var argument = attribute.NamedArguments.FirstOrDefault(candidate => candidate.Key == _keyName);
            if(argument.Key is null || argument.Value.IsNull) {
                continue;
            }

            var value = argument.Value.Value as string ?? string.Empty;
            var location = GetKeyLocation(attribute, context.CancellationToken)
                ?? context.Symbol.Locations.FirstOrDefault();
            if(!Guid.TryParse(value, out var key) || key == Guid.Empty) {
                context.ReportDiagnostic(Diagnostic.Create(CodeFirstDiagnosticDescriptors.InvalidKey, location, value, context.Symbol.Name));
                continue;
            }

            keys.Add(new KeyOccurrence(key, context.Symbol.Name, location));
        }
    }

    private static void ReportDuplicates(CompilationAnalysisContext context, ConcurrentBag<KeyOccurrence> keys) {
        foreach(var group in keys.GroupBy(occurrence => occurrence.Key).Where(group => group.Count() > 1)) {
            var occurrences = group
                .OrderBy(occurrence => occurrence.TypeName, StringComparer.Ordinal)
                .ToArray();
            foreach(var occurrence in occurrences) {
                var others = string.Join(", ", occurrences
                    .Where(other => !ReferenceEquals(other, occurrence))
                    .Select(other => $"'{other.TypeName}'"));
                context.ReportDiagnostic(Diagnostic.Create(
                    CodeFirstDiagnosticDescriptors.DuplicateKey,
                    occurrence.Location,
                    group.Key.ToString("D"),
                    occurrence.TypeName,
                    others));
            }
        }
    }

    private static Location? GetKeyLocation(AttributeData attribute, CancellationToken cancellationToken) =>
        (attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken) as AttributeSyntax)?
            .ArgumentList?
            .Arguments
            .FirstOrDefault(argument => argument.NameEquals?.Name.Identifier.ValueText == _keyName)?
            .Expression
            .GetLocation()
            ?? attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation();

    private sealed class KeyOccurrence {
        public Guid Key { get; }
        public string TypeName { get; }
        public Location? Location { get; }

        public KeyOccurrence(Guid key, string typeName, Location? location) {
            Key = key;
            TypeName = typeName;
            Location = location;
        }
    }
}
