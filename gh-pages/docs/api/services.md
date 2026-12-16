---
sidebar_position: 8
title: "Services and contracts"
---

# Services and contracts

Most sites never call Code First directly: the composer registers everything and synchronization runs at
startup. The contracts on this page are for the cases where you do want to, such as running synchronization
from a deployment step, reading the last report in a health check, or listing the declared definitions.

## Registration

`ShorthandUmbracoCodeFirstComposer` (namespace `Shorthand.UmbracoCodeFirst.Backoffice.Composers`) is an
Umbraco `IComposer`, so it runs automatically. It registers these services, all as singletons:

| Service | Implementation | Public |
| ------- | -------------- | ------ |
| `ICodeFirstDefinitionRegistry` | the generated registry, found by `CodeFirstDefinitionRegistryDiscovery.Discover()` | contract and discovery are public |
| `ICodeFirstSynchronizer` | `SynchronizationCoordinator` (internal), which wraps `CodeFirstSynchronizer` with [cluster coordination](configuration.md#enableclustercoordination) | contract |
| `CodeFirstSynchronizer` | `CodeFirstSynchronizer` | yes |
| `ICodeFirstDefinitionStore` | `UmbracoCodeFirstDefinitionStore` (internal), which also implements `ICodeFirstBlockDefinitionStore`; that contract is not registered on its own, so resolve `ICodeFirstDefinitionStore` | contract |
| `ISynchronizationReportStore` | `SynchronizationReportStore` | yes |
| `ICodeFirstCleanupService` | internal | contract |
| `ICodeFirstContentEditor` | internal; see [Content editing](content-editing.md) | contract |
| `ICodeFirstGeneratedSourceService` | internal | contract |
| `ICodeFirstOwnershipStore` | internal | contract |
| `TimeProvider` | `TimeProvider.System` | – |

It also registers internal stores for Templates, Languages and Webhooks, decorates Umbraco's `IViewHelper` and
`ITemplateRepository` so Templates are read from the code-first view files, decorates
`ITemplateContentParserService` so a `Layout` given as a view path resolves to the master template's alias,
configures the Razor view
locations, and adds the `UmbracoApplicationStartingNotification` handler that runs synchronization at
startup. `ShorthandUmbracoCodeFirstBackofficeApiComposer` registers the Management API's OpenAPI document.

## Core contracts

Namespace `Shorthand.UmbracoCodeFirst.Contracts`, in the `Shorthand.UmbracoCodeFirst.Core` assembly.

| Contract | Members | Purpose |
| -------- | ------- | ------- |
| `ICodeFirstSynchronizer` | `Task<SynchronizationReport> SynchronizeAsync(CancellationToken cancellationToken = default)` | Runs a full synchronization and stores the report. |
| `ISynchronizationReportStore` | `SynchronizationReport Current { get; }`, `void Set(SynchronizationReport report)` | Holds the report of the last run (in memory, per instance). |
| `ICodeFirstDefinitionStore` | `Task<SynchronizationResult> ApplyAsync(CodeFirstDefinition definition, CancellationToken cancellationToken)` | Applies one definition to Umbraco. |
| `ICodeFirstBlockDefinitionStore` | `Task<SynchronizationResult> PrepareBlockDataTypeAsync(CodeFirstDefinition definition, CancellationToken cancellationToken)` | Creates the placeholder of a block Data Type before the Element Types it references. |

`CodeFirstSynchronizer` (namespace `Shorthand.UmbracoCodeFirst.Synchronization`) is the default
`ICodeFirstSynchronizer` logic: it takes the registry, the definition store, the report store, a
`TimeProvider` and a logger. It fails duplicate aliases, orders the definitions (Languages with fallbacks
first, Templates with master templates first, Data Types, content types with compositions and allowed children first, Webhooks), applies them one by one,
then configures the deferred block Data Types, and stores the report. It does not coordinate between
instances; resolve `ICodeFirstSynchronizer` to get that.

The result types (`SynchronizationReport`, `SynchronizationItem`, `SynchronizationResult`,
`SynchronizationStatus`) are described on [Registry and metadata](registry-and-metadata.md#synchronization-results).

```csharp snippet="Reference/Services/SynchronizationExamples.cs#synchronize" title="Services/SynchronizationExamples.cs"
```

:::warning
`ICodeFirstSynchronizer.SynchronizeAsync` cannot run inside an Umbraco scope: called from one, it writes
nothing and returns a report with every item failed. With cluster coordination it also waits for other
instances. Call it from a background job or deployment step, not inside a request that
already opened a scope.
:::

## Backoffice contracts

Namespace `Shorthand.UmbracoCodeFirst.Backoffice.Contracts`.

| Contract | Members | Purpose |
| -------- | ------- | ------- |
| `ICodeFirstCleanupService` | `Task<CodeFirstCleanupResponse> PreviewAsync()`, `Task<CodeFirstCleanupResult> ApplyAsync()`, `Task<CodeFirstCleanupResult> ApplyAsync(IEnumerable<string> selectedKeys)` | Lists and removes what code first owns but no longer declares. `ApplyAsync()` removes everything in a fresh preview; the overload removes only the selected items, by `Key`, that are still in a fresh preview. |
| `ICodeFirstGeneratedSourceService` | `string? GetId(int definitionIndex)`, `IReadOnlyList<CodeFirstGeneratedSource>? GetSources(string id)` | Serves the generated sources shown in the dashboard. |
| `ICodeFirstOwnershipStore` | `CodeFirstDocumentTypeOwnership? Get(string alias, Guid documentTypeKey)`, `void Set(string alias, Guid documentTypeKey, IEnumerable<string> compositionAliases)` | Records which content types (and which of their compositions) code first created. |

The contracts live in `Backoffice.Contracts`, but the types they use do not: `CodeFirstDocumentTypeOwnership`
is in `Shorthand.UmbracoCodeFirst.Backoffice.Synchronization` and the cleanup types below are in
`Shorthand.UmbracoCodeFirst.Backoffice.Cleanup`.

The cleanup types (namespace `Shorthand.UmbracoCodeFirst.Backoffice.Cleanup`):

- `CodeFirstCleanupResponse(IReadOnlyList<CodeFirstCleanupItem> Items)`: the preview.
- `CodeFirstCleanupItem(string Kind, string Alias, string Name, string? ParentAlias = null, string? ParentKind = null)`.
  `Kind` is `DataType`, `DocumentType`, `MediaType`, `MemberType`, `Webhook`, `Composition`, `Property`,
  `Group` or `Tab`; the last four have a parent type. `Key` (`Kind:ParentKind:ParentAlias:Alias`)
  identifies the item in a selection.
- `CodeFirstCleanupRequest(IReadOnlyList<string> Keys)`: the body of `POST cleanup`, the keys of the
  items to remove.
- `CodeFirstCleanupResult(int RemovedCount, IReadOnlyList<CodeFirstCleanupItem> Removed,
  IReadOnlyList<CodeFirstCleanupFailure> Failed, IReadOnlyList<CodeFirstCleanupSkippedItem> Skipped)` and
  `CodeFirstCleanupFailure(CodeFirstCleanupItem Item, string Message)`.
- `CodeFirstCleanupSkippedItem(string Key, CodeFirstCleanupItem? Item, string Reason)`: an item left in
  place. `Item` is `null` for a selected key that no longer matches an obsolete item; otherwise the item
  could not be removed safely, such as a group that still holds properties that were not selected.

Cleanup removes compositions and properties first, then groups and tabs (so a group that held only obsolete
properties is empty by then), then whole types, Data Types and Webhooks. A selected group or tab that still
holds properties at that point is skipped, so it never takes unselected properties with it.
It deletes content values, so the backoffice always shows the preview first. See
[Ownership and cleanup](../how-it-works/ownership-and-cleanup.md).

## Management API

The backoffice dashboard (Settings > Advanced > Code First) uses these endpoints. They are part of the
Umbraco Management API under `/umbraco/management/api/v1/shorthandumbracocodefirstbackoffice/` and require
a signed-in backoffice user (`BackOfficeAccess` policy).

| Method | Path | Returns |
| ------ | ---- | ------- |
| `GET` | `ping` | A plain string, to check that the API is reachable. |
| `GET` | `status` | `CodeFirstStatusResponse` (namespace `Shorthand.UmbracoCodeFirst.Backoffice.Models`): the definition count per kind; one list per kind (`DataTypes`, `DocumentTypes`, `ElementTypes`, `MediaTypes`, `MemberTypes`, `Templates`, `Languages`, `Webhooks`, and all of them together in `Definitions`) with each definition's settings, properties, backoffice link and generated source id, merged with its status and message from the last report; the report's created, updated, unchanged, skipped and failed counts; `CompletedAt` and `HasReport` (`false` until the first synchronization has finished); `SynchronizationError`, the last report's `Error`; and the package `Version`. |
| `GET` | `generated-source/{id}` | The generated sources of one definition. Requires access to the Settings section; `404` when not found. Sources are only available in the Development environment for projects built in `Debug`. |
| `GET` | `cleanup-preview` | `CodeFirstCleanupResponse`. |
| `GET` | `reconciliation-preview` | `CodeFirstReconciliationPreview(SynchronizationReport Synchronization, CodeFirstCleanupResponse Cleanup)` (namespace `Shorthand.UmbracoCodeFirst.Backoffice.Reconciliation`): the last report and the cleanup preview together. |
| `POST` | `cleanup` | Takes a `CodeFirstCleanupRequest` with the keys of the items to remove, removes the selected items that are still obsolete and returns `CodeFirstCleanupResult`. A selection is required: `400` without a body, and an empty `Keys` list removes nothing. |

The OpenAPI document is at `/umbraco/openapi/shorthandumbracocodefirstbackoffice.json`. The API is meant for
the dashboard and may change between versions; prefer the C# contracts in your own code.
