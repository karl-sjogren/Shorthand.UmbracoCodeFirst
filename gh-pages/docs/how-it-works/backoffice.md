---
sidebar_position: 7
title: "The backoffice page and API"
---

# The backoffice page and API

The `Shorthand.UmbracoCodeFirst.Backoffice` package adds a **Code First** page to the Umbraco
backoffice at **Settings > Advanced > Code First**
(`/umbraco/section/settings/workspace/shorthand-code-first`). It shows every definition in the
generated registry next to the result of the latest [synchronization](synchronization.md), so you can
see what Code First did at startup and why something failed. Apart from the cleanup action, the page
is read-only: definitions are changed in code.

The package also adds a **Code First documentation** link to the backoffice Help menu, and a **Code First**
dashboard to the Content section.

## The Content dashboard

The dashboard is a tab on the Content section's start page, after Umbraco's own Welcome and
Redirect URL Management tabs. It is shown only to users with
access to the Settings section, and it uses the same status endpoint as the page:

- after a synchronization without skipped or failed definitions, one line with the number of
  definitions and when the run completed;
- otherwise the failed and skipped counts, the synchronization error if there was one, and a table of
  the failed and skipped definitions with their kind, name, alias and message. Each count is a number
  of definitions: a property or group that cannot be synchronized fails the type it belongs to;
- before the first report, a message that no synchronization report is available.

**Open Code First** links to the full page.

When another tab is open, the Code First tab shows a badge if the last synchronization needs
attention: red when definitions failed or synchronization raised an error, yellow when definitions
were only skipped.

## The header

The header summarizes the latest synchronization:

- **Title, description and the installed Code First version.**
- **Overall status:** "Synchronization completed", "Synchronization completed with failures" or "No
  synchronization report available" (before the first run has finished, or when startup
  synchronization is disabled and nothing has called the synchronizer).
- **Last synchronized:** when the latest run completed. Shown only once a report exists.
- **A synchronization error**, when the run could not start at all, for example a coordination failure
  or a call from inside an Umbraco scope.
- **Counters:** generated definitions in total and per kind (Data Types, Document Types, Element Types,
  Media Types, Member Types, Templates, Languages, Webhooks), and how many were created, updated,
  skipped and failed in the latest run. The failed counter is highlighted when it is not zero.
- **Clean up obsolete items**, which opens the [cleanup review](#cleanup).

## The definition tabs

Below the header, each kind of definition has its own tab: Data Types, Document Types, Element Types,
Media Types, Member Types, Templates, Languages and Webhooks. Only kinds with at least one definition
get a tab. The tab label shows the number of definitions and a red badge with the number of failures.
When the page opens, the first tab with a failure is selected, or the first tab if nothing failed.

| Tab | Columns |
| --- | ------- |
| Data Types | Name, Editor (formatted like Umbraco: `EditorUiAlias \| EditorAlias`), Folder, Status, Actions |
| Document, Element, Media and Member Types | Name, Alias, Properties (count), Folder, Status, Actions |
| Templates | Name, Alias, Folder, Status, Actions |
| Languages | Name, ISO code, Default, Mandatory, Fallback, Status, Actions |
| Webhooks | Name, Alias, Events, Content types ("All" when not filtered), Enabled, Status, Actions |

### Statuses and messages

The Status column shows the result of the latest run: Created, Updated, Unchanged, Skipped or Failed, or
Pending before the first report. The meaning of each is described under
[Statuses](synchronization.md#statuses). Below the status, the result's message is shown when there is
one, such as the reason a definition was skipped, the exception message of a failure, or a webhook's
missing URL. Failed rows are highlighted. Messages come from the server and are shown as received, in
English.

Webhook URLs and header values come from configuration and are never shown.

### Expanding a type

Rows on the Document, Element, Media and Member Type tabs expand when you click them (or press Enter or
Space). The expanded row shows what the declaration contains:

- **Settings:** the type's description, icon, allowed as root, allowed in library, variations,
  collection layouts and page size, history cleanup, default and allowed templates, allowed children and
  compositions, and the layout: the tabs and groups with their names and aliases.
- **Properties:** name and description, alias, Data Type, the tab and group, and validation (mandatory,
  regular expression, messages), plus the variation and, for Member Types, the sensitive data, member
  can edit and member can view settings.

This is the declared state from the registry, not a read-back from Umbraco. Use **Open in Umbraco** to
see the stored definition.

### Row actions

The **...** button on a row opens its actions:

- **Open in Umbraco** opens the definition's own workspace (the Data Type, Document Type, Template,
  Language or Webhook editor). It is available once the definition exists in Umbraco: Data Types are
  found by their ownership marker, content types and Templates by alias, Languages by ISO code and
  Webhooks by the key Code First recorded.
- **View generated code** opens a read-only, syntax-highlighted viewer with the generated and original
  sources for that definition. See below.

### View generated code

The viewer has a file picker with:

- the original files that declare the definition (marked "Original"), including the Razor view for a
  Template; a partial class declared in several files lists each of them,
- the files generated for the definition, such as its published model or `Alias` constant,
- the complete shared registry (`CodeFirstRegistry.g.cs`) and, for Templates, `UmbracoTemplates.g.cs`.

The files come from the [source catalog](source-generator.md#the-source-catalog) compiled into the
assembly, so they show the state at build time, not the files on disk. The action is only offered when
all of these hold:

- the project that contains the registry was built in **Debug** (in a separate models project, it is
  that project's configuration that counts),
- the site runs in the **Development** environment,
- the registry in use is the generated `GeneratedCodeFirstDefinitionRegistry`, not a custom
  `ICodeFirstDefinitionRegistry` registered in its place,
- the catalog has at least one file for the definition.

Otherwise the action is not shown and the endpoint returns `404 Not Found`. The endpoint also requires
access to the Settings section, which every user who can open the page has.

:::warning
The catalog is part of the Debug assembly whether or not the viewer is enabled, and it contains the
original declaring files in full. Do not distribute Debug builds if that source is sensitive.
:::

## Cleanup

**Clean up obsolete items** opens a review panel above the tabs. It lists every candidate with its
kind, name, alias and parent, and a warning that removing a composition also deletes the content stored
in its properties. Each candidate has a checkbox and all of them start out selected; the header
checkbox selects all or none, and the text above the table says how many of the items will be removed.
Properties, tabs and groups added by hand to a code-first type are listed too, so uncheck them to keep
them. Select **Cancel** to close the panel without changes, or **Proceed with cleanup** to remove the
selected items; the button is disabled when nothing is selected. The panel then shows how many items
were removed, the failures, and the selected items that were left in place with the reason, and the
status tables are reloaded. The rules for what is listed and removed are in
[Ownership and cleanup](ownership-and-cleanup.md#explicit-cleanup).

## Management API

The page uses the Management API endpoints of the package's own OpenAPI document
(`/umbraco/openapi/shorthandumbracocodefirstbackoffice.json`). All routes start with
`/umbraco/management/api/v1/shorthandumbracocodefirstbackoffice/`:

| Method and route | Returns | Authorization |
| ---------------- | ------- | ------------- |
| `GET ping` | `"Pong"` | `BackOfficeAccess` |
| `GET status` | Every definition with its declared settings, properties, latest status, message, backoffice URL and generated source id, plus the counters and the report's completion time and error. | `BackOfficeAccess` |
| `GET generated-source/{id}` | The generated and original files for one definition. `404` when the catalog is not available. Not cached. | `BackOfficeAccess` and `SectionAccessSettings` |
| `GET cleanup-preview` | The cleanup candidates. Changes nothing. | `BackOfficeAccess` |
| `GET reconciliation-preview` | The latest synchronization report and the cleanup preview in one response, for diagnostics and tooling. Changes nothing. | `BackOfficeAccess` |
| `POST cleanup` | Takes a body with `keys`, the `key` of each preview item to remove. Recomputes the candidates and removes the selected ones that are still obsolete. Returns the number removed, the removed items, the failures and the skipped items. `400` without a body. | `BackOfficeAccess` |

`BackOfficeAccess` and `SectionAccessSettings` are Umbraco's authorization policies: any authenticated
backoffice user, and a backoffice user with access to the Settings section. Requests authenticate like
any other Management API call, with a backoffice token or an API user.

:::note
Only `generated-source` requires Settings access. Any backoffice user can call `POST cleanup`; restrict
access to the Management API if that is a concern for your editors.
:::

The generated source id in the status response is a random value created when the application starts.
It identifies a definition only for the life of the process.

## Localization

The page's own text uses Umbraco's localization, with English (`en`) and Swedish (`sv`) included. The
backoffice picks the language from the user's settings and falls back to English. Definition names,
aliases and server messages are shown as they are, without translation.
