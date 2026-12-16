using Shorthand.UmbracoCodeFirst.Backoffice.Editing;
using Shorthand.UmbracoCodeFirst.Backoffice.Extensions;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Editing;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Tests;

public class CodeFirstContentEditorTests {
    private readonly IContentService _contentService = A.Fake<IContentService>();
    private readonly IElementService _elementService = A.Fake<IElementService>();
    private readonly IContentTypeService _contentTypeService = A.Fake<IContentTypeService>();
    private readonly IIdKeyMap _idKeyMap = A.Fake<IIdKeyMap>();
    private readonly IPropertyValidationService _propertyValidationService = A.Fake<IPropertyValidationService>();
    private readonly ICultureImpactFactory _cultureImpactFactory = A.Fake<ICultureImpactFactory>();

    [Fact]
    public void Get_DocumentOfMatchingType_WrapsIt() {
        // Arrange
        var content = CreateContent<IContent>("page");
        A.CallTo(() => _contentService.GetById(content.Key)).Returns(content);
        var editor = CreateEditor();

        // Act
        var writable = editor.Get<PageWritable>(content.Key, "en-US");

        // Assert
        writable.ShouldNotBeNull();
        writable.Culture.ShouldBe("en-US");
        writable.GetUmbracoContent().ShouldBeSameAs(content);
    }

    [Fact]
    public void Get_DocumentOfOtherType_ReturnsNull() {
        // Arrange
        var content = CreateContent<IContent>("article");
        A.CallTo(() => _contentService.GetById(content.Key)).Returns(content);
        var editor = CreateEditor();

        // Act
        var writable = editor.Get<PageWritable>(content.Key, null);

        // Assert
        writable.ShouldBeNull();
    }

    [Fact]
    public void Get_ElementWritable_ReadsFromElementService() {
        // Arrange
        var element = CreateContent<IElement>("card");
        A.CallTo(() => _elementService.GetByIds(A<IEnumerable<Guid>>.That.Contains(element.Key))).Returns([element]);
        var editor = CreateEditor();

        // Act
        var writable = editor.Get<CardWritable>(element.Key, null);

        // Assert
        writable.ShouldNotBeNull();
        A.CallTo(() => _contentService.GetById(A<Guid>._)).MustNotHaveHappened();
    }

    [Fact]
    public void Create_WhenContentTypeIsMissing_ReturnsNull() {
        // Arrange
        A.CallTo(() => _contentTypeService.Get("page")).Returns(null);
        var editor = CreateEditor();

        // Act
        var writable = editor.Create<PageWritable>("New page", null, null);

        // Assert
        writable.ShouldBeNull();
    }

    [Fact]
    public void Create_WhenParentIsMissing_ReturnsNull() {
        // Arrange
        var parentKey = Guid.NewGuid();
        A.CallTo(() => _contentTypeService.Get("page")).Returns(A.Fake<IContentType>());
        A.CallTo(() => _idKeyMap.GetIdForKey(parentKey, UmbracoObjectTypes.Document)).Returns(Attempt<int>.Fail());
        var editor = CreateEditor();

        // Act
        var writable = editor.Create<PageWritable>("New page", parentKey, null);

        // Assert
        writable.ShouldBeNull();
        A.CallTo(() => _contentService.Create(A<string>._, A<int>._, A<IContentType>._, A<int>._)).MustNotHaveHappened();
    }

    [Fact]
    public void Save_Document_SavesThroughContentServiceAndMapsResult() {
        // Arrange
        var content = CreateContent<IContent>("page");
        A.CallTo(() => _contentService.GetById(content.Key)).Returns(content);
        A.CallTo(() => _contentService.Save(content, A<int?>._, A<ContentScheduleCollection?>._))
            .Returns(new OperationResult(OperationResultType.FailedCancelledByEvent, new EventMessages()));
        var editor = CreateEditor();
        var writable = editor.Get<PageWritable>(content.Key, null)!;

        // Act
        var result = editor.Save(writable);

        // Assert
        result.Success.ShouldBeFalse();
        result.Status.ShouldBe(nameof(OperationResultType.FailedCancelledByEvent));
        A.CallTo(() => _elementService.Save(A<IElement>._, A<int?>._, A<ContentScheduleCollection?>._)).MustNotHaveHappened();
    }

    [Fact]
    public void Save_Element_SavesThroughElementService() {
        // Arrange
        var element = CreateContent<IElement>("card");
        A.CallTo(() => _elementService.GetByIds(A<IEnumerable<Guid>>._)).Returns([element]);
        A.CallTo(() => _elementService.Save(element, A<int?>._, A<ContentScheduleCollection?>._))
            .Returns(new OperationResult(OperationResultType.Success, new EventMessages()));
        var editor = CreateEditor();
        var writable = editor.Get<CardWritable>(element.Key, null)!;

        // Act
        var result = editor.Save(writable);

        // Assert
        result.Success.ShouldBeTrue();
        A.CallTo(() => _elementService.Save(element, A<int?>._, A<ContentScheduleCollection?>._)).MustHaveHappenedOnceExactly();
    }

    [Theory]
    [InlineData(ContentVariation.Culture, "sv-SE", new[] { "sv-SE" })]
    [InlineData(ContentVariation.Nothing, "sv-SE", new string[0])]
    [InlineData(ContentVariation.Culture, null, new[] { "en-US", "sv-SE" })]
    public void SaveAndPublish_Document_PublishesExpectedCultures(ContentVariation variation, string? culture, string[] expectedCultures) {
        // Arrange
        var content = CreateContent<IContent>("page", variation);
        A.CallTo(() => content.AvailableCultures).Returns(["en-US", "sv-SE"]);
        A.CallTo(() => _contentService.GetById(content.Key)).Returns(content);
        A.CallTo(() => _contentService.SaveAndPublish(content, A<string[]>._, A<int>._))
            .Returns(new PublishResult(PublishResultType.SuccessPublish, new EventMessages(), content));
        var editor = CreateEditor();
        var writable = editor.Get<PageWritable>(content.Key, culture)!;

        // Act
        var result = editor.SaveAndPublish(writable);

        // Assert
        result.Success.ShouldBeTrue();
        A.CallTo(() => _contentService.SaveAndPublish(content, A<string[]>.That.IsSameSequenceAs(expectedCultures), A<int>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public void SaveValidated_InvalidProperties_DoesNotSaveAndListsThem() {
        // Arrange
        var content = CreateContent<IContent>("page");
        A.CallTo(() => _contentService.GetById(content.Key)).Returns(content);
        var invalid = A.Fake<IProperty>();
        A.CallTo(() => invalid.Alias).Returns("title");
        IProperty[] ignored;
        A.CallTo(() => _propertyValidationService.IsPropertyDataValid(content, out ignored, A<CultureImpact?>._))
            .Returns(false)
            .AssignsOutAndRefParameters((object)new[] { invalid });
        var editor = CreateEditor();
        var writable = editor.Get<PageWritable>(content.Key, null)!;

        // Act
        var result = editor.SaveValidated(writable);

        // Assert
        result.Success.ShouldBeFalse();
        result.Status.ShouldBe("PropertyValidationError");
        result.Messages.ShouldBe(["Invalid property: title"]);
        A.CallTo(() => _contentService.Save(A<IContent>._, A<int?>._, A<ContentScheduleCollection?>._)).MustNotHaveHappened();
    }

    [Fact]
    public void SaveValidated_ValidProperties_Saves() {
        // Arrange
        var content = CreateContent<IContent>("page");
        A.CallTo(() => _contentService.GetById(content.Key)).Returns(content);
        IProperty[] ignored;
        A.CallTo(() => _propertyValidationService.IsPropertyDataValid(content, out ignored, A<CultureImpact?>._))
            .Returns(true)
            .AssignsOutAndRefParameters((object)Array.Empty<IProperty>());
        A.CallTo(() => _contentService.Save(content, A<int?>._, A<ContentScheduleCollection?>._))
            .Returns(new OperationResult(OperationResultType.Success, new EventMessages()));
        var editor = CreateEditor();
        var writable = editor.Get<PageWritable>(content.Key, null)!;

        // Act
        var result = editor.SaveValidated(writable);

        // Assert
        result.Success.ShouldBeTrue();
        A.CallTo(() => _contentService.Save(content, A<int?>._, A<ContentScheduleCollection?>._)).MustHaveHappenedOnceExactly();
    }

    [Theory]
    [InlineData(ContentVariation.Nothing, "sv-SE", "invariant")]
    [InlineData(ContentVariation.Culture, "sv-SE", "explicit")]
    [InlineData(ContentVariation.Culture, null, "all")]
    public void SaveValidated_Culture_ValidatesExpectedImpact(ContentVariation variation, string? culture, string expectedImpact) {
        // Arrange
        var content = CreateContent<IContent>("page", variation);
        A.CallTo(() => _contentService.GetById(content.Key)).Returns(content);
        IProperty[] ignored;
        A.CallTo(() => _propertyValidationService.IsPropertyDataValid(content, out ignored, A<CultureImpact?>._))
            .Returns(false)
            .AssignsOutAndRefParameters((object)Array.Empty<IProperty>());
        var editor = CreateEditor();
        var writable = editor.Get<PageWritable>(content.Key, culture)!;

        // Act
        editor.SaveValidated(writable);

        // Assert
        A.CallTo(() => _cultureImpactFactory.ImpactInvariant()).MustHaveHappened(expectedImpact == "invariant" ? 1 : 0, Times.Exactly);
        A.CallTo(() => _cultureImpactFactory.ImpactExplicit("sv-SE", true)).MustHaveHappened(expectedImpact == "explicit" ? 1 : 0, Times.Exactly);
        A.CallTo(() => _cultureImpactFactory.ImpactAll()).MustHaveHappened(expectedImpact == "all" ? 1 : 0, Times.Exactly);
    }

    private CodeFirstContentEditor CreateEditor() =>
        new(_contentService, _elementService, _contentTypeService, _idKeyMap, _propertyValidationService, _cultureImpactFactory);

    private static T CreateContent<T>(string contentTypeAlias, ContentVariation variation = ContentVariation.Nothing)
            where T : class, IPublishableContentBase {
        var contentType = A.Fake<ISimpleContentType>();
        A.CallTo(() => contentType.Alias).Returns(contentTypeAlias);
        A.CallTo(() => contentType.Variations).Returns(variation);
        var content = A.Fake<T>();
        A.CallTo(() => content.Key).Returns(Guid.NewGuid());
        A.CallTo(() => content.ContentType).Returns(contentType);
        return content;
    }

    // Shaped like generated Writable models.
    private sealed class PageWritable : CodeFirstWritableContent, ICodeFirstWritable<PageWritable> {
        public PageWritable(ICodeFirstContentValues values, string? culture)
            : base(values, culture) {
        }

        static string ICodeFirstWritable<PageWritable>.ContentTypeAlias => "page";

        static bool ICodeFirstWritable<PageWritable>.IsElement => false;

        static PageWritable ICodeFirstWritable<PageWritable>.Create(ICodeFirstContentValues values, string? culture) =>
            new(values, culture);
    }

    private sealed class CardWritable : CodeFirstWritableContent, ICodeFirstWritable<CardWritable> {
        public CardWritable(ICodeFirstContentValues values, string? culture)
            : base(values, culture) {
        }

        static string ICodeFirstWritable<CardWritable>.ContentTypeAlias => "card";

        static bool ICodeFirstWritable<CardWritable>.IsElement => true;

        static CardWritable ICodeFirstWritable<CardWritable>.Create(ICodeFirstContentValues values, string? culture) =>
            new(values, culture);
    }
}
