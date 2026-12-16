# Limitations and roadmap

## Implemented

- `UCFDataType`, `UCFDocument`, `UCFElementType`, `UCFMedia`, `UCFMember`, `UCFProperty`,
  `UCFMemberProperty`, `UCFDescription`, `UCFTab`, `UCFGroup`, `UCFValidation`, `UCFComposite`,
  `UCFCollection`, `UCFHistoryCleanup`, `UCFFolderPath`, `UCFTemplate`, `UCFLanguage` and `UCFWebhook`, with derivable
  tab/group/validation/property attributes
- Registry, published-model and Data Type `Alias` generation
- Data Type creation/update including editor UI alias, typed configuration and raw JSON configuration
- Document Type creation/update: name, description, icon, element/root/library flags, tabs, groups,
  properties (mandatory with message, validation, label position, sort order), compositions,
  history cleanup
- Document, Media and Member Type synchronization with folders, tabs/groups, properties and
  same-kind compositions; member property settings (sensitive data, member can view/edit)
- Template creation/update from Razor views declared with `UCFTemplate`
- Prototype writable models (`BlogPost.Writable`) and `ICodeFirstContentEditor` for creating and saving
  documents and library elements from code
- Non-destructive, ownership-based reconciliation with per-definition error reporting
- Backoffice page with split tables, links, property details, settings, errors and localization
- Explicit backoffice cleanup preview and confirmation for obsolete owned items
- Analyzer and generator diagnostics UCF001 and UCF100–UCF134, with
  [help pages](https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/docs/analyzers) and code fixes for many of them (see the
  [analyzer overview](https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/docs/analyzers))

## Declared and synchronized

The Umbraco adapter applies these settings where the Umbraco 19 API exposes them directly:

- `DefaultTemplateAlias` and `AllowedTemplateAliases` for Document Types
- `AllowedChildAliases` for Document, Media and Member Types
- `Variations` for supported content-type categories and for individual properties
- Languages declared with `UCFLanguage` (created or adopted, never deleted)
- Webhooks declared with `UCFWebhook`, with the URL and headers read from configuration per
  environment (created disabled when no URL is configured; removed only by explicit cleanup)
- The master template of a `UCFTemplate` view, which Umbraco takes from the view's Razor `Layout`
  each time the template is synchronized

Collection configuration supports the built-in document and media list/grid layouts. Custom
collection layouts and the workspace icon, name and content-first settings are not supported.

## Remaining limitations

- Full catalog-driven typed, per-editor Data Type settings; reusable configuration types and raw
  `ConfigurationJson` compatibility are available, while editor-specific schema validation remains
  in progress
- Changing the Data Type of an existing property
- Automatic deletion/migration (removed definitions, properties, tabs, groups remain until the
  explicit cleanup action is applied)
- Code fixes for diagnostics that need a human decision (for example UCF101 duplicate aliases, UCF110
  composition kinds or UCF123 Data Type choice) are deliberately not provided
- Persisting the synchronization report across restarts
- Per-property/group ownership markers (cleanup currently treats direct structure on an owned
  type as code-first-managed)
- One Umbraco major per package version: 19.x targets Umbraco 19 on .NET 11 only (see
  [Umbraco version lines](development.md#umbraco-version-lines))

## Known behaviours worth knowing

- Document Type and composition ownership is stored in Umbraco's persisted key/value store and is
  not shown in the editor-facing description. Legacy description markers are removed during the
  next synchronization.
- A property with both `UCFTab` and `UCFGroup` is placed in the group.
- Generated aliases are camel-cased from the display name, splitting on spaces, punctuation and
  case changes (`"Product page"` and `"ProductPage"` both become `productPage`); supply an explicit
  `Alias` for anything else.
- A Document Type that already exists without ownership metadata is skipped, not adopted.
- Analyzer help links point at the [documentation site](https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/docs/analyzers), which is deployed from `develop`.
- Read-only support (`supportsReadOnly`) is declared by each property editor in its own manifest,
  not by a property, Data Type or Document Type, so there is no code-first setting for it.

## Backoffice parity gaps (reviewed against Umbraco 18)

### Collection settings

- **Custom grid view alias** – grid always uses built-in `Umb.CollectionView.{entity}.Grid`; table view
  supports `ListViewAlias`
- **Workspace icon** – custom icon for the collection workspace
- **Workspace name** – custom name for the collection workspace
- **Content-first mode** – toggle between content-first vs collection-first display
- **Bulk action configuration** – configure which bulk actions are available

## Out of scope

- **Document blueprints** – blueprints are pre-filled content that editors set up for their own
  convenience, so they are managed in the backoffice rather than declared in code.
- **Creating templates from code** – a template is a Razor view marked with `UCFTemplate`, so it is
  declared by writing the `.cshtml` file.

## Possible next stages

1. Add concrete list-view entity aliases/keys.
2. Typed settings for common editors and validation of `ConfigurationJson`.
3. Opt-in destructive migrations beyond the explicit cleanup workflow.
4. Per-member ownership markers and finer-grained manual-structure preservation.
5. Typed writable values for media pickers, block editors, tags and the Umbraco 19 picker editors, which are
   raw `object?` values today; writable models for Media and Member Types.
