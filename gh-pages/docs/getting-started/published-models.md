---
sidebar_position: 10
title: "Using the published models"
---

# Using the published models

The classes you declared are also the published models of the site: the generator completes them so
Umbraco can hand you a `BlogPost` instead of an untyped `IPublishedContent`. This step uses them in
views, a partial view and a controller.

## What the generator adds

For every `UCFDocument` and `UCFElementType` class the generator writes the other half of the partial
class. Shortened, the Blog Post looks like this:

```csharp
[PublishedModel("blogPost")]
public partial class BlogPost : PublishedContentModel, ISeoComposition {
    public static class PropertyAliases {
        public const string Title = "title";
        public const string PublishDate = "publishDate";
        // ...one constant per property, including the composed SEO properties.
    }

    public new const string ModelTypeAlias = "blogPost";

    public BlogPost(IPublishedContent content, IPublishedValueFallback publishedValueFallback)
        : base(content, publishedValueFallback) { ... }

    [ImplementPropertyType("title")]
    public partial string? Title => this.Value<string?>(_publishedValueFallback, "title");

    // Culture-variant properties also get a method that reads a specific culture.
    public string? GetTitle(string? culture = null, string? segment = null, Fallback fallback = default) => ...;
}
```

It follows the shape of Umbraco's Models Builder output, so the rest of Umbraco treats it the same
way: Element Types derive from `PublishedElementModel`, and Umbraco creates the right model for every
page and block. This is why Models Builder must be off (`ModelsMode` `Nothing`, see
[Installation](installation.md)).

You can open the exact generated code from the Code First page, see
[The backoffice page and cleanup](backoffice-and-cleanup.md).

## In views

A template declares its model with `@inherits UmbracoViewPage<BlogPost>` and reads typed properties:
`Model.Title` is a `string?`, `Model.PublishDate` a `DateTime`, `Model.Body` a `BlockListModel?`. The
full Blog Post view is on the [Templates](templates.md) page.

Blocks are rendered by checking the type of the block's content. This partial view renders any of
the content blocks. The rich text of a content block is an `IHtmlEncodedString`, so `@content.Text`
writes its HTML as it is, without `Html.Raw`:

```cshtml snippet="Site/Views/Partials/Block.cshtml#block-partial" title="Views/Partials/Block.cshtml"
```

The Start Page view renders the single hero block, the Block Grid with its areas, and the picked Site
settings element:

```cshtml snippet="Site/Views/StartPage.cshtml#start-page-view" title="Views/StartPage.cshtml"
```

## In a controller

The Blog lists its posts, newest first, and leaves out the hidden ones. That logic belongs in a
controller. Umbraco routes a page to a controller named after its Document Type alias, and
`CurrentPage` is already the generated model:

```csharp snippet="Site/Controllers/BlogIndexController.cs#blog-index-controller" title="Controllers/BlogIndexController.cs"
```

`Children<BlogPost>()` returns only children of that type, already as `BlogPost` models. The view
model derives from `ContentModel`, so the Blog template can use it while the master template still
sees the page:

```cshtml snippet="Site/Views/BlogIndex.cshtml#blog-index-view" title="Views/BlogIndex.cshtml"
```

## Property aliases in code

Every code-first type gets a `PropertyAliases` class with one constant per property:
`BlogPost.PropertyAliases.PublishDate` is `"publishDate"`. Use it wherever you need an alias as a
string, such as in Examine queries or in property value converters. Where a constant is not required,
`CodeFirstHelper<BlogPost>.Alias(post => post.PublishDate)` returns the same alias from an
expression, which survives a property rename refactoring. The
[collection](collections-and-history-cleanup.md) on the Blog uses both.

## Gotchas

- **Media and Member Types have no published model.** They get `PropertyAliases`, but you read them
  through Umbraco's own APIs. See [Media Types and Member Types](media-and-member-types.md).
- **Do not implement the properties.** The `partial` property declarations are yours, the
  implementation is generated. A property with a body of its own does not compile.
- **Values are converted at runtime.** The generated property calls `Value<T>()` with the CLR type you
  declared. The analyzers check that the type matches what the editor returns, but for editors they
  do not know, a wrong type shows up as `null` or a default value when the page renders.
- **Generated aliases in attributes.** A generated `PropertyAliases` constant cannot be used in a
  code-first attribute of the same project, because the generator cannot read its own output;
  [UCF117](../analyzers/ucf117.md) reports it and offers to use the alias string instead.

See [The source generator](../how-it-works/source-generator.md) and
[Generated constants](../api/generated-constants.md).

Next: [Media Types and Member Types](media-and-member-types.md).
