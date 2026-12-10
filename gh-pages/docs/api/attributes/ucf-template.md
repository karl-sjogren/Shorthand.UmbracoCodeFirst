---
sidebar_position: 17
title: "UCFTemplate"
---

# UCFTemplate

`UCFTemplateAttribute` declares a Template. Unlike the other attributes it is not placed on a C# class
but on a Razor view, with the `@attribute` directive. The view file becomes the Template's content, and
the generator adds a constant to [`UmbracoTemplates`](../generated-constants.md#umbracotemplates) so
Document Types can reference it.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFTemplateAttribute(string name) : Attribute
```

- Targets: Razor views (`.cshtml`) in the views directory, through `@attribute [UCFTemplate("Name")]`.
  Razor compiles the directive onto the generated view class.
- `AllowMultiple`: `false`, one per view. Inherited: no. Sealed: yes.

## Constructor

```csharp
public UCFTemplateAttribute(string name)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The Template name shown in the backoffice. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The Template name, from the constructor. |

## Behaviour

- **Discovery.** The generator reads the `.cshtml` files under the views directory (see
  [MSBuild properties](../msbuild.md)) as additional files. It looks for the directive on a single line,
  written as `UCFTemplate`, `UCFTemplateAttribute`, with the `Shorthand.UmbracoCodeFirst.Attributes.`
  namespace or with `global::`. The name must be a non-empty string literal. Directives inside Razor or
  HTML comments are ignored. Views without the directive are not Templates.
- **Alias.** The alias comes from the file path, not the name: the path relative to the views directory
  without the extension, with folders joined by `_`. `Views/Article.cshtml` is `Article` and
  `Views/Blog/Post.cshtml` is `Blog_Post`. Each path segment must start with a letter and contain
  only letters, digits and underscores, and the alias can be at most 100 characters.
- **Constants.** `UmbracoTemplates` (namespace `Shorthand.UmbracoCodeFirst`) gets a constant per view,
  with nested static classes for folders: `UmbracoTemplates.Article`, `UmbracoTemplates.Blog.Post`.
- **Synchronization.** Templates synchronize after Languages and before Data Types. The Template's content
  is the view file; the Template is updated when the file's hash or the Template name changes. An
  existing Template with the same alias that code first did not create is skipped.
- **Master Template.** The master Template is taken from the view's `Layout` assignment. A file name
  without a folder (`"Layout.cshtml"` or `"Layout"`) is the alias. A path is resolved the way Razor
  resolves it: `~/` and `/` from the application root, anything else from the folder of the view.
  The result, relative to the views directory, gives the alias the same way as for a view:
  `"~/Views/Shared/SectionLayout.cshtml"` and, from a root view, `"Shared/SectionLayout.cshtml"` both
  give `Shared_SectionLayout`, and `"../Layout.cshtml"` from `Views/Shared` gives `Layout`. A path
  outside the views directory gives no master Template. A master Template that is not a code-first
  Template is [UCF148](../../analyzers/ucf148.md), and layouts that lead back to the Template are
  [UCF149](../../analyzers/ucf149.md). Umbraco cannot read paths, so Code First
  resolves them for it when the Template is saved; after an edit of the content in the backoffice, a
  relative path is resolved from the views directory instead of the view's folder.
- **Turning it off.** Set the MSBuild property `UmbracoCodeFirstGenerateTemplates` to `false` in projects
  that should not declare Templates.

## Diagnostics

- [UCF120](../../analyzers/ucf120.md) Invalid template declaration
- [UCF121](../../analyzers/ucf121.md) Duplicate template alias
- [UCF122](../../analyzers/ucf122.md) Duplicate template constant
- [UCF124](../../analyzers/ucf124.md) Multiple code-first registries
- [UCF147](../../analyzers/ucf147.md) Unknown template alias
- [UCF148](../../analyzers/ucf148.md) Template layout is not a code-first template
- [UCF149](../../analyzers/ucf149.md) Template layout cycle

## Example

```cshtml snippet="Reference/Views/Article.cshtml#template" title="Views/Article.cshtml"
```

```cshtml snippet="Reference/Views/Layout.cshtml#layout" title="Views/Layout.cshtml"
```

A master Template in a folder, which itself uses `Layout`, and a view that uses it with an
app-relative path:

```cshtml snippet="Reference/Views/Shared/SectionLayout.cshtml#section-layout" title="Views/Shared/SectionLayout.cshtml"
```

```cshtml snippet="Reference/Views/Guide.cshtml#guide" title="Views/Guide.cshtml"
```

The generated constants:

```csharp title="UmbracoTemplates.g.cs"
namespace Shorthand.UmbracoCodeFirst;

public static class UmbracoTemplates {
    public const string Article = "Article";
    public const string Guide = "Guide";
    public const string Layout = "Layout";

    public static class Shared {
        public const string SectionLayout = "Shared_SectionLayout";
    }
}
```

In the backoffice, **Site Layout** is the master Template of **Article** and **Section Layout**, and
**Section Layout** is the master Template of **Guide**.
