<img src="resources/logo.svg" alt="Umbraco Code First logo" width="240">

# Shorthand.UmbracoCodeFirst [![codecov](https://codecov.io/github/karl-sjogren/Shorthand.UmbracoCodeFirst/graph/badge.svg?token=Y1SnvwGAFf)](https://codecov.io/github/karl-sjogren/Shorthand.UmbracoCodeFirst)

Declare Umbraco Document Types, Element Types, Media Types, Member Types, Data Types, languages,
templates and webhooks as C# code instead of configuring them in the backoffice.

If you want to see a project built with this, checkout my [blog project](https://github.com/karl-sjogren/karl-sjogren.com-umbraco).

> [!WARNING]
> **Experimental: not for production sites.**
>
> - This is a proof of concept. Most of the code was written with AI assistance over a few evenings
>   and has not had the review or real-world use a production library needs.
> - Packages are published as prereleases only. Expect breaking changes between versions, and expect
>   that development may stop.
> - It creates and updates definitions in your Umbraco database when the site starts. Try it on new or
>   throwaway sites, and back up the database before pointing it at anything you care about.

## What it does

You declare partial classes with attributes. A Roslyn source generator turns them into a definition
registry and typed published models, analyzers report mistakes as you type, and when the site starts
the definitions are created or updated in Umbraco. Synchronization never deletes anything; a
**Code First** page in the backoffice shows the result and offers an explicit cleanup.

```csharp
using Shorthand.UmbracoCodeFirst.Attributes;
using Shorthand.UmbracoCodeFirst.PropertyEditors;

[UCFDataType("Article title", typeof(UmbracoEditors.TextBox))]
public partial class ArticleTitleDataType;

[UCFDocument("Article", AllowAsRoot = true)]
public partial class Article {
    [UCFProperty("Title", ArticleTitleDataType.Alias, Mandatory = true)]
    [UCFTab("Content")]
    public partial string Title { get; }
}
```

## Getting started

The package major version follows Umbraco's, so use 19.x packages with Umbraco 19:

```powershell
dotnet add package Shorthand.UmbracoCodeFirst --prerelease
```

Everything else is on the documentation site,
**[karl-sjogren.github.io/Shorthand.UmbracoCodeFirst](https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/)**:

- [Getting started](https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/docs/getting-started):
  builds a complete site step by step, starting with installation and configuration.
- [How it works](https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/docs/how-it-works):
  the source generator, synchronization, ownership and cleanup, and the limitations.
- [API reference](https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/docs/api): every
  attribute, editor configuration, setting and MSBuild property.
- [Analyzers](https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/docs/analyzers): a page for
  every diagnostic.

## Contributing

You need the .NET SDK from [`global.json`](global.json), Node.js for the backoffice client, and Docker
for the local Aspire host and the opt-in integration tests.

```powershell
dotnet build
dotnet test
```

See [development](docs/development.md) for the projects, test suites, the local sample site and the
Umbraco version lines, and [`docs/`](docs/README.md) for the rest of the repository documentation. The
documentation site's source is in [`gh-pages/`](gh-pages/README.md).
