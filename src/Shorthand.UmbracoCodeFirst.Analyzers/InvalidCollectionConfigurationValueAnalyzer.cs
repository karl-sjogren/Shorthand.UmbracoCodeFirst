using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Applies the checks <c>CodeFirstCollectionConfiguration</c> makes when the application starts to the values a
/// configuration class sets in its constructor, starting from the base class defaults.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InvalidCollectionConfigurationValueAnalyzer : DiagnosticAnalyzer {
    private const string _sortOrder = "sortOrder";
    private const string _name = "name";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.InvalidCollectionConfigurationValue];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext => {
            var configurationBase = compilationContext.Compilation.GetTypeByMetadataName(
                "Shorthand.UmbracoCodeFirst.Metadata.CodeFirstCollectionConfiguration");
            if(configurationBase is null) {
                return;
            }

            compilationContext.RegisterSymbolAction(symbolContext => {
                if(symbolContext.Symbol is INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false } type
                    && DerivesFrom(type, configurationBase)) {
                    Analyze(symbolContext, type);
                }
            }, SymbolKind.NamedType);
        });
    }

    private static void Analyze(SymbolAnalysisContext context, INamedTypeSymbol type) {
        var assignments = ConfigurationConstructorReader.Read(type, context.Compilation, context.CancellationToken);
        if(assignments is null) {
            return;
        }

        var typeLocation = type.Locations.FirstOrDefault();
        void Report(string? propertyName, string problem) =>
            context.ReportDiagnostic(Diagnostic.Create(
                CodeFirstDiagnosticDescriptors.InvalidCollectionConfigurationValue,
                (propertyName is null ? null : ConfigurationConstructorReader.Last(assignments, propertyName)?.Location) ?? typeLocation,
                type.Name,
                problem));

        var list = GetBool(assignments, "List", true);
        var grid = GetBool(assignments, "Grid", true);
        if(list == false && grid == false) {
            Report(assignments.LastOrDefault(static assignment => assignment.Property.Name is "List" or "Grid")?.Property.Name,
                "turns off both the List and the Grid layout; at least one must stay on");
        }

        var listViewAlias = ConfigurationConstructorReader.Last(assignments, "ListViewAlias");
        if(listViewAlias is not null
            && listViewAlias.Value.ConstantValue is { HasValue: true, Value: string viewAlias }
            && string.IsNullOrWhiteSpace(viewAlias)) {
            Report("ListViewAlias", "sets ListViewAlias to an empty value; leave it null to use the default view");
        }

        var pageSize = ConfigurationConstructorReader.Last(assignments, "PageSize");
        if(pageSize?.Value.ConstantValue is { HasValue: true, Value: int size } && size <= 0) {
            Report("PageSize", $"sets PageSize to {size}; it must be positive");
        }

        var orderBy = GetString(assignments, "OrderBy", _sortOrder);
        if(orderBy.Known && string.IsNullOrWhiteSpace(orderBy.Value)) {
            Report("OrderBy", "sets OrderBy to an empty value");
        }

        var orderDirection = GetString(assignments, "OrderDirection", "desc");
        if(orderDirection.Known && orderDirection.Value is not ("asc" or "desc")) {
            Report("OrderDirection",
                $"sets OrderDirection to {Quote(orderDirection.Value)}; it must be \"asc\" or \"desc\" in lower case");
        }

        var columns = GetColumns(assignments, context.Compilation);
        if(columns is null) {
            return;
        }

        if(columns.Count == 0) {
            Report("Columns", "has no columns");
            return;
        }

        if(columns.Any(static column => column.Header.Known && string.IsNullOrWhiteSpace(column.Header.Value))
            || columns.Any(static column => column.Alias.Known && string.IsNullOrWhiteSpace(column.Alias.Value))) {
            Report("Columns", "has a column with an empty alias or header");
            return;
        }

        if(columns.Any(static column => !column.Alias.Known)) {
            return;
        }

        var duplicate = columns
            .GroupBy(static column => column.Alias.Value!, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(static group => group.Count() > 1);
        if(duplicate is not null) {
            Report("Columns", $"has more than one column with the alias {Quote(duplicate.Key)}");
            return;
        }

        if(orderBy.Known
            && !string.IsNullOrWhiteSpace(orderBy.Value)
            && orderBy.Value != _name
            && !columns.Any(column => column.Alias.Value == orderBy.Value)) {
            // Reported on whichever of the two was set last, which is the assignment that broke the pair.
            Report(assignments.LastOrDefault(static assignment => assignment.Property.Name is "Columns" or "OrderBy")?.Property.Name,
                $"orders by {Quote(orderBy.Value)}, which is not one of its columns; add a column for it or order by \"name\"");
        }
    }

    private static bool? GetBool(IReadOnlyList<ConfigurationAssignment> assignments, string name, bool defaultValue) {
        var assignment = ConfigurationConstructorReader.Last(assignments, name);
        return assignment is null
            ? defaultValue
            : assignment.Value.ConstantValue is { HasValue: true, Value: bool value } ? value : null;
    }

    private static Resolved GetString(IReadOnlyList<ConfigurationAssignment> assignments, string name, string defaultValue) {
        var assignment = ConfigurationConstructorReader.Last(assignments, name);
        return assignment is null
            ? new Resolved(true, defaultValue)
            : ResolveString(assignment.Value);
    }

    /// <summary>
    /// Returns the columns, the default ones when <c>Columns</c> is not set, or <see langword="null"/> when the value
    /// is not a plain list of <c>new(alias, header)</c> columns.
    /// </summary>
    private static IReadOnlyList<Column>? GetColumns(IReadOnlyList<ConfigurationAssignment> assignments, Compilation compilation) {
        var assignment = ConfigurationConstructorReader.Last(assignments, "Columns");
        if(assignment is null) {
            return [
                new Column(new Resolved(true, _sortOrder), new Resolved(true, "Sort")),
                new Column(new Resolved(true, "updateDate"), new Resolved(true, "Last edited")),
                new Column(new Resolved(true, "creator"), new Resolved(true, "Created by")),
            ];
        }

        if(ConfigurationConstructorReader.GetElements(assignment.Value) is not { } elements) {
            return null;
        }

        var columns = new List<Column>();
        foreach(var element in elements) {
            if(element is not IObjectCreationOperation creation
                || creation.Type?.Name != "CodeFirstCollectionColumn"
                || !ConfigurationConstructorReader.HasOnlyPropertyInitializers(creation)) {
                return null;
            }

            var alias = ConfigurationConstructorReader.GetArgument(creation, "Alias");
            var header = ConfigurationConstructorReader.GetArgument(creation, "Header");
            if(alias is null || header is null) {
                return null;
            }

            columns.Add(new Column(ResolveString(alias), ResolveString(header)));
        }

        return columns;
    }

    /// <summary>Resolves a constant string, or the alias an <c>Alias(item => item.Property)</c> call returns.</summary>
    private static Resolved ResolveString(IOperation value) {
        if(value.ConstantValue.HasValue) {
            return new Resolved(true, value.ConstantValue.Value as string);
        }

        if(ConfigurationConstructorReader.SkipConversions(value) is not IInvocationOperation { TargetMethod.Name: "Alias" } invocation
            || invocation.Arguments.Length != 1
            || GetLambda(invocation.Arguments[0].Value) is not { } lambda
            || lambda.Body.Operations.FirstOrDefault() is not IReturnOperation { ReturnedValue: { } returned }
            || ConfigurationConstructorReader.SkipConversions(returned) is not IPropertyReferenceOperation { Property: var property }) {
            return new Resolved(false, null);
        }

        foreach(var attribute in property.GetAttributes()) {
            if(CodeFirstAnalyzerHelpers.IsPropertyAttribute(attribute.AttributeClass)) {
                var explicitAlias = attribute.NamedArguments.FirstOrDefault(static argument => argument.Key == "Alias").Value.Value as string;
                return explicitAlias is { Length: > 0 }
                    ? new Resolved(true, explicitAlias)
                    : attribute.ConstructorArguments.FirstOrDefault().Value is string name
                        ? new Resolved(true, CodeFirstAnalyzerHelpers.ToAlias(name))
                        : new Resolved(false, null);
            }

            if(attribute.AttributeClass?.ToDisplayString() == "Umbraco.Cms.Infrastructure.ModelsBuilder.ImplementPropertyTypeAttribute"
                && attribute.ConstructorArguments.FirstOrDefault().Value is string composedAlias) {
                return new Resolved(true, composedAlias);
            }
        }

        return new Resolved(false, null);
    }

    private static IAnonymousFunctionOperation? GetLambda(IOperation value) =>
        ConfigurationConstructorReader.SkipConversions(value) switch {
            IAnonymousFunctionOperation lambda => lambda,
            IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda } => lambda,
            _ => null,
        };

    private static string Quote(string? value) => value is null ? "null" : $"\"{value}\"";

    private static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol baseType) {
        for(var current = type.BaseType; current is not null; current = current.BaseType) {
            if(SymbolEqualityComparer.Default.Equals(current, baseType)) {
                return true;
            }
        }

        return false;
    }

    private readonly struct Resolved {
        public bool Known { get; }

        public string? Value { get; }

        public Resolved(bool known, string? value) {
            Known = known;
            Value = value;
        }
    }

    private sealed class Column {
        public Resolved Alias { get; }

        public Resolved Header { get; }

        public Column(Resolved alias, Resolved header) {
            Alias = alias;
            Header = header;
        }
    }
}
