using Shorthand.UmbracoCodeFirst.Contracts;
using Umbraco.Cms.Core.Models;
using Umbraco.Extensions;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Editing;

/// <summary>
/// The stored values of an Umbraco document or element. Values go through <see cref="IContentBase.GetValue{TValue}"/>
/// and <see cref="IContentBase.SetValue"/>, so Umbraco's own value conversion applies.
/// </summary>
public sealed class UmbracoContentValues : ICodeFirstContentValues {
    public UmbracoContentValues(IPublishableContentBase content) {
        Content = content;
    }

    public IPublishableContentBase Content { get; }

    public Guid Key => Content.Key;

    public string ContentTypeAlias => Content.ContentType.Alias;

    public bool VariesByCulture => Content.ContentType.VariesByCulture();

    public string? GetName(string? culture) =>
        culture is null ? Content.Name : Content.GetCultureName(culture);

    public void SetName(string? name, string? culture) {
        if(culture is null) {
            Content.Name = name;
            return;
        }

        Content.SetCultureName(name, culture);
    }

    public T? GetValue<T>(string alias, string? culture, string? segment) =>
        Content.GetValue<T>(alias, culture, segment);

    public void SetValue(string alias, object? value, string? culture, string? segment) =>
        Content.SetValue(alias, value, culture, segment);
}
