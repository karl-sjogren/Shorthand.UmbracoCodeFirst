---
sidebar_position: 1
title: Analyzers
slug: /analyzers
---

# Analyzers

Code First checks your declarations at compile time, so that a mistake shows up in the editor or the build
instead of as a failed synchronization when Umbraco starts. The checks come from two places:

- **Analyzers** (`Shorthand.UmbracoCodeFirst.Analyzers`) look for declarations that compile but would
  synchronize badly or not at all, such as an invalid alias or a property type that does not match its
  editor. Most of them come with a code fix.
- **The source generator** (`Shorthand.UmbracoCodeFirst.SourceGenerators`) reports declarations it
  cannot turn into a registry entry, published model or generated constant (see
  [Source generator](../how-it-works/source-generator.md)). These are always errors, because the generated
  code would be missing or wrong.

Both are dependencies of the `Shorthand.UmbracoCodeFirst` package, so installing it is enough; there is
nothing else to reference or enable. Every diagnostic has an id starting with `UCF` and the category
`CodeFirst`.

## Severity and the build

| Severity | Effect |
| -------- | ------ |
| Error | Fails the build. |
| Warning | Shown in the IDE and build output. Fails the build when the project sets `TreatWarningsAsErrors`. |
| Info | Shown as a suggestion in the IDE. Never fails the build. |

With `TreatWarningsAsErrors`, every Code First warning breaks the build. That is usually what you want,
since the warnings point at definitions that will not synchronize as declared. To keep a specific rule as a
warning, list it in `WarningsNotAsErrors`:

```xml
<PropertyGroup>
  <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  <WarningsNotAsErrors>$(WarningsNotAsErrors);UCF102</WarningsNotAsErrors>
</PropertyGroup>
```

Several analyzer rules (UCF100, UCF101, UCF102, UCF103, UCF106, UCF107, UCF108, UCF109 and UCF110) look at
the whole project at once, for example to find duplicate aliases across files. IDEs only run such rules
when full solution analysis is enabled, so you may only see them after a build.

## Configuring a rule

Change the severity of a rule in the `.editorconfig` file next to your project or solution. `none` turns
it off; `error`, `warning` and `suggestion` change how it is reported:

```ini
[*.cs]
dotnet_diagnostic.UCF102.severity = none
dotnet_diagnostic.UCF103.severity = none
dotnet_diagnostic.UCF130.severity = error
```

To suppress a single occurrence, wrap the declaration it is reported on in a pragma:

```csharp
#pragma warning disable UCF108 // Editor from a package
[UCFDataType("Icon picker", "My.IconPicker", "My.PropertyEditorUi.IconPicker")]
public partial class IconPickerDataType;
#pragma warning restore UCF108
```

Each page below has a **When to suppress** section where suppressing makes sense. Do not suppress source
generator errors: the generator has already left the declaration out, so the problem remains even when
the error is hidden.

## Help links

Every diagnostic, from the analyzers and the source generator alike, carries a help link to its page on
this site: click the id in the Visual Studio Error List, or the link in the VS Code or Rider tooltip, to
open the documentation for the rule.

## Diagnostics

| Id | Title | Severity | Reported by | Code fix |
| -- | ----- | -------- | ----------- | -------- |
| [UCF001](ucf001.md) | Unsupported published model property type | Error | Source generator | No |
| [UCF100](ucf100.md) | Invalid code-first alias | Error | Analyzer | Yes |
| [UCF101](ucf101.md) | Duplicate code-first alias | Warning | Analyzer | No |
| [UCF102](ucf102.md) | Repeated layout configuration | Warning | Analyzer | Yes |
| [UCF103](ucf103.md) | Repeated validation configuration | Info | Analyzer | Yes |
| [UCF104](ucf104.md) | Unsupported code-first property type | Warning | Analyzer | No |
| [UCF105](ucf105.md) | Code-first property requires a content type | Warning | Analyzer | Yes |
| [UCF106](ucf106.md) | Invalid content composition target | Warning | Analyzer | Yes |
| [UCF107](ucf107.md) | Invalid content composition graph | Warning | Analyzer | Yes |
| [UCF108](ucf108.md) | Unknown Umbraco property editor | Error | Analyzer | Yes |
| [UCF109](ucf109.md) | Incompatible Umbraco property editor type | Warning | Analyzer | Yes |
| [UCF110](ucf110.md) | Incompatible content composition type | Warning | Analyzer | No |
| [UCF111](ucf111.md) | Invalid Data Type configuration type | Error | Source generator | Yes |
| [UCF112](ucf112.md) | Unsupported Data Type configuration setting | Error | Source generator | No |
| [UCF113](ucf113.md) | Unresolved allowed child alias | Error | Source generator | No |
| [UCF114](ucf114.md) | Invalid collection configuration | Error | Source generator | Yes |
| [UCF115](ucf115.md) | Invalid collection configuration type | Error | Analyzer | Yes |
| [UCF116](ucf116.md) | Property alias constants conflict | Error | Source generator | No |
| [UCF117](ucf117.md) | Unresolved generated property alias | Error | Source generator | Yes |
| [UCF118](ucf118.md) | Cannot generate property aliases (no longer reported, see UCF135) | Error | Source generator | No |
| [UCF119](ucf119.md) | Default template must be allowed | Error | Analyzer | Yes |
| [UCF120](ucf120.md) | Invalid template declaration | Error | Source generator | No |
| [UCF121](ucf121.md) | Duplicate template alias | Error | Source generator | No |
| [UCF122](ucf122.md) | Duplicate template constant | Error | Source generator | No |
| [UCF123](ucf123.md) | Invalid property data type reference | Error | Source generator | No |
| [UCF124](ucf124.md) | Multiple code-first registries | Error | Source generator | No |
| [UCF125](ucf125.md) | Conflicting generated composite member | Error | Source generator | No |
| [UCF126](ucf126.md) | Invalid variations value | Error | Source generator | No |
| [UCF127](ucf127.md) | Property varies in a way its type does not | Error | Source generator | Yes |
| [UCF128](ucf128.md) | Invalid language declaration | Error | Source generator | No |
| [UCF129](ucf129.md) | Member property requires a member type | Warning | Analyzer | Yes |
| [UCF130](ucf130.md) | Mandatory message requires a mandatory property | Warning | Analyzer | Yes |
| [UCF131](ucf131.md) | Invalid history cleanup | Warning | Analyzer | Yes |
| [UCF132](ucf132.md) | Invalid color picker color | Warning | Analyzer | Yes |
| [UCF133](ucf133.md) | Invalid webhook declaration | Error | Source generator | No |
| [UCF134](ucf134.md) | Data Type name is used by a built-in Umbraco Data Type | Info | Analyzer | No |
| [UCF135](ucf135.md) | Unsupported declaration class | Error | Source generator | Yes |
| [UCF136](ucf136.md) | Unsupported derived attribute | Error | Source generator | No |
| [UCF137](ucf137.md) | Repeated tab, group or validation attribute | Error | Source generator | No |
| [UCF138](ucf138.md) | Unsupported published model constructor | Error | Source generator | No |
| [UCF139](ucf139.md) | Data Type configuration type cannot be created | Error | Source generator | No |
| [UCF140](ucf140.md) | Invalid property editor type | Error | Source generator | No |
| [UCF141](ucf141.md) | Invalid Data Type configuration JSON | Error | Analyzer | No |
| [UCF142](ucf142.md) | Unknown Data Type alias | Warning | Analyzer | No |
| [UCF143](ucf143.md) | Invalid block element type | Error | Analyzer | No |
| [UCF144](ucf144.md) | Unknown block element alias | Error | Analyzer | No |
| [UCF145](ucf145.md) | Invalid property alias selector | Error | Analyzer | No |
| [UCF146](ucf146.md) | Unknown allowed child alias | Warning | Source generator | No |
| [UCF147](ucf147.md) | Unknown template alias | Warning | Source generator | No |
| [UCF148](ucf148.md) | Template layout is not a code-first template | Warning | Source generator | No |
| [UCF149](ucf149.md) | Template layout cycle | Error | Source generator | No |
| [UCF150](ucf150.md) | Invalid collection configuration value | Error | Analyzer | No |
| [UCF151](ucf151.md) | Invalid block editor configuration | Error | Analyzer | No |
| [UCF152](ucf152.md) | Invalid validation expression | Error | Analyzer | No |
| [UCF153](ucf153.md) | Duplicate property sort order | Warning | Analyzer | Yes |
| [UCF154](ucf154.md) | Property not declared in sort order | Info | Analyzer | Yes |
| [UCF155](ucf155.md) | Member conflicts with the generated writable model | Warning | Analyzer | No |
| [UCF156](ucf156.md) | Invalid key | Error | Analyzer | Yes |
| [UCF157](ucf157.md) | Duplicate key | Error | Analyzer | Yes |

Code fixes for source generator diagnostics are provided by the analyzer package, so they appear in the
IDE like any other code fix.
