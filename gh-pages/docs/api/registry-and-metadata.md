---
sidebar_position: 10
title: "Registry and metadata"
---

# Registry and metadata

The source generator turns your attributes into plain data: a registry of `CodeFirstDefinition` records.
Synchronization reads only this registry, never the attributes, so the registry is the exact description
of what Code First will apply. The types on this page are in the `Shorthand.UmbracoCodeFirst.Metadata`
namespace unless noted. You rarely create them yourself, but they are useful for diagnostics, tests and
tooling.

## The generated registry

Each project with code-first declarations gets a `GeneratedCodeFirstDefinitionRegistry` class (namespace
`Shorthand.UmbracoCodeFirst.Generated`, file `CodeFirstRegistry.g.cs`) that implements
`ICodeFirstDefinitionRegistry`:

```csharp
public interface ICodeFirstDefinitionRegistry {
    IReadOnlyList<CodeFirstDefinition> Definitions { get; }
}
```

The file starts with a summary (for example "Contents: 21 Data Types, 21 Document Types, 2 Languages, ...")
and each entry has a comment with its index, kind, alias and the declaring C# type, which makes it easy to
review what changed in a pull request when the generated files are written to disk (see
[MSBuild properties](msbuild.md#seeing-the-generated-code)).

At startup `CodeFirstDefinitionRegistryDiscovery.Discover()` finds the registry: it scans the loaded
assemblies for a concrete `ICodeFirstDefinitionRegistry` with a public parameterless constructor, prefers a
type named `GeneratedCodeFirstDefinitionRegistry`, then orders by assembly name and full type name, and
falls back to an empty registry. Keep all declarations in one project; two projects that both generate a
registry are [UCF124](../analyzers/ucf124.md).

```csharp snippet="Reference/Services/SynchronizationExamples.cs#registry" title="Services/SynchronizationExamples.cs"
```

In the `Debug` configuration the generator also emits a `GeneratedCodeFirstSourceCatalog` that implements
`ICodeFirstGeneratedSourceCatalog` (`IReadOnlyList<CodeFirstGeneratedSource> GetSources(int
definitionIndex)`). Each `CodeFirstGeneratedSource(string FileName, string Content)` is a generated file or,
with `IsOriginal` set, the declaring source file. The backoffice shows them in the Development environment.

## CodeFirstDefinition

```csharp
public sealed record CodeFirstDefinition(
    CodeFirstDefinitionKind Kind,
    string Alias,
    string Name,
    string? EditorAlias,
    IReadOnlyList<CodeFirstPropertyDefinition> Properties,
    CodeFirstTypeSettings? Settings = null,
    IReadOnlyList<CodeFirstGroupDefinition>? Groups = null,
    string? ConfigurationJson = null,
    string? EditorUiAlias = null,
    IReadOnlyList<string>? CompositionAliases = null,
    string? FolderPath = null,
    CodeFirstEditorConfiguration? EditorConfiguration = null,
    string? TemplateContentHash = null,
    string? TemplateViewPath = null,
    CodeFirstLanguageSettings? Language = null,
    CodeFirstWebhookSettings? Webhook = null,
    string? TemplateLayoutAlias = null);
```

`CodeFirstDefinitionKind` is `DataType`, `DocumentType` (also Element Types, with `IsElement` set in the
settings), `MediaType`, `MemberType`, `Template`, `Language` or `Webhook`. Which members are set depends on
the kind:

| Kind | Members used |
| ---- | ------------ |
| `DataType` | `EditorAlias`, `EditorUiAlias`, `ConfigurationJson` or `EditorConfiguration`, `FolderPath` |
| `DocumentType`, `MediaType`, `MemberType` | `Properties`, `Settings`, `CompositionAliases`, `FolderPath` |
| `Template` | `TemplateContentHash`, `TemplateViewPath` (the alias is derived from the view path), `TemplateLayoutAlias` (the master template alias read from the view's `Layout`, with a path resolved to the alias of the view it points to; used to synchronize masters first and to set the master template when `Layout` is a path) |
| `Language` | `Language`; `Alias` is the ISO code |
| `Webhook` | `Webhook` |

Computed members:

- `EffectiveConfigurationJson`: `EditorConfiguration.Json` when a configuration class is used, otherwise
  `ConfigurationJson`.
- `EffectiveGroups` and `EffectiveTabs`: the groups and tabs collected from the properties, as
  `CodeFirstGroupDefinition(string Alias, string Name, int SortOrder)` records, ordered by sort order and
  alias. The generator never sets `Groups`; when a hand-written definition sets it, `EffectiveGroups`
  returns those groups first, in their given order, followed by the groups collected from the properties
  that sit inside a tab and are not already listed.

## Properties and settings

`CodeFirstPropertyDefinition` holds what [`UCFProperty`](attributes/ucf-property.md) and its layout and
validation attributes declare: `Alias`, `Name`, `DataTypeAlias`, `Description`, `GroupAlias`, `GroupName`,
`GroupSortOrder`, `TabAlias`, `TabName`, `TabSortOrder`, `SortOrder`, `Mandatory`, `ValidationExpression`,
`ValidationMessage`, `LabelOnTop`, `DataTypeKey`, `Variations`, `IsSensitive`, `MemberCanEdit`,
`MemberCanView` and `MandatoryMessage`. `EffectiveGroupAlias` is `tabAlias/groupAlias` for a group in a tab,
otherwise the group or tab alias.

`CodeFirstTypeSettings` holds the type-level settings: `Description`, `Icon`, `IsElement`, `AllowAsRoot`,
`AllowInLibrary`, `DefaultTemplateAlias`, `AllowedTemplateAliases`, `AllowedChildAliases`, `Variations`,
`Collection` (a `CodeFirstCollectionSettings`, see [`UCFCollection`](attributes/ucf-collection.md)) and
`HistoryCleanup`.

The other settings records:

| Record | Members | From |
| ------ | ------- | ---- |
| `CodeFirstHistoryCleanupSettings` | `bool PreventCleanup`, `int? KeepAllVersionsNewerThanDays`, `int? KeepLatestVersionPerDayForDays` | [`UCFHistoryCleanup`](attributes/ucf-history-cleanup.md) |
| `CodeFirstLanguageSettings` | `bool IsDefault`, `bool IsMandatory`, `string? FallbackIsoCode` | [`UCFLanguage`](attributes/ucf-language.md) |
| `CodeFirstWebhookSettings` | `string? Description`, `IReadOnlyList<string> Events`, `IReadOnlyList<string> ContentTypeAliases`, `bool Enabled` | [`UCFWebhook`](attributes/ucf-webhook.md) |

## Editor configuration

A Data Type with a configuration class is stored as a `CodeFirstEditorConfiguration(string EditorId, string
Json, int SchemaVersion = 1)`, created in the generated registry by
`CodeFirstEditorConfiguration.FromType(type, editorId, schemaVersion)`. `FromType` requires a concrete class
derived from `CodeFirstEditorConfigurationDefinition` with a public parameterless constructor; it creates the
class, serializes it, and collects the typed block settings into `BlockTypes`, `BlockGroups` and
`TypedSettings`. `CodeFirstEditorConfiguration.FromJson(editorId, json, schemaVersion)` does the same for raw
JSON, which must be an object; keys are sorted so the result is stable.

`CodeFirstConfigurationKeyAttribute(string path)` on a configuration property writes its value to a nested
dot-separated path, such as `validationLimit.min`. The generated `UmbracoEditors` configuration classes use it;
you can use it on your own `CodeFirstEditorConfigurationDefinition` subclasses for editors outside the catalog.

See [Property editors and configuration](property-editors.md) and
[Block editor configuration](block-editors.md) for the configuration classes themselves.

## Synchronization results

Namespace `Shorthand.UmbracoCodeFirst.Synchronization`.

- `SynchronizationStatus`: `Created`, `Updated`, `Unchanged`, `Skipped` (exists but is not owned by code
  first) or `Failed`.
- `SynchronizationResult(SynchronizationStatus Status, string? Message = null)`: the result of applying one
  definition (`ICodeFirstDefinitionStore.ApplyAsync`).
- `SynchronizationItem(CodeFirstDefinitionKind Kind, string Alias, string Name, SynchronizationStatus Status,
  string? Message = null)`: one line of a report.
- `SynchronizationReport(DateTimeOffset CompletedAt, IReadOnlyList<SynchronizationItem> Items)`: a whole run,
  with `CreatedCount`, `UpdatedCount`, `UnchangedCount`, `SkippedCount`, `FailedCount` and an `Error` that is
  set when the run could not start (for example when [cluster
  coordination](configuration.md#enableclustercoordination) blocks it).
- `SynchronizationReportStore` is the in-memory `ISynchronizationReportStore` that keeps the last report;
  `CodeFirstSynchronizer` produces the reports. See [Services and contracts](services.md).

A failure of one definition does not stop the run: the item is reported as `Failed` with the exception
message and the next definition is applied. Definitions with duplicate aliases all fail.

## Helpers

- `CodeFirstHelper<T>.Alias(x => x.Property)` returns the generated alias of a `UCFProperty` property or a composed
  property; see
  [Generated constants](generated-constants.md#property-aliases).
- `CodeFirstBlockReferences` and `CodeFirstElementPickerConfiguration` resolve the Element Type references
  in block and element picker configuration; see [Block editor configuration](block-editors.md).
- `CodeFirstCollectionConfiguration.FromType` validates and serializes collection configuration; see
  [`UCFCollection`](attributes/ucf-collection.md).

## Type index

Where each public type outside the attributes is described:

| Type | Kind | Page |
| ---- | ---- | ---- |
| `CodeFirstBlockArea` | class | [Block editors](block-editors.md#groups-and-areas) |
| `CodeFirstBlockAreaPermission` | class | [Block editors](block-editors.md#groups-and-areas) |
| `CodeFirstBlockEditorConfigurationDefinition` | abstract class | [Block editors](block-editors.md#block-list-block-grid-and-single-block) |
| `CodeFirstBlockGroup` | class | [Block editors](block-editors.md#groups-and-areas) |
| `CodeFirstBlockReferences` | static class | [Block editors](block-editors.md#groups-and-areas) |
| `CodeFirstBlockType` | class | [Block editors](block-editors.md#codefirstblocktype) |
| `CodeFirstBlockValidationRange` | class | [Block editors](block-editors.md#block-list-block-grid-and-single-block) |
| `CodeFirstCollectionColumn` | record | [`UCFCollection`](attributes/ucf-collection.md#configuration-class) |
| `CodeFirstCollectionConfiguration` | abstract class | [`UCFCollection`](attributes/ucf-collection.md#configuration-class) |
| `CodeFirstCollectionSettings` | record | [`UCFCollection`](attributes/ucf-collection.md#behaviour) |
| `CodeFirstCollectionSystemFields` | static class | [`UCFCollection`](attributes/ucf-collection.md#configuration-class) |
| `CodeFirstColorPickerItem` | record | [Property editors](property-editors.md#configuration-properties-per-editor) |
| `CodeFirstConfigurationKeyAttribute` | attribute | [Editor configuration](#editor-configuration) |
| `CodeFirstDefinition` | record | [CodeFirstDefinition](#codefirstdefinition) |
| `CodeFirstDefinitionKind` | enum | [CodeFirstDefinition](#codefirstdefinition) |
| `CodeFirstDefinitionRegistryDiscovery` | static class | [The generated registry](#the-generated-registry) |
| `CodeFirstDynamicRoot` | record | [Block editors](block-editors.md#dynamic-roots-and-start-nodes) |
| `CodeFirstDynamicRootOrigin` | enum | [Block editors](block-editors.md#dynamic-roots-and-start-nodes) |
| `CodeFirstDynamicRootQueryStep` | record | [Block editors](block-editors.md#dynamic-roots-and-start-nodes) |
| `CodeFirstDynamicRootQuerySteps` | static class | [Block editors](block-editors.md#dynamic-roots-and-start-nodes) |
| `CodeFirstEditorConfiguration` | record | [Editor configuration](#editor-configuration) |
| `CodeFirstEditorConfigurationDefinition` | abstract class | [Property editors](property-editors.md#configuration-base-classes) |
| `CodeFirstElementPickerConfiguration` | static class | [Block editors](block-editors.md#element-picker) |
| `CodeFirstElementReference` | record | [Block editors](block-editors.md#codefirstblocktype) |
| `CodeFirstGeneratedSource` | record | [The generated registry](#the-generated-registry) |
| `CodeFirstGroupDefinition` | record | [CodeFirstDefinition](#codefirstdefinition) |
| `CodeFirstHelper` | static class (`CodeFirstHelper<T>`) | [Generated constants](generated-constants.md#property-aliases) |
| `CodeFirstHistoryCleanupSettings` | record | [Properties and settings](#properties-and-settings) |
| `CodeFirstLanguageSettings` | record | [Properties and settings](#properties-and-settings) |
| `CodeFirstMediaPickerConfigurationDefinition` | abstract class | [Block editors](block-editors.md#media-pickers) |
| `CodeFirstMediaPickerCrop` | record | [Block editors](block-editors.md#media-pickers) |
| `CodeFirstMediaPickerValidationLimit` | record | [Block editors](block-editors.md#media-pickers) |
| `CodeFirstPropertyDefinition` | record | [Properties and settings](#properties-and-settings) |
| `CodeFirstRichTextDimensions` | class | [Block editors](block-editors.md#block-list-block-grid-and-single-block) |
| `CodeFirstRichTextEditorConfigurationDefinition` | abstract class | [Block editors](block-editors.md#rich-text-editor) |
| `CodeFirstSingleMediaPickerConfigurationDefinition` | abstract class | [Block editors](block-editors.md#media-pickers) |
| `CodeFirstSynchronizer` | class | [Services](services.md#core-contracts) |
| `CodeFirstTreePickerSource` | enum | [Block editors](block-editors.md#dynamic-roots-and-start-nodes) |
| `CodeFirstTreePickerStartNode` | record | [Block editors](block-editors.md#dynamic-roots-and-start-nodes) |
| `CodeFirstTypeSettings` | record | [Properties and settings](#properties-and-settings) |
| `CodeFirstWebhookSettings` | record | [Properties and settings](#properties-and-settings) |
| `ICodeFirstBlockDefinitionStore` | interface | [Services](services.md#core-contracts) |
| `ICodeFirstDefinitionRegistry` | interface | [The generated registry](#the-generated-registry) |
| `ICodeFirstDefinitionStore` | interface | [Services](services.md#core-contracts) |
| `ICodeFirstGeneratedSourceCatalog` | interface | [The generated registry](#the-generated-registry) |
| `ICodeFirstSynchronizer` | interface | [Services](services.md#core-contracts) |
| `ISynchronizationReportStore` | interface | [Services](services.md#core-contracts) |
| `SynchronizationItem` | record | [Synchronization results](#synchronization-results) |
| `SynchronizationReport` | record | [Synchronization results](#synchronization-results) |
| `SynchronizationReportStore` | class | [Synchronization results](#synchronization-results) |
| `SynchronizationResult` | record | [Synchronization results](#synchronization-results) |
| `SynchronizationStatus` | enum | [Synchronization results](#synchronization-results) |
| `TiptapExtension` | static class | [Block editors](block-editors.md#rich-text-editor) |
| `TiptapStatusbar` | static class | [Block editors](block-editors.md#rich-text-editor) |
| `TiptapToolbar` | static class | [Block editors](block-editors.md#rich-text-editor) |
| `UmbracoCodeEditorLanguages` | static class | [Generated constants](generated-constants.md#tiptap-and-code-editor-constants) |
| `UmbracoEditor` | record | [Property editors](property-editors.md#the-editor-catalog) |
| `UmbracoEditors` | static class | [Property editors](property-editors.md#the-editor-catalog) |
| `UmbracoIcons` | static class | [Generated constants](generated-constants.md#umbracoicons) |
| `UmbracoWebhookEvents` | static class | [Generated constants](generated-constants.md#umbracowebhookevents) |
