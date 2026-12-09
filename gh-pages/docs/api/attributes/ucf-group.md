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
- `AllowMultiple`: `false`, and a property takes one group counting derived attributes too: `UCFGroup`
  together with an attribute derived from it, or two derived ones, is reported as
  [UCF137](../../analyzers/ucf137.md). Inherited: yes.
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
- **Derived attributes.** Read the same way as for [`UCFTab`](ucf-tab.md#behaviour): the constructor
  chain down to `UCFGroupAttribute`, where a derived attribute may pass on its own parameters, plus
  `Alias`/`SortOrder` assignments in constructor bodies, with named arguments at the use site taking
  precedence. It must be declared in the same project ([UCF136](../../analyzers/ucf136.md)).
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
- [UCF136](../../analyzers/ucf136.md) Unsupported derived attribute
- [UCF137](../../analyzers/ucf137.md) Repeated tab, group or validation attribute

## Example

```csharp snippet="Reference/Models/VenuePage.cs#group" title="Models/VenuePage.cs"
```
