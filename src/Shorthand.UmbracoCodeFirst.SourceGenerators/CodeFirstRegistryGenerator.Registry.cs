using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

#pragma warning disable IDE0055

namespace Shorthand.UmbracoCodeFirst.SourceGenerators;

public sealed partial class CodeFirstRegistryGenerator {
    private const string _metadataNamespace = "global::Shorthand.UmbracoCodeFirst.Metadata.";
    private const string _definitionTypeName = _metadataNamespace + "CodeFirstDefinition";
    private const string _definitionKindTypeName = _metadataNamespace + "CodeFirstDefinitionKind";
    private const string _propertyDefinitionTypeName = _metadataNamespace + "CodeFirstPropertyDefinition";
    private const string _typeSettingsTypeName = _metadataNamespace + "CodeFirstTypeSettings";

    private static readonly DiagnosticDescriptor _unresolvedAllowedChild = new(
        "UCF113",
        "Unresolved allowed child alias",
        "Allowed child alias expression '{0}' on '{1}' could not be resolved; use a string constant or a generated document type's ModelTypeAlias",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF113"));

    private static readonly DiagnosticDescriptor _invalidCollectionConfiguration = new(
        "UCF114",
        "Invalid collection configuration",
        "Collection on '{0}' requires a document or media type and a concrete CodeFirstCollectionConfiguration with a public parameterless constructor",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF114"));

    private static readonly DiagnosticDescriptor _invalidPropertyDataType = new(
        "UCF123",
        "Invalid property data type reference",
        "Property '{0}' must specify exactly one data type alias or a valid non-empty GUID data type key",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF123"));

    private static void EmitRegistry(
            SourceProductionContext context,
            ImmutableArray<INamedTypeSymbol> definitionSymbols,
            Compilation compilation,
            Compilation templateCompilation,
            IReadOnlyList<TemplateDefinition> templates,
            List<CapturedSource>? capturedSources) {
        // The order of the entries must stay stable: the generated source catalog refers to
        // definitions by their index in this list.
        IEnumerable<INamedTypeSymbol> definitions = definitionSymbols
            .OrderBy(static symbol => symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), StringComparer.Ordinal);

        var dataTypeAliases = BuildDataTypeAliasMap(definitionSymbols);
        var entries = new List<RegistryEntry>();
        foreach (var definition in definitions) {
            var entry = BuildDefinitionEntry(definition, compilation, templateCompilation, definitionSymbols, dataTypeAliases, context);
            if(entry is not null) {
                entries.Add(entry);
            }
        }

        foreach(var template in templates) {
            entries.Add(BuildTemplateEntry(template));
        }

        var builder = new IndentedStringBuilder();
        AppendRegistryHeader(builder, entries);
        builder.AppendLine("#nullable enable");
        builder.AppendLine();
        builder.AppendLine("namespace Shorthand.UmbracoCodeFirst.Generated;");
        builder.AppendLine();
        builder.AppendLine("/// <summary>");
        builder.AppendLine("/// Contains every code-first definition declared in this assembly. The definitions are");
        builder.AppendLine("/// synchronized to Umbraco when the application starts.");
        builder.AppendLine("/// </summary>");
        AppendGeneratedCodeAttribute(builder, fullyQualified: true);
        builder.AppendLine("public sealed class GeneratedCodeFirstDefinitionRegistry : global::Shorthand.UmbracoCodeFirst.Metadata.ICodeFirstDefinitionRegistry {");
        builder.Indent++;
        builder.AppendLine("/// <inheritdoc />");
        builder.Append("public global::System.Collections.Generic.IReadOnlyList<");
        builder.Append(_definitionTypeName);
        builder.AppendLine("> Definitions { get; } = [");
        builder.Indent++;

        for(var index = 0; index < entries.Count; index++) {
            var entry = entries[index];
            if(index > 0) {
                builder.AppendLine();
            }

            builder.Append("// [");
            builder.Append(FormatLiteral(index));
            builder.Append("] ");
            builder.Append(GetKindDisplayName(entry.Kind));
            builder.Append(" ");
            builder.AppendLine(SymbolDisplay.FormatLiteral(entry.Alias, true));
            builder.Append("//     ");
            builder.AppendLine(entry.Origin);
            entry.Call.WriteTo(builder);
            builder.AppendLine(",");
        }

        builder.Indent--;
        builder.AppendLine("];");
        builder.Indent--;
        builder.AppendLine("}");

        AddGeneratedSource(context, "CodeFirstRegistry.g.cs", builder.ToString(), capturedSources);
    }

    private static void AppendRegistryHeader(IndentedStringBuilder builder, IReadOnlyList<RegistryEntry> entries) {
        var counts = entries
            .GroupBy(static entry => entry.Kind, StringComparer.Ordinal)
            .OrderBy(static group => group.Key, StringComparer.Ordinal)
            .Select(static group => group.Count() == 1
                ? $"1 {GetKindDisplayName(group.Key)}"
                : $"{FormatLiteral(group.Count())} {GetKindDisplayName(group.Key)}s");

        builder.AppendLine("// <auto-generated>");
        builder.Append("//     This code was generated by ");
        builder.Append(_generatorName);
        builder.AppendLine(".");
        builder.AppendLine("//     Changes to this file will be lost when the code is regenerated.");
        builder.AppendLine("//");
        builder.AppendLine("//     The number in brackets before each definition is its index in");
        builder.AppendLine("//     GeneratedCodeFirstDefinitionRegistry.Definitions. Arguments that match");
        builder.AppendLine("//     the parameter's default value are omitted.");
        builder.AppendLine("//");
        builder.Append("//     Contents: ");
        builder.AppendLine(string.Join(", ", counts));
        builder.AppendLine("// </auto-generated>");
    }

    private static string GetKindDisplayName(string kind) => kind switch {
        "DataType" => "Data Type",
        "DocumentType" => "Document Type",
        "MediaType" => "Media Type",
        "MemberType" => "Member Type",
        _ => kind,
    };

    private static RegistryEntry BuildTemplateEntry(TemplateDefinition template) {
        var call = new ConstructorCall(_definitionTypeName)
            .Argument("Kind", _definitionKindTypeName + ".Template")
            .Argument("Alias", SymbolDisplay.FormatLiteral(template.Alias, true))
            .Argument("Name", SymbolDisplay.FormatLiteral(template.Name, true))
            .Argument("EditorAlias", "null")
            .Argument("Properties", "[]")
            .Argument("TemplateContentHash", SymbolDisplay.FormatLiteral(template.ContentHash, true))
            .Argument("TemplateViewPath", SymbolDisplay.FormatLiteral(template.RelativePath, true))
            .OptionalArgument("TemplateLayoutAlias", FormatNullableLiteral(template.LayoutAlias));
        return new RegistryEntry("Template", template.Alias, $"View: {SymbolDisplay.FormatLiteral(template.RelativePath, true)}", call);
    }

    private static RegistryEntry? BuildDefinitionEntry(
            INamedTypeSymbol definition,
            Compilation compilation,
            Compilation templateCompilation,
            ImmutableArray<INamedTypeSymbol> definitionSymbols,
            IReadOnlyDictionary<string, string> dataTypeAliases,
            SourceProductionContext context) {
        var origin = $"Declared by {definition.ToDisplayString()}";
        if (FindLanguageAttribute(definition) is { } languageAttribute) {
            return BuildLanguageEntry(definition, languageAttribute);
        }

        if (FindWebhookAttribute(definition) is { } webhookAttribute) {
            return BuildWebhookEntry(definition, webhookAttribute);
        }

        var contentTypeAttribute = FindContentTypeAttribute(definition);
        if (contentTypeAttribute is not null) {
            var name = GetNameArgument(contentTypeAttribute);
            var alias = GetAliasArgument(contentTypeAttribute, name);
            var kind = IsAttribute(contentTypeAttribute, _mediaTypeAttributeMetadataName)
                ? "MediaType"
                : IsAttribute(contentTypeAttribute, _memberTypeAttributeMetadataName)
                    ? "MemberType"
                    : "DocumentType";

            var properties = new List<CommentedConstructorCall>();
            foreach (var property in definition.GetMembers().OfType<IPropertySymbol>()) {
                var propertyCall = BuildPropertyDefinition(property, compilation, templateCompilation, dataTypeAliases, context);
                if(propertyCall is not null) {
                    properties.Add(new CommentedConstructorCall([$"Declared by {property.ToDisplayString()}"], propertyCall));
                }
            }

            var contentTypeCall = new ConstructorCall(_definitionTypeName)
                .Argument("Kind", $"{_definitionKindTypeName}.{kind}")
                .Argument("Alias", SymbolDisplay.FormatLiteral(alias, true))
                .Argument("Name", SymbolDisplay.FormatLiteral(name, true))
                .Argument("EditorAlias", "null")
                .ListArgument("Properties", properties)
                .OptionalArgument("Settings", BuildTypeSettings(contentTypeAttribute, definition, compilation, templateCompilation, definitionSymbols, context))
                .Argument("CompositionAliases", BuildCompositionAliases(definition))
                .OptionalArgument("FolderPath", BuildFolderPath(definition))
                .OptionalArgument("Key", GetKeyLiteral(contentTypeAttribute));
            return new RegistryEntry(kind, alias, origin, contentTypeCall);
        }

        var dataTypeAttribute = definition.GetAttributes().FirstOrDefault(
            attribute => IsAttribute(attribute, _dataTypeAttributeMetadataName));
        if (dataTypeAttribute is null) {
            return null;
        }

        var dataTypeName = GetNameArgument(dataTypeAttribute);
        var dataTypeAlias = GetAliasArgument(dataTypeAttribute, dataTypeName);
        ReportInvalidEditorType(dataTypeAttribute, dataTypeName, context);
        var dataTypeCall = new ConstructorCall(_definitionTypeName)
            .Argument("Kind", _definitionKindTypeName + ".DataType")
            .Argument("Alias", SymbolDisplay.FormatLiteral(dataTypeAlias, true))
            .Argument("Name", SymbolDisplay.FormatLiteral(dataTypeName, true))
            .Argument("EditorAlias", SymbolDisplay.FormatLiteral(GetDataTypeEditorArgument(dataTypeAttribute), true))
            .Argument("Properties", "[]")
            .OptionalArgument("ConfigurationJson", GetConfigurationJsonLiteral(dataTypeAttribute, context))
            .OptionalArgument("EditorUiAlias", GetDataTypeEditorUiArgument(dataTypeAttribute))
            .OptionalArgument("FolderPath", BuildFolderPath(definition))
            .OptionalArgument("EditorConfiguration", BuildEditorConfiguration(dataTypeAttribute, context))
            .OptionalArgument("Key", GetKeyLiteral(dataTypeAttribute));
        return new RegistryEntry("DataType", dataTypeAlias, origin, dataTypeCall);
    }

    private static ConstructorCall? BuildPropertyDefinition(
            IPropertySymbol property,
            Compilation compilation,
            Compilation templateCompilation,
            IReadOnlyDictionary<string, string> dataTypeAliases,
            SourceProductionContext context) {
        var propertyAttribute = FindPropertyAttribute(property);
        if (propertyAttribute is null) {
            return null;
        }

        propertyAttribute = GetReboundAttribute(propertyAttribute, templateCompilation);
        var propertySyntax = FindPropertyAttributeSyntax(property);
        var (propertyName, propertyAlias) = GetPropertyMetadata(propertyAttribute, propertySyntax);
        var dataTypeAlias = GetDataTypeArgument(propertyAttribute, dataTypeAliases, propertySyntax);
        var dataTypeKey = GetNamedStringArgument(propertyAttribute, "DataTypeKey");
        var hasDataTypeKey = propertyAttribute.NamedArguments.Any(static argument => argument.Key == "DataTypeKey");
        if((!hasDataTypeKey && string.IsNullOrWhiteSpace(dataTypeAlias))
            || (hasDataTypeKey && (!string.IsNullOrWhiteSpace(dataTypeAlias)
                || !Guid.TryParse(dataTypeKey, out var key) || key == Guid.Empty))) {
            context.ReportDiagnostic(Diagnostic.Create(
                _invalidPropertyDataType,
                propertySyntax?.GetLocation() ?? property.Locations.FirstOrDefault(),
                property.Name));
        }

        var descriptionAttribute = FindAttribute(property, _descriptionAttributeMetadataName);
        var groupMetadata = GetLayoutMetadata(property, _groupAttributeMetadataName, "group", compilation, context);
        var tabMetadata = GetLayoutMetadata(property, _tabAttributeMetadataName, "tab", compilation, context);
        var validationMetadata = GetValidationMetadata(property, compilation, context);

        return new ConstructorCall(_propertyDefinitionTypeName)
            .Argument("Alias", SymbolDisplay.FormatLiteral(propertyAlias, true))
            .Argument("Name", SymbolDisplay.FormatLiteral(propertyName, true))
            .Argument("DataTypeAlias", SymbolDisplay.FormatLiteral(dataTypeAlias, true))
            .OptionalArgument("DataTypeKey", GetNamedStringLiteral(propertyAttribute, "DataTypeKey"))
            .OptionalArgument("Description", GetConstructorStringLiteral(descriptionAttribute))
            .OptionalArgument("GroupAlias", FormatNullableLiteral(groupMetadata?.Alias))
            .OptionalArgument("GroupName", FormatNullableLiteral(groupMetadata?.Name))
            .OptionalArgument("GroupSortOrder", FormatLiteral(groupMetadata?.SortOrder ?? 0), "0")
            .OptionalArgument("TabAlias", FormatNullableLiteral(tabMetadata?.Alias))
            .OptionalArgument("TabName", FormatNullableLiteral(tabMetadata?.Name))
            .OptionalArgument("TabSortOrder", FormatLiteral(tabMetadata?.SortOrder ?? 0), "0")
            .OptionalArgument("SortOrder", FormatLiteral(GetNamedIntArgument(propertyAttribute, "SortOrder")), "0")
            .OptionalArgument("Mandatory", FormatLiteral(GetNamedBoolArgument(propertyAttribute, "Mandatory")), "false")
            .OptionalArgument("MandatoryMessage", GetNamedStringLiteral(propertyAttribute, "MandatoryMessage"))
            .OptionalArgument("ValidationExpression", FormatNullableLiteral(validationMetadata?.Expression))
            .OptionalArgument("ValidationMessage", FormatNullableLiteral(validationMetadata?.Message))
            .OptionalArgument("LabelOnTop", FormatLiteral(GetNamedBoolArgument(propertyAttribute, "LabelOnTop")), "false")
            .OptionalArgument("Variations", GetNamedStringLiteral(propertyAttribute, "Variations"))
            .OptionalArgument("IsSensitive", FormatLiteral(GetNamedBoolArgument(propertyAttribute, "IsSensitive")), "false")
            .OptionalArgument("MemberCanEdit", FormatLiteral(GetNamedBoolArgument(propertyAttribute, "MemberCanEdit")), "false")
            .OptionalArgument("MemberCanView", FormatLiteral(GetNamedBoolArgument(propertyAttribute, "MemberCanView")), "false");
    }

    private static ConstructorCall BuildTypeSettings(
            AttributeData attribute,
            INamedTypeSymbol definition,
            Compilation compilation,
            Compilation templateCompilation,
            ImmutableArray<INamedTypeSymbol> definitions,
            SourceProductionContext context) {
        var templateAttribute = ReferenceEquals(compilation, templateCompilation)
            ? attribute
            : GetReboundAttribute(attribute, templateCompilation);
        var allowedTemplates = BuildStringArray(templateAttribute, "AllowedTemplateAliases");
        var allowedChildren = BuildAllowedChildren(attribute, definition, compilation, definitions, context);
        var descriptionAttribute = FindAttribute(definition, _descriptionAttributeMetadataName);

        // The alias lists are always written, even when empty, so the runtime values (and the
        // definition fingerprint) stay the same as before the generated output was reformatted.
        return new ConstructorCall(_typeSettingsTypeName)
            .OptionalArgument("Description", GetConstructorStringLiteral(descriptionAttribute))
            .OptionalArgument("Icon", GetNamedStringLiteral(attribute, "Icon"))
            .OptionalArgument("IsElement", FormatLiteral(IsAttribute(attribute, _elementTypeAttributeMetadataName)), "false")
            .OptionalArgument("AllowAsRoot", FormatLiteral(GetNamedBoolArgument(attribute, "AllowAsRoot")), "false")
            .OptionalArgument("AllowInLibrary", FormatLiteral(GetNamedBoolArgument(attribute, "AllowInLibrary")), "false")
            .OptionalArgument("DefaultTemplateAlias", GetNamedStringLiteral(templateAttribute, "DefaultTemplateAlias"))
            .Argument("AllowedTemplateAliases", allowedTemplates)
            .Argument("AllowedChildAliases", allowedChildren)
            .OptionalArgument("Variations", GetNamedStringLiteral(attribute, "Variations"))
            .OptionalArgument("Collection", BuildCollectionSettings(definition, attribute, context))
            .OptionalArgument("HistoryCleanup", BuildHistoryCleanupSettings(definition));
    }

    /// <summary>
    /// Builds the history cleanup settings, or null when the type has no <c>UCFHistoryCleanup</c> so Umbraco's value
    /// is left alone. A day value is only written when its named argument is present; unset means "use the global
    /// setting", which an attribute property cannot express as an <see cref="int"/>.
    /// </summary>
    private static ConstructorCall? BuildHistoryCleanupSettings(INamedTypeSymbol definition) {
        var attribute = FindAttribute(definition, _historyCleanupAttributeMetadataName);
        if(attribute is null) {
            return null;
        }

        return new ConstructorCall(_metadataNamespace + "CodeFirstHistoryCleanupSettings")
            .OptionalArgument("PreventCleanup", FormatLiteral(GetNamedBoolArgument(attribute, "PreventCleanup")), "false")
            .OptionalArgument("KeepAllVersionsNewerThanDays", GetNamedIntLiteralOrNull(attribute, "KeepAllVersionsNewerThanDays"))
            .OptionalArgument("KeepLatestVersionPerDayForDays", GetNamedIntLiteralOrNull(attribute, "KeepLatestVersionPerDayForDays"));
    }

    private static string GetNamedIntLiteralOrNull(AttributeData attribute, string name) {
        var argument = attribute.NamedArguments.FirstOrDefault(candidate => candidate.Key == name);
        return argument.Key is not null && argument.Value.Value is int value ? FormatLiteral(value) : "null";
    }

    private static string FormatLiteral(bool value) => value ? "true" : "false";

    private static string FormatLiteral(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string FormatNullableLiteral(string? value) =>
        value is null ? "null" : SymbolDisplay.FormatLiteral(value, true);

    private static string FormatStringList(IEnumerable<string> values) =>
        $"[{string.Join(", ", values.Select(static value => SymbolDisplay.FormatLiteral(value, true)))}]";

    /// <summary>One entry in the generated <c>Definitions</c> list.</summary>
    private sealed class RegistryEntry {
        public string Kind { get; }

        public string Alias { get; }

        public string Origin { get; }

        public ConstructorCall Call { get; }

        /// <summary>Initializes a new instance of the <see cref="RegistryEntry"/> class.</summary>
        /// <param name="kind">The <c>CodeFirstDefinitionKind</c> member name.</param>
        /// <param name="alias">The definition alias, shown in the entry's comment.</param>
        /// <param name="origin">Where the definition comes from, shown in the entry's comment.</param>
        /// <param name="call">The constructor call that creates the definition.</param>
        public RegistryEntry(
                string kind,
                string alias,
                string origin,
                ConstructorCall call) {
            Kind = kind;
            Alias = alias;
            Origin = origin;
            Call = call;
        }
    }

    private static AttributeData GetReboundAttribute(AttributeData attribute, Compilation compilation) {
        if(attribute.ApplicationSyntaxReference?.GetSyntax() is not AttributeSyntax syntax) {
            return attribute;
        }

        var model = compilation.GetSemanticModel(syntax.SyntaxTree);
        ISymbol? symbol = syntax.FirstAncestorOrSelf<PropertyDeclarationSyntax>() is { } property
            ? model.GetDeclaredSymbol(property)
            : syntax.FirstAncestorOrSelf<ClassDeclarationSyntax>() is { } declaration
                ? model.GetDeclaredSymbol(declaration)
                : null;
        return symbol?.GetAttributes().FirstOrDefault(candidate =>
            candidate.ApplicationSyntaxReference?.SyntaxTree == syntax.SyntaxTree
            && candidate.ApplicationSyntaxReference.Span == syntax.Span) ?? attribute;
    }

    private static string BuildCollectionSettings(
            INamedTypeSymbol definition, AttributeData typeAttribute, SourceProductionContext context) {
        var collection = FindAttribute(definition, _collectionAttributeMetadataName);
        if(collection is null) {
            return "null";
        }

        var configurationType = collection.ConstructorArguments.FirstOrDefault().Value as INamedTypeSymbol;
        var validBase = false;
        for(var current = configurationType?.BaseType; current is not null; current = current.BaseType) {
            if(current.ToDisplayString() == "Shorthand.UmbracoCodeFirst.Metadata.CodeFirstCollectionConfiguration") {
                validBase = true;
                break;
            }
        }

        if(configurationType is null || configurationType.IsAbstract || !validBase
            || !configurationType.InstanceConstructors.Any(constructor =>
                constructor.Parameters.Length == 0 && constructor.DeclaredAccessibility == Accessibility.Public)
            || (!IsAttribute(typeAttribute, _documentTypeAttributeMetadataName)
                && !IsAttribute(typeAttribute, _mediaTypeAttributeMetadataName))) {
            context.ReportDiagnostic(Diagnostic.Create(
                _invalidCollectionConfiguration,
                collection.ApplicationSyntaxReference?.GetSyntax().GetLocation(),
                definition.ToDisplayString()));
            return "null";
        }

        var kind = IsAttribute(typeAttribute, _mediaTypeAttributeMetadataName) ? "MediaType" : "DocumentType";
        return $"global::Shorthand.UmbracoCodeFirst.Metadata.CodeFirstCollectionConfiguration.FromType(typeof({configurationType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}), global::Shorthand.UmbracoCodeFirst.Metadata.CodeFirstDefinitionKind.{kind})";
    }

    private static string BuildCompositionAliases(INamedTypeSymbol definition) {
        var aliases = definition.GetAttributes()
            .Where(attribute => IsAttribute(attribute, _compositeAttributeMetadataName))
            .Select(attribute => attribute.ConstructorArguments.FirstOrDefault())
            .Where(argument => argument.Kind == TypedConstantKind.Type
                               && argument.Value is INamedTypeSymbol)
            .Select(argument => {
                var target = (INamedTypeSymbol)argument.Value!;
                var contentTypeAttribute = FindContentTypeAttribute(target);
                var targetName = contentTypeAttribute is null
                    ? target.Name
                    : GetNameArgument(contentTypeAttribute);
                return contentTypeAttribute is null
                    ? ToAlias(targetName)
                    : GetAliasArgument(contentTypeAttribute, targetName);
            })
            .Distinct(StringComparer.Ordinal)
            .OrderBy(alias => alias, StringComparer.Ordinal)
            .ToArray();

        return FormatStringList(aliases);
    }

    private static string BuildFolderPath(INamedTypeSymbol definition) {
        var attribute = FindAttribute(definition, _folderPathAttributeMetadataName);
        return attribute is null || attribute.ConstructorArguments.Length == 0
            ? "null"
            : SymbolDisplay.FormatLiteral(
                attribute.ConstructorArguments[0].Value?.ToString() ?? string.Empty,
                true);
    }

    private static string BuildStringArray(AttributeData attribute, string name) {
        var value = attribute.NamedArguments.FirstOrDefault(argument => argument.Key == name).Value;
        if(value.Kind != TypedConstantKind.Array) {
            return "[]";
        }

        return FormatStringList(value.Values.Select(static item => item.Value?.ToString() ?? string.Empty));
    }

    private static string BuildAllowedChildren(
            AttributeData attribute,
            INamedTypeSymbol definition,
            Compilation compilation,
            ImmutableArray<INamedTypeSymbol> definitions,
            SourceProductionContext context) {
        var syntax = attribute.ApplicationSyntaxReference?.GetSyntax() as AttributeSyntax;
        var argument = syntax?.ArgumentList?.Arguments.FirstOrDefault(argument =>
            argument.NameEquals?.Name.Identifier.ValueText == "AllowedChildAliases");
        if(argument is null) {
            return BuildStringArray(attribute, "AllowedChildAliases");
        }

        var value = attribute.NamedArguments.FirstOrDefault(argument => argument.Key == "AllowedChildAliases").Value;
        if(value.Kind == TypedConstantKind.Array && value.IsNull) {
            return "[]";
        }

        if(value.Kind == TypedConstantKind.Array
            && value.Values.All(item => item.Kind != TypedConstantKind.Error)) {
            return BuildStringArray(attribute, "AllowedChildAliases");
        }

        var arrayExpression = argument.Expression;
        while(arrayExpression is ParenthesizedExpressionSyntax parenthesizedArray) {
            arrayExpression = parenthesizedArray.Expression;
        }

        var elements = arrayExpression switch {
            ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions.ToArray<SyntaxNode>(),
            ImplicitArrayCreationExpressionSyntax array => array.Initializer.Expressions.ToArray<SyntaxNode>(),
            CollectionExpressionSyntax collection => collection.Elements
                .Select(static SyntaxNode (element) => element is ExpressionElementSyntax expressionElement
                    ? expressionElement.Expression
                    : element)
                .ToArray(),
            _ => null,
        };
        if(elements is null) {
            context.ReportDiagnostic(Diagnostic.Create(
                _unresolvedAllowedChild, argument.Expression.GetLocation(), argument.Expression.ToString(), definition.Name));
            return "[]";
        }

        var semanticModel = compilation.GetSemanticModel(argument.SyntaxTree);
        var aliases = new List<string>();
        foreach(var element in elements) {
            if(element is not ExpressionSyntax expression) {
                // Spread elements (..values) cannot be resolved to individual aliases.
                context.ReportDiagnostic(Diagnostic.Create(
                    _unresolvedAllowedChild, element.GetLocation(), element.ToString(), definition.Name));
                continue;
            }

            var constant = semanticModel.GetConstantValue(expression);
            if(constant.HasValue) {
                aliases.Add(constant.Value?.ToString() ?? string.Empty);
                continue;
            }

            var reference = expression;
            while(reference is ParenthesizedExpressionSyntax parenthesized) {
                reference = parenthesized.Expression;
            }

            if(reference is MemberAccessExpressionSyntax member
                && member.Name.Identifier.ValueText == "ModelTypeAlias"
                && semanticModel.GetSymbolInfo(member.Expression).Symbol is INamedTypeSymbol child
                && definitions.Any(candidate => SymbolEqualityComparer.Default.Equals(candidate, child))
                && FindDocumentTypeAttribute(child) is { } childAttribute) {
                aliases.Add(GetAliasArgument(childAttribute, GetNameArgument(childAttribute)));
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                _unresolvedAllowedChild, expression.GetLocation(), expression.ToString(), definition.Name));
        }

        return FormatStringList(aliases);
    }
}
