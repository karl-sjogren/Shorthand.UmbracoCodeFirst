namespace Shorthand.UmbracoCodeFirst.Contracts;

/// <summary>
/// The stored values of one content item, as a writable model reads and changes them. The Backoffice package
/// implements this over Umbraco's <c>IContent</c> and <c>IElement</c>.
/// </summary>
public interface ICodeFirstContentValues {
    Guid Key { get; }

    string ContentTypeAlias { get; }

    bool VariesByCulture { get; }

    string? GetName(string? culture);

    void SetName(string? name, string? culture);

    T? GetValue<T>(string alias, string? culture, string? segment);

    void SetValue(string alias, object? value, string? culture, string? segment);
}
