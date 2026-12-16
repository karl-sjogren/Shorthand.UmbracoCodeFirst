using Microsoft.CodeAnalysis;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

internal static class CodeFirstDiagnosticDescriptors {
    public static readonly DiagnosticDescriptor InvalidAlias = new(
            CodeFirstDiagnosticIds.InvalidAlias,
        "Invalid code-first alias",
        "Alias '{0}' contains characters that are not valid for a code-first alias",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF100"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor DuplicateAlias = new(
            CodeFirstDiagnosticIds.DuplicateAlias,
        "Duplicate code-first alias",
        "Alias '{0}' is declared more than once in the same code-first scope",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF101"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor DuplicateLayout = new(
            CodeFirstDiagnosticIds.DuplicateLayout,
        "Repeated layout configuration",
        "The {0} alias '{1}' is repeated; use one shared derived attribute",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF102"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor DuplicateValidation = new(
            CodeFirstDiagnosticIds.DuplicateValidation,
        "Repeated validation configuration",
        "The validation '{0}' is repeated; use one shared derived UCFValidation attribute",
        "CodeFirst",
            DiagnosticSeverity.Info,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF103"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor UnsupportedPropertyType = new(
            CodeFirstDiagnosticIds.UnsupportedPropertyType,
        "Unsupported code-first property type",
        "Property '{0}' has type '{1}', which is not supported by the code-first contract",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF104"));

    public static readonly DiagnosticDescriptor PropertyOutsideDocumentType = new(
            CodeFirstDiagnosticIds.PropertyOutsideDocumentType,
        "Code-first property requires a content type",
        "Property '{0}' uses UCFProperty but its containing class is not a UCFDocument",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF105"));

    public static readonly DiagnosticDescriptor InvalidCompositionTarget = new(
            CodeFirstDiagnosticIds.InvalidCompositionTarget,
        "Invalid content composition target",
        "Composition target '{0}' must be a code-first content type (UCFDocument, UCFElementType, UCFMedia or UCFMember)",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF106"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor InvalidCompositionGraph = new(
            CodeFirstDiagnosticIds.InvalidCompositionGraph,
        "Invalid content composition graph",
        "Composition from '{0}' to '{1}' is duplicated or creates a composition cycle",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF107"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor UnknownEditorAlias = new(
            CodeFirstDiagnosticIds.UnknownEditorAlias,
        "Unknown Umbraco property editor",
        "Data Type '{0}' references editor alias '{1}', which is not in the built-in editor catalog",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF108"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor IncompatibleEditorType = new(
            CodeFirstDiagnosticIds.IncompatibleEditorType,
        "Incompatible Umbraco property editor type",
        "Property '{0}' has CLR type '{1}', but editor '{2}' documents return type '{3}'",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF109"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor IncompatibleCompositionType = new(
            CodeFirstDiagnosticIds.IncompatibleCompositionType,
        "Incompatible content composition type",
        "Composition from {1} type '{0}' to {3} type '{2}' must use the same content type kind",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF110"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor InvalidCollectionConfigurationType = new(
            CodeFirstDiagnosticIds.InvalidCollectionConfigurationType,
        "Invalid collection configuration type",
        "Collection configuration type '{0}' must inherit from CodeFirstCollectionConfiguration",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF115"));

    public static readonly DiagnosticDescriptor DefaultTemplateNotAllowed = new(
            CodeFirstDiagnosticIds.DefaultTemplateNotAllowed,
        "Default template must be allowed",
        "Default template '{0}' must be included in AllowedTemplateAliases",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF119"));

    public static readonly DiagnosticDescriptor MemberPropertyOutsideMemberType = new(
            CodeFirstDiagnosticIds.MemberPropertyOutsideMemberType,
        "Member property requires a member type",
        "Property '{0}' uses UCFMemberProperty {1}",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF129"));

    public static readonly DiagnosticDescriptor MandatoryMessageWithoutMandatory = new(
            CodeFirstDiagnosticIds.MandatoryMessageWithoutMandatory,
        "Mandatory message requires a mandatory property",
        "Property '{0}' sets MandatoryMessage but is not Mandatory, so the message is never shown",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF130"));

    public static readonly DiagnosticDescriptor InvalidHistoryCleanup = new(
            CodeFirstDiagnosticIds.InvalidHistoryCleanup,
        "Invalid history cleanup",
        "UCFHistoryCleanup on '{0}' {1}",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF131"));

    public static readonly DiagnosticDescriptor InvalidColorPickerItem = new(
            CodeFirstDiagnosticIds.InvalidColorPickerItem,
        "Invalid color picker color",
        "Color picker color '{0}' {1}",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF132"));

    public static readonly DiagnosticDescriptor BuiltInDataTypeName = new(
            CodeFirstDiagnosticIds.BuiltInDataTypeName,
        "Data Type name is used by a built-in Umbraco Data Type",
        "The Data Type name '{0}' is used by a built-in Umbraco Data Type. Synchronization creates a second Data Type, which Umbraco names '{0} (1)'. Choose another name.",
        "CodeFirst",
            DiagnosticSeverity.Info,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF134"));

    public static readonly DiagnosticDescriptor InvalidConfigurationJson = new(
            CodeFirstDiagnosticIds.InvalidConfigurationJson,
        "Invalid Data Type configuration JSON",
        "{0} {1}; synchronization reads Data Type configuration as a JSON object",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF141"));

    public static readonly DiagnosticDescriptor UnknownDataTypeAlias = new(
            CodeFirstDiagnosticIds.UnknownDataTypeAlias,
        "Unknown Data Type alias",
        "Property '{0}' uses Data Type alias '{1}', but no UCFDataType in this project has that alias; use a code-first Data Type's generated Alias constant, or DataTypeKey for a Data Type created in the backoffice",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF142"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor InvalidBlockElementType = new(
            CodeFirstDiagnosticIds.InvalidBlockElementType,
        "Invalid block element type",
        "'{0}' {1}; blocks, block settings, area permissions and element picker filters can only reference code-first Element Types declared in this project",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF143"));

    public static readonly DiagnosticDescriptor UnknownBlockElementAlias = new(
            CodeFirstDiagnosticIds.UnknownBlockElementAlias,
        "Unknown block element alias",
        "No UCFElementType in this project has the alias '{0}'; blocks, block settings, area permissions and element picker filters can only reference code-first Element Types declared in this project",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF144"),
            customTags: ["CompilationEnd"]);

    public static readonly DiagnosticDescriptor InvalidAliasSelector = new(
            CodeFirstDiagnosticIds.InvalidAliasSelector,
        "Invalid property alias selector",
        "The alias selector '{0}' {1}; Alias accepts only a direct property of the lambda parameter that is marked with UCFProperty or generated from a composition, and throws otherwise",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF145"));

    public static readonly DiagnosticDescriptor InvalidCollectionConfigurationValue = new(
            CodeFirstDiagnosticIds.InvalidCollectionConfigurationValue,
        "Invalid collection configuration value",
        "Collection configuration '{0}' {1}; the collection fails when the application starts",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF150"));

    public static readonly DiagnosticDescriptor InvalidBlockConfiguration = new(
            CodeFirstDiagnosticIds.InvalidBlockConfiguration,
        "Invalid block editor configuration",
        "Block editor configuration '{0}' {1}; the Data Type fails when the application starts",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF151"));

    public static readonly DiagnosticDescriptor InvalidValidationExpression = new(
            CodeFirstDiagnosticIds.InvalidValidationExpression,
        "Invalid validation expression",
        "The validation expression '{0}' on '{1}' is not a valid regular expression ({2}); saving content with this property fails",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF152"));

    public static readonly DiagnosticDescriptor DuplicatePropertySortOrder = new(
            CodeFirstDiagnosticIds.DuplicatePropertySortOrder,
        "Duplicate property sort order",
        "Properties '{0}' and '{1}' in {2} have the same SortOrder {3}",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF153"));

    public static readonly DiagnosticDescriptor PropertySortOrderMismatch = new(
            CodeFirstDiagnosticIds.PropertySortOrderMismatch,
        "Property not declared in sort order",
        "Property '{0}' has SortOrder {1} but is declared after '{2}' with SortOrder {3}",
        "CodeFirst",
            DiagnosticSeverity.Info,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF154"));

    public static readonly DiagnosticDescriptor WritableMemberConflict = new(
            CodeFirstDiagnosticIds.WritableMemberConflict,
        "Member conflicts with the generated writable model",
        "'{0}' declares a member named 'Writable', so no writable model is generated for it",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF155"));

    public static readonly DiagnosticDescriptor InvalidKey = new(
            CodeFirstDiagnosticIds.InvalidKey,
        "Invalid key",
        "Key '{0}' on '{1}' is not a GUID; use a non-empty GUID such as 'd7b0c2f4-6a8e-4c1b-9f3e-2a5d8c6b1e04'",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF156"));

    public static readonly DiagnosticDescriptor DuplicateKey = new(
            CodeFirstDiagnosticIds.DuplicateKey,
        "Duplicate key",
        "Key '{0}' on '{1}' is also used by {2}; every type and Data Type needs its own key",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF157"),
            customTags: ["CompilationEnd"]);
}
