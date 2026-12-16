using System.Text.Json;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;

namespace Shorthand.UmbracoCodeFirst.Tests;

public class CodeFirstSynchronizerTests {
    [Fact]
    public async Task SynchronizeAsync_TemplateAndDocumentWithSameAlias_TemplateIsAppliedFirst_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null, []),
            new(CodeFirstDefinitionKind.Template, "page", "Page template", null, []),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.FailedCount.ShouldBe(0);
        report.Items.Select(item => item.Kind).ShouldBe([
            CodeFirstDefinitionKind.Template,
            CodeFirstDefinitionKind.DocumentType,
        ]);
        store.Calls.Count.ShouldBe(2);
    }

    [Fact]
    public async Task SynchronizeAsync_DuplicateTemplateAliases_FailsTemplatesButNotDocument_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Template, "page", "One", null, []),
            new(CodeFirstDefinitionKind.Template, "Page", "Two", null, []),
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null, []),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.FailedCount.ShouldBe(2);
        report.Items.Single(item => item.Kind == CodeFirstDefinitionKind.DocumentType).Status.ShouldNotBe(SynchronizationStatus.Failed);
        store.Calls.ShouldBe(["apply:page"]);
    }

    [Fact]
    public async Task SynchronizeAsync_Languages_AppliesFallbackTargetsFirstAndBeforeOtherKinds_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null, []),
            new(CodeFirstDefinitionKind.Template, "page", "Page template", null, []),
            new(CodeFirstDefinitionKind.Language, "da-DK", "Danish", null, [],
                Language: new CodeFirstLanguageSettings(FallbackIsoCode: "sv-SE")),
            new(CodeFirstDefinitionKind.Language, "sv-SE", "Swedish", null, [],
                Language: new CodeFirstLanguageSettings(FallbackIsoCode: "EN-us")),
            new(CodeFirstDefinitionKind.Language, "en-US", "English", null, [],
                Language: new CodeFirstLanguageSettings(IsDefault: true)),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.FailedCount.ShouldBe(0);
        report.Items.Select(item => $"{item.Kind}:{item.Alias}").ShouldBe([
            "Language:en-US",
            "Language:sv-SE",
            "Language:da-DK",
            "Template:page",
            "DocumentType:page",
        ]);
    }

    [Fact]
    public async Task SynchronizeAsync_LanguageFallbackCycle_AppliesEachLanguageOnce_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Language, "en-US", "English", null, [],
                Language: new CodeFirstLanguageSettings(FallbackIsoCode: "sv-SE")),
            new(CodeFirstDefinitionKind.Language, "sv-SE", "Swedish", null, [],
                Language: new CodeFirstLanguageSettings(FallbackIsoCode: "en-US")),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.Items.Count.ShouldBe(2);
        store.Calls.Count.ShouldBe(2);
    }

    [Fact]
    public async Task SynchronizeAsync_TemplateSortsBeforeItsLayout_AppliesLayoutFirst_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Template, "zebra", "Zebra", null, []),
            new(CodeFirstDefinitionKind.Template, "article", "Article", null, [], TemplateLayoutAlias: "Master"),
            new(CodeFirstDefinitionKind.Template, "master", "Master", null, [], TemplateLayoutAlias: "root"),
            new(CodeFirstDefinitionKind.Template, "root", "Root", null, []),
            new(CodeFirstDefinitionKind.Template, "blog", "Blog", null, [], TemplateLayoutAlias: "missing"),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.FailedCount.ShouldBe(0);
        report.Items.Select(item => item.Alias).ShouldBe(["root", "master", "article", "blog", "zebra"]);
    }

    [Fact]
    public async Task SynchronizeAsync_TemplateLayoutCycle_AppliesEachTemplateOnce_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Template, "first", "First", null, [], TemplateLayoutAlias: "second"),
            new(CodeFirstDefinitionKind.Template, "second", "Second", null, [], TemplateLayoutAlias: "first"),
            new(CodeFirstDefinitionKind.Template, "self", "Self", null, [], TemplateLayoutAlias: "self"),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.Items.Select(item => item.Alias).ShouldBe(["second", "first", "self"]);
        store.Calls.Count.ShouldBe(3);
    }

    [Fact]
    public async Task SynchronizeAsync_DuplicateLanguageIsoCodes_FailsLanguagesButNotOtherKinds_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Language, "sv-SE", "Swedish", null, []),
            new(CodeFirstDefinitionKind.Language, "SV-se", "Also Swedish", null, []),
            new(CodeFirstDefinitionKind.Template, "sv-SE", "Swedish template", null, []),
            new(CodeFirstDefinitionKind.DocumentType, "sv-SE", "Swedish page", null, []),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.FailedCount.ShouldBe(2);
        report.Items.Where(item => item.Kind == CodeFirstDefinitionKind.Language)
            .ShouldAllBe(item => item.Status == SynchronizationStatus.Failed
                && item.Message!.Contains("ISO code", StringComparison.Ordinal));
        store.Calls.Count.ShouldBe(2);
    }

    [Fact]
    public async Task SynchronizeAsync_Webhooks_AppliedAfterEveryOtherKind_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Webhook, "alpha", "Alpha", null, [],
                Webhook: new CodeFirstWebhookSettings(null, ["Umbraco.ContentPublish"], ["page"])),
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null, []),
            new(CodeFirstDefinitionKind.MediaType, "photo", "Photo", null, []),
            new(CodeFirstDefinitionKind.DataType, "text", "Text", "Umbraco.TextBox", []),
            new(CodeFirstDefinitionKind.Language, "en-US", "English", null, []),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.FailedCount.ShouldBe(0);
        report.Items.Select(item => $"{item.Kind}:{item.Alias}").ShouldBe([
            "Language:en-US",
            "DataType:text",
            "DocumentType:page",
            "MediaType:photo",
            "Webhook:alpha",
        ]);
    }

    [Fact]
    public async Task SynchronizeAsync_WebhookContentTypeFailed_FailsWebhookWithoutApplyingIt_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null, []),
            new(CodeFirstDefinitionKind.Webhook, "published", "Published", null, [],
                Webhook: new CodeFirstWebhookSettings(null, ["Umbraco.ContentPublish"], ["page"])),
            new(CodeFirstDefinitionKind.Webhook, "everything", "Everything", null, [],
                Webhook: new CodeFirstWebhookSettings(null, ["Umbraco.ContentPublish"], [])),
        ]);
        var store = new RecordingStore(failingAlias: "page");
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        var webhook = report.Items.Single(item => item.Alias == "published");
        webhook.Status.ShouldBe(SynchronizationStatus.Failed);
        webhook.Message.ShouldBe("Content type 'page' for webhook 'published' was not synchronized (Failed).");
        report.Items.Single(item => item.Alias == "everything").Status.ShouldBe(SynchronizationStatus.Created);
        store.AppliedAliases.ShouldBe(["page", "everything"]);
    }

    [Fact]
    public async Task SynchronizeAsync_DuplicateWebhookAliases_FailsWebhooksButNotOtherKinds_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Webhook, "search", "Search", null, [],
                Webhook: new CodeFirstWebhookSettings(null, ["Umbraco.ContentPublish"], [])),
            new(CodeFirstDefinitionKind.Webhook, "SEARCH", "Also search", null, [],
                Webhook: new CodeFirstWebhookSettings(null, ["Umbraco.ContentPublish"], [])),
            new(CodeFirstDefinitionKind.DocumentType, "search", "Search page", null, []),
        ]);
        var store = new RecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.FailedCount.ShouldBe(2);
        report.Items.Where(item => item.Kind == CodeFirstDefinitionKind.Webhook)
            .ShouldAllBe(item => item.Status == SynchronizationStatus.Failed
                && item.Message!.Contains("webhooks have alias", StringComparison.Ordinal));
        store.AppliedAliases.ShouldBe(["search"]);
    }

    [Fact]
    public async Task SynchronizeAsync_BlockDataType_PreparesThenResolvesElementDependency_Async() {
        // Arrange
        var editor = new CodeFirstEditorConfiguration("Umbraco.BlockList", "{}") {
            BlockTypes = [new CodeFirstBlockType("element")],
        };
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "blocks", "Blocks", "Umbraco.BlockList", [],
                EditorConfiguration: editor),
            new(CodeFirstDefinitionKind.DocumentType, "element", "Element", null,
                [new("nested", "Nested", "blocks")], Settings: new(IsElement: true)),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.Calls.ShouldBe(["prepare:blocks", "apply:element", "apply:blocks"]);
        report.FailedCount.ShouldBe(0);
        report.Items.Single(item => item.Alias == "blocks").Status.ShouldBe(SynchronizationStatus.Created);
    }

    [Fact]
    public async Task SynchronizeAsync_ElementPicker_PreparesBeforeItsReferencedElement_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "picker", "Picker", "Umbraco.ElementPicker", [],
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.ElementPicker",
                    """{"filter":["element","otherElement","a76b4594-6a30-45d7-ac42-4bcf878f0258"],"maxNumber":1}""")),
            new(CodeFirstDefinitionKind.DocumentType, "element", "Element", null,
                [new("nested", "Nested", "picker")], Settings: new(IsElement: true)),
            new(CodeFirstDefinitionKind.DocumentType, "otherElement", "Other element", null,
                [], Settings: new(IsElement: true)),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.FailedCount.ShouldBe(0);
        store.Calls.ShouldBe(["prepare:picker", "apply:element", "apply:otherElement", "apply:picker"]);
    }

    [Theory]
    [InlineData("""{"filter":[" first ","","second"]}""", new[] { "first", "second" })]
    [InlineData("""{"filter":" first, ,second "}""", new[] { "first", "second" })]
    [InlineData("""{"filter":[]}""", new string[0])]
    [InlineData("""{"filter":null}""", new string[0])]
    public void ElementPickerFilter_ParsesCollectionAndLegacyString(string json, string[] expected) {
        // Arrange
        var configuration = new CodeFirstEditorConfiguration("Umbraco.ElementPicker", json);

        // Act
        var values = CodeFirstElementPickerConfiguration.FilterValues(configuration);

        // Assert
        values.ShouldBe(expected);
    }

    [Theory]
    [InlineData("""{"filter":42}""")]
    [InlineData("""{"filter":["valid",null]}""")]
    [InlineData("""{"filter":[42]}""")]
    public void ElementPickerFilter_RejectsInvalidValues(string json) {
        // Arrange
        var configuration = new CodeFirstEditorConfiguration("Umbraco.ElementPicker", json);

        // Act & Assert
        Should.Throw<InvalidOperationException>(() => CodeFirstElementPickerConfiguration.FilterValues(configuration));
    }

    [Fact]
    public async Task SynchronizeAsync_ElementPicker_MissingElementFailsBeforePreparing_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "picker", "Picker", "Umbraco.ElementPicker", [],
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.ElementPicker", """{"filter":["missing"]}""")),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.Calls.ShouldBeEmpty();
        report.Items.Single().Status.ShouldBe(SynchronizationStatus.Failed);
        report.Items.Single().Message.ShouldNotBeNull().ShouldContain("missing");
    }

    [Fact]
    public async Task SynchronizeAsync_ElementPicker_KeyFilterDoesNotRequireElementDependency_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "picker", "Picker", "Umbraco.ElementPicker", [],
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.ElementPicker",
                    """{"filter":"a76b4594-6a30-45d7-ac42-4bcf878f0258","maxNumber":1}""")),
        ]);
        var store = new RecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.FailedCount.ShouldBe(0);
        store.AppliedAliases.ShouldBe(["picker"]);
    }

    [Theory]
    [InlineData("""{"filter":"a76b4594-6a30-45d7-ac42-4bcf878f0258"}""", """{"allowedContentTypes":""}""")]
    [InlineData("""{"maxNumber":1}""", """{"validationLimit":{"max":2}}""")]
    public async Task SynchronizeAsync_ElementPicker_ConflictingSettingsAcrossConfigurationsFail_Async(
        string editorJson, string definitionJson) {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "picker", "Picker", "Umbraco.ElementPicker", [],
                ConfigurationJson: definitionJson,
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.ElementPicker", editorJson)),
        ]);
        var store = new RecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.Items.Single().Status.ShouldBe(SynchronizationStatus.Failed);
        report.Items.Single().Message.ShouldNotBeNull().ShouldContain("specifies both");
        store.AppliedAliases.ShouldBeEmpty();
    }

    [Fact]
    public async Task SynchronizeAsync_BlockReferenceMissing_ReportsFailureWithoutPreparing_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "blocks", "Blocks", "Umbraco.BlockList", [],
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.BlockList", "{}") {
                    BlockTypes = [new CodeFirstBlockType("missing")],
                }),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.Calls.ShouldBeEmpty();
        report.Items.Single().Status.ShouldBe(SynchronizationStatus.Failed);
        report.Items.Single().Message.ShouldNotBeNull().ShouldContain("missing");
    }

    [Fact]
    public async Task SynchronizeAsync_EmptyBlocks_AppliesWithoutPlaceholder_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "blocks", "Blocks", "Umbraco.BlockList", [],
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.BlockList", "{}") { BlockTypes = [] }),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.Calls.ShouldBe(["apply:blocks"]);
        report.FailedCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("Managed externally.", "Managed externally.")]
    [InlineData(null, "The definition store skipped this definition without providing a reason.")]
    [InlineData(" ", "The definition store skipped this definition without providing a reason.")]
    public async Task SynchronizeAsync_SkippedStoreResult_ReportsReason_Async(string? message, string expected) {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DocumentType, "article", "Article", null, []),
        ]);
        var synchronizer = new CodeFirstSynchronizer(
            registry, new ResultStore(new(SynchronizationStatus.Skipped, message)),
            new SynchronizationReportStore(), TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.Items.Single().Message.ShouldBe(expected);
        report.SkippedCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("direct")]
    [InlineData("prepare")]
    [InlineData("deferred")]
    public async Task SynchronizeAsync_SkippedBlockResult_ReportsReason_Async(string stage) {
        // Arrange
        var isDirect = stage == "direct";
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "blocks", "Blocks", "Umbraco.BlockList", [],
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.BlockList", "{}") {
                    BlockTypes = isDirect ? [] : [new CodeFirstBlockType("element")],
                }),
            .. isDirect ? Array.Empty<CodeFirstDefinition>() : [
                new(CodeFirstDefinitionKind.DocumentType, "element", "Element", null, [], Settings: new(IsElement: true)),
            ],
        ]);
        var skipped = new SynchronizationResult(SynchronizationStatus.Skipped, $"Skipped during {stage}.");
        var store = new BlockRecordingStore {
            PrepareResult = stage == "prepare" ? skipped : new(SynchronizationStatus.Created),
            BlockResult = stage == "prepare" ? new(SynchronizationStatus.Updated) : skipped,
        };
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        var item = report.Items.Single(item => item.Alias == "blocks");
        // Assert
        item.Status.ShouldBe(SynchronizationStatus.Skipped);
        item.Message.ShouldBe($"Skipped during {stage}.");
        if(stage == "prepare") {
            store.Calls.ShouldNotContain("apply:blocks");
        }
    }

    [Theory]
    [InlineData(SynchronizationStatus.Created, SynchronizationStatus.Created)]
    [InlineData(SynchronizationStatus.Unchanged, SynchronizationStatus.Updated)]
    public async Task SynchronizeAsync_BlockApplied_PreservesPreparationMessage_Async(
        SynchronizationStatus preparedStatus,
        SynchronizationStatus expectedStatus) {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "blocks", "Blocks", "Umbraco.BlockList", [],
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.BlockList", "{}") {
                    BlockTypes = [new CodeFirstBlockType("element")],
                }),
            new(CodeFirstDefinitionKind.DocumentType, "element", "Element", null, [], Settings: new(IsElement: true)),
        ]);
        var store = new BlockRecordingStore {
            PrepareResult = new(preparedStatus, "Preparation completed."),
        };
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        var item = report.Items.Single(item => item.Alias == "blocks");
        // Assert
        item.Status.ShouldBe(expectedStatus);
        item.Message.ShouldBe("Preparation completed.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SynchronizeAsync_TypedAndRawBlocks_ReportsConflictBeforePreparing_Async(bool rawInDefinition) {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "blocks", "Blocks", "Umbraco.BlockList", [],
                ConfigurationJson: rawInDefinition ? """{"blocks":[]}""" : null,
                EditorConfiguration: new CodeFirstEditorConfiguration(
                    "Umbraco.BlockList", rawInDefinition ? "{}" : """{"blocks":[]}""") {
                    BlockTypes = [],
                }),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.Calls.ShouldBeEmpty();
        report.Items.Single().Status.ShouldBe(SynchronizationStatus.Failed);
        report.Items.Single().Message.ShouldNotBeNull().ShouldContain("both typed blocks and raw blocks");
    }

    [Fact]
    public async Task SynchronizeAsync_TypedAndRawSetting_ReportsConflictBeforeApplying_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "blocks", "Blocks", "Umbraco.BlockList", [],
                ConfigurationJson: """{"validationLimit":{"max":2}}""",
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.BlockList", "{}") {
                    TypedSettings = new Dictionary<string, JsonElement> {
                        ["validationLimit"] = JsonSerializer.SerializeToElement(new { max = 4 }),
                    },
                }),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.Calls.ShouldBeEmpty();
        report.Items.Single().Status.ShouldBe(SynchronizationStatus.Failed);
        report.Items.Single().Message.ShouldNotBeNull().ShouldContain("validationLimit");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SynchronizeAsync_BlockReferenceNotUniqueElement_FailsWithoutPreparing_Async(bool duplicate) {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "blocks", "Blocks", "Umbraco.BlockList", [],
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.BlockList", "{}") {
                    BlockTypes = [new("element")],
                }),
            new(CodeFirstDefinitionKind.DocumentType, "element", "Element", null, [],
                Settings: new(IsElement: duplicate)),
            .. duplicate
                ? new[] { new CodeFirstDefinition(CodeFirstDefinitionKind.DocumentType, "element", "Duplicate", null, [], Settings: new(IsElement: true)) }
                : Array.Empty<CodeFirstDefinition>(),
        ]);
        var store = new BlockRecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.Calls.ShouldNotContain("prepare:blocks");
        report.Items.Single(item => item.Alias == "blocks").Status.ShouldBe(SynchronizationStatus.Failed);
        report.Items.Single(item => item.Alias == "blocks").Message.ShouldNotBeNull().ShouldContain("element");
    }

    [Theory]
    [InlineData(SynchronizationStatus.Failed)]
    [InlineData(SynchronizationStatus.Skipped)]
    public async Task SynchronizeAsync_BlockElementNotApplied_DoesNotApplyBlocks_Async(SynchronizationStatus status) {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "blocks", "Blocks", "Umbraco.BlockList", [],
                EditorConfiguration: new CodeFirstEditorConfiguration("Umbraco.BlockList", "{}") {
                    BlockTypes = [new("element")],
                }),
            new(CodeFirstDefinitionKind.DocumentType, "element", "Element", null, [], Settings: new(IsElement: true)),
        ]);
        var store = new BlockRecordingStore { ElementStatus = status };
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.Calls.ShouldBe(["prepare:blocks", "apply:element"]);
        report.Items.Single(item => item.Alias == "blocks").Status.ShouldBe(SynchronizationStatus.Failed);
        report.Items.Single(item => item.Alias == "blocks").Message.ShouldNotBeNull().ShouldContain(status.ToString());
    }

    [Fact]
    public async Task SynchronizeAsync_Cancellation_PropagatesAsync() {
        // Arrange
        var registry = new TestRegistry([new(CodeFirstDefinitionKind.DataType, "text", "Text", "Umbraco.TextBox", [])]);
        var synchronizer = new CodeFirstSynchronizer(
            registry, new CancellingStore(), new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act & Assert
        await Should.ThrowAsync<OperationCanceledException>(() => synchronizer.SynchronizeAsync(cancellation.Token));
    }

    [Fact]
    public async Task SynchronizeAsync_DataTypesBeforeDocumentTypes_AppliesDependenciesFirst_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(
                CodeFirstDefinitionKind.DocumentType,
                "productPage",
                "Product Page",
                null,
                [new("price", "Price", "codeFirstDecimal")]),
            new(
                CodeFirstDefinitionKind.DataType,
                "codeFirstDecimal",
                "Code First Decimal",
                "Umbraco.Decimal",
                []),
        ]);
        var store = new RecordingStore();
        var reportStore = new SynchronizationReportStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry,
            store,
            reportStore,
            TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.AppliedAliases.ShouldBe(["codeFirstDecimal", "productPage"]);
    }

    [Fact]
    public async Task SynchronizeAsync_ComposedDocumentTypes_AppliesCompositionFirst_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(
                CodeFirstDefinitionKind.DocumentType,
                "productPage",
                "Product Page",
                null,
                [],
                CompositionAliases: ["article"]),
            new(
                CodeFirstDefinitionKind.DocumentType,
                "article",
                "Article",
                null,
                []),
        ]);
        var store = new RecordingStore();
        var reportStore = new SynchronizationReportStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry,
            store,
            reportStore,
            TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.AppliedAliases.ShouldBe(["article", "productPage"]);
    }

    [Fact]
    public async Task SynchronizeAsync_AllowedChildTypes_AppliesChildrenFirst_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(
                CodeFirstDefinitionKind.DocumentType,
                "folder",
                "Folder",
                null,
                [],
                Settings: new(AllowedChildAliases: ["article"])),
            new(
                CodeFirstDefinitionKind.DocumentType,
                "article",
                "Article",
                null,
                []),
        ]);
        var store = new RecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry,
            store,
            new SynchronizationReportStore(),
            TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.AppliedAliases.ShouldBe(["article", "folder"]);
    }

    [Fact]
    public async Task SynchronizeAsync_WhenOneDefinitionFails_ContinuesAndReportsFailure_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "broken", "Broken", "Umbraco.TextBox", []),
            new(CodeFirstDefinitionKind.DataType, "valid", "Valid", "Umbraco.TextBox", []),
        ]);
        var store = new RecordingStore("broken");
        var reportStore = new SynchronizationReportStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry,
            store,
            reportStore,
            TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.AppliedAliases.ShouldBe(["broken", "valid"]);
        report.FailedCount.ShouldBe(1);
        report.Items.Single(item => item.Alias == "broken")
            .ShouldSatisfyAllConditions(
                item => item.Status.ShouldBe(SynchronizationStatus.Failed),
                item => item.Message.ShouldBe("Could not apply 'broken'."));
        report.Items.Single(item => item.Alias == "valid")
            .Status
            .ShouldBe(SynchronizationStatus.Created);
        reportStore.Current.ShouldBe(report);
    }

    [Fact]
    public async Task SynchronizeAsync_DuplicateDataTypeAliases_FailsBothWithoutApplyingEither_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "C# editor", "Umbraco.Plain.String", []),
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "JavaScript editor", "Umbraco.Plain.String", []),
            new(CodeFirstDefinitionKind.DataType, "other", "Other", "Umbraco.TextBox", []),
            new(CodeFirstDefinitionKind.DocumentType, "codeEditor", "Document", null, []),
        ]);
        var store = new RecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, new SynchronizationReportStore(), TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.AppliedAliases.ShouldBe(["other", "codeEditor"]);
        report.FailedCount.ShouldBe(2);
        foreach(var item in report.Items.Where(item => item.Kind == CodeFirstDefinitionKind.DataType && item.Alias == "codeEditor")) {
            item.Status.ShouldBe(SynchronizationStatus.Failed);
            item.Message.ShouldNotBeNull().ShouldContain("set its Alias explicitly");
        }

        report.Items.Single(item => item.Kind == CodeFirstDefinitionKind.DocumentType).Status
            .ShouldBe(SynchronizationStatus.Created);
    }

    [Fact]
    public async Task SynchronizeAsync_CyclicCompositions_AppliesEachDefinitionOnce_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(
                CodeFirstDefinitionKind.DocumentType,
                "article",
                "Article",
                null,
                [],
                CompositionAliases: ["page"]),
            new(
                CodeFirstDefinitionKind.DocumentType,
                "page",
                "Page",
                null,
                [],
                CompositionAliases: ["article"]),
        ]);
        var store = new RecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry,
            store,
            new SynchronizationReportStore(),
            TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.AppliedAliases.ShouldBe(["page", "article"]);
        report.FailedCount.ShouldBe(0);
    }

    [Fact]
    public async Task SynchronizeAsync_MediaAndMemberTypes_AreOrderedDeterministically_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.MemberType, "member", "Member", null, []),
            new(CodeFirstDefinitionKind.MediaType, "media", "Media", null, []),
            new(CodeFirstDefinitionKind.DocumentType, "document", "Document", null, []),
            new(CodeFirstDefinitionKind.DataType, "text", "Text", "Umbraco.TextBox", []),
        ]);
        var store = new RecordingStore();
        var synchronizer = new CodeFirstSynchronizer(
            registry,
            store,
            new SynchronizationReportStore(),
            TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        store.AppliedAliases.ShouldBe(["text", "document", "media", "member"]);
    }

    [Fact]
    public async Task SynchronizeAsync_ReportsAllStatusCategories_AndAggregatesCounts_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "created", "Created", "Umbraco.TextBox", []),
            new(CodeFirstDefinitionKind.DataType, "updated", "Updated", "Umbraco.TextBox", []),
            new(CodeFirstDefinitionKind.DataType, "unchanged", "Unchanged", "Umbraco.TextBox", []),
            new(CodeFirstDefinitionKind.DataType, "skipped", "Skipped", "Umbraco.TextBox", []),
            new(CodeFirstDefinitionKind.DataType, "failed", "Failed", "Umbraco.TextBox", []),
        ]);
        var store = new StatusStore(new Dictionary<string, SynchronizationStatus> {
            ["created"] = SynchronizationStatus.Created,
            ["updated"] = SynchronizationStatus.Updated,
            ["unchanged"] = SynchronizationStatus.Unchanged,
            ["skipped"] = SynchronizationStatus.Skipped,
            ["failed"] = SynchronizationStatus.Failed,
        });
        var synchronizer = new CodeFirstSynchronizer(
            registry,
            store,
            new SynchronizationReportStore(),
            TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.CreatedCount.ShouldBe(1);
        report.UpdatedCount.ShouldBe(1);
        report.UnchangedCount.ShouldBe(1);
        report.SkippedCount.ShouldBe(1);
        report.FailedCount.ShouldBe(1);
    }

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }

    private sealed class BlockRecordingStore : ICodeFirstDefinitionStore, ICodeFirstBlockDefinitionStore {
        public List<string> Calls { get; } = [];
        public SynchronizationStatus ElementStatus { get; init; } = SynchronizationStatus.Updated;
        public SynchronizationResult PrepareResult { get; init; } = new(SynchronizationStatus.Created);
        public SynchronizationResult BlockResult { get; init; } = new(SynchronizationStatus.Updated);

        public Task<SynchronizationResult> PrepareBlockDataTypeAsync(
            CodeFirstDefinition definition,
            CancellationToken cancellationToken) {
            Calls.Add($"prepare:{definition.Alias}");
            return Task.FromResult(PrepareResult);
        }

        public Task<SynchronizationResult> ApplyAsync(
            CodeFirstDefinition definition,
            CancellationToken cancellationToken) {
            Calls.Add($"apply:{definition.Alias}");
            return Task.FromResult(definition.Alias == "element" ? new SynchronizationResult(ElementStatus) : BlockResult);
        }
    }

    private sealed class CancellingStore : ICodeFirstDefinitionStore {
        public Task<SynchronizationResult> ApplyAsync(CodeFirstDefinition definition, CancellationToken cancellationToken) {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new SynchronizationResult(SynchronizationStatus.Unchanged));
        }
    }

    private sealed class RecordingStore : ICodeFirstDefinitionStore {
        private readonly string? _failingAlias;

        public List<string> AppliedAliases { get; } = [];

        public RecordingStore(string? failingAlias = null) {
            _failingAlias = failingAlias;
        }

        public Task<SynchronizationResult> ApplyAsync(
            CodeFirstDefinition definition,
            CancellationToken cancellationToken) {
            AppliedAliases.Add(definition.Alias);
            if(definition.Alias == _failingAlias) {
                throw new InvalidOperationException($"Could not apply '{definition.Alias}'.");
            }

            return Task.FromResult(new SynchronizationResult(SynchronizationStatus.Created));
        }
    }

    private sealed class StatusStore : ICodeFirstDefinitionStore {
        private readonly IReadOnlyDictionary<string, SynchronizationStatus> _statuses;

        public StatusStore(IReadOnlyDictionary<string, SynchronizationStatus> statuses) {
            _statuses = statuses;
        }

        public Task<SynchronizationResult> ApplyAsync(
            CodeFirstDefinition definition,
            CancellationToken cancellationToken) =>
            Task.FromResult(new SynchronizationResult(_statuses[definition.Alias]));
    }

    private sealed class ResultStore : ICodeFirstDefinitionStore {
        private readonly SynchronizationResult _result;

        public ResultStore(SynchronizationResult result) {
            _result = result;
        }

        public Task<SynchronizationResult> ApplyAsync(
            CodeFirstDefinition definition,
            CancellationToken cancellationToken) => Task.FromResult(_result);
    }
}
