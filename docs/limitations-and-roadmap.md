# Limitations and roadmap

## Implemented

- `UCFDataType`, `UCFDocument`, `UCFProperty`, `UCFDescription`, `UCFTab`, `UCFGroup`,
  `UCFValidation`, `UCFComposite`, with derivable tab/group/validation attributes
- Registry, published-model and Data Type `Alias` generation
- Data Type creation/update including editor UI alias and raw JSON configuration
- Document Type creation/update: name, description, icon, element/root/library flags, tabs, groups,
  properties (mandatory, validation, label position, sort order), compositions
- Non-destructive, ownership-based reconciliation with per-definition error reporting
- Document, Media and Member Type synchronization with folders, tabs/groups and properties
- Backoffice page with split tables, links, property details, settings, errors and localization
- Explicit backoffice cleanup preview and confirmation for obsolete owned items
- Analyzers UCF100–UCF107, generator diagnostic UCF001

## Declared and synchronized

The Umbraco adapter applies these settings where the Umbraco 18.3 API exposes them directly:

- `DefaultTemplateAlias` and `AllowedTemplateAliases` for Document Types
- `AllowedChildAliases` for Document, Media and Member Types
- `Variations` for supported content-type categories

Collection configuration supports the built-in document and media list/grid layouts. Custom
collection layouts and the workspace icon, name and content-first settings are not supported.

## Remaining limitations

- Full catalog-driven typed, per-editor Data Type settings; reusable configuration types and raw
  `ConfigurationJson` compatibility are available, while editor-specific schema validation remains
  in progress
- Changing the Data Type of an existing property
- Automatic deletion/migration (removed definitions, properties, tabs, groups remain until the
  explicit cleanup action is applied)
- Analyzer code fixes
- Persisting the synchronization report across restarts
- Per-property/group ownership markers (cleanup currently treats direct structure on an owned
  type as code-first-managed)
- Multi-version support: the code targets Umbraco 18.3 and .NET 10 only

## Known behaviours worth knowing

- Document Type and composition ownership is stored in Umbraco's persisted key/value store and is
  not shown in the editor-facing description. Legacy description markers are removed during the
  next synchronization.
- A property with both `UCFTab` and `UCFGroup` is placed in the group.
- Generated aliases lower-case letters inside words (`ProductPage` → `productpage`); supply explicit
  aliases for mixed case.
- A Document Type that already exists without the marker is skipped, not adopted.
- Analyzer help links point at the `feature/initial-implementation` branch until merged.

## Backoffice parity gaps (Umbraco 18)

### Document Type settings

- **History cleanup** – `HistoryCleanup` settings (enable/disable, keep all versions, keep latest versions
  for days)
- **Per-property culture variations** – `Variations` on individual properties, not just at type level
- **Mandatory with message** – `MandatoryMessage` custom validation message for mandatory fields

### Member Type settings

- **IsSensitive** – masks property values in backoffice for sensitive member data
- **MemberCanView** – controls whether members can view this property value
- **MemberCanEdit** – controls whether members can edit this property value
- **Compositions** – member types cannot currently use `UCFComposite`

### Media Type settings

- **Compositions** – media types cannot currently use `UCFComposite`

### Template settings

- **Master template** – specifying a parent/master template for layout inheritance
- **Code-first template creation** – currently requires pre-existing Razor files

### Collection settings

- **Custom grid view alias** – grid always uses built-in `Umb.CollectionView.{entity}.Grid`; table view
  supports `ListViewAlias`
- **Workspace icon** – custom icon for the collection workspace
- **Workspace name** – custom name for the collection workspace
- **Content-first mode** – toggle between content-first vs collection-first display
- **Bulk action configuration** – configure which bulk actions are available

### Data Type / Property Editor configurations

Editors with partial typed configuration (raw JSON only for some properties):

- **Checkbox List** – `Items` is raw JSON only
- **Color Picker** – `Items` (color palette) is raw JSON only
- **Content Picker** – `DynamicRoot` is raw JSON only
- **Document Picker** – `DynamicRoot` is raw JSON only
- **Dropdown** – `Items` is raw JSON only
- **Eye Dropper** – `Items` is raw JSON only
- **File Upload** – `FileExtensions` is raw JSON only
- **Image Cropper** – `Crops` is raw JSON only (Media Picker has typed crops)
- **Radio Button List** – `Items` is raw JSON only

### Property settings

- **SupportsReadOnly** – mark property as supporting read-only mode

### Additional Umbraco features

- **Webhook configuration** – per-document-type webhook event triggers
- **Document blueprints** – content blueprints/scaffolds
- **Segment variations** – property-level segment configuration

## Possible next stages

1. Add concrete list-view entity aliases/keys.
2. Typed settings for common editors and validation of `ConfigurationJson`.
3. Opt-in destructive migrations beyond the explicit cleanup workflow.
4. Per-member ownership markers and finer-grained manual-structure preservation.
5. Code fixes for the analyzers; switch help links to `main`.
