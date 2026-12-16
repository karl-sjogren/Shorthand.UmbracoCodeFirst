---
sidebar_position: 4
title: "Aliases and naming"
---

# Aliases and naming

Umbraco identifies Data Types, Document Types, properties, tabs, groups and Templates by alias, and
Code First uses the same aliases to find what it created before. Every code-first attribute takes a
display name as its first argument and derives the alias from it, unless you set the `Alias` property.
Knowing how the alias is derived matters because changing it is not a rename in Umbraco: it creates a
new definition.

## Derived aliases

The generator (and the analyzers, with the same code) turns a display name into an alias like this:

1. **Split into words.** Every character that is not a letter or digit (`char.IsLetterOrDigit`, so any
   Unicode letter counts) ends a word and is dropped. Spaces, punctuation, `_`, `-`, `(` and `)` all
   separate words.
2. **Split camel case.** Inside a run of letters and digits, an uppercase letter starts a new word when
   the character before it is lowercase or a digit, or when the character after it is lowercase. This
   keeps acronyms together: `XMLParser` is `XML` + `Parser`.
3. **Join in camel case.** The first word is lowercased completely. Every following word gets an
   uppercase first character and the rest lowercased.

| Display name | Alias |
| ------------ | ----- |
| `Recipe` | `recipe` |
| `Recipe Category` | `recipeCategory` |
| `RecipeCategory` | `recipeCategory` |
| `Cooking time (minutes)` | `cookingTimeMinutes` |
| `Body text` | `bodyText` |
| `SEO` | `seo` |
| `SEO URL` | `seoUrl` |
| `XMLParser` | `xmlParser` |
| `version2Value` | `version2Value` |
| `foo_bar-baz` | `fooBarBaz` |
| `  Multiple   words  ` | `multipleWords` |
| `Crème brûlée` | `crèmeBrûlée` |

Some consequences of these rules:

- **Letters inside a word are lowercased.** `SEO URL` becomes `seoUrl`, not `SEOURL` or `seoURL`. Set
  `Alias` when you need another casing, for example to match an existing alias.
- **Digits are kept where they are.** A name that starts with a digit, such as `2 Columns`, gives an
  alias that starts with a digit (`2Columns`). Nothing is prefixed or removed.
- **There is no length limit and no list of reserved words** in the derivation. Umbraco's own validation
  applies when the definition is saved; if Umbraco rejects an alias, that definition fails
  synchronization with Umbraco's message.
- **A name without letters or digits gives an empty alias.** Set `Alias` explicitly in that case.

The same rules apply to Document, Element, Media and Member Types, Data Types, properties, tabs,
groups and Webhooks. A tab or group alias is local to its type; a group inside a tab gets the
effective alias `<tab>/<group>`, as in Umbraco.

Languages are the exception: their alias is the ISO code, the first argument of `UCFLanguage`.

## Explicit aliases

Every attribute that has an alias accepts it only through the named `Alias` property, never as a
constructor argument:

```csharp snippet="Reference/HowItWorks/RecipeDataTypes.cs#recipe-data-types" title="RecipeDataTypes.cs"
```

`Recipe Text` would derive `recipeText`; the explicit `Alias = "recipeShortText"` wins. An explicit
alias is used exactly as written. The analyzers check it:

- [UCF100](../analyzers/ucf100.md) reports an alias with characters other than letters, digits,
  whitespace, `.` and `-` (an underscore is not allowed). Derived aliases always pass.
- Webhook aliases follow a stricter rule because they are part of a configuration key:
  [UCF133](../analyzers/ucf133.md) requires ASCII letters, digits, `_` and `-`, starting with a letter or
  digit. That applies to derived aliases too, so a name with accented letters, such as `Crème`, needs
  an explicit `Alias`.
- [UCF101](../analyzers/ucf101.md) reports duplicate aliases: two definitions of the same kind, two
  properties on one type (including properties that arrive through compositions), or conflicting
  tab and group declarations.

Synchronization checks duplicates again before writing anything. Data Types have their own namespace,
compared case-sensitively. Document, Element, Media and Member Types share one namespace, so a Media
Type cannot have the alias of a Document Type. Templates, Languages and Webhooks are each compared
case-insensitively. All definitions with a duplicated alias are reported as failed and none of them is
applied.

## Template aliases

A template's alias comes from its file, not from the display name in `UCFTemplate`. The alias is the
path of the view relative to the views directory, without the `.cshtml` extension, with `/` replaced
by `_`:

| View | Alias | Constant |
| ---- | ----- | -------- |
| `Views/recipe.cshtml` | `recipe` | `UmbracoTemplates.Recipe` |
| `Views/recipeCategory.cshtml` | `recipeCategory` | `UmbracoTemplates.RecipeCategory` |
| `Views/Recipes/Print.cshtml` | `Recipes_Print` | `UmbracoTemplates.Recipes.Print` |
| `Views/Recipes/Seasonal/Summer.cshtml` | `Recipes_Seasonal_Summer` | `UmbracoTemplates.Recipes.Seasonal.Summer` |

- The case of the file name is kept: `recipe.cshtml` has the alias `recipe`, `Recipe.cshtml` has
  `Recipe`. Use the constant to avoid getting it wrong.
- Every path segment must start with an ASCII letter and contain only ASCII letters, digits and
  underscores, and the alias may be at most 100 characters. Other paths report
  [UCF120](../analyzers/ucf120.md).
- Two views whose aliases differ only in case report [UCF121](../analyzers/ucf121.md).
- A nested view keeps its physical path. Umbraco stores the flattened alias (`Recipes_Print`) but
  renders and edits the nested file; no copy is created in the root of `Views`.

## Generated identifiers

Generated C# names come from your C# names, not from aliases, so they follow normal refactoring:

- **`PropertyAliases` constants** are named after the C# property: `Recipe.PropertyAliases.CookingTimeMinutes`
  holds `"cookingTimeMinutes"`. Renaming the C# property renames the constant but not the alias.
- **Data Type constants** are always called `Alias` and live on the Data Type class:
  `CookingTimeDataType.Alias`.
- **Composition interfaces** are the class name with an `I` prefix (`IRecipeMetadata`), and composition
  getters are `Get` plus the property name (`RecipeMetadata.GetServes`). Clashes with existing members
  report [UCF125](../analyzers/ucf125.md).
- **Culture accessors** are `Get` plus the property name (`GetRecipeTitle`).
- **`UmbracoTemplates`** uses the path segments: each folder becomes a nested static class and each view
  a constant. The first character of a segment is uppercased and the rest is kept, so `recipe.cshtml`
  becomes `Recipe`. Two adjustments avoid invalid C#: a segment that would be called
  `UmbracoTemplates` is named `TemplateUmbracoTemplates`, and a member with the same name as its
  enclosing class is prefixed with `Template` (`Recipe/Recipe.cshtml` becomes
  `UmbracoTemplates.Recipe.TemplateRecipe`). Segments that still collide as C# identifiers, such as the
  view `Recipe.cshtml` and the folder `recipe/` (both become `Recipe`), report
  [UCF122](../analyzers/ucf122.md).

## Derived keys

Umbraco gives most definitions a random GUID key when they are created, and Code First uses those
keys, not its own, unless a type or Data Type declares a fixed `Key` (see [UCFType](../api/attributes/ucf-type.md)). A few keys inside a Data Type's configuration are not definitions in their own
right and would otherwise change on every synchronization, so Code First derives them
deterministically from aliases:

| Key | Derived from |
| --- | ------------ |
| Block Grid group key | `"group"`, the Data Type alias and the group alias |
| Block Grid area key | `"area"`, the Data Type alias, the content Element Type alias and the area alias |

The parts are joined with a NUL character and hashed with SHA-256; the first 16 bytes, with the UUID
version and variant bits set, form the GUID. The same aliases always give the same key, on every
machine and in every environment, and reordering groups or areas does not change them. Renaming one
of the aliases does. Set the group's or area's `Key` to keep a key across a rename or to match an
existing, manually configured key. See [Block editors](../api/block-editors.md).

Collections work the same way with aliases: the list view Data Type behind a `UCFCollection` gets the
internal alias `collection:<Kind>:<type alias>` (for example `collection:DocumentType:recipe`) and the
name `Code First DocumentType recipe collection`.

## What happens when you rename

Code First finds existing definitions by alias, so the effect of a rename depends on whether the alias
changes. A type or Data Type with a declared `Key` is the exception: it is found by its key first, so
changing its alias renames it in place.

| You change | Result in Umbraco |
| ---------- | ----------------- |
| The display name, with an explicit `Alias` | The name is updated in place. |
| The display name, with a derived alias | A new definition is created with the new alias. The old one stays. |
| The C# class or property name | Nothing in Umbraco changes. Generated identifiers change. |
| A view's file name or folder | A new Template is created. The old Template and its view registration stay. |
| A type's or Data Type's alias, with a declared `Key` | The existing definition is renamed in place. |
| A Data Type's alias | A new Data Type is created and properties that use it are switched to it (only when the storage type is the same). The old Data Type stays. |
| A property's alias | A new, empty property is created. Content stays in the old property. |
| A tab or group alias | A new tab or group is created and the properties move into it. The old one stays, empty. |

Because synchronization never deletes, the old definition, property, tab or group stays in Umbraco.
Code First still owns it, so it is listed by the [cleanup action](ownership-and-cleanup.md#explicit-cleanup),
except Templates, which cleanup does not remove. Values are never migrated: if content exists, move it
yourself before cleaning up.

:::tip
To change a display name without changing anything in Umbraco, first set `Alias` to the current
alias, then change the name. The generated `PropertyAliases` constants or the backoffice page show the
current aliases.
:::
