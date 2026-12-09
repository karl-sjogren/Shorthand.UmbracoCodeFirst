---
sidebar_position: 16
title: "UCFTab"
---

# UCFTab

`UCFTabAttribute` puts a property on a tab of its content type. Combine it with [`UCFGroup`](ucf-group.md)
to put the property in a group inside the tab. Because the same tab is usually repeated on many
properties, derive an attribute once and reuse it.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
public class UCFTabAttribute : Attribute
```

- Targets: properties marked with [`UCFProperty`](ucf-property.md).
- `AllowMultiple`: `false`. Inherited: yes.
- Not sealed: derive from it to define a tab once.

## Constructors

```csharp
public UCFTabAttribute(string name)
public UCFTabAttribute(string name, int sortOrder)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The tab name shown in the backoffice. |
| `sortOrder` | The tab's position among the type's tabs. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The tab name. |
| `Alias` | `string?` | derived from `Name` | The tab alias. |
| `SortOrder` | `int` | `0` | The tab's position. |

## Behaviour

- **Identity.** Tabs are identified by alias. Every declaration of the same tab on one type must use the
  same name and sort order, or the type fails to synchronize; a shared derived attribute avoids that. The
  analyzers suggest one with [UCF102](../../analyzers/ucf102.md) when the same tab is written out several
  times.
- **Derived attributes.** The generator reads the base constructor arguments from a primary constructor
  (`: UCFTabAttribute("SEO", 4)`) or a `: base(...)` call, and constant `Alias` and `SortOrder`
  assignments in the constructor body. A named argument at the use site wins over both.
- **Groups in tabs.** With `UCFGroup` on the same property the group is created inside the tab and its
  alias becomes `tabAlias/groupAlias`. A tab alias may not equal a group alias on the same type.
- **Existing layouts.** A tab or group that already exists in Umbraco with a matching alias is reused
  and renamed. For layouts created before code first, an existing tab (or, for a group, a group in
  the same tab) is also reused when its alias is the name with a lowercase first letter, or when
  both its name and its alias equal the declared name, ignoring case. Turning a group
  into a tab or back fails if it still holds manual properties or nested groups.
- **Cleanup.** Tabs are never deleted by synchronization. The backoffice cleanup action lists an
  undeclared tab on a code-first type when it has no nested groups and holds only undeclared properties.

## Diagnostics

- [UCF100](../../analyzers/ucf100.md) Invalid alias
- [UCF101](../../analyzers/ucf101.md) Duplicate alias
- [UCF102](../../analyzers/ucf102.md) Repeated layout

## Example

```csharp snippet="Reference/Models/EventPage.cs#tab" title="Models/EventPage.cs"
```
