using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public abstract class AnalyzerTestBase {
    protected const string AttributeDefinitions = """
        namespace Shorthand.UmbracoCodeFirst.Attributes
        {
            public sealed class UCFDocumentAttribute : global::System.Attribute {
                public UCFDocumentAttribute(string name) { }
                public string? Alias { get; set; }
                public string? Key { get; set; }
                public string? DefaultTemplateAlias { get; set; }
                public string[] AllowedTemplateAliases { get; set; } = [];
            }
            public sealed class UCFMediaAttribute : global::System.Attribute {
                public UCFMediaAttribute(string name) { }
                public string? Alias { get; set; }
                public string? Key { get; set; }
            }
            public sealed class UCFMemberAttribute : global::System.Attribute {
                public UCFMemberAttribute(string name) { }
                public string? Alias { get; set; }
                public string? Key { get; set; }
            }
            public sealed class UCFElementTypeAttribute : global::System.Attribute {
                public UCFElementTypeAttribute(string name) { }
                public string? Alias { get; set; }
                public string? Key { get; set; }
            }
            public sealed class UCFDataTypeAttribute : global::System.Attribute {
                public UCFDataTypeAttribute(string name, string editorAlias) { }
                public UCFDataTypeAttribute(string name, string editorAlias, string editorUiAlias) { }
                public UCFDataTypeAttribute(string name, global::System.Type editor) { }
                public UCFDataTypeAttribute(string name, global::System.Type editor, global::System.Type? configurationType) { }
                public string? Alias { get; set; }
                public string? Key { get; set; }
                public string? ConfigurationJson { get; set; }
                public global::System.Type? ConfigurationType { get; set; }
            }
            public class UCFPropertyAttribute : global::System.Attribute {
                public UCFPropertyAttribute(string name) { }
                public UCFPropertyAttribute(string name, string dataTypeAlias) { }
                public string? Alias { get; set; }
                public string? DataTypeKey { get; set; }
                public bool Mandatory { get; set; }
                public string? MandatoryMessage { get; set; }
                public int SortOrder { get; set; }
            }
            public sealed class UCFMemberPropertyAttribute : UCFPropertyAttribute {
                public UCFMemberPropertyAttribute(string name) : base(name) { }
                public UCFMemberPropertyAttribute(string name, string dataTypeAlias) : base(name, dataTypeAlias) { }
                public bool IsSensitive { get; set; }
                public bool MemberCanEdit { get; set; }
                public bool MemberCanView { get; set; }
            }
            [global::System.AttributeUsage(global::System.AttributeTargets.Class)]
            public sealed class UCFCollectionAttribute(global::System.Type collectionConfiguration) : global::System.Attribute;
            [global::System.AttributeUsage(global::System.AttributeTargets.Class)]
            public sealed class UCFHistoryCleanupAttribute : global::System.Attribute {
                public bool PreventCleanup { get; set; }
                public int KeepAllVersionsNewerThanDays { get; set; }
                public int KeepLatestVersionPerDayForDays { get; set; }
            }
            [global::System.AttributeUsage(global::System.AttributeTargets.Class, AllowMultiple = true)]
            public sealed class UCFCompositeAttribute(global::System.Type contentType) : global::System.Attribute;
            public class UCFGroupAttribute : global::System.Attribute {
                public UCFGroupAttribute(string name) { }
                public UCFGroupAttribute(string name, int sortOrder) { }
                public string? Alias { get; set; }
                public int SortOrder { get; set; }
            }
            public class UCFTabAttribute : global::System.Attribute {
                public UCFTabAttribute(string name) { }
                public UCFTabAttribute(string name, int sortOrder) { }
                public string? Alias { get; set; }
                public int SortOrder { get; set; }
            }
            public class UCFValidationAttribute(string expression, string message = null!) : global::System.Attribute;
        }
        namespace Shorthand.UmbracoCodeFirst.Metadata
        {
            public abstract class CodeFirstCollectionConfiguration;
            public sealed record CodeFirstColorPickerItem(string Value, string? Label = null);
        }
        """;

    protected const string EditorMetadata = """
        {
          "editors": [
            {
              "id": "textBox",
              "name": "Textbox",
              "description": "A single-line text editor.",
              "alias": "Umbraco.TextBox",
              "uiAlias": "Umb.PropertyEditorUi.TextBox",
              "returnType": "string",
              "documentationUrl": "https://docs.umbraco.com/example"
            }
          ]
        }
        """;

    protected static ImmutableArray<DiagnosticAnalyzer> AllAnalyzers =>
    [
        new InvalidAliasAnalyzer(),
        new DuplicateAliasAnalyzer(),
        new RepeatedLayoutAnalyzer(),
        new RepeatedValidationAnalyzer(),
        new UnsupportedPropertyTypeAnalyzer(),
        new PropertyOutsideDocumentTypeAnalyzer(),
        new InvalidCompositionTargetAnalyzer(),
        new InvalidCompositionGraphAnalyzer(),
        new EditorAliasAnalyzer(),
        new IncompatibleEditorTypeAnalyzer(),
        new IncompatibleCompositionTypeAnalyzer(),
        new InvalidCollectionConfigurationTypeAnalyzer(),
        new DefaultTemplateNotAllowedAnalyzer(),
        new MemberPropertyOutsideMemberTypeAnalyzer(),
        new MandatoryMessageWithoutMandatoryAnalyzer(),
        new InvalidHistoryCleanupAnalyzer(),
        new InvalidColorPickerItemAnalyzer(),
        new BuiltInDataTypeNameAnalyzer(),
        new InvalidConfigurationJsonAnalyzer(),
        new UnknownDataTypeAliasAnalyzer(),
        new InvalidBlockElementReferenceAnalyzer(),
        new InvalidAliasSelectorAnalyzer(),
        new InvalidCollectionConfigurationValueAnalyzer(),
        new InvalidBlockConfigurationAnalyzer(),
        new InvalidValidationExpressionAnalyzer(),
        new PropertySortOrderAnalyzer(),
        new DeclaredKeyAnalyzer(),
    ];

    protected static string Source(string source) {
        return Normalize(source) + AttributeDefinitions;
    }

    protected static string SourceWithAppended(string source, string appended) {
        return Source(source) + Normalize(appended);
    }

    private static string Normalize(string source) {
        var lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var indentation = lines
            .Where(static line => !string.IsNullOrWhiteSpace(line))
            .Select(static line => line.Length - line.TrimStart().Length)
            .DefaultIfEmpty(0)
            .Min();

        return string.Join(
            '\n',
            lines.Select(line => line.Length >= indentation ? line[indentation..] : string.Empty));
    }
}
