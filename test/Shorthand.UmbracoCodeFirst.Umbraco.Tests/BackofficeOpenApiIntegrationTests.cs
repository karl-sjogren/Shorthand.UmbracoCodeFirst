using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class BackofficeOpenApiIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public BackofficeOpenApiIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task GetOpenApiDocumentAsync_BackofficeDocument_ContainsCodeFirstEndpoints_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        var provider = _fixture.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>(
            Backoffice.Constants.ApiName);

        // Act
        var document = await provider.GetOpenApiDocumentAsync(TestContext.Current.CancellationToken);
        var management = await _fixture.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("management")
            .GetOpenApiDocumentAsync(TestContext.Current.CancellationToken);
        management.Paths.Count.ShouldBeGreaterThan(0, "control: Umbraco's own management document");

        // Assert
        document.Paths.Keys.ShouldBe(
            [
                "/umbraco/management/api/v1/shorthandumbracocodefirstbackoffice/cleanup",
                "/umbraco/management/api/v1/shorthandumbracocodefirstbackoffice/cleanup-preview",
                "/umbraco/management/api/v1/shorthandumbracocodefirstbackoffice/generated-source/{id}",
                "/umbraco/management/api/v1/shorthandumbracocodefirstbackoffice/ping",
                "/umbraco/management/api/v1/shorthandumbracocodefirstbackoffice/reconciliation-preview",
                "/umbraco/management/api/v1/shorthandumbracocodefirstbackoffice/status",
            ],
            ignoreOrder: true);
    }
}
