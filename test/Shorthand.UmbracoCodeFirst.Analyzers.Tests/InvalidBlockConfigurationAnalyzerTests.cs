using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.InvalidBlockConfigurationAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class InvalidBlockConfigurationAnalyzerTests {
    // The configuration base classes live in a referenced assembly, as Shorthand.UmbracoCodeFirst.Core does.
    private const string _coreStubs = """
        using System;
        using System.Collections.Generic;
        using System.Text.Json;
        using System.Text.Json.Serialization;

        namespace Shorthand.UmbracoCodeFirst.Metadata
        {
            [AttributeUsage(AttributeTargets.Property)]
            public sealed class CodeFirstConfigurationKeyAttribute(string path) : Attribute;

            public abstract class CodeFirstEditorConfigurationDefinition;

            public abstract class CodeFirstBlockEditorConfigurationDefinition : CodeFirstEditorConfigurationDefinition
            {
                [JsonIgnore] public IReadOnlyList<CodeFirstBlockType> BlockTypes { get; set; }
                [JsonIgnore] public IReadOnlyList<CodeFirstBlockGroup> Groups { get; set; }
                [JsonIgnore] public CodeFirstBlockValidationRange ValidationRange { get; set; }
                [JsonIgnore] public List<List<List<string>>> ToolbarRows { get; set; }
                [JsonIgnore] public List<List<string>> StatusbarGroups { get; set; }
                [JsonIgnore] public object EditorDimensions { get; set; }
                [JsonIgnore] public IReadOnlyList<string> StylesheetPaths { get; set; }
            }

            public abstract class CodeFirstRichTextEditorConfigurationDefinition : CodeFirstBlockEditorConfigurationDefinition
            {
                protected CodeFirstRichTextEditorConfigurationDefinition() { ToolbarRows = [[["bold"]]]; }
            }

            public sealed class CodeFirstBlockValidationRange { public int? Min { get; set; } public int? Max { get; set; } }

            public sealed class CodeFirstBlockType(string contentAlias)
            {
                public string GroupAlias { get; set; }
                public IReadOnlyList<CodeFirstBlockArea> Areas { get; set; }
            }

            public sealed class CodeFirstBlockArea(string alias)
            {
                public int? ColumnSpan { get; set; }
                public IReadOnlyList<CodeFirstBlockAreaPermission> SpecifiedAllowance { get; set; }
            }

            public sealed class CodeFirstBlockAreaPermission { public string GroupAlias { get; set; } }

            public sealed class CodeFirstBlockGroup(string alias, string name) { public Guid? Key { get; set; } }
        }

        namespace Shorthand.UmbracoCodeFirst.PropertyEditors
        {
            using Shorthand.UmbracoCodeFirst.Metadata;

            public static class UmbracoEditors
            {
                public static class BlockGrid
                {
                    public class Configuration : CodeFirstBlockEditorConfigurationDefinition
                    {
                        public JsonElement? Blocks { get; set; }
                        public JsonElement? BlockGroups { get; set; }
                        [CodeFirstConfigurationKey("validationLimit.max")] public int? MaxItems { get; set; }
                        [CodeFirstConfigurationKey("validationLimit.min")] public int? MinItems { get; set; }
                        public JsonElement? ValidationLimit { get; set; }
                        public int? GridColumns { get; set; }
                    }
                }

                public static class RichTextEditor
                {
                    public class Configuration : CodeFirstRichTextEditorConfigurationDefinition
                    {
                        public JsonElement? Toolbar { get; set; }
                        [JsonPropertyName("stylesheets")] public string[] StyleSheetList { get; set; }
                    }
                }
            }
        }
        """;

    [Theory]
    [InlineData("ValidationRange = new() { Max = 3 }; {|#0:MaxItems = 5|};", "sets both ValidationRange and MaxItems, which are both written to 'validationLimit'; use one of them")]
    [InlineData("Blocks = JsonDocument.Parse(\"[]\").RootElement; {|#0:BlockTypes = [new(\"hero\")]|};", "sets both BlockTypes and Blocks, which are both written to 'blocks'; use one of them")]
    [InlineData("Groups = [new(\"layout\", \"Layout\")]; BlockGroups = null; {|#0:BlockGroups = JsonDocument.Parse(\"[]\").RootElement|};", "sets both Groups and BlockGroups, which are both written to 'blockGroups'; use one of them")]
    public async Task BlockGridConfiguration_TypedAndRawSetting_ReportsDiagnosticAsync(string body, string problem) {
        // Arrange
        var source = BlockGrid(body);

        // Act & Assert
        await VerifyAsync(source, Expected(problem));
    }

    [Theory]
    [InlineData("Groups = [new(\"layout\", \"Layout\"), {|#0:new(\"layout\", \"Other\")|}];", "has more than one block group with the alias 'layout'")]
    [InlineData("Groups = [{|#0:new(\" \", \"Blank\")|}];", "has a block group with an empty alias")]
    [InlineData("Groups = [new(\"layout\", \"Layout\")]; BlockTypes = [new(\"hero\") { GroupAlias = {|#0:\"layuot\"|} }];", "refers to the block group 'layuot', which is not one of its Groups")]
    [InlineData("BlockTypes = [new(\"hero\") { GroupAlias = {|#0:\"layout\"|} }];", "refers to the block group 'layout', but declares no Groups")]
    [InlineData("Groups = [new(\"layout\", \"Layout\")]; BlockTypes = [new(\"hero\") { Areas = [new(\"main\") { SpecifiedAllowance = [new() { GroupAlias = {|#0:\"other\"|} }] }] }];", "refers to the block group 'other', which is not one of its Groups")]
    [InlineData("BlockTypes = [new(\"hero\") { Areas = [new(\"main\"), {|#0:new(\"main\") { ColumnSpan = 6 }|}] }];", "has more than one area with the alias 'main' in the same block")]
    public async Task BlockGridConfiguration_InvalidGroupsOrAreas_ReportsDiagnosticAsync(string body, string problem) {
        // Arrange
        var source = BlockGrid(body);

        // Act & Assert
        await VerifyAsync(source, Expected(problem));
    }

    [Theory]
    [InlineData("ValidationRange = new() { Max = 3 }; GridColumns = 12;")]
    [InlineData("MaxItems = 5; MinItems = 1;")]
    [InlineData("ValidationRange = new() { Max = 3 }; MaxItems = null;")]
    [InlineData("Groups = [new(\"layout\", \"Layout\"), new(\"other\", \"Other\")]; BlockTypes = [new(\"hero\") { GroupAlias = \"layout\", Areas = [new(\"main\"), new(\"aside\")] }];")]
    [InlineData("Groups = [new(GroupAliases.Layout, \"Layout\")]; BlockTypes = [new(\"hero\") { GroupAlias = GroupAliases.Layout }];")]
    [InlineData("Groups = CreateGroups(); BlockTypes = [new(\"hero\") { GroupAlias = \"layout\" }];")]
    [InlineData("Blocks = Load(); BlockTypes = [new(\"hero\")];")]
    public async Task BlockGridConfiguration_ValidOrUnresolvedValues_DoesNotReportDiagnosticAsync(string body) {
        // Arrange
        var source = BlockGrid(body) + """

            public static class GroupAliases { public const string Layout = "layout"; }
            """;

        // Act & Assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task RichTextConfiguration_RawToolbarWithDefaultToolbarRows_ReportsDiagnosticAsync() {
        // Arrange
        const string source = """
            using System.Text.Json;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;

            public sealed class BodyText : UmbracoEditors.RichTextEditor.Configuration
            {
                public BodyText()
                {
                    {|#0:Toolbar = JsonDocument.Parse("[]").RootElement|};
                }
            }
            """;

        // Act & Assert
        await VerifyAsync(source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidBlockConfiguration).WithLocation(0).WithArguments(
                "BodyText",
                "sets Toolbar, but the base class already sets ToolbarRows and both are written to 'toolbar'; set ToolbarRows = null before using Toolbar"));
    }

    [Theory]
    [InlineData("ToolbarRows = null; Toolbar = JsonDocument.Parse(\"[]\").RootElement;", null)]
    [InlineData("StylesheetPaths = [\"/css/rte.css\"]; {|#0:StyleSheetList = [\"/css/other.css\"]|};", "sets both StylesheetPaths and StyleSheetList, which are both written to 'stylesheets'; use one of them")]
    public async Task RichTextConfiguration_Settings_ReportsExpectedDiagnosticsAsync(string body, string? problem) {
        // Arrange
        var source = $$"""
            using System.Text.Json;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;

            public sealed class BodyText : UmbracoEditors.RichTextEditor.Configuration
            {
                public BodyText()
                {
                    {{body}}
                }
            }
            """;

        // Act & Assert
        await VerifyAsync(source, problem is null
            ? []
            : [VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidBlockConfiguration).WithLocation(0).WithArguments("BodyText", problem)]);
    }

    private static string BlockGrid(string body) => $$"""
        using System.Collections.Generic;
        using System.Text.Json;
        using Shorthand.UmbracoCodeFirst.Metadata;
        using Shorthand.UmbracoCodeFirst.PropertyEditors;

        public sealed class LayoutBlocks : UmbracoEditors.BlockGrid.Configuration
        {
            public LayoutBlocks()
            {
                {{body}}
            }

            private static IReadOnlyList<CodeFirstBlockGroup> CreateGroups() => [];

            private static JsonElement? Load() => null;
        }
        """;

    private static DiagnosticResult Expected(string problem) =>
        VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidBlockConfiguration)
            .WithLocation(0)
            .WithArguments("LayoutBlocks", problem);

    private static async Task VerifyAsync(string source, params DiagnosticResult[] expected) {
        var test = new VerifyCS.Test { TestCode = source };
        test.TestState.AdditionalProjects["Core"].Sources.Add(_coreStubs);
        test.TestState.AdditionalProjectReferences.Add("Core");
        test.ExpectedDiagnostics.AddRange(expected);
        await test.RunAsync(TestContext.Current.CancellationToken);
    }
}
