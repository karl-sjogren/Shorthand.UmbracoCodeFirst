using Shorthand.UmbracoCodeFirst.Backoffice.Models;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Tests;

public class CodeFirstStatusMappingTests {
    [Fact]
    public void Map_PropertyWithDataTypeKey_ExposesReference() {
        // Arrange
        const string key = "ad9f0cf2-bda2-45d5-9ea1-a63cfc873fd3";
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null,
                [new("image", "Image", "", DataTypeKey: key)]),
        ]);

        // Act
        var result = CodeFirstStatusMapping.Map(registry, new SynchronizationReportStore());

        // Assert
        var property = result.Definitions.Single().Properties.Single();
        property.DataTypeAlias.ShouldBeEmpty();
        property.DataTypeKey.ShouldBe(key);
    }

    [Fact]
    public void Map_TemplateAndDocumentWithSameAlias_ReportsSeparateOutcomes() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Template, "page", "Page template", null, []),
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null, []),
        ]);
        var reports = new SynchronizationReportStore();
        reports.Set(new SynchronizationReport(DateTimeOffset.UtcNow, [
            new(CodeFirstDefinitionKind.Template, "page", "Page template", SynchronizationStatus.Skipped, "Not owned."),
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", SynchronizationStatus.Created),
        ]));

        // Act
        var result = CodeFirstStatusMapping.Map(registry, reports);

        // Assert
        result.TemplateCount.ShouldBe(1);
        result.Definitions.Count.ShouldBe(2);
        result.Templates.Single().Status.ShouldBe("Skipped");
        result.Templates.Single().Message.ShouldBe("Not owned.");
        result.DocumentTypes.Single().Status.ShouldBe("Created");
    }

    [Fact]
    public void Map_Languages_ReportsSettingsOutcomesAndUrls() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Language, "sv-SE", "Svenska", null, [],
                Language: new CodeFirstLanguageSettings(IsMandatory: true, FallbackIsoCode: "en-US")),
            new(CodeFirstDefinitionKind.Language, "en-US", "en-US", null, [],
                Language: new CodeFirstLanguageSettings(IsDefault: true)),
        ]);
        var reports = new SynchronizationReportStore();
        reports.Set(new SynchronizationReport(DateTimeOffset.UtcNow, [
            new(CodeFirstDefinitionKind.Language, "en-US", "en-US", SynchronizationStatus.Unchanged),
            new(CodeFirstDefinitionKind.Language, "sv-SE", "Svenska", SynchronizationStatus.Created),
        ]));
        var urls = new Dictionary<(CodeFirstDefinitionKind Kind, string Alias), string> {
            [(CodeFirstDefinitionKind.Language, "sv-SE")] = "/umbraco/section/settings/workspace/language/edit/sv-SE",
        };

        // Act
        var result = CodeFirstStatusMapping.Map(registry, reports, urls);

        // Assert
        result.LanguageCount.ShouldBe(2);
        result.Definitions.Count.ShouldBe(2);
        result.Languages.Select(language => language.Alias).ShouldBe(["en-US", "sv-SE"]);
        var swedish = result.Languages.Single(language => language.Alias == "sv-SE");
        swedish.Status.ShouldBe("Created");
        swedish.Language.ShouldBe(new CodeFirstLanguageStatus(false, true, "en-US"));
        swedish.BackofficeUrl.ShouldBe("/umbraco/section/settings/workspace/language/edit/sv-SE");
        var english = result.Languages.Single(language => language.Alias == "en-US");
        english.Language!.IsDefault.ShouldBeTrue();
        english.Name.ShouldBe("English (United States)");
        swedish.Name.ShouldBe("Svenska");
    }

    [Fact]
    public void Map_Webhooks_ReportsDeclaredSettingsAndStoreMessage() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Webhook, "search", "Search", null, [],
                Webhook: new CodeFirstWebhookSettings("Reindexes posts", ["Umbraco.ContentPublish"], ["blogPost"], Enabled: false)),
        ]);
        var reports = new SynchronizationReportStore();
        reports.Set(new SynchronizationReport(DateTimeOffset.UtcNow, [
            new(CodeFirstDefinitionKind.Webhook, "search", "Search", SynchronizationStatus.Created, "No URL is configured."),
        ]));

        // Act
        var result = CodeFirstStatusMapping.Map(registry, reports);

        // Assert
        result.WebhookCount.ShouldBe(1);
        result.Definitions.Count.ShouldBe(1);
        var webhook = result.Webhooks.ShouldHaveSingleItem();
        webhook.Kind.ShouldBe("Webhook");
        webhook.Description.ShouldBe("Reindexes posts");
        webhook.Status.ShouldBe("Created");
        webhook.Message.ShouldBe("No URL is configured.");
        webhook.Webhook.ShouldNotBeNull();
        webhook.Webhook.Events.ShouldBe(["Umbraco.ContentPublish"]);
        webhook.Webhook.ContentTypeAliases.ShouldBe(["blogPost"]);
        webhook.Webhook.Enabled.ShouldBeFalse();
    }

    [Fact]
    public void Map_PropertyVariations_ExposesVariations() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null,
                [new("heading", "Heading", "text", Variations: "Culture")],
                Settings: new CodeFirstTypeSettings(Variations: "Culture")),
        ]);

        // Act
        var result = CodeFirstStatusMapping.Map(registry, new SynchronizationReportStore());

        // Assert
        result.DocumentTypes.Single().Variations.ShouldBe("Culture");
        result.DocumentTypes.Single().Properties.Single().Variations.ShouldBe("Culture");
    }

    [Fact]
    public void Map_MandatoryMessage_ExposesMessage() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null,
                [new("heading", "Heading", "text", Mandatory: true, MandatoryMessage: "Enter a heading")]),
        ]);

        // Act
        var result = CodeFirstStatusMapping.Map(registry, new SynchronizationReportStore());

        // Assert
        result.DocumentTypes.Single().Properties.Single().MandatoryMessage.ShouldBe("Enter a heading");
    }

    [Fact]
    public void Map_HistoryCleanup_ExposesDeclaredSettingsOnly() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null, [],
                new CodeFirstTypeSettings(HistoryCleanup: new CodeFirstHistoryCleanupSettings(KeepAllVersionsNewerThanDays: 7))),
            new(CodeFirstDefinitionKind.DocumentType, "plain", "Plain", null, [], new CodeFirstTypeSettings()),
        ]);

        // Act
        var result = CodeFirstStatusMapping.Map(registry, new SynchronizationReportStore());

        // Assert
        result.DocumentTypes.Single(item => item.Alias == "page").HistoryCleanup
            .ShouldBe(new CodeFirstHistoryCleanupStatus(false, 7, null));
        result.DocumentTypes.Single(item => item.Alias == "plain").HistoryCleanup.ShouldBeNull();
    }

    [Fact]
    public void Map_MemberPropertySettings_ExposesSensitiveAndMemberAccess() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.MemberType, "profile", "Profile", null,
                [
                    new("dateOfBirth", "Date of birth", "date", IsSensitive: true),
                    new("nickname", "Nickname", "text", MemberCanEdit: true, MemberCanView: true),
                ]),
        ]);

        // Act
        var result = CodeFirstStatusMapping.Map(registry, new SynchronizationReportStore());

        // Assert
        var properties = result.MemberTypes.Single().Properties;
        properties.Single(property => property.Alias == "dateOfBirth").ShouldSatisfyAllConditions(
            property => property.IsSensitive.ShouldBeTrue(),
            property => property.MemberCanEdit.ShouldBeFalse(),
            property => property.MemberCanView.ShouldBeFalse());
        properties.Single(property => property.Alias == "nickname").ShouldSatisfyAllConditions(
            property => property.IsSensitive.ShouldBeFalse(),
            property => property.MemberCanEdit.ShouldBeTrue(),
            property => property.MemberCanView.ShouldBeTrue());
    }

    [Theory]
    [InlineData("SomePage.cshtml", "/")]
    [InlineData("Stuff/MoreStuff/SomePage2.cshtml", "Stuff/MoreStuff")]
    [InlineData("Stuff\\MoreStuff\\SomePage2.cshtml", "Stuff/MoreStuff")]
    [InlineData(null, "/")]
    public void Map_TemplateFolder_UsesRelativeViewDirectory(string? viewPath, string expectedFolder) {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Template, "page", "Page", null, [], TemplateViewPath: viewPath),
        ]);

        // Act
        var result = CodeFirstStatusMapping.Map(registry, new SynchronizationReportStore());

        // Assert
        result.Templates.Single().Folder.ShouldBe(expectedFolder);
    }

    [Fact]
    public void Map_Collection_ReportsSummaryAndFailure() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.MediaType, "assets", "Assets", null, [],
                new CodeFirstTypeSettings(Collection: new CodeFirstCollectionSettings("{}", true, false, 25))),
        ]);
        var reports = new SynchronizationReportStore();
        reports.Set(new SynchronizationReport(DateTimeOffset.UtcNow, [
            new(CodeFirstDefinitionKind.MediaType, "assets", "Assets", SynchronizationStatus.Failed, "Conflict"),
        ]));

        // Act
        var result = CodeFirstStatusMapping.Map(registry, reports);

        // Assert
        var item = result.MediaTypes.Single();
        item.Collection.ShouldNotBeNull().List.ShouldBeTrue();
        item.Collection.Grid.ShouldBeFalse();
        item.Collection.PageSize.ShouldBe(25);
        item.Status.ShouldBe("Failed");
        item.Message.ShouldBe("Conflict");
    }

    [Fact]
    public void Map_DefinitionsAndReportStatuses_OrdersDefinitionsAndUsesStatuses() {
        // Arrange
        var registry = new TestRegistry([
            new(
                CodeFirstDefinitionKind.DocumentType,
                "productPage",
                "Product Page",
                null,
                [new(
                    "price",
                    "Price",
                    "decimal",
                    "The product price.",
                    "pricing",
                    "Pricing",
                    TabAlias: "commerce",
                    TabName: "Commerce",
                    SortOrder: 2,
                    Mandatory: true,
                    ValidationExpression: "^[0-9]+$",
                    ValidationMessage: "Numbers only",
                    LabelOnTop: true)],
                FolderPath: "Commerce/Pages"),
            new(
                CodeFirstDefinitionKind.DocumentType,
                "seoComposite",
                "SEO Composite",
                null,
                [],
                new CodeFirstTypeSettings(IsElement: true),
                FolderPath: "Shared/Elements"),
            new(
                CodeFirstDefinitionKind.DataType,
                "decimal",
                "Decimal",
                "Umbraco.Decimal",
                [],
                EditorUiAlias: "Umb.PropertyEditorUi.Decimal"),
            new(
                CodeFirstDefinitionKind.MediaType,
                "imageAsset",
                "Image Asset",
                null,
                [new("caption", "Caption", "text")]),
            new(
                CodeFirstDefinitionKind.MemberType,
                "memberProfile",
                "Member Profile",
                null,
                [new("displayName", "Display name", "text", Mandatory: true)]),
        ]);
        var reports = new SynchronizationReportStore();
        reports.Set(new SynchronizationReport(
            DateTimeOffset.UtcNow,
            [
                new(
                    CodeFirstDefinitionKind.DocumentType,
                    "productPage",
                    "Product Page",
                    SynchronizationStatus.Created,
                    null),
                new(
                    CodeFirstDefinitionKind.DocumentType,
                    "seoComposite",
                    "SEO Composite",
                    SynchronizationStatus.Failed,
                    "Element synchronization failed."),
            ]));

        // Act
        var result = CodeFirstStatusMapping.Map(
            registry,
            reports,
            new Dictionary<(CodeFirstDefinitionKind Kind, string Alias), string> {
                [(CodeFirstDefinitionKind.DocumentType, "productPage")] =
                    "/umbraco/section/settings/workspace/document-type/edit/product-key",
            });

        // Assert
        result.DefinitionCount.ShouldBe(5);
        result.DataTypeCount.ShouldBe(1);
        result.DocumentTypeCount.ShouldBe(1);
        result.ElementTypeCount.ShouldBe(1);
        result.MediaTypeCount.ShouldBe(1);
        result.MemberTypeCount.ShouldBe(1);
        result.HasReport.ShouldBeTrue();
        result.SkippedCount.ShouldBe(3);
        result.Definitions.Select(item => item.Alias)
            .ShouldBe(["decimal", "productPage", "seoComposite", "imageAsset", "memberProfile"]);
        result.Definitions.Single(item => item.Alias == "productPage").ShouldSatisfyAllConditions(
            item => item.Status.ShouldBe(nameof(SynchronizationStatus.Created)),
            item => item.PropertyCount.ShouldBe(1),
            item => item.Groups.Single().Alias.ShouldBe("commerce/pricing"),
            item => item.BackofficeUrl.ShouldBe(
                "/umbraco/section/settings/workspace/document-type/edit/product-key"),
            item => item.Properties.Single().ShouldSatisfyAllConditions(
                property => property.Alias.ShouldBe("price"),
                property => property.Description.ShouldBe("The product price."),
                property => property.GroupAlias.ShouldBe("pricing"),
                property => property.TabAlias.ShouldBe("commerce"),
                property => property.Mandatory.ShouldBeTrue(),
                property => property.ValidationExpression.ShouldBe("^[0-9]+$"),
                property => property.ValidationMessage.ShouldBe("Numbers only"),
                property => property.LabelOnTop.ShouldBeTrue()));
        result.Definitions.Single(item => item.Alias == "decimal").Status
            .ShouldBe(nameof(SynchronizationStatus.Skipped));
        result.Definitions.Single(item => item.Alias == "decimal").Message
            .ShouldBe("No synchronization result is available for this definition.");
        result.DataTypes.Single().ShouldSatisfyAllConditions(
            item => item.Alias.ShouldBe("decimal"),
            item => item.Folder.ShouldBe("/"),
            item => item.EditorAlias.ShouldBe("Umbraco.Decimal"),
            item => item.EditorUiAlias.ShouldBe("Umb.PropertyEditorUi.Decimal"));
        result.DocumentTypes.Single().Alias.ShouldBe("productPage");
        result.DocumentTypes.Single().Folder.ShouldBe("Commerce/Pages");
        result.ElementTypes.Single().ShouldSatisfyAllConditions(
            item => item.Alias.ShouldBe("seoComposite"),
            item => item.IsElement.ShouldBeTrue(),
            item => item.Folder.ShouldBe("Shared/Elements"),
            item => item.Status.ShouldBe(nameof(SynchronizationStatus.Failed)),
            item => item.Message.ShouldBe("Element synchronization failed."));
        result.MediaTypes.Single().ShouldSatisfyAllConditions(
            item => item.Alias.ShouldBe("imageAsset"),
            item => item.PropertyCount.ShouldBe(1));
        result.MemberTypes.Single().ShouldSatisfyAllConditions(
            item => item.Alias.ShouldBe("memberProfile"),
            item => item.PropertyCount.ShouldBe(1),
            item => item.Properties.Single().Mandatory.ShouldBeTrue());
    }

    [Fact]
    public void Map_NoReport_ExplainsMissingResult() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DocumentType, "article", "Article", null, []),
        ]);

        // Act
        var result = CodeFirstStatusMapping.Map(registry, new SynchronizationReportStore());

        // Assert
        result.HasReport.ShouldBeFalse();
        result.SkippedCount.ShouldBe(0);
        result.Definitions.Single().Status.ShouldBe("Pending");
        result.Definitions.Single().Message.ShouldBe("No synchronization report is available yet.");
    }

    [Fact]
    public void Map_SkippedResult_PreservesStoreMessage() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DocumentType, "article", "Article", null, []),
        ]);
        var reports = new SynchronizationReportStore();
        reports.Set(new SynchronizationReport(DateTimeOffset.UtcNow, [
            new(CodeFirstDefinitionKind.DocumentType, "article", "Article", SynchronizationStatus.Skipped, "Managed externally."),
        ]));

        // Act
        var result = CodeFirstStatusMapping.Map(registry, reports);

        // Assert
        result.SkippedCount.ShouldBe(1);
        result.Definitions.Single().Message.ShouldBe("Managed externally.");
    }

    [Fact]
    public void Map_DuplicateAliases_MapsEachResultWithoutCrashing() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "First", "Umbraco.Plain.String", []),
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "Second", "Umbraco.Plain.String", []),
            new(CodeFirstDefinitionKind.DocumentType, "codeEditor", "Document", null, []),
        ]);
        var reports = new SynchronizationReportStore();
        reports.Set(new SynchronizationReport(DateTimeOffset.UtcNow, [
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "Second", SynchronizationStatus.Failed, "Second failed."),
            new(CodeFirstDefinitionKind.DocumentType, "codeEditor", "Document", SynchronizationStatus.Created),
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "First", SynchronizationStatus.Failed, "First failed."),
        ]));

        // Act
        var result = CodeFirstStatusMapping.Map(registry, reports);

        // Assert
        result.DataTypeCount.ShouldBe(2);
        result.FailedCount.ShouldBe(2);
        result.DataTypes.Single(item => item.Name == "First").Message.ShouldBe("First failed.");
        result.DataTypes.Single(item => item.Name == "Second").Message.ShouldBe("Second failed.");
        result.DocumentTypes.Single().Status.ShouldBe(nameof(SynchronizationStatus.Created));
    }

    [Fact]
    public void Map_DuplicateAliasesWithSameNameAndIncompleteReport_DoesNotReuseResult() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "Code Editor", "Umbraco.Plain.String", []),
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "Code Editor", "Umbraco.Plain.String", []),
        ]);
        var reports = new SynchronizationReportStore();
        reports.Set(new SynchronizationReport(DateTimeOffset.UtcNow, [
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "Code Editor", SynchronizationStatus.Failed, "Conflict."),
        ]));

        // Act
        var result = CodeFirstStatusMapping.Map(registry, reports);

        // Assert
        result.DataTypes.Select(item => item.Status).ShouldBe(["Failed", "Skipped"]);
        result.DataTypes[0].Message.ShouldBe("Conflict.");
        result.DataTypes[1].Message.ShouldBe("No synchronization result is available for this definition.");
    }

    [Fact]
    public void Map_OrchestrationError_ExposesErrorWithoutDefinitions() {
        // Arrange
        var reports = new SynchronizationReportStore();
        reports.Set(new SynchronizationReport(DateTimeOffset.UtcNow, []) { Error = "Coordination unavailable." });

        // Act
        var result = CodeFirstStatusMapping.Map(new TestRegistry([]), reports);

        // Assert
        result.HasReport.ShouldBeTrue();
        result.SynchronizationError.ShouldBe("Coordination unavailable.");
    }

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }
}
