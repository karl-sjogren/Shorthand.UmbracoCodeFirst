---
sidebar_position: 1
title: Attributes
---

# Attributes

Every code-first definition starts with an attribute in the `Shorthand.UmbracoCodeFirst.Attributes`
namespace. The source generator reads the attributes at compile time, the analyzers check them, and
synchronization applies the result to Umbraco when the application starts.

| Attribute | Target | Declares | Sealed |
| --------- | ------ | -------- | ------ |
| [`UCFDocument`](ucf-document.md) | Class | A Document Type | Yes |
| [`UCFElementType`](ucf-element-type.md) | Class | An Element Type (a Document Type with `IsElement` set) | Yes |
| [`UCFMedia`](ucf-media.md) | Class | A Media Type | Yes |
| [`UCFMember`](ucf-member.md) | Class | A Member Type | Yes |
| [`UCFType`](ucf-type.md) | – | Abstract base of the four type attributes above | No (abstract) |
| [`UCFDataType`](ucf-data-type.md) | Class | A Data Type: editor and configuration | Yes |
| [`UCFProperty`](ucf-property.md) | Property | A property on a Document, Element, Media or Member Type | No |
| [`UCFMemberProperty`](ucf-member-property.md) | Property | A Member Type property with member visibility settings | Yes |
| [`UCFTab`](ucf-tab.md) | Property | The tab a property is shown in | No |
| [`UCFGroup`](ucf-group.md) | Property | The group a property is shown in | No |
| [`UCFValidation`](ucf-validation.md) | Property | A regular expression the property value must match | No |
| [`UCFDescription`](ucf-description.md) | Class, Property | The description of a type or property | Yes |
| [`UCFComposite`](ucf-composite.md) | Class | A composition (repeatable) | Yes |
| [`UCFFolderPath`](ucf-folder-path.md) | Class | The backoffice folder a type or Data Type is placed in | Yes |
| [`UCFCollection`](ucf-collection.md) | Class | A collection (list view) on a Document or Media Type | Yes |
| [`UCFHistoryCleanup`](ucf-history-cleanup.md) | Class | The version history cleanup policy of a Document or Element Type | Yes |
| [`UCFTemplate`](ucf-template.md) | Razor view | A Template, declared with `@attribute` in a `.cshtml` file | Yes |
| [`UCFLanguage`](ucf-language.md) | Class | A Language | Yes |
| [`UCFWebhook`](ucf-webhook.md) | Class | A Webhook | Yes |

## Shared rules

**The display name is the first constructor argument.** Every attribute that names something takes
the backoffice name first: `[UCFDocument("Article Page")]`, `[UCFProperty("Title", ...)]`,
`[UCFTab("Content")]`. The generator and the analyzers rely on this position.

**An explicit alias is only ever the named `Alias` property.** No attribute takes the alias as a
constructor argument. `UCFTemplate` has no `Alias` at all: a Template's alias comes from the view's
file path (see [UCFTemplate](ucf-template.md)). When `Alias` is left out, it is derived from the
name: the name is split into words at spaces, punctuation and case changes, the first word is lowercased and the rest are
capitalized. `"Product Page"` becomes `productPage`, `"SEO Title"` becomes `seoTitle`. The explicit
`Alias` always wins. See [Aliases and naming](../../how-it-works/aliases-and-naming.md).

**Arguments must be constants.** The source generator reads attribute arguments at compile time
(from the compiler's view of the attribute, falling back to the syntax for constants it generates
itself), so they must be compile-time constants: string literals, `const` fields such as the
generated `TextDataType.Alias` or `UmbracoIcons.Home`, `typeof(...)` and arrays of those. An argument
it cannot resolve is reported (for example [UCF113](../../analyzers/ucf113.md) for allowed children).

**Some attributes can be derived from.** `UCFProperty`, `UCFTab`, `UCFGroup` and `UCFValidation` are
not sealed. Derive from `UCFTab`, `UCFGroup` or `UCFValidation` to define a tab, group or rule once and
reuse it: the generator follows the constructor chain down to the base attribute (primary constructors,
`: base(...)` and `: this(...)`, over any number of levels) and reads `Alias` and `SortOrder`
assignments in constructor bodies. Arguments must be constants or the derived constructor's own
parameters, so a derived attribute can take parameters of its own, and it must be declared in the same
project ([UCF136](../../analyzers/ucf136.md)). A named argument at the use site wins over the body,
which wins over the constructor arguments. A property takes one tab, one group and one validation,
counting derived attributes ([UCF137](../../analyzers/ucf137.md)).
`UCFMemberProperty` is the built-in example of a derived `UCFProperty`.

**`UCFLanguage` and `UCFTemplate` are the exceptions.** The first argument of `UCFLanguage` is the
ISO culture code, not a display name, and it has no `Alias`: a Language is identified by its ISO code.
`UCFTemplate` takes a display name but has no `Alias`: its alias is derived from the file path.

**Declarations must be `partial`.** Classes that carry a type, Data Type or Language attribute get
generated members (`Alias`, `ModelTypeAlias`, `PropertyAliases`, `IsoCode`), so they must be
`partial`, and so must a Webhook class. The generator ignores a class that is not `partial`: nothing
is generated or synchronized for it and no diagnostic is reported. It only fails to compile indirectly,
for example when it declares `partial` properties or other code uses one of its generated members.

**Declarations must be public, top-level and non-generic.** A declaration class that is not `public`
(including one with no access modifier), is `file`-local, is nested in another type or is generic gets
[UCF135](../../analyzers/ucf135.md), and nothing is generated or synchronized for it. That is the shape
Umbraco's own Models Builder generates. On Document and Element Types the properties are `partial` too: the generator implements them as published model properties and reports
[UCF001](../../analyzers/ucf001.md) for a property type it cannot generate.
