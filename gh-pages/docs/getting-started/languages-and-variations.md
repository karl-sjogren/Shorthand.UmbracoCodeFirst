---
sidebar_position: 13
title: "Languages and variations"
---

# Languages and variations

The company also sells in Sweden, so the site gets Swedish content next to English. This step
declares the two Languages and explains the `Variations = "Culture"` lines you have been writing
since the first Document Type.

## Declare the Languages

Each Language is a partial class with `UCFLanguage`. Its first argument is the ISO code, not a
display name:

```csharp snippet="Site/Models/Languages/Languages.cs#languages" title="Models/Languages/Languages.cs"
```

- **`IsDefault`** makes English the default language.
- **`Name`** sets the display name. Without it, the culture's English name ("Swedish (Sweden)" for
  `sv-SE`) is used when the Language is created; it is not updated afterwards.
- **`FallbackLanguage`** points at another `UCFLanguage` class. When a Swedish value is missing and a
  view asks for a fallback, the English value is used.
- **`IsMandatory`** (not used here) requires content in the language before a page can be published.

The generator adds an `IsoCode` constant, so code uses `Swedish.IsoCode` instead of repeating
`"sv-SE"`.

The Umbraco installer already created **English (United States)** (`en-US`). Declaring `en-US` takes
it over instead of creating a second one, and the declared settings are applied to it. `English`
does not set `IsMandatory`, so the installer's language stays optional.

## Vary content by culture

A property can only hold one value per language when both the property and its type vary by
culture. The Blog Post does both:

```csharp snippet="Site/Models/Documents/BlogPost.cs#blog-post-content" title="Models/Documents/BlogPost.cs"
```

The class has `Variations = "Culture"`, and so do `Title`, `Summary` and `Body`. `MainImage` and the
settings properties do not set it, so they are shared by both languages: a post has one publish date
and one image, but a title and body per language. The Start Page, the Blog and the SEO composition
vary by culture the same way.

`Variations` takes `Invariant`, `Culture`, `Segment` or `CultureAndSegment`, or a comma-separated
combination. When you leave it out, the setting in Umbraco is not changed, so a type created without
it stays invariant until you set it.

## Read a specific culture

A generated property such as `Model.Title` reads the culture of the current request. Every property
that varies also gets a `Get` method that reads a specific culture and segment, with an optional
fallback. The Blog Post view uses it to show the Swedish title under the English one:

```cshtml snippet="Site/Views/BlogPost.cshtml#culture-accessor" title="Views/BlogPost.cshtml"
```

`GetTitle(culture, segment, fallback)` takes all three arguments optionally. Composed properties get
the method too, so `Model.GetSeoTitle(Swedish.IsoCode)` works on a Blog Post.

## Run the site

Restart the site. **Settings > Languages** shows English as the default and Svenska with English as
its fallback. The **Languages** tab of the Code First page shows both with their ISO code, default,
mandatory and fallback settings.

![The Languages tab on the Code First page](/img/screenshots/code-first-languages.png)

Open a Blog Post in **Content**: a language picker appears at the top, and the title, summary and
body can be filled in per language while the image and settings are shared.

![A Blog Post in the content editor with the language picker open](/img/screenshots/content-language-picker.png)

To serve both languages, add a domain per language to the Start Page with **Culture and Hostnames**,
for example `example.com` for English and `example.com/sv` for Swedish.

## Gotchas

- **A property cannot vary more than its type.** [UCF127](../analyzers/ucf127.md) reports a property
  with `Variations = "Culture"` on an invariant type; its code fixes set the variation on the type or
  remove it from the property. [UCF126](../analyzers/ucf126.md) reports an unknown value.
- **Changing variation on existing content** is a change to the stored data. Umbraco moves values
  between the invariant and culture-specific slots when you switch, so try it on a copy of the
  database first.
- **Existing Languages are adopted.** A Language that already exists with the declared ISO code, for
  example one added in the backoffice, is taken over: its mandatory setting and fallback are replaced
  by the declared ones. Its name only changes when `Name` is set.
- **The default is only ever moved.** `IsDefault = true` makes the Language the default. Leaving it
  out never takes the default away from a Language.
- **Languages are never deleted**, not even by the cleanup action, and Languages that are not
  declared in code are left alone.
- [UCF128](../analyzers/ucf128.md) reports duplicate ISO codes, several defaults, an invalid fallback,
  an unknown culture or an empty name.

See [`UCFLanguage`](../api/attributes/ucf-language.md).

Next: [Webhooks](webhooks.md).
