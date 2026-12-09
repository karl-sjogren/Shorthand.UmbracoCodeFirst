---
sidebar_position: 2
title: "Architecture and data flow"
---

# Architecture and data flow

Code First has two halves. At compile time a source generator turns your attributed classes into data
and typed models, and analyzers check the declarations. At runtime a synchronizer reads that data
and applies it to Umbraco. The halves only share plain metadata records, which is why the generator
never needs Umbraco and why the synchronizer can run against any registry.

## Packages

Install the `Shorthand.UmbracoCodeFirst` package. It is a meta package with no code of its own; it
brings in the other four:

| Package | Runs | Contains |
| ------- | ---- | -------- |
| `Shorthand.UmbracoCodeFirst` | | Depends on the four packages below and adds the build targets that pass your Razor views and settings to the generator. |
| `Shorthand.UmbracoCodeFirst.Core` | Compile time and runtime | The `UCF*` attributes, the metadata records (`CodeFirstDefinition` and friends), the editor catalog (`UmbracoEditors`), `UmbracoIcons`, and the Umbraco-independent `CodeFirstSynchronizer` with its report types. |
| `Shorthand.UmbracoCodeFirst.Backoffice` | Runtime | Everything that talks to Umbraco: the composer, the definition stores that create and update Umbraco definitions, ownership tracking, cleanup, cluster coordination, the Management API controller and the backoffice page. |
| `Shorthand.UmbracoCodeFirst.SourceGenerators` | Compile time | The incremental source generator. It writes the registry, published models and constants and reports the generator diagnostics. |
| `Shorthand.UmbracoCodeFirst.Analyzers` | Compile time | Analyzers and code fixes for the rules that can be checked while you type. |

The generator and analyzer packages target `netstandard2.0`, as Roslyn requires. The other packages
target the .NET version of the Umbraco major they are built for: version 19.x of every package
targets Umbraco 19 on .NET 11.

## Compile time and runtime

```text
 COMPILE TIME
 ┌──────────────────────────────┐      ┌───────────────────────────────────────────────┐
 │ Recipe.cs                    │      │ Source generator                              │
 │ [UCFDocument("Recipe")]      │ ───▶ │  CodeFirstRegistry.g.cs   (the registry)      │
 │ partial class Recipe { ... } │      │  *.PublishedModel.g.cs    (typed models)      │
 │                              │      │  *.DataType.g.cs, UmbracoTemplates.g.cs, ...  │
 │ Views/recipe.cshtml          │      │  diagnostics UCF001 and some UCF1xx rules     │
 │ @attribute [UCFTemplate(..)] │ ───▶ ├───────────────────────────────────────────────┤
 └──────────────────────────────┘      │ Analyzers: the other UCF1xx rules, code fixes │
                                       └───────────────────────────────────────────────┘
 RUNTIME
 ┌──────────────────────────┐   ┌─────────────────────────┐   ┌──────────────────────────┐
 │ Registry discovery       │──▶│ CodeFirstSynchronizer   │──▶│ Definition stores        │
 │ (first generated         │   │ orders definitions,     │   │ IDataTypeService,        │
 │  registry in the domain) │   │ collects results        │   │ IContentTypeService, ... │
 └──────────────────────────┘   └───────────┬─────────────┘   └──────────────────────────┘
                                            │ SynchronizationReport (in memory)
                                            ▼
                               Management API ──▶ Settings > Advanced > Code First
```

Everything that can be decided from the source is decided at compile time: aliases are derived,
compositions are resolved to aliases, typed configuration classes are checked, and invalid
declarations fail the build. The registry is therefore a fixed list of records. The one exception is
typed configuration: Data Type configuration classes and collection configuration classes are referenced
with `FromType(typeof(...))` and instantiated and serialized when the registry is created at runtime.

## The data flow, step by step

1. **You declare definitions.** A partial class with `UCFDocument`, `UCFElementType`, `UCFMedia`,
   `UCFMember`, `UCFDataType`, `UCFLanguage` or `UCFWebhook`, partial properties with `UCFProperty`,
   and Razor views with `@attribute [UCFTemplate("...")]`.
2. **The generator builds the registry.** `Shorthand.UmbracoCodeFirst.Generated.GeneratedCodeFirstDefinitionRegistry`
   implements `ICodeFirstDefinitionRegistry` and exposes every definition as a `CodeFirstDefinition`
   record: kind, alias, name, editor, configuration, settings, properties and composition aliases.
   It also writes the published models and constants; see [The source generator](source-generator.md).
3. **Umbraco boots and the composer registers the services.** `ShorthandUmbracoCodeFirstComposer` is
   picked up by Umbraco's composer scan, so you do not register anything yourself. It registers the
   registry, the definition stores, `CodeFirstSynchronizer`, the `ICodeFirstSynchronizer` coordinator,
   the in-memory report store and the cleanup service, all as singletons.
4. **The synchronizer runs.** A startup handler calls `ICodeFirstSynchronizer` when Umbraco reaches
   `RuntimeLevel.Run`. The synchronizer orders the definitions and hands each to the definition
   store, which creates, updates or skips the Umbraco definition and records ownership. See
   [Synchronization](synchronization.md).
5. **The report is stored.** The resulting `SynchronizationReport` (one item per definition with a
   status and message) is kept in memory for the life of the process.
6. **The backoffice shows it.** The Code First page under Settings reads the registry and the latest
   report through the Management API. See [The backoffice page and API](backoffice.md).

## Registry discovery

The composer does not reference your assembly, so it finds the registry by reflection when the
`ICodeFirstDefinitionRegistry` service is first resolved. `CodeFirstDefinitionRegistryDiscovery`
scans the assemblies loaded in the application domain for non-abstract classes that implement
`ICodeFirstDefinitionRegistry` and have a parameterless constructor, then picks one:

1. a class named `GeneratedCodeFirstDefinitionRegistry` before any other implementation,
2. then by assembly name, then by full type name (ordinal).

If none is found, an empty registry is used: synchronization runs and reports nothing.

Registries are never merged. Only one registry is used per application, so all code-first
definitions must be compiled into one project.

### Models in a separate project

You can keep the models in a class library that the Umbraco site references. Put every code-first
declaration in that models project and let it own the Razor template declarations too:

- In the models project, point `UmbracoCodeFirstViewsDirectory` at the site's `Views` folder so the
  generator can read the `UCFTemplate` views and generate `UmbracoTemplates` and the template
  definitions there.
- In the site, set `UmbracoCodeFirstGenerateTemplates` to `false`. The site still compiles its own
  views but does not produce a second registry.

The generator checks this arrangement: if a project that has definitions or template views of its own
references an assembly that already contains a generated registry, it reports
[UCF124](../analyzers/ucf124.md) instead of generating a competing registry. A project with no
definitions and no template views generates nothing and is not reported. See
[MSBuild properties](../api/msbuild.md) for the properties and
[Templates](../getting-started/templates.md) for the template side.

:::warning
UCF124 only looks at referenced assemblies. If two projects that do not reference each other both
declare definitions, both compile, and discovery silently uses only one registry (the one from the
assembly whose name sorts first). Keep all declarations in one project.
:::

The models project also decides whether the [backoffice source viewer](backoffice.md#view-generated-code)
works: the source catalog is generated only when the project containing the registry is built in
Debug.
