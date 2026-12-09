---
sidebar_position: 1
title: API reference
slug: /api
---

# API reference

Reference for every attribute, configuration setting, MSBuild property and public type in Code First. For
an introduction, start with [Getting started](../getting-started/installation.md); for how the pieces fit
together, see [How it works](../how-it-works/architecture.md).

## Pages

- [Attributes](attributes/index.md): the shared rules and one page per attribute.
- [Configuration (appsettings)](configuration.md): the `Shorthand:UmbracoCodeFirst` settings and the Models
  Builder mode.
- [MSBuild properties](msbuild.md): the `UmbracoCodeFirst*` properties, the `UCFB001`/`UCFB002` build
  warnings and how to see the generated code.
- [Property editors and configuration](property-editors.md): the `UmbracoEditors` catalog, typed
  configuration classes and return-type checks.
- [Block editor configuration](block-editors.md): Block List, Block Grid, Single Block, rich text, element
  pickers, media pickers and dynamic roots.
- [Generated constants](generated-constants.md): Data Type aliases, property aliases, published models,
  `UmbracoTemplates`, `UmbracoIcons`, `UmbracoWebhookEvents` and more.
- [Services and contracts](services.md): what is registered, the public contracts and the Management API.
- [Registry and metadata](registry-and-metadata.md): the generated registry, the definition records and the
  synchronization results.
- [Analyzers](../analyzers/index.md): one page per diagnostic.

## Attribute map

| You want | Attribute | Applied to |
| -------- | --------- | ---------- |
| A Document Type | [`UCFDocument`](attributes/ucf-document.md) | `partial` class |
| An Element Type | [`UCFElementType`](attributes/ucf-element-type.md) | `partial` class |
| A Media Type | [`UCFMedia`](attributes/ucf-media.md) | `partial` class |
| A Member Type | [`UCFMember`](attributes/ucf-member.md) | `partial` class |
| A Data Type | [`UCFDataType`](attributes/ucf-data-type.md) | `partial` class |
| A property | [`UCFProperty`](attributes/ucf-property.md) | property of a type class |
| A Member Type property with member settings | [`UCFMemberProperty`](attributes/ucf-member-property.md) | property of a `UCFMember` class |
| A tab | [`UCFTab`](attributes/ucf-tab.md) | property (or a derived attribute) |
| A group | [`UCFGroup`](attributes/ucf-group.md) | property (or a derived attribute) |
| Regex validation | [`UCFValidation`](attributes/ucf-validation.md) | property (or a derived attribute) |
| A description | [`UCFDescription`](attributes/ucf-description.md) | type class or property |
| A composition | [`UCFComposite`](attributes/ucf-composite.md) | type class, once per composition |
| A backoffice folder | [`UCFFolderPath`](attributes/ucf-folder-path.md) | type or Data Type class |
| A collection (list view) | [`UCFCollection`](attributes/ucf-collection.md) | Document or Media Type class |
| A history cleanup policy | [`UCFHistoryCleanup`](attributes/ucf-history-cleanup.md) | Document or Element Type class |
| A Template | [`UCFTemplate`](attributes/ucf-template.md) | Razor view, with `@attribute` |
| A Language | [`UCFLanguage`](attributes/ucf-language.md) | `partial` class |
| A Webhook | [`UCFWebhook`](attributes/ucf-webhook.md) | `partial` class |

[`UCFType`](attributes/ucf-type.md) is the abstract base of the four content type attributes.

## Namespaces

| Namespace | Contains |
| --------- | -------- |
| `Shorthand.UmbracoCodeFirst.Attributes` | All `UCF*` attributes. |
| `Shorthand.UmbracoCodeFirst` | Generated `UmbracoTemplates` and `UmbracoIcons`. |
| `Shorthand.UmbracoCodeFirst.PropertyEditors` | `UmbracoEditors`, `UmbracoEditor`, `TiptapToolbar`, `TiptapExtension`, `TiptapStatusbar`, `UmbracoCodeEditorLanguages`. |
| `Shorthand.UmbracoCodeFirst.Metadata` | Registry records, configuration base classes, block and collection types, `UmbracoWebhookEvents`, `CodeFirstHelper<T>`. |
| `Shorthand.UmbracoCodeFirst.Contracts` | `ICodeFirstSynchronizer`, `ICodeFirstDefinitionStore`, `ICodeFirstBlockDefinitionStore`, `ISynchronizationReportStore`. |
| `Shorthand.UmbracoCodeFirst.Synchronization` | `CodeFirstSynchronizer` and the report types. |
| `Shorthand.UmbracoCodeFirst.Backoffice.Contracts` | Cleanup, ownership and generated source contracts. |
| `Shorthand.UmbracoCodeFirst.Generated` | The generated registry in your project. |
