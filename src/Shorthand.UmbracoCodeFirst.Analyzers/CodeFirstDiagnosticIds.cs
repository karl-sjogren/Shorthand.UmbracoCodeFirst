namespace Shorthand.UmbracoCodeFirst.Analyzers;

internal static class CodeFirstDiagnosticIds {
    public const string InvalidAlias = "UCF100";
    public const string DuplicateAlias = "UCF101";
    public const string DuplicateLayout = "UCF102";
    public const string DuplicateValidation = "UCF103";
    public const string UnsupportedPropertyType = "UCF104";
    public const string PropertyOutsideDocumentType = "UCF105";
    public const string InvalidCompositionTarget = "UCF106";
    public const string InvalidCompositionGraph = "UCF107";
    public const string UnknownEditorAlias = "UCF108";
    public const string IncompatibleEditorType = "UCF109";
    public const string IncompatibleCompositionType = "UCF110";
    public const string InvalidCollectionConfigurationType = "UCF115";
    public const string DefaultTemplateNotAllowed = "UCF119";
    public const string MemberPropertyOutsideMemberType = "UCF129";
    public const string MandatoryMessageWithoutMandatory = "UCF130";
    public const string InvalidHistoryCleanup = "UCF131";
    public const string InvalidColorPickerItem = "UCF132";
    public const string BuiltInDataTypeName = "UCF134";
    public const string InvalidConfigurationJson = "UCF141";
    public const string UnknownDataTypeAlias = "UCF142";
    public const string InvalidBlockElementType = "UCF143";
    public const string UnknownBlockElementAlias = "UCF144";
    public const string InvalidAliasSelector = "UCF145";
    public const string InvalidCollectionConfigurationValue = "UCF150";
    public const string InvalidBlockConfiguration = "UCF151";
    public const string InvalidValidationExpression = "UCF152";
    public const string DuplicatePropertySortOrder = "UCF153";
    public const string PropertySortOrderMismatch = "UCF154";
    public const string WritableMemberConflict = "UCF155";
    public const string InvalidKey = "UCF156";
    public const string DuplicateKey = "UCF157";

    // Reported by the source generator; listed here so code fixes can target them.
    public const string InvalidUntypedConfiguration = "UCF111";
    public const string InvalidCollection = "UCF114";
    public const string GeneratedAliasInAttribute = "UCF117";
    public const string PropertyVariesMoreThanType = "UCF127";
    public const string UnsupportedDeclarationClass = "UCF135";
}
