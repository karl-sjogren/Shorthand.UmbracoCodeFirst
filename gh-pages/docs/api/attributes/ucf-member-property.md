---
sidebar_position: 14
title: "UCFMemberProperty"
---

# UCFMemberProperty

`UCFMemberPropertyAttribute` is a [`UCFProperty`](ucf-property.md) for Member Types that adds the three
member-specific settings: whether the value is sensitive data, and whether the member can view and edit
it on their own profile.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class UCFMemberPropertyAttribute : UCFPropertyAttribute
```

- Targets: properties of a [`UCFMember`](ucf-member.md) class.
- `AllowMultiple`: `false`. Inherited: no. Sealed: yes.
- Use it instead of `UCFProperty`, not together with it.

## Constructors

```csharp
public UCFMemberPropertyAttribute(string name, string dataTypeAlias)
public UCFMemberPropertyAttribute(string name)
```

The same as [`UCFProperty`](ucf-property.md#constructors).

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The property name. |
| `Alias` | `string?` | derived from `Name` | The property alias. |
| `DataTypeAlias` | `string` | `""` | The code-first Data Type alias. |
| `DataTypeKey` | `string?` | `null` | The key of an existing Data Type. |
| `SortOrder` | `int` | `0` | Position within the group or tab. |
| `Mandatory` | `bool` | `false` | Whether a value is required. |
| `MandatoryMessage` | `string?` | `null` | Message shown when a mandatory value is missing. |
| `LabelOnTop` | `bool` | `false` | Shows the label above the editor. |
| `Variations` | `string?` | `null` | How the property varies; `null` leaves it unchanged. |
| `IsSensitive` | `bool` | `false` | Marks the value as sensitive data; only users with access to sensitive data can see it. |
| `MemberCanEdit` | `bool` | `false` | Whether the member can edit the value on their profile. |
| `MemberCanView` | `bool` | `false` | Whether the member can see the value on their profile. |

## Behaviour

- Everything in [`UCFProperty`](ucf-property.md#behaviour) applies.
- The three member settings are written on every synchronization, so changes made in the backoffice are
  reset to the declared values. A plain `UCFProperty` on a Member Type is treated as all three set to
  `false`, so they are switched off on every synchronization too.

## Diagnostics

- [UCF129](../../analyzers/ucf129.md) Member property outside member type: the attribute is used in a
  Document, Element or Media Type, or together with `UCFProperty` on the same property. In a class
  without any content type attribute, [UCF105](../../analyzers/ucf105.md) is reported instead.
- All diagnostics listed for [`UCFProperty`](ucf-property.md#diagnostics).

## Example

```csharp snippet="Reference/Models/Customer.cs#member" title="Models/Customer.cs"
```
