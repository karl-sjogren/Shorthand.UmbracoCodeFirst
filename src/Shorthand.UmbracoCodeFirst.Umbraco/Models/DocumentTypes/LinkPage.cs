using Shorthand.UmbracoCodeFirst.Attributes;
using Shorthand.UmbracoCodeFirst.Umbraco.Models.DataTypes;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Models.DocumentTypes;

[UCFDocument("Link Page", Icon = UmbracoIcons.Link, AllowAsRoot = true)]
[UCFDescription("Links to other pages; covers the picker values of writable models.")]
public partial class LinkPage {
    [UCFProperty("Related page", CodeFirstDocumentPickerDataType.Alias)]
    public partial IPublishedContent? RelatedPage { get; }

    [UCFProperty("Related pages", CodeFirstTreePickerDataType.Alias, SortOrder = 1)]
    public partial IEnumerable<IPublishedContent>? RelatedPages { get; }
}
