---
sidebar_position: 8
title: "Limitations"
---

# Limitations

Code First covers the definitions most sites declare, and it is deliberately conservative about
changing data. This page lists what it does not do, what it leaves to you on purpose, and behaviours
that tend to surprise. Planned work is tracked in the
[limitations and roadmap](https://github.com/karl-sjogren/Shorthand.UmbracoCodeFirst/blob/develop/docs/limitations-and-roadmap.md)
document in the repository.

## Not supported

- **Document Blueprints.** Blueprints are prefilled content that editors set up for their own use, so
  they are managed in the backoffice.
- **Templates declared in C#.** A Template is a Razor view with `@attribute [UCFTemplate("...")]`; the
  view file is the declaration. The master template comes from the view's `Layout`, not from an
  attribute.
- **Some collection settings.** `UCFCollection` supports the built-in list and grid layouts for Document and
  Media Types. Custom grid views, the collection workspace's icon and name, content-first mode and bulk
  action configuration cannot be declared. A collection configured in the backoffice is not replaced.
- **Read-only mode.** Whether a property editor supports read-only mode is declared by the editor's own
  manifest, so there is no Code First setting for it.
- **Published models for Media and Member Types.** They get `PropertyAliases` constants for the
  properties they declare, but no typed model.
- **Internal, nested, file-local or generic declaration classes.** Every declaration class must be a
  `public partial class` directly in a namespace, without type parameters. That is the shape Umbraco's own
  Models Builder generates and the only one Umbraco supports, so Code First does not rely on other shapes
  that only happen to work. Any other shape gets [UCF135](../analyzers/ucf135.md).
- **Compositions across projects in generated code.** A composition from a referenced assembly is
  synchronized, but its interface and properties are not added to the composing model.
- **Derived tab, group and validation attributes from another project.** The generator reads a derived
  attribute such as `SeoTabAttribute : UCFTabAttribute` from its source, and a referenced project or
  package only provides compiled metadata. Declare derived attributes in the project that uses them, or
  apply `UCFTab`, `UCFGroup` or `UCFValidation` directly; a derived attribute from another assembly gets
  [UCF136](../analyzers/ucf136.md).
- **Several registries.** One registry is used per application; registries in different projects are
  not merged. See [Registry discovery](architecture.md#registry-discovery).
- **More than one Umbraco major per package version.** Version 19.x of the packages targets Umbraco 19
  on .NET 11 only.

## Left to you on purpose

- **Deleting anything.** Synchronization never deletes. The explicit [cleanup action](ownership-and-cleanup.md#explicit-cleanup)
  removes obsolete Data Types, content types, properties, tabs, groups, compositions and Webhooks after
  a preview. It does not remove Templates or Languages; delete those in the backoffice.
- **Migrating content.** Renaming an alias creates a new definition, and changing a property's Data Type
  or a Data Type's editor does not convert stored values. A property's Data Type is only switched
  when the database storage type stays the same; otherwise synchronization fails for that type and you
  change it manually after migrating the values.
- **Taking over existing definitions.** Document Types, Data Types, Templates and Webhooks created in the
  backoffice are never adopted, and a manual Data Type with the declared name makes the declaration
  `Skipped`; a Language with the declared ISO code always is adopted, and its settings are overwritten. See
  [Ownership and cleanup](ownership-and-cleanup.md#definitions-created-in-the-backoffice).
- **Code fixes that need a decision.** Diagnostics such as duplicate aliases or the choice of a Data Type
  have no automatic code fix.

## Known behaviours

- **Ownership is per type, not per property.** A property, tab or group added in the backoffice to a
  code-first type is kept by synchronization but listed as obsolete by cleanup, selected like every other
  item; uncheck it in the preview to keep it.
- **Declared settings are reset on every start.** Changes in the backoffice to anything a declaration
  controls (names, descriptions, icons, folders, allowed children and templates, property settings) are
  overwritten by the next synchronization. See
  [Manual edits](ownership-and-cleanup.md#manual-edits-to-code-first-definitions).
- **Optional settings are not reset.** Leaving out `Variations`, a default template or
  `UCFHistoryCleanup` leaves Umbraco's current value as it is; it does not reset it.
- **Derived aliases lowercase letters inside words.** `SEO URL` becomes `seoUrl`. Set `Alias` for other
  casing; see [Aliases and naming](aliases-and-naming.md).
- **Mapped Templates cannot be renamed in the backoffice.** A nested Template, or any Template when
  `TemplateViewsDirectory` is set, takes its alias from the view path; rename the file instead. See
  [Synchronization](synchronization.md#templates).
- **Template aliases keep the file name's case.** `Recipe.cshtml` has the alias `Recipe`, not `recipe`.
- **The report is in memory.** The synchronization report is not stored; after a restart the backoffice
  shows the run from that start. In a cluster each instance has its own report.
- **Synchronization is per process unless coordinated.** Instances that share a database must enable
  [cluster coordination](synchronization.md#clustered-deployments). A crashed instance can leave a claim
  that needs manual [recovery](synchronization.md#recovery).
- **A failed definition can block others.** A Document Type that uses a Data Type which failed, a block
  Data Type whose Element Type failed, or a Webhook whose content type failed, fails too.
- **Blocks reference code-first Element Types only.** Every Element Type a block Data Type references by
  alias or model type must be one that Code First owns; an Element Type created in the backoffice cannot
  be referenced that way. See [Block editors](../api/block-editors.md#codefirstblocktype).
- **Debug builds embed source.** The source catalog for the backoffice viewer contains the original
  declaring files and is compiled into Debug assemblies. See
  [The source catalog](source-generator.md#the-source-catalog).
- **Removing a composition deletes data.** That is why only cleanup does it. The same holds for
  removing properties and deleting Document Types.
