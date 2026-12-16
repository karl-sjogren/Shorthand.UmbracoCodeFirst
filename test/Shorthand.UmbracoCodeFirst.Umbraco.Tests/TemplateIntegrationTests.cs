using System.Text;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Persistence.Repositories;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class TemplateIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public TemplateIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task Templates_RegisterBeforeDocuments_PreserveViewsAndSkipUnowned_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var views = services.GetRequiredService<FileSystems>().MvcViewsFileSystem.ShouldNotBeNull();
        var templateService = services.GetRequiredService<ITemplateService>();
        var leaf = "ucfTemplate" + Guid.NewGuid().ToString("N");
        var alias = "Features_Blog_" + leaf;
        var manualAlias = "ucfManual" + Guid.NewGuid().ToString("N");
        var path = "Features/Blog/" + leaf + ".cshtml";
        var rootPath = alias + ".cshtml";
        var manualPath = manualAlias + ".cshtml";
        const string content = "@attribute [Shorthand.UmbracoCodeFirst.Attributes.UCFTemplate(\"Test\")]\n<h1>Template content</h1>";
        views.FileExists(path).ShouldBeFalse();
        views.FileExists(rootPath).ShouldBeFalse();
        views.FileExists(manualPath).ShouldBeFalse();
        var createdPath = false;
        var createdManualPath = false;
        try {
            using(var data = new MemoryStream(Encoding.UTF8.GetBytes(content))) {
                views.AddFile(path, data, false);
                createdPath = true;
            }

            using(var data = new MemoryStream(Encoding.UTF8.GetBytes(content))) {
                views.AddFile(manualPath, data, false);
                createdManualPath = true;
            }

            var manual = await templateService.CreateAsync("Manual", manualAlias, content, Constants.Security.SuperUserKey);
            manual.Success.ShouldBeTrue();
            byte[] manualBytes;
            using(var manualStream = views.OpenFile(manualPath)) {
                using var buffer = new MemoryStream();
                await manualStream.CopyToAsync(buffer, TestContext.Current.CancellationToken);
                manualBytes = buffer.ToArray();
            }

            var registry = new TestRegistry([
                new(CodeFirstDefinitionKind.DocumentType, alias, "Template document", null, [],
                    new CodeFirstTypeSettings(AllowAsRoot: true, DefaultTemplateAlias: alias, AllowedTemplateAliases: [alias])),
                new(CodeFirstDefinitionKind.Template, alias, "Test", null, [], TemplateViewPath: path),
                new(CodeFirstDefinitionKind.Template, manualAlias, "Changed", null, [], TemplateViewPath: "Features/Blog/Manual.cshtml"),
            ]);
            var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
            var synchronizer = new CodeFirstSynchronizer(
                registry, store, new SynchronizationReportStore(), TimeProvider.System,
                NullLogger<CodeFirstSynchronizer>.Instance);

            // Act
            var first = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);
            var second = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);
            var updated = await store.ApplyAsync(
                new CodeFirstDefinition(CodeFirstDefinitionKind.Template, alias, "Renamed", null, [], TemplateViewPath: path),
                TestContext.Current.CancellationToken);

            // Assert
            first.FailedCount.ShouldBe(0);
            var templateItem = first.Items.Single(item => item.Kind == CodeFirstDefinitionKind.Template && item.Alias == alias);
            templateItem.Status.ShouldBe(SynchronizationStatus.Created);
            var template = (await templateService.GetAsync(alias)).ShouldNotBeNull();
            template.Content.ShouldBe(content);
            template.VirtualPath.ShouldEndWith(path);
            views.FileExists(rootPath).ShouldBeFalse();
            var document = services.GetRequiredService<IContentTypeService>().Get(alias).ShouldNotBeNull();
            first.Items.Single(item => item.Alias == manualAlias).Status.ShouldBe(SynchronizationStatus.Skipped);
            second.FailedCount.ShouldBe(0);
            second.Items.Single(item => item.Kind == CodeFirstDefinitionKind.Template && item.Alias == alias)
                .Status.ShouldBe(SynchronizationStatus.Unchanged);
            document.DefaultTemplate.ShouldNotBeNull().Key.ShouldBe(template.Key);
            document.AllowedTemplates.ShouldNotBeNull().Select(item => item.Key).ShouldContain(template.Key);
            updated.Status.ShouldBe(SynchronizationStatus.Updated);
            (await templateService.GetAsync(alias)).ShouldNotBeNull().Name.ShouldBe("Renamed");
            (await templateService.GetAsync(manualAlias)).ShouldNotBeNull().Name.ShouldBe("Manual");
            var view = services.GetRequiredService<IRazorViewEngine>().GetView(null, $"~/Views/{path}", true);
            view.Success.ShouldBeTrue();
            var httpContext = new DefaultHttpContext { RequestServices = services };
            var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
            var aliasView = services.GetRequiredService<IRazorViewEngine>().FindView(actionContext, alias, true);
            aliasView.Success.ShouldBeTrue();
            var freshPaths = new CodeFirstTemplatePaths(registry, services.GetRequiredService<IKeyValueService>(),
                services.GetRequiredService<FileSystems>());
            var expander = new CodeFirstTemplateViewLocationExpander(
                freshPaths, services.GetRequiredService<ITemplateRepository>(), services.GetRequiredService<ICoreScopeProvider>());
            var expanderContext = new ViewLocationExpanderContext(actionContext, alias, "Render", null, null, true) {
                Values = new Dictionary<string, string?>(),
            };
            expander.PopulateValues(expanderContext);
            expander.ExpandViewLocations(expanderContext, []).Single().ShouldBe("/Views/" + path);
            var viewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary());
            var tempData = new TempDataDictionary(httpContext, A.Fake<ITempDataProvider>());
            using var output = new StringWriter();
            await aliasView.View.RenderAsync(new ViewContext(
                actionContext, aliasView.View, viewData, tempData, output, new HtmlHelperOptions()));
            output.ToString().ShouldContain("<h1>Template content</h1>");
            var contentService = services.GetRequiredService<IContentService>();
            var page = contentService.Create("Template test", -1, alias);
            contentService.SaveAndPublish(page, []).Success.ShouldBeTrue();
            var addresses = services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().ShouldNotBeNull().Addresses;
            using var client = new HttpClient();
            var html = await client.GetStringAsync(addresses.First(address => address.StartsWith("http://", StringComparison.Ordinal)),
                TestContext.Current.CancellationToken);
            html.ShouldContain("<h1>Template content</h1>");
            using(var stream = views.OpenFile(path))
            using(var reader = new StreamReader(stream)) {
                (await reader.ReadToEndAsync(TestContext.Current.CancellationToken)).ShouldBe(content);
            }
            using var unchangedStream = views.OpenFile(manualPath);
            using var unchangedBytes = new MemoryStream();
            await unchangedStream.CopyToAsync(unchangedBytes, TestContext.Current.CancellationToken);
            unchangedBytes.ToArray().ShouldBe(manualBytes);

            var changedContent = content + "\n<p>Changed</p>";
            using(var data = new MemoryStream(Encoding.UTF8.GetBytes(changedContent))) {
                views.AddFile(path, data, true);
            }

            var changed = await store.ApplyAsync(
                new CodeFirstDefinition(CodeFirstDefinitionKind.Template, alias, "Renamed", null, [], TemplateViewPath: path),
                TestContext.Current.CancellationToken);
            changed.Status.ShouldBe(SynchronizationStatus.Updated);
            (await templateService.GetAsync(alias)).ShouldNotBeNull().Content.ShouldBe(changedContent);
            using var contentStream = await templateService.GetFileContentStreamAsync(rootPath);
            using var contentReader = new StreamReader(contentStream);
            (await contentReader.ReadToEndAsync(TestContext.Current.CancellationToken)).ShouldBe(changedContent);
            views.FileExists(rootPath).ShouldBeFalse();
            var unchanged = await store.ApplyAsync(
                new CodeFirstDefinition(CodeFirstDefinitionKind.Template, alias, "Renamed", null, [], TemplateViewPath: path),
                TestContext.Current.CancellationToken);
            unchanged.Status.ShouldBe(SynchronizationStatus.Unchanged);
        } finally {
            if(createdPath) {
                views.DeleteFile(path);
                if(views.FileExists(rootPath)) {
                    views.DeleteFile(rootPath);
                }
            }

            if(createdManualPath) {
                views.DeleteFile(manualPath);
            }
        }
    }

    [Fact]
    public async Task Templates_NestedViewWithExistingRootFile_FailsWithoutOverwritingEither_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var views = services.GetRequiredService<FileSystems>().MvcViewsFileSystem.ShouldNotBeNull();
        var alias = "ucfConflict" + Guid.NewGuid().ToString("N");
        var nestedPath = "Features/" + alias + ".cshtml";
        var rootPath = alias + ".cshtml";
        const string nestedContent = "Nested content";
        const string rootContent = "Manual root content";
        using(var nested = new MemoryStream(Encoding.UTF8.GetBytes(nestedContent))) {
            views.AddFile(nestedPath, nested, false);
        }

        using(var root = new MemoryStream(Encoding.UTF8.GetBytes(rootContent))) {
            views.AddFile(rootPath, root, false);
        }

        try {
            var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
            var templates = services.GetRequiredService<ITemplateService>();

            // Act
            var exception = await Should.ThrowAsync<InvalidOperationException>(async () =>
                await store.ApplyAsync(new(CodeFirstDefinitionKind.Template, alias, "Conflict", null, [], TemplateViewPath: nestedPath),
                    TestContext.Current.CancellationToken));

            // Assert
            exception.Message.ShouldContain("conflicts");
            (await templates.GetAsync(alias)).ShouldBeNull();
            using var nestedReader = new StreamReader(views.OpenFile(nestedPath));
            using var rootReader = new StreamReader(views.OpenFile(rootPath));
            (await nestedReader.ReadToEndAsync(TestContext.Current.CancellationToken)).ShouldBe(nestedContent);
            (await rootReader.ReadToEndAsync(TestContext.Current.CancellationToken)).ShouldBe(rootContent);
        } finally {
            views.DeleteFile(nestedPath);
            views.DeleteFile(rootPath);
        }
    }

    [Fact]
    public async Task Templates_NestedView_PreservesLayoutMetadataOnCreateAndUpdate_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var views = services.GetRequiredService<FileSystems>().MvcViewsFileSystem.ShouldNotBeNull();
        var templates = services.GetRequiredService<ITemplateService>();
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var suffix = Guid.NewGuid().ToString("N");
        var layoutAlias = "ucfLayout" + suffix;
        var leaf = "ucfChild" + suffix;
        var alias = "Features_" + leaf;
        var path = "Features/" + leaf + ".cshtml";
        var rootPath = alias + ".cshtml";
        var layoutPath = layoutAlias + ".cshtml";
        var withLayout = $"@{{ Layout = \"{layoutAlias}.cshtml\"; }}\n<h1>Nested</h1>";
        const string withoutLayout = "@{ Layout = null; }\n<h1>Nested</h1>";
        var layout = await templates.CreateAsync("Layout", layoutAlias, "@RenderBody()", Constants.Security.SuperUserKey);
        layout.Success.ShouldBeTrue();
        using(var stream = new MemoryStream(Encoding.UTF8.GetBytes(withLayout))) {
            views.AddFile(path, stream, false);
        }

        try {
            var definition = new CodeFirstDefinition(CodeFirstDefinitionKind.Template, alias, "Child", null, [], TemplateViewPath: path);

            // Act
            var created = await store.ApplyAsync(definition, TestContext.Current.CancellationToken);
            var initial = (await templates.GetAsync(alias)).ShouldNotBeNull();
            var initialLayout = initial.LayoutTemplateAlias;
            using(var stream = new MemoryStream(Encoding.UTF8.GetBytes(withoutLayout))) {
                views.AddFile(path, stream, true);
            }

            var updated = await store.ApplyAsync(definition, TestContext.Current.CancellationToken);

            // Assert
            created.Status.ShouldBe(SynchronizationStatus.Created);
            initialLayout.ShouldBe(layoutAlias);
            updated.Status.ShouldBe(SynchronizationStatus.Updated);
            (await templates.GetAsync(alias)).ShouldNotBeNull().LayoutTemplateAlias.ShouldBeNull();
            views.FileExists(rootPath).ShouldBeFalse();
        } finally {
            views.DeleteFile(path);
            views.DeleteFile(layoutPath);
            if(views.FileExists(rootPath)) {
                views.DeleteFile(rootPath);
            }
        }
    }

    [Fact]
    public async Task Templates_ChildSortsBeforeItsLayout_CreatesBothInOneSynchronization_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var views = services.GetRequiredService<FileSystems>().MvcViewsFileSystem.ShouldNotBeNull();
        var templates = services.GetRequiredService<ITemplateService>();
        var suffix = Guid.NewGuid().ToString("N");
        var childAlias = "ucfAChild" + suffix;
        var layoutAlias = "ucfZLayout" + suffix;
        var childPath = childAlias + ".cshtml";
        var layoutPath = layoutAlias + ".cshtml";
        using(var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            $"@attribute [Shorthand.UmbracoCodeFirst.Attributes.UCFTemplate(\"Child\")]\n@{{ Layout = \"{layoutAlias}.cshtml\"; }}\n<h1>Child</h1>"))) {
            views.AddFile(childPath, stream, false);
        }

        using(var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            "@attribute [Shorthand.UmbracoCodeFirst.Attributes.UCFTemplate(\"Layout\")]\n@RenderBody()"))) {
            views.AddFile(layoutPath, stream, false);
        }

        try {
            var registry = new TestRegistry([
                new(CodeFirstDefinitionKind.Template, childAlias, "Child", null, [], TemplateViewPath: childPath,
                    TemplateLayoutAlias: layoutAlias),
                new(CodeFirstDefinitionKind.Template, layoutAlias, "Layout", null, [], TemplateViewPath: layoutPath),
            ]);
            var synchronizer = new CodeFirstSynchronizer(
                registry, services.GetRequiredService<ICodeFirstDefinitionStore>(), new SynchronizationReportStore(),
                TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance);

            // Act
            var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

            // Assert
            report.FailedCount.ShouldBe(0);
            report.Items.Select(item => item.Alias).ShouldBe([layoutAlias, childAlias]);
            report.Items.ShouldAllBe(item => item.Status == SynchronizationStatus.Created);
            (await templates.GetAsync(layoutAlias)).ShouldNotBeNull();
            (await templates.GetAsync(childAlias)).ShouldNotBeNull().LayoutTemplateAlias.ShouldBe(layoutAlias);
        } finally {
            views.DeleteFile(childPath);
            views.DeleteFile(layoutPath);
        }
    }

    [Fact]
    public async Task Templates_RootView_IsNeverRewrittenOnCreateOrUpdate_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var views = services.GetRequiredService<FileSystems>().MvcViewsFileSystem.ShouldNotBeNull();
        var templates = services.GetRequiredService<ITemplateService>();
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var alias = "ucfRoot" + Guid.NewGuid().ToString("N");
        var path = alias + ".cshtml";
        const string content = "@attribute [Shorthand.UmbracoCodeFirst.Attributes.UCFTemplate(\"Root\")]\n<h1>Root</h1>\n";
        var originalBytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(content);
        using(var stream = new MemoryStream(originalBytes)) {
            views.AddFile(path, stream, false);
        }

        async Task<byte[]> ReadBytesAsync() {
            using var stream = views.OpenFile(path);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, TestContext.Current.CancellationToken);
            return buffer.ToArray();
        }

        try {
            var registry = new TestRegistry([
                new(CodeFirstDefinitionKind.Template, alias, "Root", null, [], TemplateViewPath: path),
            ]);
            var synchronizer = new CodeFirstSynchronizer(
                registry, store, new SynchronizationReportStore(), TimeProvider.System,
                NullLogger<CodeFirstSynchronizer>.Instance);

            // Act
            var first = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);
            var afterFirst = await ReadBytesAsync();
            var second = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);
            var afterSecond = await ReadBytesAsync();
            var renamed = await store.ApplyAsync(
                new CodeFirstDefinition(CodeFirstDefinitionKind.Template, alias, "Renamed", null, [], TemplateViewPath: path),
                TestContext.Current.CancellationToken);
            var afterRename = await ReadBytesAsync();

            // Assert
            first.Items.Single().Status.ShouldBe(SynchronizationStatus.Created);
            second.Items.Single().Status.ShouldBe(SynchronizationStatus.Unchanged);
            renamed.Status.ShouldBe(SynchronizationStatus.Updated);
            (await templates.GetAsync(alias)).ShouldNotBeNull().Name.ShouldBe("Renamed");
            afterFirst.ShouldBe(originalBytes);
            afterSecond.ShouldBe(originalBytes);
            afterRename.ShouldBe(originalBytes);
        } finally {
            views.DeleteFile(path);
        }
    }

    [Fact]
    public async Task Templates_MissingView_FailsWithoutCreatingTemplate_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var alias = "ucfMissing" + Guid.NewGuid().ToString("N");
        var store = scope.ServiceProvider.GetRequiredService<ICodeFirstDefinitionStore>();
        var templates = scope.ServiceProvider.GetRequiredService<ITemplateService>();

        // Act & Assert
        var exception = await Should.ThrowAsync<InvalidOperationException>(async () =>
            await store.ApplyAsync(new(CodeFirstDefinitionKind.Template, alias, "Missing", null, []),
                TestContext.Current.CancellationToken));
        exception.Message.ShouldContain("does not exist");
        (await templates.GetAsync(alias)).ShouldBeNull();
    }

    [Theory]
    [InlineData("", "Shared/{0}.cshtml", true)]
    [InlineData("", "~/Views/Shared/{0}.cshtml", true)]
    [InlineData("Features/", "~/Views/Shared/{0}.cshtml", true)]
    [InlineData("Features/", "../Shared/{0}.cshtml", false)]
    public async Task Templates_LayoutPathToNestedMaster_ResolvesLayoutOnCreateUpdateAndBackofficeSave_Async(
            string childFolder,
            string layoutFormat,
            bool resolvesAfterBackofficeEdit) {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var views = services.GetRequiredService<FileSystems>().MvcViewsFileSystem.ShouldNotBeNull();
        var templates = services.GetRequiredService<ITemplateService>();
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var suffix = Guid.NewGuid().ToString("N");
        var layoutLeaf = "ucfLayout" + suffix;
        var layoutAlias = "Shared_" + layoutLeaf;
        var layoutPath = "Shared/" + layoutLeaf + ".cshtml";
        var childLeaf = "ucfChild" + suffix;
        var childAlias = childFolder.Replace('/', '_') + childLeaf;
        var childPath = childFolder + childLeaf + ".cshtml";
        var childContent = $"@{{ Layout = \"{string.Format(System.Globalization.CultureInfo.InvariantCulture, layoutFormat, layoutLeaf)}\"; }}\n<h1>Child</h1>";
        using(var stream = new MemoryStream(Encoding.UTF8.GetBytes("@RenderBody()"))) {
            views.AddFile(layoutPath, stream, false);
        }

        using(var stream = new MemoryStream(Encoding.UTF8.GetBytes(childContent))) {
            views.AddFile(childPath, stream, false);
        }

        try {
            var layoutDefinition = new CodeFirstDefinition(CodeFirstDefinitionKind.Template, layoutAlias, "Layout", null, [],
                TemplateViewPath: layoutPath);
            var childDefinition = new CodeFirstDefinition(CodeFirstDefinitionKind.Template, childAlias, "Child", null, [],
                TemplateViewPath: childPath, TemplateLayoutAlias: layoutAlias);

            // Act
            var layoutCreated = await store.ApplyAsync(layoutDefinition, TestContext.Current.CancellationToken);
            var childCreated = await store.ApplyAsync(childDefinition, TestContext.Current.CancellationToken);
            var afterCreate = (await templates.GetAsync(childAlias)).ShouldNotBeNull().LayoutTemplateAlias;
            using(var stream = new MemoryStream(Encoding.UTF8.GetBytes(childContent + "\n<p>Changed</p>"))) {
                views.AddFile(childPath, stream, true);
            }

            // Umbraco reads a root view from disk, so the rename makes sure the store saves it.
            var childUpdated = await store.ApplyAsync(childDefinition with { Name = "Renamed child" },
                TestContext.Current.CancellationToken);
            var afterStoreUpdate = (await templates.GetAsync(childAlias)).ShouldNotBeNull().LayoutTemplateAlias;
            var renamed = (await templates.GetAsync(childAlias)).ShouldNotBeNull();
            renamed.Name = "Renamed in the backoffice";
            var renameResult = await templates.UpdateAsync(renamed, Constants.Security.SuperUserKey);
            var afterBackofficeRename = (await templates.GetAsync(childAlias)).ShouldNotBeNull().LayoutTemplateAlias;
            var edited = (await templates.GetAsync(childAlias)).ShouldNotBeNull();
            edited.Content += "\n<p>Edited in the backoffice</p>";
            var editResult = await templates.UpdateAsync(edited, Constants.Security.SuperUserKey);
            var afterBackofficeEdit = (await templates.GetAsync(childAlias)).ShouldNotBeNull().LayoutTemplateAlias;

            // Assert
            layoutCreated.Status.ShouldBe(SynchronizationStatus.Created);
            childCreated.Status.ShouldBe(SynchronizationStatus.Created);
            afterCreate.ShouldBe(layoutAlias);
            childUpdated.Status.ShouldBe(SynchronizationStatus.Updated);
            afterStoreUpdate.ShouldBe(layoutAlias);
            renameResult.Success.ShouldBeTrue();
            afterBackofficeRename.ShouldBe(layoutAlias);
            editResult.Success.ShouldBeTrue();
            afterBackofficeEdit.ShouldBe(resolvesAfterBackofficeEdit ? layoutAlias : null);
        } finally {
            views.DeleteFile(childPath);
            views.DeleteFile(layoutPath);
        }
    }

    [Fact]
    public async Task Templates_ChildSortsBeforeItsNestedLayout_CreatesBothInOneSynchronization_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var views = services.GetRequiredService<FileSystems>().MvcViewsFileSystem.ShouldNotBeNull();
        var templates = services.GetRequiredService<ITemplateService>();
        var suffix = Guid.NewGuid().ToString("N");
        var childAlias = "AUcfChild" + suffix;
        var layoutLeaf = "ucfLayout" + suffix;
        var layoutAlias = "Shared_" + layoutLeaf;
        var childPath = childAlias + ".cshtml";
        var layoutPath = "Shared/" + layoutLeaf + ".cshtml";
        using(var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            $"@attribute [Shorthand.UmbracoCodeFirst.Attributes.UCFTemplate(\"Child\")]\n@{{ Layout = \"~/Views/{layoutPath}\"; }}\n<h1>Child</h1>"))) {
            views.AddFile(childPath, stream, false);
        }

        using(var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            "@attribute [Shorthand.UmbracoCodeFirst.Attributes.UCFTemplate(\"Layout\")]\n@RenderBody()"))) {
            views.AddFile(layoutPath, stream, false);
        }

        try {
            var registry = new TestRegistry([
                new(CodeFirstDefinitionKind.Template, childAlias, "Child", null, [], TemplateViewPath: childPath,
                    TemplateLayoutAlias: layoutAlias),
                new(CodeFirstDefinitionKind.Template, layoutAlias, "Layout", null, [], TemplateViewPath: layoutPath),
            ]);
            var synchronizer = new CodeFirstSynchronizer(
                registry, services.GetRequiredService<ICodeFirstDefinitionStore>(), new SynchronizationReportStore(),
                TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance);

            // Act
            var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

            // Assert
            report.FailedCount.ShouldBe(0);
            report.Items.Select(item => item.Alias).ShouldBe([layoutAlias, childAlias]);
            report.Items.ShouldAllBe(item => item.Status == SynchronizationStatus.Created);
            (await templates.GetAsync(layoutAlias)).ShouldNotBeNull();
            (await templates.GetAsync(childAlias)).ShouldNotBeNull().LayoutTemplateAlias.ShouldBe(layoutAlias);
        } finally {
            views.DeleteFile(childPath);
            views.DeleteFile(layoutPath);
        }
    }

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }
}
