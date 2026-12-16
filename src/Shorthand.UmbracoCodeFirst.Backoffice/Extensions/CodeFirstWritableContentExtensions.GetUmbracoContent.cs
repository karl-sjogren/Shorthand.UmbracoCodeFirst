using Shorthand.UmbracoCodeFirst.Backoffice.Editing;
using Shorthand.UmbracoCodeFirst.Editing;
using Umbraco.Cms.Core.Models;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Extensions;

public static partial class CodeFirstWritableContentExtensions {
    /// <summary>
    /// Gets the Umbraco document or element a writable model wraps, for anything the model does not cover, or
    /// <see langword="null"/> when the model was not created by <c>ICodeFirstContentEditor</c>.
    /// </summary>
    public static IPublishableContentBase? GetUmbracoContent(this CodeFirstWritableContent writable) =>
        (writable.Values as UmbracoContentValues)?.Content;
}
