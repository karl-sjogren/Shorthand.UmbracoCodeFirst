---
sidebar_position: 1
title: Getting started
slug: /getting-started
---

# Getting started

:::warning[Experimental]
Shorthand.UmbracoCodeFirst is an experiment, and the code is not production-ready. Expect breaking
changes, and expect that development may stop. Try it on sites where that is acceptable.
:::

This guide builds one small Umbraco 19 site from an empty project, step by step, and uses every
feature of Shorthand.UmbracoCodeFirst on the way. Each page adds something the site needs next,
shows the code, and explains what appears in the backoffice when you run the site.

## What you will build

A company website with a blog:

- a **Start Page** with a hero block, a Block Grid of content and a link to shared site settings;
- a **Blog** page that lists **Blog Posts** in a collection and also renders an RSS feed;
- **Blog Posts** with a title, summary, image, Block List body, tags, reading time and a publish date;
- an **SEO** composition shared by every page type;
- Element Types for the blocks, and a **Site settings** element in the element library;
- a **Photo** Media Type with crops and a credit, and a **Photo album** that lists photos;
- a **Customer** Member Type;
- Razor Templates with a master template;
- English and Swedish content;
- a Webhook that notifies a search service when a blog post is published.

All of it is declared in C#. When the site starts, the definitions are synchronized into Umbraco,
and the source generator gives you typed models to render them.

## How it fits together

You write partial classes with attributes. At compile time a Roslyn source generator reads them and
generates a definition registry, typed published models and constants. Analyzers check the
declarations while you type. When Umbraco starts, the registry is synchronized: Data Types,
Document Types and everything else are created or updated, but nothing is deleted. The
[How it works](../how-it-works/index.md) section explains each part in depth.

## The steps

1. [Installation](installation.md): create the project, add the package and configure it.
2. [Data Types](data-types.md): editors and their configuration.
3. [Custom property editors](custom-property-editors.md): Data Types for an editor you wrote.
4. [Document Types](document-types.md): pages and their properties.
5. [Tabs, groups and validation](layout-and-validation.md): arrange properties and check input.
6. [Element Types and blocks](element-types-and-blocks.md): Block List, Block Grid, single blocks,
   rich text, media and element pickers.
7. [Compositions](compositions.md): share properties between types.
8. [Templates](templates.md): Razor views, master templates and nested views.
9. [Using the published models](published-models.md): render content in views and controllers.
10. [Media Types and Member Types](media-and-member-types.md).
11. [Collections and history cleanup](collections-and-history-cleanup.md).
12. [Languages and variations](languages-and-variations.md): culture-variant content.
13. [Webhooks](webhooks.md): per-environment URLs and headers.
14. [The backoffice page and cleanup](backoffice-and-cleanup.md).
15. [Going to production](production.md).

The complete example site is in the repository under `gh-pages/samples/Site`. Every declaration and
view of the example site shown in this guide is taken from it, and it is compiled with the source
generator and analyzers on every build, so that code is code that builds. Generated code listings and
a few configuration fragments are written inline.

:::tip[Building along]
The code on each page is the finished version from the example site, so a class can already use
things that a later step introduces, such as a tab, a block Data Type or a Template. Either work in a
copy of `gh-pages/samples/Site`, or leave out the lines that refer to something you have not added
yet and put them back when you reach that step. This matters most on the
[Document Types](document-types.md) page, which lists what its classes borrow from later steps.
:::

Next: [Installation](installation.md).
