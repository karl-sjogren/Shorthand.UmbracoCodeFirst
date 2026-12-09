using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.InvalidBlockElementReferenceAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class InvalidBlockElementReferenceAnalyzerTests : AnalyzerTestBase {
    private const string _blockStubs = """
        namespace Shorthand.UmbracoCodeFirst.Metadata
        {
            public sealed record CodeFirstElementReference {
                public CodeFirstElementReference(string alias) { }
                public CodeFirstElementReference(global::System.Type modelType) { }
            }
            public sealed class CodeFirstBlockType {
                public CodeFirstBlockType(string contentAlias) { }
                public CodeFirstBlockType(global::System.Type contentType) { }
                public CodeFirstElementReference? Settings { get; set; }
            }
        }
        """;

    [Fact]
    public async Task CodeFirstBlockType_TypeThatIsNotAnElementType_ReportsDiagnosticAsync() {
        // Arrange
        var source = SourceWithAppended("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                using Shorthand.UmbracoCodeFirst.Metadata;
                [UCFDocument("Home")]
                public partial class HomePage;
                [UCFElementType("Hero")]
                public partial class Hero;
                public static class Blocks {
                    public static readonly CodeFirstBlockType[] All = [
                        new CodeFirstBlockType({|#0:typeof(HomePage)|}),
                        new CodeFirstBlockType(typeof(Hero)) { Settings = new({|#1:typeof(string)|}) },
                    ];
                }
                """, _blockStubs);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidBlockElementType).WithLocation(0)
                .WithArguments("HomePage", "is not a code-first Element Type (it has no UCFElementType attribute)"),
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidBlockElementType).WithLocation(1)
                .WithArguments("string", "is not a code-first Element Type (it has no UCFElementType attribute)"));
    }

    [Fact]
    public async Task CodeFirstElementReference_UnknownAlias_ReportsDiagnosticAsync() {
        // Arrange
        var source = SourceWithAppended("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                using Shorthand.UmbracoCodeFirst.Metadata;
                [UCFElementType("Hero")]
                public partial class Hero;
                [UCFElementType("Hero settings", Alias = "heroOptions")]
                public partial class HeroSettings;
                public static class Blocks {
                    public const string Typo = "heroo";
                    public static readonly CodeFirstBlockType[] All = [
                        new CodeFirstBlockType({|#0:Typo|}) { Settings = new CodeFirstElementReference({|#1:"heroSettings"|}) },
                        new CodeFirstBlockType("hero") { Settings = new CodeFirstElementReference("heroOptions") },
                    ];
                }
                """, _blockStubs);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.UnknownBlockElementAlias).WithLocation(0).WithArguments("heroo"),
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.UnknownBlockElementAlias).WithLocation(1).WithArguments("heroSettings"));
    }

    [Fact]
    public async Task CodeFirstBlockType_ElementTypesAndNonConstantAlias_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = SourceWithAppended("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                using Shorthand.UmbracoCodeFirst.Metadata;
                [UCFElementType("Hero")]
                public partial class Hero;
                public static class Blocks {
                    public static string Dynamic() => "anything";
                    public static readonly CodeFirstBlockType[] All = [
                        new CodeFirstBlockType(typeof(Hero)) { Settings = new(typeof(Hero)) },
                        new CodeFirstBlockType(Dynamic()),
                    ];
                }
                """, _blockStubs);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    private const string _pickerStubs = """
        namespace Shorthand.UmbracoCodeFirst.PropertyEditors
        {
            public static class UmbracoEditors
            {
                public static class ElementPicker
                {
                    public class Configuration
                    {
                        public global::System.Collections.Generic.ICollection<string>? Filter { get; set; }
                    }
                }
            }
        }
        """;

    [Fact]
    public async Task ElementPickerFilter_UnknownAliases_ReportsDiagnosticAsync() {
        // Arrange
        var source = SourceWithAppended("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                using Shorthand.UmbracoCodeFirst.PropertyEditors;
                [UCFElementType("Hero")]
                public partial class Hero;
                public sealed class HeroPicker : UmbracoEditors.ElementPicker.Configuration {
                    public HeroPicker() {
                        Filter = ["hero", {|#0:"heroo"|}, "9f2c7d0e-58b1-4f43-9a4e-2f6d1c0b7a11", " ", {|#1:" Hero "|}];
                    }
                }
                public static class Pickers {
                    public static readonly UmbracoEditors.ElementPicker.Configuration Inline = new() { Filter = new[] { {|#2:"banner"|} } };
                }
                """, _pickerStubs);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.UnknownBlockElementAlias).WithLocation(0).WithArguments("heroo"),
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.UnknownBlockElementAlias).WithLocation(1).WithArguments("Hero"),
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.UnknownBlockElementAlias).WithLocation(2).WithArguments("banner"));
    }

    [Fact]
    public async Task FilterOnOtherConfiguration_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = SourceWithAppended("""
                public sealed class OtherConfiguration {
                    public System.Collections.Generic.ICollection<string>? Filter { get; set; }
                    public OtherConfiguration() {
                        Filter = ["anything"];
                    }
                }
                """, _pickerStubs);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }
}
