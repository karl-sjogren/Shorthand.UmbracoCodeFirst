using Shorthand.UmbracoCodeFirst.Editing;

namespace Shorthand.UmbracoCodeFirst.Contracts;

/// <summary>
/// Gets, creates and saves content through the generated <c>Writable</c> models, for example
/// <c>editor.Get&lt;BlogPost.Writable&gt;(key, "en-US")</c>.
/// </summary>
public interface ICodeFirstContentEditor {
    /// <summary>
    /// Gets a writable model for the content item with <paramref name="key"/>, or <see langword="null"/> when there
    /// is no such item or it is of another content type.
    /// </summary>
    /// <param name="culture">The culture that culture-variant properties and the name are read and written in.</param>
    TWritable? Get<TWritable>(Guid key, string? culture)
        where TWritable : CodeFirstWritableContent, ICodeFirstWritable<TWritable>;

    /// <summary>
    /// Creates a new, unsaved content item, or returns <see langword="null"/> when the content type or the parent
    /// does not exist.
    /// </summary>
    /// <param name="parentKey">The parent document or element folder; <see langword="null"/> creates it at the root.</param>
    /// <param name="culture">The culture that culture-variant properties and the name are read and written in.</param>
    TWritable? Create<TWritable>(string name, Guid? parentKey, string? culture)
        where TWritable : CodeFirstWritableContent, ICodeFirstWritable<TWritable>;

    CodeFirstSaveResult Save(CodeFirstWritableContent writable);

    /// <summary>
    /// Validates the item like publishing does (mandatory, regex and editor validation) and saves it only when it
    /// is valid; otherwise returns a failed result with status <c>PropertyValidationError</c> and the invalid
    /// properties. Validates <see cref="CodeFirstWritableContent.Culture"/> and invariant properties when the
    /// content type varies by culture and a culture is set, otherwise every culture.
    /// </summary>
    CodeFirstSaveResult SaveValidated(CodeFirstWritableContent writable);

    /// <summary>
    /// Saves and publishes the item. When the content type varies by culture, publishes
    /// <see cref="CodeFirstWritableContent.Culture"/>, or every culture the item has a name in when it is not set.
    /// </summary>
    CodeFirstSaveResult SaveAndPublish(CodeFirstWritableContent writable);
}
