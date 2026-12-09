---
sidebar_position: 11
title: "UCFLanguage"
---

# UCFLanguage

`UCFLanguageAttribute` declares a Language. It is the one attribute whose first argument is not a display
name: a Language is identified by its ISO culture code, so the code is the first argument and the name
is optional. The generator adds a `public const string IsoCode` to the class.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFLanguageAttribute : Attribute
```

- Targets: classes. The class must be `partial`, otherwise the generator ignores it, and should declare
  nothing else (no content type, Data Type or Webhook attribute).
- `AllowMultiple`: `false`. Inherited: no. Sealed: yes.

## Constructor

```csharp
public UCFLanguageAttribute(string isoCode)
```

| Parameter | Description |
| --------- | ----------- |
| `isoCode` | An ISO culture code known to .NET, such as `en-US`, `sv-SE` or `sr-Latn-RS`. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `IsoCode` | `string` | – | The ISO culture code, from the constructor. |
| `Name` | `string?` | `null` | The display name. `null` uses the culture's English name when the Language is created. |
| `IsDefault` | `bool` | `false` | Makes this the default Language. At most one Language can be the default. |
| `IsMandatory` | `bool` | `false` | Content must be published in this Language. |
| `FallbackLanguage` | `Type?` | `null` | Another `UCFLanguage` class to fall back to when a value is missing, for example `typeof(English)`. |

## Behaviour

- **ISO code.** The casing is normalized: lowercase language, uppercase two-letter region, title-case
  four-letter script (`SV-se` becomes `sv-SE`). The normalized code is the generated `IsoCode` constant
  and, lowercased, the key of the ownership record
  `shorthand.umbraco-codefirst:language:<iso code>`.
- **Ordering.** Languages synchronize first, fallback targets before the Languages that use them, so
  Templates and content types can rely on them.
- **Creating and adopting.** A missing Language is created. A Language with the same ISO code that code
  first did not create (such as the installer's `en-US`, or one added in the backoffice) is adopted: the
  declared mandatory flag and fallback are applied to it, and it is owned from then on.
- **Name.** Without `Name`, an adopted or created Language keeps the name it has, and is never renamed
  later. An explicit `Name` is kept in sync.
- **Default.** `IsDefault = true` makes the Language the default. A Language is never made non-default by
  synchronization: Umbraco always needs one default, so switch defaults by declaring the new one.
- **Never deleted.** Languages are not deleted, by synchronization or by the cleanup action, because that
  would delete content.
- **Culture variants.** The `IsoCode` constants are handy for the generated culture accessors:
  `page.GetTitle(Swedish.IsoCode)`.

## Diagnostics

[UCF128](../../analyzers/ucf128.md) Invalid language declaration covers:

- an empty or unknown ISO code, or an empty `Name`;
- a class that also declares a content type or Data Type;
- two classes with the same ISO code, or more than one `IsDefault`;
- a `FallbackLanguage` that is not a `partial` `UCFLanguage` class in the project, or a fallback cycle.

[UCF135](../../analyzers/ucf135.md) Unsupported declaration class reports a language class that is not public, is nested or is generic.

## Example

```csharp snippet="Reference/Models/Languages.cs#languages" title="Models/Languages.cs"
```

```csharp snippet="Reference/Models/Languages.cs#iso-code" title="Models/Languages.cs"
```
