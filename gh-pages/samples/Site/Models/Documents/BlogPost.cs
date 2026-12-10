// <snippet:blog-post>
using MySite.Models.DataTypes;
using Shorthand.UmbracoCodeFirst;
using Shorthand.UmbracoCodeFirst.Attributes;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Blocks;
using UmbracoConstants = Umbraco.Cms.Core.Constants;

namespace MySite.Models.Documents;

// <snippet:blog-post-class>
[UCFDocument(
    "Blog Post",
    Icon = UmbracoIcons.Article,
    Variations = "Culture",
    DefaultTemplateAlias = UmbracoTemplates.BlogPost,
    AllowedTemplateAliases = [UmbracoTemplates.BlogPost])]
[UCFComposite(typeof(SeoComposition))]
[UCFHistoryCleanup(KeepAllVersionsNewerThanDays = 7, KeepLatestVersionPerDayForDays = 90)]
[UCFDescription("A post in the blog.")]
[UCFFolderPath("Pages")]
public partial class BlogPost {
    // </snippet:blog-post-class>
    // <snippet:blog-post-content>
    [UCFProperty(
        "Title",
        HeadingDataType.Alias,
        Mandatory = true,
        MandatoryMessage = "Every post needs a title.",
        Variations = "Culture")]
    [ContentTab]
    public partial string? Title { get; }

    [UCFProperty("Summary", SummaryDataType.Alias, SortOrder = 1, Variations = "Culture")]
    [UCFDescription("Shown in the blog listing and in search results.")]
    [ContentTab]
    public partial string? Summary { get; }

    [UCFProperty("Main image", ImagePickerDataType.Alias, SortOrder = 2)]
    [ContentTab]
    public partial MediaWithCrops? MainImage { get; }

    [UCFProperty("Body", ContentBlocksDataType.Alias, SortOrder = 3, Variations = "Culture", LabelOnTop = true)]
    [ContentTab]
    public partial BlockListModel? Body { get; }
    // </snippet:blog-post-content>

    // <snippet:blog-post-tagline>
    [UCFProperty("Tagline", TaglineDataType.Alias, SortOrder = 4, Variations = "Culture")]
    [UCFDescription("Shown under the title. Stuck? Ask for a suggestion.")]
    [ContentTab]
    public partial string? Tagline { get; }
    // </snippet:blog-post-tagline>

    // <snippet:blog-post-settings>
    [UCFProperty("Publish date", DateDataType.Alias, Mandatory = true)]
    [SettingsTab]
    [PublishingGroup]
    public partial DateTime PublishDate { get; }

    [UCFProperty("Tags", BlogTagsDataType.Alias, SortOrder = 1)]
    [SettingsTab]
    [PublishingGroup]
    public partial IEnumerable<string>? Tags { get; }

    [UCFProperty("Reading time", ReadingTimeDataType.Alias, SortOrder = 2)]
    [UCFDescription("In minutes.")]
    [SettingsTab]
    [PublishingGroup]
    public partial int ReadingTime { get; }

    // An existing Umbraco data type, referenced by its key instead of a code-first alias.
    [UCFProperty("Hide from listing", DataTypeKey = UmbracoConstants.DataTypes.Guids.Checkbox)]
    [SettingsTab]
    [UCFGroup("Visibility", 20)]
    public partial bool HideFromListing { get; }
    // </snippet:blog-post-settings>
}
// </snippet:blog-post>
