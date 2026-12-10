---
sidebar_position: 8
title: "Compositions"
---

# Compositions

Every page needs the same SEO fields. Instead of declaring them three times, this step declares them
once in an **SEO** composition and adds it to the Start Page, the Blog and the Blog Post.

## Declare the composition

A composition is an ordinary Document Type. Nothing marks it as a composition; it becomes one when
another type composes it:

```csharp snippet="Site/Models/Documents/SeoComposition.cs#seo-composition" title="Models/Documents/SeoComposition.cs"
```

`UCFFolderPath("Compositions")` keeps it apart from the page types in the backoffice. It is not
allowed at the root or below any other type, so editors cannot create content with it directly.

## Compose it

Add `UCFComposite` with the composition's class to each type that should have the fields. It can be
repeated to compose several types:

```csharp snippet="Site/Models/Documents/BlogPost.cs#blog-post-class" title="Models/Documents/BlogPost.cs"
```

The Start Page and the Blog have the same `[UCFComposite(typeof(SeoComposition))]` line, as shown on
the previous pages.

C# inheritance is not used for this on purpose: Umbraco types can be composed of several other types,
which a C# class cannot inherit from, and the composed types keep their own identity in Umbraco.

## What the generator adds

Because `SeoComposition` is composed by other types in the same project, the generator also creates
an interface for it, named after the class with an `I` prefix:

```csharp
public partial interface ISeoComposition : IPublishedContent {
    string? CanonicalUrl { get; }
    string? SeoDescription { get; }
    string? SeoTitle { get; }
}
```

`SeoComposition` and every type that composes it implement `ISeoComposition`, and the composing models
get the composed properties as well. So `BlogPost` has `SeoTitle`, and code that only cares about SEO
can take any `ISeoComposition`, for example a partial view for the `<head>` of every page. The
`PropertyAliases` class of a composing type also contains the composed properties' aliases.

## Run the site

Restart the site. **Settings > Document Types > Compositions > SEO** exists, and the Start Page, Blog
and Blog Post list it under **Compositions** in the Document Type editor. Each of them has a new
**SEO** tab with the three fields.

![The Compositions dialog of the Blog Post Document Type with SEO selected](/img/screenshots/document-type-compositions.png)

## Gotchas

- **Same kind only.** A Document Type composes Document Types, an Element Type composes Element
  Types, a Media Type Media Types and a Member Type Member Types. [UCF110](../analyzers/ucf110.md)
  reports a mismatch, [UCF106](../analyzers/ucf106.md) a target that is not a code-first type, and
  [UCF107](../analyzers/ucf107.md) duplicates and cycles. Media Types use a composition on the
  [Media Types and Member Types](media-and-member-types.md) page.
- **Compositions are synchronized first.** A composed type is always created before the types that
  compose it.
- **Removing a composition from code does not remove it from the type.** Removing a composition in
  Umbraco deletes the content stored in its properties on every item of that type, so synchronization
  leaves it in place. The [cleanup](backoffice-and-cleanup.md) action lists it and removes it only
  when you confirm. Compositions added by hand in the backoffice are never removed.
- **Same project only for generated members.** The interface and composed properties are generated
  only when both types are declared in the same project.

See [`UCFComposite`](../api/attributes/ucf-composite.md) and
[The source generator](../how-it-works/source-generator.md).

Next: [Templates](templates.md).
