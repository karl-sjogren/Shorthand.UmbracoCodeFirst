---
sidebar_position: 12
title: "Collections and history cleanup"
---

# Collections and history cleanup

A blog collects hundreds of posts, and a tree with hundreds of children is hard to work with. This
step shows the Blog's posts as a sortable list (a collection), does the same for photo albums, and
limits how many old versions of each post Umbraco keeps.

## A collection for the Blog

`UCFCollection` turns on Umbraco's collection view for a Document or Media Type. Its argument is a
class that describes the collection:

```csharp snippet="Site/Models/Documents/BlogIndex.cs#blog-index" title="Models/Documents/BlogIndex.cs"
```

`BlogPostCollection` derives from `CodeFirstCollectionConfiguration<BlogPost>` and sets its values in
the constructor:

- **`List`** and **`Grid`** turn the table and grid layouts on or off. At least one must be on.
- **`PageSize`**, **`OrderBy`** and **`OrderDirection`** (`"asc"` or `"desc"`) set paging and the
  default sort. `OrderBy` must be `name` or one of the columns.
- **`Columns`** lists the columns of the table layout, each with a property alias and a heading.
  `Alias(post => post.PublishDate)` gets the alias from the model's property, so a rename refactoring
  keeps it right; `BlogPost.PropertyAliases.ReadingTime` is the generated constant;
  `CodeFirstCollectionSystemFields` has the built-in fields such as the last edit date and the
  published state.
- **`ListViewAlias`** (not used here) selects a custom collection view registered by a backoffice
  extension instead of Umbraco's table.

Without any settings, a collection shows both layouts, 10 items per page, sorted by sort order (descending), with
the Sort, Last edited and Created by columns.

## A collection for photo albums

Collections work the same way on Media Types. A **Photo album** Media Type holds Photos and shows them
as a grid sorted by name:

```csharp snippet="Site/Models/Media/PhotoAlbum.cs#photo-album" title="Models/Media/PhotoAlbum.cs"
```

`AllowedChildAliases = ["photo"]` uses the Photo's alias as a string: Media Types have no
`ModelTypeAlias` constant, because no published model is generated for them.

## History cleanup

Umbraco keeps a new version of a page every time it is saved, and its content version cleanup removes
old ones based on global settings. A blog post is edited a lot just before publishing, so for posts
the site keeps every version for a week and then one version per day for three months:

```csharp snippet="Site/Models/Documents/BlogPost.cs#blog-post-class" title="Models/Documents/BlogPost.cs"
```

`UCFHistoryCleanup` has three settings:

- **`KeepAllVersionsNewerThanDays`**: keep every version for this many days.
- **`KeepLatestVersionPerDayForDays`**: then keep the latest version of each day for this many days.
- **`PreventCleanup`**: never clean up this type's versions; the day values are then ignored.

A day value you leave out means "use the global setting" (`Umbraco:CMS:Content:ContentVersionCleanupPolicy`).

## Run the site

Restart the site and open the Blog in **Content**: its posts are shown in a table with the Publish
date, Reading time, Last edited and Published columns, newest first. Posts no longer appear as
children in the content tree.

![The Blog collection view with blog posts](/img/screenshots/blog-collection.png)

In **Settings > Document Types > Blog Post**, the **History cleanup** settings show the two values.

## Gotchas

- **The collection owns a Data Type.** Each type with `UCFCollection` gets a collection Data Type of
  its own, created and owned by Code First, even when several types share the configuration class.
- **Existing collections are not replaced.** If the Document Type already has a collection that was
  set up in the backoffice, synchronization leaves it unchanged and the definition fails with
  the message "already has a manually managed collection". Removing
  `UCFCollection` detaches the code-first collection and leaves its Data Type in place.
- **Configuration errors are reported when synchronizing.** An `OrderBy` that is not a column, or an
  `Alias()` expression that does not select a code-first property, is shown as a failure on the Code
  First page. [UCF115](../analyzers/ucf115.md) and [UCF114](../analyzers/ucf114.md) catch an invalid
  configuration class at compile time.
- **With or without `UCFHistoryCleanup`.** Without the attribute, synchronization leaves the Document
  Type's history cleanup alone, so it can be managed in the backoffice. With it, code owns all three
  values, and an empty `[UCFHistoryCleanup]` resets the type to the global settings.
  [UCF131](../analyzers/ucf131.md) warns about the attribute on types other than Document Types and Element Types, day
  values combined with `PreventCleanup`, and negative days.

See [`UCFCollection`](../api/attributes/ucf-collection.md) and
[`UCFHistoryCleanup`](../api/attributes/ucf-history-cleanup.md).

Next: [Languages and variations](languages-and-variations.md).
