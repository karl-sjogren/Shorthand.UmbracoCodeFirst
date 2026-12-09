---
sidebar_position: 9
title: "UCFGroup"
---

# UCFGroup

`UCFGroupAttribute` puts a property in a group (a box of properties) on its content type. On its own the
group sits at the root of the type; together with [`UCFTab`](ucf-tab.md) it sits inside that tab.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
public class UCFGroupAttribute : Attribute
```

- Targets: properties marked with [`UCFProperty`](ucf-property.md).
- `AllowMultiple`: `false`. Inherited: yes.
- Not sealed: derive from it to define a group once.

## Constructors

```csharp
public UCFGroupAttribute(string name)
public UCFGroupAttribute(string name, int sortOrder)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The group name shown in the backoffice. |
| `sortOrder` | The group's position among its siblings. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The group name. |
| `Alias` | `string?` | derived from `Name` | The group alias. Inside a tab the stored alias is `tabAlias/groupAlias`. |
| `SortOrder` | `int` | `0` | The group's position. |

## Behaviour

- **Identity.** Groups are identified by their effective alias (including the tab prefix). All
  declarations of one group must agree on name and sort order, or the type fails to synchronize.
- **Derived attributes.** Read the same way as for [`UCFTab`](ucf-tab.md#behaviour): base constructor
  arguments plus constant `Alias`/`SortOrder` assignments in the constructor body, with named arguments at
  the use site taking precedence.
- **Existing groups.** A group with a matching alias is reused and renamed. For groups created before
  code first, an existing group in the same tab is also reused when its alias is the name with a
  lowercase first letter, or when both its name and its alias equal the declared name, ignoring case.
  Turning a group into a tab or back fails if it still holds manual properties or nested groups.
- **Cleanup.** Groups are never deleted by synchronization. The backoffice cleanup action lists an
  undeclared group on a code-first type when it has no nested groups and holds only undeclared properties.

## Diagnostics

- [UCF100](../../analyzers/ucf100.md) Invalid alias
- [UCF101](../../analyzers/ucf101.md) Duplicate alias
- [UCF102](../../analyzers/ucf102.md) Repeated layout

## Example

```csharp snippet="Reference/Models/VenuePage.cs#group" title="Models/VenuePage.cs"
```
