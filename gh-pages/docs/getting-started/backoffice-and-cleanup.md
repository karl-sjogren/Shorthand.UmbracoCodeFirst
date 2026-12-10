---
sidebar_position: 15
title: "The backoffice page and cleanup"
---

# The backoffice page and cleanup

The site now uses every kind of definition. This step tours the **Code First** page you have been
glancing at, renames something to see how obsolete definitions are cleaned up, and looks at the help
you get in the IDE while writing declarations.

## The Code First page

Open **Settings**, then **Code First** under **Advanced**.

![The Code First page with the header tiles and the Document types tab](/img/screenshots/code-first-page.png)

**The header** shows the overall result of the last synchronization, when it ran, and tiles with the
number of generated definitions, the number of each kind (Data Types, Document Types and so on) and how
many were created, updated, skipped and failed. Failures are highlighted.

**One tab per kind of definition**: Data types, Document types, Element types, Media types, Member
types, Templates, Languages and Webhooks. A tab is only shown when the site declares something of that
kind. When something failed, the page opens on the first tab with a failure.

Each row shows the name and the synchronization status, with a message for skipped and failed items.
The other columns depend on the kind: the content-type tabs show the alias, number of properties and
folder; the Data types tab shows the editor and folder; the Languages tab shows the ISO code and
whether the Language is the default, is mandatory and which Language it falls back to. The statuses are:

| Status | Meaning |
| ------ | ------- |
| Created | It did not exist and was created. |
| Updated | It is owned by Code First and was changed to match the code. |
| Unchanged | It is owned by Code First and already matched. |
| Skipped | It was not applied, usually because something with the same alias exists that Code First does not own. |
| Failed | An error occurred; the message says why. The other definitions are still synchronized. |
| Pending | The site has not finished its first synchronization since it started. |

**Expand a row** on the Document, Element, Media or Member types tab to see what the code declares:
settings such as icon, variations, templates,
allowed children, collection and history cleanup, the compositions, and every property with its
Data Type, tab or group, mandatory setting and validation. Member Type properties also show the
sensitive data and member access settings.

**Row actions** open the item in its Umbraco workspace, and **View generated code** opens a
read-only dialog with the C# the generator wrote for it. Its **File** list switches between the
generated files and your original declaration.

![The generated code viewer for the Blog Post](/img/screenshots/code-first-generated-code.png)

The generated code viewer is a development aid. It only works when the project with the declarations
is built in the **Debug** configuration and the site runs in the **Development** environment, and only
for users with access to the Settings section. Debug builds embed the source in the assembly, so do
not deploy Debug builds if the source is sensitive.

The report on the page is kept in memory: restarting the site synchronizes again and replaces it.

## The Code First dashboard

The **Content** section's start page also has a **Code First** dashboard, which opens first for users
who have access to the Settings section. It says how many definitions were synchronized and when.
When something was skipped or failed, it lists those definitions with their messages instead, so a
problem after a deploy is visible without opening Settings. **Open Code First** goes to the full page.

![The Code First dashboard on the Content start page after a successful synchronization](/img/screenshots/content-code-first-dashboard.png)

## Clean up obsolete definitions

Synchronization never deletes anything. Rename the Quote block's Author property to see what that
means: change `[UCFProperty("Author", ...)]` to `[UCFProperty("Attribution", ...)]` and restart. The
Quote block now has an **Attribution** property, and the old **Author** property is still there,
with its content, because removing it from code does not remove it from Umbraco.

To remove it, select **Clean up obsolete items** on the Code First page. A preview lists every
candidate with its kind, name, alias and parent, each with a checkbox. Every item starts out selected;
uncheck the ones you want to keep, or use the checkbox in the header to select all or none. The text
above the list says how many of the items will be removed.

![The cleanup preview listing the Quote block's old Author property, selected for removal](/img/screenshots/code-first-cleanup.png)

Select **Cancel** to leave everything as it is, or **Proceed with cleanup** to delete the selected
items; the button is disabled when nothing is selected. The result says how many were removed, lists
anything Umbraco refused to delete, for example a Data Type that is still in use, and lists selected
items that were left in place with the reason, such as a group whose properties you kept.

The cleanup only considers definitions Code First owns:

- Data Types, Document Types, Element Types, Media Types and Member Types that are no longer declared;
- properties, tabs and groups on owned types that are not declared in code, including any added to
  them by hand in the backoffice;
- compositions that Code First added and that are no longer declared (removing a composition deletes
  the content stored in its properties);
- Webhooks whose declaration was removed.

Types and Data Types created in the backoffice, properties that come from a composition, Templates and
Languages are never candidates. The preview and the cleanup both work from the current code, so nothing is
deleted that the preview did not show, and a selected item that is no longer obsolete is left alone. See [Ownership and cleanup](../how-it-works/ownership-and-cleanup.md).

:::danger
Cleanup deletes content. Removing a property or composition deletes the values stored in it on every
item. Read the preview carefully and back up the database before you proceed on a site with real
content.
:::

:::warning
Properties, tabs and groups added by hand in the backoffice to a code-first type are not declared in
code, so they appear in the preview too, selected like everything else. Uncheck them before you
proceed, or they are deleted along with their content. A group or tab is only removed when its
properties are removed with it, so unchecking the properties is enough to keep the group they are in.
:::

## Help in the IDE

The analyzers run in Visual Studio, Rider and VS Code as you type, and in every build. Most of the
diagnostics you met in this guide have code fixes (the light bulb):

| Diagnostic | Code fix |
| ---------- | -------- |
| [UCF100](../analyzers/ucf100.md) invalid alias | Change the alias to a valid one. |
| [UCF102](../analyzers/ucf102.md) repeated tab or group | Create a shared layout attribute. |
| [UCF103](../analyzers/ucf103.md) repeated validation | Create a shared validation attribute. |
| [UCF105](../analyzers/ucf105.md) property outside a content type | Add `UCFDocument` to the class. |
| [UCF106](../analyzers/ucf106.md) composition target is not a code-first type | Add the type attribute to the target. |
| [UCF107](../analyzers/ucf107.md) duplicate or cyclic composition | Remove the composition. |
| [UCF108](../analyzers/ucf108.md) unknown editor alias | Use the closest known alias. |
| [UCF109](../analyzers/ucf109.md) property type does not match the editor | Change the property type. |
| [UCF115](../analyzers/ucf115.md) invalid collection configuration class | Inherit from `CodeFirstCollectionConfiguration`. |
| [UCF117](../analyzers/ucf117.md) generated alias used in an attribute | Use the alias string. |
| [UCF119](../analyzers/ucf119.md) default template not allowed | Add it to `AllowedTemplateAliases`. |
| [UCF127](../analyzers/ucf127.md) property varies more than its type | Set the variation on the type, or remove it from the property. |
| [UCF129](../analyzers/ucf129.md) member property outside a Member Type | Use `UCFProperty`. |
| [UCF130](../analyzers/ucf130.md) mandatory message without `Mandatory` | Set `Mandatory = true`, or remove the message. |
| [UCF131](../analyzers/ucf131.md) invalid history cleanup | Remove the attribute or the conflicting values. |
| [UCF132](../analyzers/ucf132.md) duplicate color | Remove the duplicate. |

The [Analyzers](../analyzers/index.md) section has a page for every diagnostic.

:::tip
The IDE runs the generator and analyzers from the package. If you build the library from source and
the IDE shows errors the command-line build does not, rebuild in the Debug configuration: IDEs load
the Debug build of a referenced generator.
:::

Next: [Going to production](production.md).
