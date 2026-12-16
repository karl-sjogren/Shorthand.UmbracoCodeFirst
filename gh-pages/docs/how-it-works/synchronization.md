---
sidebar_position: 5
title: "Synchronization"
---

# Synchronization

Synchronization writes the definitions from the generated registry into Umbraco. It creates what is
missing, updates what Code First owns and has changed, and leaves everything else alone. It never
deletes anything; removing obsolete definitions is a separate, explicit
[cleanup action](ownership-and-cleanup.md#explicit-cleanup).

## When it runs

### At startup

The package registers a handler for Umbraco's `UmbracoApplicationStartingNotification`. When the
notification reports `RuntimeLevel.Run`, the handler runs synchronization, and Umbraco's startup waits
for it to finish. This includes a boot in which Umbraco has just
completed an unattended install or upgrade. At any other runtime level (for example while the
installer or an upgrade is waiting for a user) nothing is synchronized; it happens on the first start
that reaches `Run`.

The same handler logs a warning when Models Builder's `ModelsMode` is anything but `Nothing`, because
Models Builder models would conflict with the generated ones.

To turn startup synchronization off, set `DisableStartupSynchronization`:

```json
{
  "Shorthand": {
    "UmbracoCodeFirst": {
      "DisableStartupSynchronization": true
    }
  }
}
```

See [Configuration](../api/configuration.md) for all settings.

### Explicitly

`ICodeFirstSynchronizer` is registered in the container and can be called at any time, for example from
a scheduled job, a deployment step or a backoffice action of your own:

```csharp snippet="Reference/HowItWorks/RecipeSynchronization.cs#explicit-synchronization" title="RecipeSynchronizationJob.cs"
```

- Calls are serialized within the process: a second call waits for the first to finish.
- The returned report also replaces the report shown in the backoffice.
- **Call it outside any Umbraco scope.** Synchronization opens its own scopes, and the coordinator
  refuses to run when a scope is already active. It does not throw: every definition is reported as
  `Failed` with the message "Code-first synchronization cannot run inside an existing Umbraco scope."
- Do not keep an explicit call at startup next to the built-in one; that only synchronizes twice.

## Order

Definitions depend on each other: a property needs its Data Type, a Document Type needs its
compositions, a Webhook needs the types it filters on. The synchronizer therefore applies them in this
order:

1. **Languages**, each after its fallback language, otherwise by ISO code.
2. **Templates**, each after its master template (the view's `Layout`, also when it is a path to a
   view in a folder), otherwise by alias. Umbraco refuses to save a Template whose master template
   does not exist yet.
3. **Data Types**, by alias.
4. **Document, Element, Media and Member Types**, depth first: before a type, its compositions and its
   allowed child types are applied, so both exist when the type references them. Ties are broken by
   alias.
5. **Webhooks**, by alias.

Data Types that reference Element Types are the exception to "Data Types before content types": Block
List, Block Grid and Single Block Data Types, Rich Text Data Types with blocks, and Element Pickers that
filter by Element Type alias. They refer to Element Types, and an Element Type can have a property that
uses such a Data Type. They are applied in two steps (a block Data Type without any Element
Type references is applied directly in the Data Type step):

1. In the Data Type step, a new block Data Type is created with an empty configuration, so Element
   Types can use it. An existing one is left as it is.
2. After all content types, the block configuration is resolved to the persisted Element Type keys
   and applied. If a referenced Element Type failed or was skipped, the Data Type fails and its
   existing configuration is kept.

A block Data Type that is new in this run is reported as `Created` even though it was written twice.

## Statuses

Every definition in the registry gets exactly one result:

| Status | Meaning |
| ------ | ------- |
| `Created` | It did not exist and was created. Ownership is recorded. |
| `Updated` | It is owned by Code First, something differed and it was saved. |
| `Unchanged` | It is owned by Code First and already matched. Nothing was saved. |
| `Skipped` | Something with the same identity exists but is not owned by Code First, so it was left alone. The message says why, for example "An existing definition is not owned by code-first and was left unchanged." |
| `Failed` | An error occurred. The message is the exception message. Other definitions still run. |

`Updated` is only reported when a value actually changed; a definition is not saved just because
synchronization ran. A Language that existed without being owned is adopted, and reported as `Updated`
or `Unchanged` depending on whether its settings already matched; it is owned from then on. What "owned" means is described in [Ownership and cleanup](ownership-and-cleanup.md).

## What is applied

Synchronization overwrites the settings that a declaration controls and leaves the rest alone. When a
setting is optional in the attributes (such as `Variations`), leaving it out means "do not manage it",
not "reset it".

### Languages

| | |
| - | - |
| Found by | ISO code. |
| Created with | ISO code, name (the declared name, or the culture's English name), default, mandatory, fallback. |
| Updated | Mandatory and fallback. The name only when one is declared. `IsDefault = true` makes it the default; a declaration without it never unsets the default. |
| Existing, not owned | Adopted: the declared settings are applied as for an owned Language, and it is owned from then on. |
| Never | Deleted. |

### Templates

| | |
| - | - |
| Found by | Alias (from the view's path). |
| Created with | The display name from `UCFTemplate` and the view's content. |
| Updated | Display name and content, when either differs from the view. |
| Existing, not owned | `Skipped`. Code First never adopts a Template created in the backoffice; a Document Type can still allow it by alias. |
| Fails when | The view is missing or empty, or a root view with the flattened alias of a nested view exists. |

The physical view is the source: synchronization reads it, it does not create one. Deploy the `.cshtml`
files even when views are precompiled. Umbraco sets a Template's master template from the view's
`Layout` every time the Template is saved, but only understands a file name. For a path such as
`"~/Views/Shared/Layout.cshtml"`, Code First supplies the alias (`Shared_Layout`) it resolved when the
view was built, found by the view's content. When the content was edited in the backoffice, the path
is resolved again from the views folder, and is only used when it names a code-first Template; see
[`UCFTemplate`](../api/attributes/ucf-template.md#behaviour). Synchronization never writes the view back: the file keeps its exact bytes, including its
encoding and final newline. Only an edit of a Template's content in the backoffice writes the view,
and only when the content differs.

A Template whose view is mapped, because it is nested (such as `Blog/Rss.cshtml`) or because
[`TemplateViewsDirectory`](../api/configuration.md#templateviewsdirectory) is set, is tied to its view
file in two more ways:

- **Renaming it in the backoffice is refused** ("The code-first template '…' cannot be renamed in
  Umbraco."): its alias comes from the view's path, so rename the file instead.
- **Deleting it is refused while a root view with the same alias exists** in the default views folder
  ("A root view conflicts with code-first template '…'."). Remove or rename the root view first.

### Data Types

| | |
| - | - |
| Found by | The declared `Key`, when there is one, then the ownership marker in the Data Type's configuration, not by name. |
| Created with | Name, folder, editor, editor UI, configuration and the declared `Key`. |
| Updated | Name, folder, editor UI alias, editor and the declared configuration keys. |
| Existing, not owned | Never matched, because lookup uses the ownership marker. When a manual Data Type already has the declared name, the declaration is `Skipped` and nothing is created. |

- **Configuration is merged, not replaced.** Each declared key is compared with the stored value and
  written when it differs. Keys you do not declare keep their stored values, including ones set in the
  backoffice.
- **Name clashes.** A Data Type is only created when no manual Data Type has the same name (compared
  case-insensitively). Otherwise it is `Skipped` with "A Data Type named 'Cooking Time' that is not
  owned by Code First already exists. Rename the declaration or delete the manual Data Type.", and
  every type that uses it fails with a message that points at the clash. Umbraco's built-in Data
  Types, such as `Textstring` or `Textarea`, do not count: a declaration with one of their names is
  created next to it as `Textarea (1)`. Pick a distinct name to avoid the near-duplicate;
  [UCF134](../analyzers/ucf134.md) reports these names at compile time.
- **Suffixed names.** A code-first Data Type that Umbraco created as `Cooking Time (1)`, for example
  next to a built-in one or before name clashes were checked, stays owned: it keeps updating, and the
  suffixed name is accepted rather than renamed on every run.
- **Changing the editor** does not convert stored values or change the database storage type. An
  unknown editor alias fails the Data Type without applying any change.

### Document, Element, Media and Member Types

| | |
| - | - |
| Found by | The declared `Key`, when there is one, then the alias. Element Types are Document Types with `IsElement` set. |
| Created with | Everything below, and the declared `Key`. |
| Existing, not owned | `Skipped`. |

For a type Code First owns, these are applied on every run:

- **Type settings:** name, description, icon, folder, element flag, allowed as root, allowed in library,
  and allowed child types (replaced by the declared list, in declared order). `Variations` only when
  declared.
- **Templates (Document Types):** the allowed templates are replaced by the declared list. The default
  template is set only when declared and must be one of the allowed templates.
- **History cleanup (Document Types):** only when `UCFHistoryCleanup` is declared; then all three values
  are set.
- **Collection (Document and Media Types):** a declared `UCFCollection` creates or updates a list view Data
  Type that Code First owns. Removing the declaration removes that list view from the type. A list view
  configured in the backoffice is not replaced; the type fails with a message instead.
- **Compositions:** declared compositions are added. A composition that is no longer declared is kept,
  because removing it deletes the content stored in its properties; the
  [cleanup action](ownership-and-cleanup.md#explicit-cleanup) removes it.
- **Tabs and groups:** created when missing; name, sort order and type (tab or group) updated. Changing
  the type fails the content type while the tab or group still holds manual properties or nested groups.
- **Properties:** created when missing. For existing properties: name, description, sort order, mandatory and
  mandatory message, validation expression and message, label on top, `Variations` (when declared), the
  tab or group it is in, and its Data Type.
- **Member Type properties:** the sensitive data, member can edit and member can view flags from
  `UCFMemberProperty` (all off for a plain `UCFProperty`).

Things that are kept:

- Properties, tabs and groups that are not declared, such as ones added in the backoffice. Their sort
  orders are reserved: a declared property that would take the same position moves to the next free one.
- A composition that is no longer declared (see above).

A property's Data Type is only switched when the old and new Data Types store values the same way (the
same database storage type); otherwise the type fails with a message asking you to migrate the values
and change the Data Type manually. Even with the same storage type, values are not converted.

### Webhooks

| | |
| - | - |
| Found by | The key recorded when Code First created it. |
| Created with | Name, description, events, content types and the declared enabled state, plus URL and headers from configuration. Configuration can also override the enabled state. |
| Updated | Everything above. Configured headers replace the webhook's headers. |
| Existing, not owned | Never adopted: a webhook created in the backoffice is a different webhook. |

The URL and headers come from `Shorthand:UmbracoCodeFirst:Webhooks:<alias>`, because they usually differ
per environment. Without a URL the webhook is saved disabled, with a placeholder URL, and the result
message says which setting is missing. A webhook fails when a Document or Media Type it filters on
failed or was skipped. See [Webhooks](../getting-started/webhooks.md).

## The report

The result of a run is a `SynchronizationReport`: a completion time and one item per definition with
kind, alias, name, status and message. It is kept in memory by `ISynchronizationReportStore` and
replaced by the next run. It is not persisted, so after a restart you see the report of the
synchronization that ran during that start.

The [backoffice page](backoffice.md) combines it with the registry:

- Before the first report exists, every definition is shown as `Pending` with "No synchronization
  report is available yet."
- A definition that is missing from a completed report is shown as `Skipped` with "No synchronization
  result is available for this definition."
- When the run could not start at all, for example because of a coordination error, the error is shown
  in the header and every definition is reported as `Failed` with it.

## Error handling

Each definition is applied in its own `try`/`catch`. When it fails:

- the exception is logged with the definition's alias,
- the item is recorded as `Failed` with the exception message,
- synchronization continues with the next definition, and startup continues.

Typical messages:

- `The data type 'cookingTime' references unknown editor 'My.Editor'.`
- `The DocumentType 'recipe' property 'recipeTitle' references unknown data type 'recipeShortText'.`
  (usually because that Data Type failed earlier in the same run)
- `The DocumentType 'recipe' property 'recipeTitle' references data type 'recipeShortText', which was skipped because a manual Data Type named 'Short text' already exists.`
- `The DocumentType 'recipe' references unknown composition 'recipeMetadata'. A composition must be of the same kind as the type that uses it.`
- `Multiple code-first data types have alias 'cookingTime'. Give each data type a unique name or set its Alias explicitly.`
- Umbraco's own validation results, such as `Could not update the document type 'recipe': InvalidAlias.`

A failure is not rolled back across definitions: what was saved before the failing definition stays
saved. Fix the cause and restart (or call `ICodeFirstSynchronizer` again); the next run continues from
the current state.

## Clustered deployments

By default synchronization is serialized only within one process. When several instances share a
database (load balancing, slot swaps, rolling deployments), enable cluster coordination on **every**
instance:

```json
{
  "Shorthand": {
    "UmbracoCodeFirst": {
      "EnableClusterCoordination": true
    }
  }
}
```

Restart the application after changing this setting. With coordination enabled:

- When an instance first synchronizes, it registers itself with a fingerprint of its definitions (a
  SHA-256 hash of the registry, including the template content hashes) in Umbraco's key/value store under
  `shorthand.umbraco-codefirst:synchronization-coordination`. The state is updated in short
  transactions under Umbraco's key/value write lock; the synchronization itself uses normal scopes.
- Only one instance synchronizes at a time. Others wait, checking every second, for up to two minutes,
  and then fail with "Timed out waiting for another code-first synchronization. A stopped instance may
  require recovery."
- Instances with the same fingerprint synchronize one after the other. An instance with **different**
  definitions fails without writing while another registered instance exists, so an old and a new
  version never fight over the definitions. Drain old instances before starting the new version, and
  restart any new instance whose synchronization was blocked.
- Coordination needs Umbraco's distributed locking. If it is not enabled, synchronization fails instead
  of running uncoordinated.
- A graceful shutdown removes the instance's registration.

Coordination only protects writers that go through the registered `ICodeFirstSynchronizer`. Instances
without the setting, older versions and manual changes do not take part.

### Recovery

A crash or a lost database connection can leave a claim or a registration behind. It is deliberately
not expired or taken over automatically, because Code First cannot tell a dead instance from a paused
one. Synchronization then keeps failing with a timeout or a "different definitions" error. To recover:

1. **Stop every instance that can synchronize** and verify they are stopped, including paused or
   partitioned ones. Clearing the claim while a writer is alive allows concurrent writes.
2. Clear the coordination value. One way is a temporary piece of code that runs right after
   `await app.BootUmbracoAsync();` in `Program.cs`:

   ```csharp snippet="Reference/HowItWorks/RecipeSynchronization.cs#coordination-recovery" title="RecipeCoordinationRecovery.cs"
   ```

   Call `RecipeCoordinationRecovery.TryRecover(app)` after booting and stop (`return`) when it
   returns `true`, so the recovery process exits without serving requests.

3. Run that process once with `UCF_RECOVER=true` and
   `Shorthand__UmbracoCodeFirst__DisableStartupSynchronization=true` in its environment and wait for it
   to exit.
4. Remove the temporary code and both environment variables, then start the instances normally.
