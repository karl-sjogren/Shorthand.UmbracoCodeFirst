using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Applies the checks synchronization makes on a typed block editor configuration (Block List, Block Grid, Single
/// Block and rich text) to the values its constructor sets: a typed setting together with the raw property written to
/// the same configuration key, duplicate or empty block group and area aliases, and block group references that match
/// no declared group.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InvalidBlockConfigurationAnalyzer : DiagnosticAnalyzer {
    private const string _blockDefinitionMetadataName =
        "Shorthand.UmbracoCodeFirst.Metadata.CodeFirstBlockEditorConfigurationDefinition";

    private const string _richTextDefinitionMetadataName =
        "Shorthand.UmbracoCodeFirst.Metadata.CodeFirstRichTextEditorConfigurationDefinition";

    // The typed settings of CodeFirstBlockEditorConfigurationDefinition and the configuration key each is written to.
    private static readonly IReadOnlyDictionary<string, string> _typedSettings = new Dictionary<string, string>(StringComparer.Ordinal) {
        ["BlockTypes"] = "blocks",
        ["Groups"] = "blockGroups",
        ["ValidationRange"] = "validationLimit",
        ["ToolbarRows"] = "toolbar",
        ["StatusbarGroups"] = "statusbar",
        ["EditorDimensions"] = "dimensions",
        ["StylesheetPaths"] = "stylesheets",
    };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.InvalidBlockConfiguration];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext => {
            var blockDefinition = compilationContext.Compilation.GetTypeByMetadataName(_blockDefinitionMetadataName);
            if(blockDefinition is null) {
                return;
            }

            var richTextDefinition = compilationContext.Compilation.GetTypeByMetadataName(_richTextDefinitionMetadataName);
            compilationContext.RegisterSymbolAction(symbolContext => {
                if(symbolContext.Symbol is INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false } type
                    && DerivesFrom(type, blockDefinition)) {
                    Analyze(symbolContext, type, richTextDefinition is not null && DerivesFrom(type, richTextDefinition));
                }
            }, SymbolKind.NamedType);
        });
    }

    private static void Analyze(SymbolAnalysisContext context, INamedTypeSymbol type, bool isRichText) {
        var assignments = ConfigurationConstructorReader.Read(type, context.Compilation, context.CancellationToken);
        if(assignments is null) {
            return;
        }

        void Report(Location? location, string problem) =>
            context.ReportDiagnostic(Diagnostic.Create(
                CodeFirstDiagnosticDescriptors.InvalidBlockConfiguration,
                location ?? type.Locations.FirstOrDefault(),
                type.Name,
                problem));

        ReportTypedAndRawSettings(assignments, isRichText, Report);

        var groups = ConfigurationConstructorReader.Last(assignments, "Groups");
        var groupAliases = groups is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : GetGroupAliases(groups, Report);

        if(ConfigurationConstructorReader.Last(assignments, "BlockTypes") is { } blockTypes
            && ConfigurationConstructorReader.GetElements(blockTypes.Value) is { } blocks) {
            foreach(var block in blocks.OfType<IObjectCreationOperation>()) {
                CheckBlock(block, groupAliases, Report);
            }
        }
    }

    private static void ReportTypedAndRawSettings(
            IReadOnlyList<ConfigurationAssignment> assignments,
            bool isRichText,
            Action<Location?, string> report) {
        foreach(var typed in _typedSettings) {
            var typedAssignment = ConfigurationConstructorReader.Last(assignments, typed.Key);
            var typedIsDefault = typedAssignment is null && isRichText && typed.Key == "ToolbarRows";
            if(!typedIsDefault && (typedAssignment is null || !IsDefinitelyNotNull(typedAssignment.Value))) {
                continue;
            }

            foreach(var raw in assignments
                .Where(assignment => !_typedSettings.ContainsKey(assignment.Property.Name)
                    && GetConfigurationKey(assignment.Property) == typed.Value
                    && IsDefinitelyNotNull(assignment.Value))
                .GroupBy(static assignment => assignment.Property.Name, StringComparer.Ordinal)
                .Select(static group => group.Last())) {
                var problem = typedIsDefault
                    ? $"sets {raw.Property.Name}, but the base class already sets ToolbarRows and both are written to '{typed.Value}'; set ToolbarRows = null before using {raw.Property.Name}"
                    : $"sets both {typed.Key} and {raw.Property.Name}, which are both written to '{typed.Value}'; use one of them";
                // Reported on the later of the two assignments, the one that made the pair conflict.
                report(typedIsDefault || IndexOf(assignments, raw) > IndexOf(assignments, typedAssignment!)
                    ? raw.Location
                    : typedAssignment!.Location, problem);
            }
        }
    }

    private static HashSet<string>? GetGroupAliases(ConfigurationAssignment groups, Action<Location?, string> report) {
        if(groups.Value.ConstantValue is { HasValue: true, Value: null }) {
            return [];
        }

        if(ConfigurationConstructorReader.GetElements(groups.Value) is not { } elements) {
            return null;
        }

        var aliases = new HashSet<string>(StringComparer.Ordinal);
        var resolved = true;
        foreach(var element in elements) {
            if(element is not IObjectCreationOperation creation
                || ConfigurationConstructorReader.GetArgument(creation, "alias") is not { ConstantValue.HasValue: true } aliasValue) {
                resolved = false;
                continue;
            }

            var alias = aliasValue.ConstantValue.Value as string;
            if(string.IsNullOrWhiteSpace(alias)) {
                report(element.Syntax.GetLocation(), "has a block group with an empty alias");
            } else if(!aliases.Add(alias!)) {
                report(element.Syntax.GetLocation(), $"has more than one block group with the alias '{alias}'");
            }
        }

        // A group that could not be read may be the one a block refers to.
        return resolved ? aliases : null;
    }

    private static void CheckBlock(IObjectCreationOperation block, HashSet<string>? groupAliases, Action<Location?, string> report) {
        if(!ConfigurationConstructorReader.HasOnlyPropertyInitializers(block)) {
            return;
        }

        CheckGroupReference(ConfigurationConstructorReader.GetInitializedProperty(block, "GroupAlias"), groupAliases, report);
        if(ConfigurationConstructorReader.GetInitializedProperty(block, "Areas") is not { } areasValue
            || ConfigurationConstructorReader.GetElements(areasValue) is not { } areas) {
            return;
        }

        var areaAliases = new HashSet<string>(StringComparer.Ordinal);
        foreach(var area in areas.OfType<IObjectCreationOperation>()) {
            if(ConfigurationConstructorReader.GetArgument(area, "alias") is { ConstantValue.HasValue: true } aliasValue) {
                var alias = aliasValue.ConstantValue.Value as string;
                if(string.IsNullOrWhiteSpace(alias)) {
                    report(area.Syntax.GetLocation(), "has a block area with an empty alias");
                } else if(!areaAliases.Add(alias!)) {
                    report(area.Syntax.GetLocation(), $"has more than one area with the alias '{alias}' in the same block");
                }
            }

            if(!ConfigurationConstructorReader.HasOnlyPropertyInitializers(area)
                || ConfigurationConstructorReader.GetInitializedProperty(area, "SpecifiedAllowance") is not { } allowanceValue
                || ConfigurationConstructorReader.GetElements(allowanceValue) is not { } permissions) {
                continue;
            }

            foreach(var permission in permissions.OfType<IObjectCreationOperation>()) {
                if(ConfigurationConstructorReader.HasOnlyPropertyInitializers(permission)) {
                    CheckGroupReference(ConfigurationConstructorReader.GetInitializedProperty(permission, "GroupAlias"), groupAliases, report);
                }
            }
        }
    }

    private static void CheckGroupReference(IOperation? value, HashSet<string>? groupAliases, Action<Location?, string> report) {
        if(groupAliases is null || value is not { ConstantValue: { HasValue: true, Value: string alias } }) {
            return;
        }

        if(!groupAliases.Contains(alias)) {
            report(value.Syntax.GetLocation(), groupAliases.Count == 0
                ? $"refers to the block group '{alias}', but declares no Groups"
                : $"refers to the block group '{alias}', which is not one of its Groups");
        }
    }

    /// <summary>
    /// The top-level configuration key a raw property is written to: the first segment of its
    /// <c>CodeFirstConfigurationKey</c>, its <c>JsonPropertyName</c>, or its camelCase name. Ignored properties have none.
    /// </summary>
    private static string? GetConfigurationKey(IPropertySymbol property) {
        string? jsonName = null;
        foreach(var attribute in property.GetAttributes()) {
            switch(attribute.AttributeClass?.Name) {
                case "JsonIgnoreAttribute":
                    return null;
                case "CodeFirstConfigurationKeyAttribute" when attribute.ConstructorArguments.FirstOrDefault().Value is string path:
                    return path.Split('.')[0];
                case "JsonPropertyNameAttribute" when attribute.ConstructorArguments.FirstOrDefault().Value is string name:
                    jsonName = name;
                    break;
            }
        }

        return jsonName ?? (property.Name.Length == 0
            ? property.Name
            : char.ToLowerInvariant(property.Name[0]) + property.Name.Substring(1));
    }

    /// <summary>
    /// Returns <see langword="true"/> when the value cannot be null: a new object or collection, a non-null constant, or
    /// an expression of a non-nullable value type (such as a <c>JsonElement</c> or an <c>int</c>).
    /// </summary>
    private static bool IsDefinitelyNotNull(IOperation value) {
        if(value.ConstantValue.HasValue) {
            return value.ConstantValue.Value is not null;
        }

        var operand = ConfigurationConstructorReader.SkipConversions(value);
        return operand is IObjectCreationOperation or ICollectionExpressionOperation or IArrayCreationOperation
            || operand.Type is { IsValueType: true, OriginalDefinition.SpecialType: not SpecialType.System_Nullable_T };
    }

    private static int IndexOf(IReadOnlyList<ConfigurationAssignment> assignments, ConfigurationAssignment assignment) {
        for(var index = 0; index < assignments.Count; index++) {
            if(ReferenceEquals(assignments[index], assignment)) {
                return index;
            }
        }

        return -1;
    }

    private static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol baseType) {
        for(var current = type.BaseType; current is not null; current = current.BaseType) {
            if(SymbolEqualityComparer.Default.Equals(current, baseType)) {
                return true;
            }
        }

        return false;
    }
}
