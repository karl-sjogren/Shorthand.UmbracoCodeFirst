using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Editing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Extensions;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Editing;

internal sealed class CodeFirstContentEditor : ICodeFirstContentEditor {
    private readonly IContentService _contentService;
    private readonly IElementService _elementService;
    private readonly IContentTypeService _contentTypeService;
    private readonly IIdKeyMap _idKeyMap;
    private readonly IPropertyValidationService _propertyValidationService;
    private readonly ICultureImpactFactory _cultureImpactFactory;

    public CodeFirstContentEditor(
            IContentService contentService,
            IElementService elementService,
            IContentTypeService contentTypeService,
            IIdKeyMap idKeyMap,
            IPropertyValidationService propertyValidationService,
            ICultureImpactFactory cultureImpactFactory) {
        _contentService = contentService;
        _elementService = elementService;
        _contentTypeService = contentTypeService;
        _idKeyMap = idKeyMap;
        _propertyValidationService = propertyValidationService;
        _cultureImpactFactory = cultureImpactFactory;
    }

    public TWritable? Get<TWritable>(Guid key, string? culture)
            where TWritable : CodeFirstWritableContent, ICodeFirstWritable<TWritable> {
        IPublishableContentBase? content = TWritable.IsElement
            ? _elementService.GetByIds([key]).FirstOrDefault()
            : _contentService.GetById(key);
        if(content is null || !string.Equals(content.ContentType.Alias, TWritable.ContentTypeAlias, StringComparison.Ordinal)) {
            return null;
        }

        return TWritable.Create(new UmbracoContentValues(content), culture);
    }

    public TWritable? Create<TWritable>(string name, Guid? parentKey, string? culture)
            where TWritable : CodeFirstWritableContent, ICodeFirstWritable<TWritable> {
        var contentType = _contentTypeService.Get(TWritable.ContentTypeAlias);
        if(contentType is null) {
            return null;
        }

        var parentObjectType = TWritable.IsElement ? UmbracoObjectTypes.ElementContainer : UmbracoObjectTypes.Document;
        var parentId = UmbracoConstants.System.Root;
        if(parentKey is Guid key) {
            var attempt = _idKeyMap.GetIdForKey(key, parentObjectType);
            if(!attempt.Success) {
                return null;
            }

            parentId = attempt.Result;
        }

        IPublishableContentBase content = TWritable.IsElement
            ? new Element(name, parentId, contentType)
            : _contentService.Create(name, parentId, contentType);
        if(culture is not null && contentType.VariesByCulture()) {
            content.SetCultureName(name, culture);
        }

        return TWritable.Create(new UmbracoContentValues(content), culture);
    }

    public CodeFirstSaveResult Save(CodeFirstWritableContent writable) {
        var result = GetContent(writable) switch {
            IContent content => _contentService.Save(content),
            IElement element => _elementService.Save(element),
            var other => throw new InvalidOperationException($"Cannot save content of type '{other.GetType()}'.")
        };

        return ToSaveResult(result.Success, result.Result.ToString(), result.EventMessages, []);
    }

    public CodeFirstSaveResult SaveValidated(CodeFirstWritableContent writable) {
        var content = GetContent(writable);
        var impact = GetCultureImpact(writable, content);
        if(!_propertyValidationService.IsPropertyDataValid(content, out var invalidProperties, impact)) {
            return new CodeFirstSaveResult(
                false,
                nameof(ContentEditingOperationStatus.PropertyValidationError),
                [.. GetInvalidPropertyMessages(invalidProperties)]);
        }

        return Save(writable);
    }

    public CodeFirstSaveResult SaveAndPublish(CodeFirstWritableContent writable) {
        var content = GetContent(writable);
        var cultures = GetCulturesToPublish(writable, content);
        var result = content switch {
            IContent document => _contentService.SaveAndPublish(document, cultures),
            IElement element => _elementService.SaveAndPublish(element, cultures),
            var other => throw new InvalidOperationException($"Cannot publish content of type '{other.GetType()}'.")
        };

        var invalidProperties = GetInvalidPropertyMessages(result.InvalidProperties ?? []);
        return ToSaveResult(result.Success, result.Result.ToString(), result.EventMessages, invalidProperties);
    }

    // Umbraco rejects the "*" wildcard: invariant content publishes with no cultures, and variant content needs each
    // culture named, so without a writable culture every culture the item has a name in is published.
    private static string[] GetCulturesToPublish(CodeFirstWritableContent writable, IPublishableContentBase content) {
        if(!content.ContentType.VariesByCulture()) {
            return [];
        }

        return writable.Culture is null ? [.. content.AvailableCultures] : [writable.Culture];
    }

    // Mirrors SaveAndPublish: the writable model's culture plus invariant properties, or every culture.
    private CultureImpact GetCultureImpact(CodeFirstWritableContent writable, IPublishableContentBase content) {
        if(!content.ContentType.VariesByCulture()) {
            return _cultureImpactFactory.ImpactInvariant();
        }

        return writable.Culture is null
            ? _cultureImpactFactory.ImpactAll()
            : _cultureImpactFactory.ImpactExplicit(writable.Culture, includeInvariantForVariant: true);
    }

    private static IEnumerable<string> GetInvalidPropertyMessages(IEnumerable<IProperty> properties) =>
        properties.Select(property => $"Invalid property: {property.Alias}");

    private static IPublishableContentBase GetContent(CodeFirstWritableContent writable) {
        if(writable.Values is not UmbracoContentValues values) {
            throw new InvalidOperationException(
                $"The writable model for '{writable.Values.ContentTypeAlias}' was not created by {nameof(CodeFirstContentEditor)}.");
        }

        return values.Content;
    }

    private static CodeFirstSaveResult ToSaveResult(bool success, string status, EventMessages? eventMessages, IEnumerable<string> extraMessages) {
        var messages = (eventMessages?.GetAll() ?? [])
            .Select(message => $"{message.Category}: {message.Message}")
            .Concat(extraMessages)
            .ToArray();
        return new CodeFirstSaveResult(success, status, messages);
    }
}
