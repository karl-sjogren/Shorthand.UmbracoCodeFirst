using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

#pragma warning disable IDE0055

namespace Shorthand.UmbracoCodeFirst.SourceGenerators;

[Generator]
public sealed partial class CodeFirstRegistryGenerator : IIncrementalGenerator {
    private const string _generatorName = "Shorthand.UmbracoCodeFirst.SourceGenerators";

    private static readonly string _generatorVersion =
        typeof(CodeFirstRegistryGenerator).Assembly.GetName().Version?.ToString()
        ?? throw new InvalidOperationException("The source generator assembly has no version.");

    private const string _documentTypeAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFDocumentAttribute";

    private const string _elementTypeAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFElementTypeAttribute";

    private const string _mediaTypeAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFMediaAttribute";

    private const string _memberTypeAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFMemberAttribute";

    private const string _dataTypeAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFDataTypeAttribute";

    private const string _propertyAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFPropertyAttribute";

    private const string _memberPropertyAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFMemberPropertyAttribute";

    private const string _descriptionAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFDescriptionAttribute";

    private const string _groupAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFGroupAttribute";

    private const string _tabAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFTabAttribute";

    private const string _validationAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFValidationAttribute";

    private const string _compositeAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFCompositeAttribute";

    private const string _folderPathAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFFolderPathAttribute";

    private const string _collectionAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFCollectionAttribute";

    private const string _historyCleanupAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFHistoryCleanupAttribute";

    private const string _configurationDefinitionMetadataName =
        "Shorthand.UmbracoCodeFirst.Metadata.CodeFirstEditorConfigurationDefinition";

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var definitions = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax classDeclaration
                    && classDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword),
                static (syntaxContext, _) => {
                    var symbol = (INamedTypeSymbol)syntaxContext.SemanticModel.GetDeclaredSymbol(syntaxContext.Node)!;
                    return symbol.GetAttributes().Any(IsDefinitionAttribute) ? symbol : null;
                })
            .Where(static symbol => symbol is not null)
            .Select(static (symbol, _) => symbol!);
        var templates = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase)
                || file.Path.EndsWith(".cshtml.ucftemplate", StringComparison.OrdinalIgnoreCase))
            .Collect()
            .Combine(context.AnalyzerConfigOptionsProvider.Select(static (options, _) => {
                options.GlobalOptions.TryGetValue("build_property.MSBuildProjectDirectory", out var directory);
                options.GlobalOptions.TryGetValue("build_property.UmbracoCodeFirstViewsDirectory", out var viewsDirectory);
                options.GlobalOptions.TryGetValue("build_property.UmbracoCodeFirstGenerateTemplates", out var enabled);
                options.GlobalOptions.TryGetValue("build_property.Configuration", out var configuration);
                return (directory, viewsDirectory, enabled: !string.Equals(enabled, "false", StringComparison.OrdinalIgnoreCase), configuration, options);
            }));
        context.RegisterSourceOutput(
            definitions.Collect().Combine(context.CompilationProvider).Combine(templates),
            static (productionContext, input) => {
                var distinctDefinitions = FilterSupportedDeclarations(productionContext, input.Left.Left
                    .Distinct(SymbolEqualityComparer.Default)
                    .Cast<INamedTypeSymbol>()
                    .OrderBy(static symbol => symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), StringComparer.Ordinal)
                    .ToImmutableArray());

                var (directory, viewsDirectory, enabled, configuration, options) = input.Right.Right;
                var templateDefinitions = ReadTemplates(productionContext, input.Right.Left, directory, viewsDirectory, enabled, options);
                if(distinctDefinitions.Length == 0 && templateDefinitions.Count == 0) {
                    return;
                }

                if(input.Left.Right.SourceModule.ReferencedAssemblySymbols.Any(static assembly =>
                    assembly.GetTypeByMetadataName("Shorthand.UmbracoCodeFirst.Generated.GeneratedCodeFirstDefinitionRegistry") is not null)) {
                    productionContext.ReportDiagnostic(Diagnostic.Create(_multipleRegistries, Location.None));
                    return;
                }

                List<CapturedSource>? capturedSources = string.Equals(configuration, "Debug", StringComparison.OrdinalIgnoreCase)
                    ? []
                    : null;
                var templateCompilation = EmitDataTypeAliases(productionContext, distinctDefinitions, input.Left.Right, capturedSources);
                if(templateDefinitions.Count > 0) {
                    var source = BuildTemplateAliases(templateDefinitions, viewsDirectory);
                    AddGeneratedSource(productionContext, "UmbracoTemplates.g.cs", source, capturedSources);
                    var parseOptions = input.Left.Right.SyntaxTrees.FirstOrDefault()?.Options as CSharpParseOptions;
                    templateCompilation = templateCompilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(source, parseOptions));
                }

                ReportUnresolvedPropertyAliasArguments(productionContext, distinctDefinitions, input.Left.Right);
                ReportVariationProblems(productionContext, distinctDefinitions, templateCompilation);
                ReportLanguageProblems(productionContext, distinctDefinitions);
                ReportWebhookProblems(productionContext, distinctDefinitions);
                ReportPublishedModelConstructorProblems(productionContext, distinctDefinitions, input.Left.Right);
                EmitLanguageConstants(productionContext, distinctDefinitions, capturedSources);
                EmitRegistry(productionContext, distinctDefinitions, input.Left.Right, templateCompilation, templateDefinitions, capturedSources);
                EmitPublishedModels(productionContext, distinctDefinitions, input.Left.Right, templateCompilation, capturedSources);
                EmitOtherPropertyAliases(productionContext, distinctDefinitions, capturedSources);
                if(capturedSources is not null) {
                    EmitSourceCatalog(productionContext, distinctDefinitions, templateDefinitions, capturedSources);
                }
            });
    }

    private static void AppendGeneratedCodeAttribute(
            IndentedStringBuilder builder,
            bool fullyQualified = false) {
        builder.Append(fullyQualified
            ? "[global::System.CodeDom.Compiler.GeneratedCode("
            : "[GeneratedCode(");
        builder.Append(SymbolDisplay.FormatLiteral(_generatorName, true));
        builder.Append(", ");
        builder.Append(SymbolDisplay.FormatLiteral(_generatorVersion, true));
        builder.AppendLine(")]");
    }

    private static string SanitizeHintName(string value) {
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (var character in value) {
            builder.Append(char.IsLetterOrDigit(character) ? character : '_');
        }

        return builder.ToString();
    }

    private static string GetStringArgument(AttributeData attribute, int index) =>
        index < attribute.ConstructorArguments.Length
            ? attribute.ConstructorArguments[index].Value?.ToString() ?? string.Empty
            : string.Empty;

    // Every code-first attribute takes its display name as the first constructor argument; an explicit
    // alias is only ever given through the named Alias property.
    private static string GetNameArgument(AttributeData attribute) =>
        GetStringArgument(attribute, 0);

    private static string GetAliasArgument(AttributeData attribute, string name) =>
        GetNamedStringArgument(attribute, "Alias") is { Length: > 0 } alias
            ? alias
            : ToAlias(name);

    private static (string Name, string Alias) GetPropertyMetadata(
            AttributeData attribute,
            AttributeSyntax? syntax) {
        // The constructor may be unresolved while the attribute references constants this generator
        // has not emitted yet (e.g. a data type's Alias); read the syntax then.
        var name = GetNameArgument(attribute);
        if (name.Length == 0) {
            name = GetSyntaxStringArgument(syntax, 0);
        }

        var alias = GetNamedStringArgument(attribute, "Alias");
        if (alias.Length == 0) {
            alias = GetSyntaxNamedStringArgument(syntax, "Alias");
        }

        return (name, alias.Length > 0 ? alias : ToAlias(name));
    }

    private static AttributeSyntax? FindAttributeSyntax(ISymbol symbol, string metadataName) =>
        symbol.DeclaringSyntaxReferences
            .SelectMany(static reference => reference.GetSyntax().DescendantNodes().OfType<AttributeSyntax>())
            .FirstOrDefault(attribute => attribute.Name.ToString().EndsWith(
                metadataName.Substring(metadataName.LastIndexOf('.') + 1).Replace("Attribute", string.Empty),
                StringComparison.Ordinal));

    private static string GetSyntaxStringArgument(AttributeSyntax? syntax, int index) {
        if (syntax?.ArgumentList?.Arguments
                .Where(static argument => argument.NameColon is null && argument.NameEquals is null)
                .ElementAtOrDefault(index)?.Expression is not ExpressionSyntax expression) {
            return string.Empty;
        }

        return expression is LiteralExpressionSyntax literal
            ? literal.Token.ValueText
            : string.Empty;
    }

    private static string GetSyntaxNamedStringArgument(AttributeSyntax? syntax, string name) =>
        syntax?.ArgumentList?.Arguments
            .FirstOrDefault(argument => argument.NameEquals?.Name.Identifier.ValueText == name)
            ?.Expression is LiteralExpressionSyntax literal
                ? literal.Token.ValueText
                : string.Empty;

    private static AttributeData? FindAttribute(ISymbol symbol, string metadataName) =>
        symbol.GetAttributes().FirstOrDefault(attribute => IsAttribute(attribute, metadataName));

    // UCFProperty or a derived property attribute such as UCFMemberProperty.
    private static AttributeData? FindPropertyAttribute(ISymbol symbol) =>
        symbol.GetAttributes().FirstOrDefault(static attribute => IsDerivedAttribute(attribute, _propertyAttributeMetadataName));

    private static AttributeSyntax? FindPropertyAttributeSyntax(ISymbol symbol) =>
        FindPropertyAttribute(symbol)?.ApplicationSyntaxReference?.GetSyntax() as AttributeSyntax
            ?? FindAttributeSyntax(symbol, _propertyAttributeMetadataName)
            ?? FindAttributeSyntax(symbol, _memberPropertyAttributeMetadataName);

    private static AttributeData? FindDocumentTypeAttribute(ISymbol symbol) =>
        symbol.GetAttributes().FirstOrDefault(attribute =>
            IsDerivedAttribute(attribute, _documentTypeAttributeMetadataName)
            || IsAttribute(attribute, _elementTypeAttributeMetadataName));

    private static AttributeData? FindContentTypeAttribute(ISymbol symbol) =>
        symbol.GetAttributes().FirstOrDefault(attribute =>
            IsDerivedAttribute(attribute, _documentTypeAttributeMetadataName)
            || IsAttribute(
                attribute,
                _elementTypeAttributeMetadataName,
                _mediaTypeAttributeMetadataName,
                _memberTypeAttributeMetadataName));

    private static AttributeData? FindLayoutAttribute(ISymbol symbol, string metadataName) =>
        symbol.GetAttributes().FirstOrDefault(attribute => IsDerivedAttribute(attribute, metadataName));

    private static AttributeData? FindValidationAttribute(ISymbol symbol) =>
        symbol.GetAttributes().FirstOrDefault(attribute => IsDerivedAttribute(attribute, _validationAttributeMetadataName));

    private static ValidationMetadata? GetValidationMetadata(
            AttributeData? attribute,
            Compilation compilation) {
        if (attribute is null) {
            return null;
        }

        IReadOnlyList<object?> constructorArguments = attribute.ConstructorArguments
            .Select(static argument => argument.Value)
            .ToArray();
        if (constructorArguments.Count == 0) {
            constructorArguments = GetBaseConstructorValues(attribute, compilation).Arguments;
        }

        if (constructorArguments.Count == 0 || constructorArguments[0] is not string expression) {
            return null;
        }

        return new ValidationMetadata(
            expression,
            constructorArguments.Count > 1 ? constructorArguments[1] as string : null);
    }

    private static GroupMetadata? GetLayoutMetadata(AttributeData? attribute, Compilation compilation) {
        if (attribute is null) {
            return null;
        }

        IReadOnlyList<object?> constructorArguments = attribute.ConstructorArguments
            .Select(static argument => argument.Value)
            .ToArray();
        IReadOnlyDictionary<string, object?> assignments = _noAssignments;
        if (constructorArguments.Count == 0) {
            (constructorArguments, assignments) = GetBaseConstructorValues(attribute, compilation);
        }

        if (constructorArguments.Count == 0) {
            return null;
        }

        // Constructors are (name) and (name, sortOrder). A value set in a derived attribute's constructor
        // body overrides the base arguments, and a named argument where the attribute is applied
        // overrides both, matching the order C# runs them in.
        var name = constructorArguments[0]?.ToString() ?? string.Empty;
        var alias = GetNamedStringArgument(attribute, "Alias") is { Length: > 0 } namedAlias
            ? namedAlias
            : assignments.TryGetValue("Alias", out var assignedAlias) && assignedAlias is string { Length: > 0 } bodyAlias
                ? bodyAlias
                : ToAlias(name);
        var sortOrder = attribute.NamedArguments.Any(static argument => argument.Key == "SortOrder")
            ? GetNamedIntArgument(attribute, "SortOrder")
            : assignments.TryGetValue("SortOrder", out var assignedSortOrder) && assignedSortOrder is int bodySortOrder
                ? bodySortOrder
                : constructorArguments.Count > 1 && constructorArguments[1] is int constructorSortOrder
                    ? constructorSortOrder
                    : 0;
        return new GroupMetadata(alias, name, sortOrder);
    }

    private static readonly IReadOnlyDictionary<string, object?> _noAssignments =
        new Dictionary<string, object?>(StringComparer.Ordinal);

    // Reads what a derived attribute passes to its base constructor, plus constant property
    // assignments in its constructor body, e.g. `public PricingGroupAttribute() : base("Pricing", 1) => Alias = "pricing";`.
    private static (IReadOnlyList<object?> Arguments, IReadOnlyDictionary<string, object?> Assignments) GetBaseConstructorValues(
            AttributeData attribute,
            Compilation compilation) {
        if (attribute.AttributeClass is null) {
            return (Array.Empty<object?>(), _noAssignments);
        }

        foreach (var syntaxReference in attribute.AttributeClass.DeclaringSyntaxReferences) {
            if (syntaxReference.GetSyntax() is not ClassDeclarationSyntax classDeclaration) {
                continue;
            }

            var semanticModel = compilation.GetSemanticModel(classDeclaration.SyntaxTree);
            var primaryConstructorArguments = classDeclaration.BaseList?
                .Types
                .SelectMany(static baseType => baseType.ChildNodes().OfType<ArgumentListSyntax>())
                .FirstOrDefault();
            if (primaryConstructorArguments is not null) {
                return (GetConstantArguments(primaryConstructorArguments, semanticModel), _noAssignments);
            }

            var constructor = classDeclaration.Members
                .OfType<ConstructorDeclarationSyntax>()
                .FirstOrDefault(candidate => candidate.Initializer?.Kind() == SyntaxKind.BaseConstructorInitializer);
            if (constructor?.Initializer is not ConstructorInitializerSyntax initializer) {
                continue;
            }

            return (
                GetConstantArguments(initializer.ArgumentList, semanticModel),
                GetConstantAssignments(constructor, semanticModel));
        }

        return (Array.Empty<object?>(), _noAssignments);
    }

    private static IReadOnlyList<object?> GetConstantArguments(ArgumentListSyntax arguments, SemanticModel semanticModel) =>
        arguments.Arguments
            .Select(argument => semanticModel.GetConstantValue(argument.Expression))
            .Where(static value => value.HasValue)
            .Select(static value => value.Value)
            .ToArray();

    private static IReadOnlyDictionary<string, object?> GetConstantAssignments(
            ConstructorDeclarationSyntax constructor,
            SemanticModel semanticModel) {
        var expressions = constructor.ExpressionBody is { } expressionBody
            ? new[] { expressionBody.Expression }
            : constructor.Body?.Statements
                .OfType<ExpressionStatementSyntax>()
                .Select(static statement => statement.Expression)
                .ToArray() ?? Array.Empty<ExpressionSyntax>();
        var assignments = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var expression in expressions) {
            if (expression is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment) {
                continue;
            }

            var target = assignment.Left switch {
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => member.Name.Identifier.ValueText,
                _ => null,
            };
            var value = semanticModel.GetConstantValue(assignment.Right);
            if (target is not null && value.HasValue) {
                assignments[target] = value.Value;
            }
        }

        return assignments;
    }

    private static bool IsDerivedAttribute(AttributeData attribute, string metadataName) {
        var attributeClass = attribute.AttributeClass;
        while (attributeClass is not null) {
            if (string.Equals(
                    attributeClass.ToDisplayString(),
                    metadataName,
                    StringComparison.Ordinal)) {
                return true;
            }

            attributeClass = attributeClass.BaseType;
        }

        return false;
    }

    private static string GetConstructorStringLiteral(AttributeData? attribute, int index = 0) =>
        attribute is null || attribute.ConstructorArguments.Length <= index
            ? "null"
            : SymbolDisplay.FormatLiteral(GetStringArgument(attribute, index), true);

    private static bool IsAttribute(AttributeData attribute, params string[] metadataNames) =>
        metadataNames.Contains(attribute.AttributeClass?.ToDisplayString(), StringComparer.Ordinal);

    private static bool IsDefinitionAttribute(AttributeData attribute) =>
        IsDerivedAttribute(attribute, _documentTypeAttributeMetadataName)
        || IsAttribute(
            attribute,
            _elementTypeAttributeMetadataName,
            _mediaTypeAttributeMetadataName,
            _memberTypeAttributeMetadataName,
            _dataTypeAttributeMetadataName,
            _languageAttributeMetadataName,
            _webhookAttributeMetadataName);

    internal static string ToAlias(string value) {
        var words = new List<string>();
        var word = new System.Text.StringBuilder();

        for(var index = 0; index < value.Length; index++) {
            var character = value[index];
            if(!char.IsLetterOrDigit(character)) {
                AddWord();
                continue;
            }

            var startsNewWord = word.Length > 0
                && char.IsUpper(character)
                && (char.IsLower(value[index - 1])
                    || char.IsDigit(value[index - 1])
                    || (index + 1 < value.Length && char.IsLower(value[index + 1])));
            if(startsNewWord) {
                AddWord();
            }

            word.Append(character);
        }

        AddWord();
        if(words.Count == 0) {
            return string.Empty;
        }

        return string.Join(
            string.Empty,
            new[] { words[0].ToLowerInvariant() }
                .Concat(words.Skip(1).Select(word =>
                    char.ToUpperInvariant(word[0]) + word.Substring(1).ToLowerInvariant())));

        void AddWord() {
            if(word.Length > 0) {
                words.Add(word.ToString());
                word.Clear();
            }
        }
    }

    private static string GetNamedStringArgument(AttributeData attribute, string name) =>
        attribute.NamedArguments.FirstOrDefault(argument => argument.Key == name).Value.Value?.ToString() ?? string.Empty;

    private static string GetNamedStringLiteral(AttributeData attribute, string name) {
        var argument =
            attribute.NamedArguments.FirstOrDefault(candidate => candidate.Key == name);
        return argument.Key is null || argument.Value.IsNull
            ? "null"
            : SymbolDisplay.FormatLiteral(argument.Value.Value?.ToString() ?? string.Empty, true);
    }

    private static int GetNamedIntArgument(AttributeData? attribute, string name) =>
        attribute?.NamedArguments.FirstOrDefault(argument => argument.Key == name).Value.Value is int value ? value : 0;

    private static bool GetNamedBoolArgument(AttributeData? attribute, string name) =>
        attribute?.NamedArguments.FirstOrDefault(argument => argument.Key == name).Value.Value is true;

    private sealed class IndentedStringBuilder {
        private readonly System.Text.StringBuilder _builder = new();
        private bool _atLineStart = true;

        public int Indent { get; set; }

        public void Append(string value) {
            AppendIndent();
            _builder.Append(value);
        }

        public void AppendLine() {
            _builder.AppendLine();
            _atLineStart = true;
        }

        public void AppendLine(string value) {
            AppendIndent();
            _builder.AppendLine(value);
            _atLineStart = true;
        }

        public override string ToString() => _builder.ToString();

        private void AppendIndent() {
            if (!_atLineStart) {
                return;
            }

            _builder.Append(' ', Indent * 4);
            _atLineStart = false;
        }
    }

    private sealed class GroupMetadata(string alias, string name, int sortOrder) {
        public string Alias { get; } = alias;

        public string Name { get; } = name;

        public int SortOrder { get; } = sortOrder;
    }

    private sealed class ValidationMetadata(string expression, string? message) {
        public string Expression { get; } = expression;

        public string? Message { get; } = message;
    }
}
