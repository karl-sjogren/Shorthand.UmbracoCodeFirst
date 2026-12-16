using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Editing;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Extensions;

public static partial class ICodeFirstContentEditorExtensions {
    /// <summary>Gets a writable model for the item behind a published model, for example <c>editor.Get&lt;BlogPost.Writable&gt;(Model, "en-US")</c>.</summary>
    public static TWritable? Get<TWritable>(this ICodeFirstContentEditor editor, IPublishedElement published, string? culture)
            where TWritable : CodeFirstWritableContent, ICodeFirstWritable<TWritable> =>
        editor.Get<TWritable>(published.Key, culture);
}
