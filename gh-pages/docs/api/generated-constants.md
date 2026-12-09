---
sidebar_position: 7
title: "Generated constants"
---

# Generated constants

Code First generates constants so declarations reference each other by symbol instead of by string. Some
are generated from your declarations by the source generator; others ship with the package. Of those,
`UmbracoIcons`, `UmbracoEditors` and the Tiptap classes are generated from catalogs of Umbraco's own
lists when the package is built, and `UmbracoWebhookEvents` and `UmbracoCodeEditorLanguages` are
maintained by hand.

| Constant | Namespace | Generated from |
| -------- | --------- | -------------- |
| `<DataType>.Alias` | yours | each [`UCFDataType`](attributes/ucf-data-type.md) class |
| `<Model>.ModelTypeAlias` | yours | each Document and Element Type (in its published model) |
| `<Model>.PropertyAliases` | yours | each Document, Element, Media and Member Type that has properties |
| `<Language>.IsoCode` | yours | each [`UCFLanguage`](attributes/ucf-language.md) class |
| `UmbracoTemplates` | `Shorthand.UmbracoCodeFirst` | [`UCFTemplate`](attributes/ucf-template.md) views in your project |
| `UmbracoIcons` | `Shorthand.UmbracoCodeFirst` | Umbraco's icon list (package) |
| `UmbracoWebhookEvents` | `Shorthand.UmbracoCodeFirst.Metadata` | Umbraco's webhook event aliases (package, maintained by hand) |
| `UmbracoEditors` | `Shorthand.UmbracoCodeFirst.PropertyEditors` | the editor catalog (package); see [Property editors](property-editors.md) |
| `TiptapToolbar`, `TiptapExtension`, `TiptapStatusbar` | `Shorthand.UmbracoCodeFirst.PropertyEditors` | Umbraco's Tiptap aliases (package); see [Rich text](block-editors.md#rich-text-editor) |
| `UmbracoCodeEditorLanguages` | `Shorthand.UmbracoCodeFirst.PropertyEditors` | the code editor languages (package, maintained by hand) |

## Data Type Alias

Every `UCFDataType` class gets a `public const string Alias` in a `<Type>.DataType.g.cs` file, where
`<Type>` is the fully qualified class name with every character that is not a letter or digit replaced
by `_` (such as `global__MySite_Models_TextDataType.DataType.g.cs`; the listings below show short
names). Use it in
[`UCFProperty`](attributes/ucf-property.md):

```csharp title="TextDataType.DataType.g.cs"
public partial class TextDataType {
    public const string Alias = "text";
}
```

## Property aliases

Every content type with at least one property gets a nested `PropertyAliases` class with one constant per
property, named after the C# property and holding the Umbraco alias; a type without properties gets no
`PropertyAliases` class. Document and Element Types include properties from compositions.
Media and Member Types, which have no published model, get only this class, in a `<Type>.PropertyAliases.g.cs`
file:

```csharp title="DocumentFile.PropertyAliases.g.cs"
public partial class DocumentFile {
    public static class PropertyAliases {
        public const string Summary = "summary";
    }
}
```

A class that already declares a member named `PropertyAliases` is [UCF116](../analyzers/ucf116.md). The
constants are only generated for public, top-level, non-generic classes; any other declaration class is
[UCF135](../analyzers/ucf135.md). The generator cannot read its own
`PropertyAliases` constants, so they cannot be used in code-first attribute arguments of the same project
([UCF117](../analyzers/ucf117.md)); use them in your code instead.

`CodeFirstHelper<T>.Alias(x => x.Property)` returns the same value at runtime from a lambda. It only accepts
a direct property marked with `UCFProperty`, or one generated on the model from a composition, and throws
otherwise; [UCF143](../analyzers/ucf143.md) reports other selectors at compile time:

```csharp snippet="Reference/Services/SynchronizationExamples.cs#helper" title="Services/SynchronizationExamples.cs"
```

## Published models

Document and Element Types become Umbraco published models in a `<Type>.PublishedModel.g.cs` file. For the
`ArticlePage` example on the [`UCFDocument`](attributes/ucf-document.md) page the generator produces
(attributes trimmed):

```csharp title="ArticlePage.PublishedModel.g.cs"
[PublishedModel("articlePage")]
public partial class ArticlePage : PublishedContentModel {
    public static class PropertyAliases {
        public const string PublishDate = "publishedOn";
        public const string Title = "title";
    }

    public new const string ModelTypeAlias = "articlePage";
    public new const PublishedItemType ModelItemType = PublishedItemType.Content;

    public new static IPublishedContentType GetModelContentType(IPublishedContentTypeCache contentTypeCache) => ...;
    public static IPublishedPropertyType GetModelPropertyType<TValue>(
        IPublishedContentTypeCache contentTypeCache, Expression<Func<ArticlePage, TValue>> selector) => ...;

    private readonly IPublishedValueFallback _publishedValueFallback;

    public ArticlePage(IPublishedContent content, IPublishedValueFallback publishedValueFallback)
        : base(content, publishedValueFallback) {
        _publishedValueFallback = publishedValueFallback;
    }

    /// <summary>Published On</summary>
    [ImplementPropertyType("publishedOn")]
    public partial DateTime? PublishDate => this.Value<DateTime?>(_publishedValueFallback, "publishedOn");

    /// <summary>Title</summary>
    [ImplementPropertyType("title")]
    public partial string? Title => this.Value<string?>(_publishedValueFallback, "title");

    /// <summary>Gets Title for a specific culture and segment.</summary>
    public string? GetTitle(string? culture = null, string? segment = null, Fallback fallback = default)
        => this.Value<string?>(_publishedValueFallback, "title", culture, segment, fallback);
}
```

- Document Types derive from `PublishedContentModel`, Element Types from `PublishedElementModel` (with an
  `IPublishedElement` constructor and `PublishedItemType.Element`).
- The constructor belongs to the generator. A constructor of your own must chain to it with
  `: this(content, publishedValueFallback)` and must not compete with it; anything else is
  [UCF136](../analyzers/ucf136.md).
- Each `partial` property gets an implementation that reads the value with `Value<T>`. The XML summary is the
  property name, or `Name: description` with [`UCFDescription`](attributes/ucf-description.md).
- Properties whose `Variations` include culture or segment also get a `Get<Property>(culture, segment,
  fallback)` method; these are the culture accessors. Pass a Language's generated `IsoCode`:
  `page.GetTitle(Swedish.IsoCode)`.
- A composed type gets an interface `I<Name>` with its properties and a static
  `Get<Property>(I<Name> that, IPublishedValueFallback publishedValueFallback, ...)` per property; composing models
  implement the interface and get the composed properties. See [`UCFComposite`](attributes/ucf-composite.md).
- Properties of a type the generator cannot express are [UCF001](../analyzers/ucf001.md).

Because the models carry `[PublishedModel]`, Umbraco's published model factory picks them up like Models
Builder models; set `ModelsMode` to `Nothing` (see [Configuration](configuration.md#models-builder-mode)).

## Language IsoCode

Every `UCFLanguage` class gets the normalized ISO code in a `<Type>.Language.g.cs` file:

```csharp title="Swedish.Language.g.cs"
public partial class Swedish {
    public const string IsoCode = "sv-SE";
}
```

## UmbracoTemplates

One constant per Template view, in nested static classes that follow the folders below the views
directory. The value is the Template alias (the path joined with `_`):

```csharp title="UmbracoTemplates.g.cs"
namespace Shorthand.UmbracoCodeFirst;

public static class UmbracoTemplates {
    public const string Article = "Article";

    public static class Blog {
        public const string Post = "Blog_Post";
    }
}
```

Constant and nested class names start with an uppercase letter at every level (`blog/post.cshtml`
gives `UmbracoTemplates.Blog.Post`). A member that would have the same name as its
enclosing class gets a `Template` prefix (a view named `UmbracoTemplates.cshtml` becomes
`TemplateUmbracoTemplates`). Two views that would produce the same constant are
[UCF122](../analyzers/ucf122.md).

## UmbracoIcons

`UmbracoIcons` has a constant for each of Umbraco's built-in backoffice icons. The name is the icon name
without the `icon-` prefix, in PascalCase: `icon-alert-alt` is `UmbracoIcons.AlertAlt`, `icon-document` is
`UmbracoIcons.Document`. Names that would start with a digit or clash with a C# keyword get an `Icon`
prefix. Use the constants for `Icon` on the type attributes.

## UmbracoWebhookEvents

`UmbracoWebhookEvents` mirrors Umbraco's `Constants.WebhookEvents.Aliases`, so webhook declarations do not
need an Umbraco reference. The list is maintained by hand, and a test checks it against Umbraco's. It has 87 constants of four event types: content, element, media and
"other" (members, users, Data Types, Languages and the rest), for example `ContentPublish` (`Umbraco.ContentPublish`), `MediaSave` and `ElementPublish`. The
XML documentation of each constant says whether the event can be limited to content types.

Only content publish, unpublish and delete, media save and delete, and element publish, unpublish and delete
are registered by Umbraco by default. Register other events with `builder.WebhookEvents()` in a composer.
See [`UCFWebhook`](attributes/ucf-webhook.md).

## Tiptap and code editor constants

- `TiptapToolbar`: toolbar button aliases, such as `TiptapToolbar.Bold` (`Umb.Tiptap.Toolbar.Bold`).
- `TiptapExtension`: extension aliases, such as `TiptapExtension.WordCount`.
- `TiptapStatusbar`: status bar item aliases, such as `TiptapStatusbar.WordCount`.
- `UmbracoCodeEditorLanguages`: `CSharp`, `Css`, `Html`, `JavaScript`, `Json`, `Markdown`, `Razor` and
  `TypeScript`, for `UmbracoEditors.CodeEditor.Configuration.Language`.
