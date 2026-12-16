namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class AnalyzerInfrastructureTests : AnalyzerTestBase {
    [Fact]
    public void AnalyzerDescriptors_HaveDocumentationLinks_ReturnDocumentationSiteUris() {
        // Arrange
        const string documentationBaseUrl =
            "https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/docs/analyzers";

        // Act
        var descriptors = AllAnalyzers
            .SelectMany(static analyzer => analyzer.SupportedDiagnostics)
            .ToDictionary(
                descriptor => descriptor.Id,
                descriptor => descriptor.HelpLinkUri);

        // Assert
        descriptors.ShouldBe(new Dictionary<string, string> {
            ["UCF100"] = $"{documentationBaseUrl}/ucf100",
            ["UCF101"] = $"{documentationBaseUrl}/ucf101",
            ["UCF102"] = $"{documentationBaseUrl}/ucf102",
            ["UCF103"] = $"{documentationBaseUrl}/ucf103",
            ["UCF104"] = $"{documentationBaseUrl}/ucf104",
            ["UCF105"] = $"{documentationBaseUrl}/ucf105",
            ["UCF106"] = $"{documentationBaseUrl}/ucf106",
            ["UCF107"] = $"{documentationBaseUrl}/ucf107",
            ["UCF108"] = $"{documentationBaseUrl}/ucf108",
            ["UCF109"] = $"{documentationBaseUrl}/ucf109",
            ["UCF110"] = $"{documentationBaseUrl}/ucf110",
            ["UCF115"] = $"{documentationBaseUrl}/ucf115",
            ["UCF119"] = $"{documentationBaseUrl}/ucf119",
            ["UCF129"] = $"{documentationBaseUrl}/ucf129",
            ["UCF130"] = $"{documentationBaseUrl}/ucf130",
            ["UCF131"] = $"{documentationBaseUrl}/ucf131",
            ["UCF132"] = $"{documentationBaseUrl}/ucf132",
            ["UCF134"] = $"{documentationBaseUrl}/ucf134",
            ["UCF141"] = $"{documentationBaseUrl}/ucf141",
            ["UCF142"] = $"{documentationBaseUrl}/ucf142",
            ["UCF143"] = $"{documentationBaseUrl}/ucf143",
            ["UCF144"] = $"{documentationBaseUrl}/ucf144",
            ["UCF145"] = $"{documentationBaseUrl}/ucf145",
            ["UCF150"] = $"{documentationBaseUrl}/ucf150",
            ["UCF151"] = $"{documentationBaseUrl}/ucf151",
            ["UCF152"] = $"{documentationBaseUrl}/ucf152",
            ["UCF153"] = $"{documentationBaseUrl}/ucf153",
            ["UCF154"] = $"{documentationBaseUrl}/ucf154",
            ["UCF156"] = $"{documentationBaseUrl}/ucf156",
            ["UCF157"] = $"{documentationBaseUrl}/ucf157",
        });
    }

    [Fact]
    public void AnalyzerAssembly_LoadProjectAssembly_LoadsSuccessfully() {
        // Arrange
        var assembly = typeof(AnalyzerInfrastructureTests).Assembly;

        // Act
        var name = assembly.GetName().Name;

        // Assert
        name.ShouldBe("Shorthand.UmbracoCodeFirst.Analyzers.Tests");
    }
}
