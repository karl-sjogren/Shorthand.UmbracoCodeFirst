using Shorthand.UmbracoCodeFirst;
using Shorthand.UmbracoCodeFirst.Attributes;

namespace MyProject.Models;

// <snippet:keyed-element-type>
// Block content stores the Element Type's key, so a fixed key lets that content move between environments.
[UCFElementType("Testimonial", Icon = UmbracoIcons.Quote, Key = "3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d")]
public partial class Testimonial {
    [UCFProperty("Quote", LongTextDataType.Alias, Mandatory = true)]
    public partial string? Quote { get; }

    [UCFProperty("Author", TextDataType.Alias)]
    public partial string? Author { get; }
}
// </snippet:keyed-element-type>
