---
sidebar_position: 6
title: "Ownership and cleanup"
---

# Ownership and cleanup

Code First shares the database with editors and with whatever else configures Umbraco. To stay safe it
follows one rule: **synchronization is non-destructive**. It creates and updates definitions that Code
First owns, it never changes definitions it does not own, and it never deletes anything. Removing
obsolete definitions is a separate action that you start yourself, after reviewing a preview.

## How ownership is tracked

When synchronization creates a definition, it records that Code First created it. Later runs only update
definitions with such a record. The record lives in Umbraco's own database, so it survives restarts and
deployments, and it is tied to the Umbraco key of the definition, not just to its alias.

| Definition | Ownership record |
| ---------- | ---------------- |
| Data Type | A `shorthand.umbraco-codefirst` entry in the Data Type's configuration data, holding the code-first alias. Collection list views also get `shorthand.umbraco-codefirst.collection`. |
| Document, Element, Media and Member Type | A key/value entry `shorthand.umbraco-codefirst:content-type:<alias>` holding the type's key, its alias and the compositions declared in code (including ones no longer declared that cleanup has not removed yet). |
| Template | A key/value entry `shorthand.umbraco-codefirst:template:<alias>` holding the template's key. A mapped Template (a nested view, or any view when `TemplateViewsDirectory` is set) also gets `shorthand.umbraco-codefirst:template:<alias>:content-hash`, a hash of the view content that decides whether the Template is `Unchanged` or `Updated`. |
| Language | A key/value entry `shorthand.umbraco-codefirst:language:<iso code>` holding the language's id. |
| Webhook | A key/value entry `shorthand.umbraco-codefirst:webhook:<alias>` holding the webhook's key. |

The key/value entries are stored in Umbraco's key/value table (`IKeyValueService`), with template,
language and webhook aliases in lowercase. Content type records only count when the stored key matches
the current type: if someone deletes a code-first Document Type and creates a new one with the same
alias in the backoffice, the new one is not owned.

Nothing is written into names or descriptions, so editors do not see the records. Sites upgraded from
early versions, which kept a marker line in a Document Type's description, are migrated on the next
synchronization: the marker is removed from the description and turned into a key/value entry.

## Definitions created in the backoffice

A definition without an ownership record is never changed by synchronization:

- **Document, Element, Media and Member Types and Templates** with the same alias as a declaration are
  reported as `Skipped` and left untouched. Code First does not take them over. To bring one under Code
  First, delete it (after moving any content) or give the declaration another alias.
- **Data Types** are looked up by their ownership record only, so a manual Data Type is never matched,
  not even when it has the same name. A declaration whose name is already used by a manual Data Type
  is `Skipped` instead of creating a duplicate; rename the declaration or delete the manual Data Type.
  Umbraco's built-in Data Types are the exception: the code-first one is created next to it with a
  `" (1)"`-style name.
- **Languages** are the one kind that is adopted: an existing language with the declared ISO code is
  taken over, and its mandatory and fallback settings (and its name, if one is declared) are replaced
  by the declared ones.
- **Webhooks** created in the backoffice are never adopted; the code-first webhook is created as a
  separate webhook.

Manual definitions can still be used from code. A declaration can reference an existing Data Type by
key (`UCFProperty(..., DataTypeKey = "...")`) and allow a manually created Template by alias.

## Manual edits to code-first definitions

Code First owns the settings it declares, and it applies them on every synchronization, so a change made
in the backoffice to one of those settings lasts until the next start. Settings it does not declare are
left alone. For an owned Document Type, for example:

| Edited in the backoffice | Next synchronization |
| ------------------------ | -------------------- |
| Name, description, icon, folder | Reset to the declaration. |
| Allowed child types, allowed templates | Replaced by the declared lists. |
| A declared property's name, description, sort order, validation, mandatory or label settings | Reset to the declaration. |
| A declared property moved to another tab or group | Moved back. |
| A declared property deleted | Created again (empty). |
| A property, tab or group added | Kept. |
| `Variations`, default template, history cleanup, when not declared | Kept. |
| A composition added | Kept. Cleanup never removes it, unless it is later declared in code and then removed from the declaration. |
| Data Type configuration keys that are not declared | Kept. |

[Synchronization](synchronization.md#what-is-applied) lists exactly what is applied for each kind.
Make permanent changes in code; use the backoffice to look, or for settings Code First does not manage.

:::warning
A property, tab or group added in the backoffice to a code-first type is kept by synchronization, but
it is not declared, so the cleanup action lists it as obsolete. Code First records ownership per type,
not per property, so it cannot tell a hand-added property from one that was removed from code. Every
item in the preview starts out selected: uncheck hand-added properties, tabs and groups before you
proceed, or they are deleted with their content. Declaring them in code keeps them out of the preview.
:::

## Removed and renamed declarations

When you delete a declaration, or change something so that its alias changes, the old definition stays
in Umbraco. Code First still owns it; it just no longer appears in the registry. The same holds for
pieces of a type:

- A removed property stays on the type, with its content.
- A removed tab or group stays on the type.
- A removed `UCFComposite` stays on the type. Removing a composition deletes the values stored in its
  properties on every item of that type, so synchronization only logs that it is no longer declared.
- A removed Data Type stays, and so do properties that still use it.
- A removed Webhook stays and keeps firing.

[Aliases and naming](aliases-and-naming.md#what-happens-when-you-rename) explains which changes count as
a new alias. All of these are listed by the cleanup action.

## Explicit cleanup

Cleanup removes code-first definitions and structure that are no longer declared. It never runs as part
of synchronization; you start it from the [Code First page](backoffice.md) (or the
[Management API](backoffice.md#management-api)).

### The flow

1. Open **Settings > Advanced > Code First** and select **Clean up obsolete items**.
2. The page calls the preview endpoint, which compares Umbraco with the registry without changing
   anything, and lists each candidate with its kind, name, alias and parent.
3. Every candidate has a checkbox and starts out selected. Uncheck what you want to keep; the header
   checkbox selects all or none.
4. Select **Cancel** to leave everything as it is, or **Proceed with cleanup** to remove the selected
   items. The button is disabled when nothing is selected.
5. The page sends the keys of the selected items. The apply endpoint computes the candidates again on
   the server and only removes selected items that are still among them, so it never trusts the browser
   to say what is obsolete. A selected item that is no longer obsolete, for example because it has been
   declared in code since the preview, is skipped.
6. The result shows how many items were removed, lists each failure with its message and each skipped
   item with the reason. The status tables are refreshed.

Cleanup is not reversible.

### What it removes

| Kind | Candidate when |
| ---- | -------------- |
| `DataType` | An owned Data Type (including a code-first collection list view) whose alias is no longer declared. |
| `DocumentType`, `MediaType`, `MemberType` | An owned type (Element Types included) whose alias is no longer declared. |
| `Property` | A property directly on an owned, still declared type that the declaration does not have. |
| `Group`, `Tab` | A group or tab directly on an owned, still declared type that is not declared, has no nested groups and contains only obsolete properties. |
| `Composition` | A composition that was declared in code on an owned type and is no longer declared. |
| `Webhook` | An owned Webhook whose alias is no longer declared. |

Compositions, properties, groups and tabs are removed first, then types, Data Types and Webhooks, so a
composition type is no longer in use when its own deletion is attempted. Within that, items are
processed by parent alias and alias. Each removal is attempted on its own: a failure is reported and
the rest continue. A selected group or tab that still holds properties when its turn comes, because
some of its properties were not selected, is skipped rather than removed with them. Umbraco can refuse a deletion, for example when something still references the
item; its reason is shown as the failure message.

:::danger
Cleanup goes through Umbraco's services, with Umbraco's consequences. Deleting a Document Type deletes
the content of that type. Removing a property or a composition deletes the values stored in it.
Migrate content you want to keep before you confirm.
:::

### What it never removes

- Definitions without an ownership record: anything created in the backoffice or by other tools.
- Compositions that were never declared in code, and properties, groups and tabs that come from a
  composition.
- Items you did not select in the preview.
- Groups and tabs that still contain declared properties, properties you did not select, or nested
  groups.
- Templates and their views, and Languages. Delete these in the backoffice when they are no longer
  needed.
- Anything still declared in code.
