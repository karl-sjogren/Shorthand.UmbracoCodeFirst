---
sidebar_position: 9
title: "Templates"
---

# Templates

The pages have content but nothing renders them yet. In Umbraco a Template is a Razor view in the
`Views` folder that is registered in the backoffice and allowed on a Document Type. This step adds a
master template, a template per page type and an RSS feed as an alternative template for the blog.

## Mark a view as a Template

A view becomes a code-first Template when it has the `UCFTemplate` attribute. Add the attributes
namespace to `Views/_ViewImports.cshtml` once:

```cshtml snippet="Site/Views/_ViewImports.cshtml" title="Views/_ViewImports.cshtml"
```

The master template is a normal layout view with `RenderBody()`:

```cshtml snippet="Site/Views/BaseLayout.cshtml#base-layout" title="Views/BaseLayout.cshtml"
```

- The **name** passed to `UCFTemplate` is the Template's display name. It must be a non-empty string
  literal, and the `@attribute` directive must be on one line.
- The **alias** is the file name without extension, with its casing kept: `BaseLayout`. Every path
  segment must start with an ASCII letter and contain only ASCII letters, digits and underscores.
- Views without the attribute, such as partial views and the `_ViewImports` file, are left alone.

## Templates for the pages

Each page template sets `Layout` to the master template's file name:

```cshtml snippet="Site/Views/BlogPost.cshtml#blog-post-view" title="Views/BlogPost.cshtml"
```

The master template is read from the `Layout` line when the Template is synchronized, so
**Base Layout** shows as the master template of **Blog Post** in the backoffice. There is no attribute
setting for it. Removing the line, or setting `Layout = null`, clears the master template on the next
synchronization. A master template is synchronized before the templates that use it, whatever their
names. The master template can also live in a subfolder; see
[Master templates in folders](#master-templates-in-folders) below. The model and the Swedish title at the end are explained in the next steps. The
Start Page and the Blog have templates of their own,
`Views/StartPage.cshtml` and `Views/BlogIndex.cshtml`, which are shown on the
[next page](published-models.md) together with the models they render.

## A nested view: the RSS feed

Views can live in subfolders. The RSS feed for the blog is `Views/Blog/Rss.cshtml`:

```cshtml snippet="Site/Views/Blog/Rss.cshtml#rss-view" title="Views/Blog/Rss.cshtml"
```

A nested view gets a flattened alias, with the folders joined by underscores: `Blog_Rss`. Umbraco
renders the nested file itself; Code First does not copy it to `Views/Blog_Rss.cshtml`.

## Generated constants

The generator turns the marked views into constants in the `UmbracoTemplates` class (namespace
`Shorthand.UmbracoCodeFirst`). Root views become constants named after the file, with the first
letter upper-cased, and nested views become nested classes:

```csharp
public static class UmbracoTemplates {
    public const string BaseLayout = "BaseLayout";
    public const string BlogIndex = "BlogIndex";
    public const string BlogPost = "BlogPost";
    public const string StartPage = "StartPage";

    public static class Blog {
        public const string Rss = "Blog_Rss";
    }
}
```

## Allow the Templates on the Document Types

Registering a Template does not attach it to a Document Type. That is done on `UCFDocument`, with
the constants:

```csharp snippet="Site/Models/Documents/BlogIndex.cs#blog-index-class" title="Models/Documents/BlogIndex.cs"
```

`AllowedTemplateAliases` lists the Templates editors may choose, and `DefaultTemplateAlias` is the one
new content gets. The default must also be allowed; [UCF119](../analyzers/ucf119.md) reports it when
it is not, with a code fix that adds it. The Blog allows both its normal template and the RSS feed, so
`/blog?altTemplate=Blog_Rss` renders the feed.

## Run the site

Restart the site. **Settings > Templates** shows **Base Layout** with **Blog Index**, **Blog Post**
and **Start Page** below it, and **Blog RSS feed** at the root. On the **Code First** page the
**Templates** tab lists all five.

![The Templates tree under Settings, with Base Layout as master template](/img/screenshots/templates-tree.png)

Open a published blog post on the front end: it renders with the base layout.

## Master templates in folders

This site keeps its master template in the root of the views folder, but it can live in a subfolder,
such as `Views/Shared/Layout.cshtml` with the alias `Shared_Layout`. Point `Layout` at it with a path,
written the way Razor resolves it:

- **Relative**, such as `Layout = "Shared/Layout.cshtml"`. Razor looks for the file relative to the
  folder of the view that uses it, so this works from a view in the root of the views folder. From
  `Views/Blog/Post.cshtml`, write `"../Shared/Layout.cshtml"`.
- **App-relative**, such as `Layout = "~/Views/Shared/Layout.cshtml"`. This is the same from any
  folder.

Code First resolves the path the same way, removes `.cshtml` and joins the folders with `_`, so both
give the master template `Shared_Layout`. A plain file name without a folder, such as
`"BaseLayout.cshtml"`, is used as the alias directly, as Umbraco does. A path to a file outside the
views folder gives the Template no master template.

## Gotchas

- **Layout paths edited in the backoffice.** Umbraco itself does not understand a path in `Layout`.
  Code First recognizes the view by its content and uses the master template it resolved at build
  time. When the content was changed in the backoffice, it resolves the path again, but without the
  view's own folder: an app-relative path still works, and a relative path is resolved from the root
  of the views folder. A master template that is not a code-first Template is then not set.
- **Existing templates are not adopted.** A Template with the same alias that was created in the
  backoffice is reported as **Skipped** and left unchanged.
- **The view must exist.** A missing or empty view fails synchronization instead of creating an empty
  Template. Deploy the `.cshtml` files with the site, even when the views are precompiled; the
  package's build targets copy the views folder to the build and publish output for you.
- **Removing a Template from code** does not delete it or its view.
- [UCF120](../analyzers/ucf120.md) reports invalid directives and file names,
  [UCF121](../analyzers/ucf121.md) two views with the same alias (case-insensitive) and
  [UCF122](../analyzers/ucf122.md) aliases that would produce the same constant.

Views in a folder other than `Views`, and templates declared in a separate models project, are
configured with [MSBuild properties](../api/msbuild.md) and the `TemplateViewsDirectory` setting,
described in [Going to production](production.md). See
[`UCFTemplate`](../api/attributes/ucf-template.md) for the full rules.

Next: [Using the published models](published-models.md).
