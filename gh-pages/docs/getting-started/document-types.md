---
sidebar_position: 5
title: "Document Types"
---

# Document Types

With the Data Types in place, the site can declare its pages. This step adds the **Blog Post**
Document Type and introduces the **Blog** and **Start Page** types that hold it.

:::note[Code from later steps]
The classes on this page are shown as they are in the finished example site, so they use things that
later steps add: the `ContentTab`, `SettingsTab` and `PublishingGroup` attributes
([Tabs, groups and validation](layout-and-validation.md)), the `ImagePickerDataType` and
`ContentBlocksDataType` Data Types ([Element Types and blocks](element-types-and-blocks.md)),
`SeoComposition` ([Compositions](compositions.md)), the `UmbracoTemplates` constants
([Templates](templates.md)) and `BlogPostCollection` and `UCFHistoryCleanup`
([Collections and history cleanup](collections-and-history-cleanup.md)). If you are building along,
leave those lines out for now; the project does not compile with them until those steps are done.
:::

## The Blog Post

A Document Type is a partial class with `UCFDocument`. Each property is a partial, get-only C#
property with `UCFProperty`:

```csharp snippet="Site/Models/Documents/BlogPost.cs#blog-post-content" title="Models/Documents/BlogPost.cs (properties)"
```

- **`UCFProperty(name, dataTypeAlias)`** declares an Umbraco property. The alias is derived from the
  name (`"Main image"` becomes `mainImage`); set `Alias = "..."` to choose another one.
- **The Data Type** is referenced by its generated constant, such as `HeadingDataType.Alias`.
- **`SortOrder`** orders properties within their tab or group. Properties with the same sort order
  keep their declaration order, which [UCF153](../analyzers/ucf153.md) warns about;
  [UCF154](../analyzers/ucf154.md) suggests declaring properties in their sort order.
- **`Mandatory`** makes the property required, and **`MandatoryMessage`** replaces Umbraco's default
  message. A message without `Mandatory = true` has no effect, which
  [UCF130](../analyzers/ucf130.md) points out.
- **`LabelOnTop`** shows the label above the editor instead of beside it, which suits wide editors
  such as a Block List.
- **`UCFDescription`** sets the help text shown under the property name. On a class it sets the
  Document Type's description.
- **The CLR type** is the type of the published value. Pick the type the editor returns: `string` for
  text, `DateTime` for the date picker, `MediaWithCrops` for the single media picker,
  `IEnumerable<MediaWithCrops>` for the media picker (it returns a list even when it allows one item),
  `BlockListModel` for a
  Block List. [UCF109](../analyzers/ucf109.md) warns, with a code fix, when the type does not match
  what the editor returns.

`ContentTab`, `SettingsTab` and `PublishingGroup` place the properties on tabs and in groups. They are
covered in the [next step](layout-and-validation.md); `Variations = "Culture"` is covered in
[Languages and variations](languages-and-variations.md).

The rest of the class adds a few settings that are not about content:

```csharp snippet="Site/Models/Documents/BlogPost.cs#blog-post-settings" title="Models/Documents/BlogPost.cs (settings)"
```

**Hide from listing** does not use a code-first Data Type. `DataTypeKey` references an existing
Umbraco Data Type by its key instead, here the built-in **Checkbox**. Use it for Umbraco's own Data
Types or ones created in the backoffice. Code First never changes a Data Type it references by key,
and synchronization fails the Document Type if the key does not exist. A property must have exactly
one of a Data Type alias or a `DataTypeKey` ([UCF123](../analyzers/ucf123.md)).

### The class

This is the top of the class. It grows over the next steps, so it already contains lines for the
template, the SEO composition and history cleanup; each is explained on its own page:

```csharp snippet="Site/Models/Documents/BlogPost.cs#blog-post-class" title="Models/Documents/BlogPost.cs"
```

- **`Icon`** takes an Umbraco icon alias. The `UmbracoIcons` class (namespace
  `Shorthand.UmbracoCodeFirst`) has a constant for every built-in icon, so `UmbracoIcons.Article` is
  `"icon-article"`.
- **The alias** of the Document Type is derived from the name: `"Blog Post"` becomes `blogPost`.
- **`UCFFolderPath("Pages")`** puts the Document Type in a **Pages** folder under
  **Settings > Document Types**.

## Where pages can be created

Umbraco only lets editors create content where the Document Types allow it. The Start Page may be
created at the root of the content tree, the Blog below it, and Blog Posts below the Blog:

```csharp snippet="Site/Models/Documents/BlogIndex.cs#blog-index-class" title="Models/Documents/BlogIndex.cs"
```

- **`AllowedChildAliases`** lists the Document Types that may be created below this one, in the order
  the backoffice offers them. The generator adds a `ModelTypeAlias` constant to every Document Type,
  so `BlogPost.ModelTypeAlias` refers to the Blog Post without repeating its alias.
- **`Alias = "blogIndex"`** gives the Blog an alias other than the derived `blog`.
- **`AllowAsRoot = true`** on the Start Page lets it be created at the content root. It is shown in
  full on the [Element Types and blocks](element-types-and-blocks.md) page.

## Run the site

Restart the site. **Settings > Document Types** has a **Pages** folder with **Blog Post** and
**Blog** (and **Start Page**, once you add it on the
[Element Types and blocks](element-types-and-blocks.md) page). Open the Blog Post: its properties are
there with their names, descriptions, Data Types and mandatory settings.

![The Blog Post Document Type in the backoffice, Design view](/img/screenshots/document-type-blog-post.png)

On the **Code First** page, the **Document types** tab lists the types. Expand a row to see
its settings, tabs, groups and properties as the code declares them.

![An expanded Blog Post row on the Document types tab of the Code First page](/img/screenshots/code-first-document-type-expanded.png)

In **Content**, once the Start Page exists, you can create it at the root, a Blog below it and posts
below the Blog.

## What synchronization owns

Code First records the Document Types it creates and from then on keeps them in step with the code:
name, description, icon, permissions, allowed children, tabs, groups and the properties it declares.
It never touches a Document Type it did not create: if a type with the same alias already exists in
Umbraco, the code-first one is reported as **Skipped** and the existing type is left alone.

## Gotchas

- **Changing a property's Data Type does not convert its values.** It is only applied when the old and
  new Data Types store values the same way; otherwise synchronization fails that Document Type and
  you migrate the content yourself. See [Synchronization](../how-it-works/synchronization.md).
- **Removing a property from code does not delete it** or its content. The
  [cleanup](backoffice-and-cleanup.md) action removes obsolete properties after a preview.
- **A property needs a content type.** `UCFProperty` on a class without `UCFDocument`,
  `UCFElementType`, `UCFMedia` or `UCFMember` is reported by [UCF105](../analyzers/ucf105.md).
- **Unsupported CLR types** are reported by [UCF104](../analyzers/ucf104.md) and
  [UCF001](../analyzers/ucf001.md).

See [`UCFDocument`](../api/attributes/ucf-document.md),
[`UCFProperty`](../api/attributes/ucf-property.md) and
[`UCFDescription`](../api/attributes/ucf-description.md) for every option, and
[Aliases and naming](../how-it-works/aliases-and-naming.md) for how aliases are derived.

Next: [Tabs, groups and validation](layout-and-validation.md).
