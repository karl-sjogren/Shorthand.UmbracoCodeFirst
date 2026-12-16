---
sidebar_position: 13
title: "UCFMember"
---

# UCFMember

`UCFMemberAttribute` declares a Member Type. Like Media Types, Member Types get no published model, only a
generated `PropertyAliases` class. Use [`UCFMemberProperty`](ucf-member-property.md) for properties that
need the member-specific settings (sensitive data, member can view, member can edit).

## Usage

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFMemberAttribute : UCFTypeAttribute
```

- Targets: classes. The class must be `partial`; the generator ignores a class that is not.
- `AllowMultiple`: `false`. Inherited: no. Sealed: yes.
- Derives from [`UCFType`](ucf-type.md) and adds no properties of its own.

## Constructor

```csharp
public UCFMemberAttribute(string name)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The display name of the Member Type. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The display name, from the constructor. |
| `Alias` | `string?` | derived from `Name` | The Member Type alias. |
| `Icon` | `string?` | `null` | The backoffice icon, for example `UmbracoIcons.User`. `null` clears an icon set in the backoffice. |
| `Variations` | `string?` | `null` | `Invariant`, `Culture`, `Segment` or `CultureAndSegment`. `null` leaves it unchanged. |
| `Key` | `string?` | `null` | A fixed Umbraco key (GUID), so the type has the same key in every environment. See [UCFType](ucf-type.md#behaviour). |

## Behaviour

- **Kind.** The definition kind is `MemberType`.
- **Properties.** Member settings are owned by code for every declared property: a `UCFMemberProperty`
  sets them to the declared values and a plain [`UCFProperty`](ucf-property.md) sets all three to
  `false`, on every synchronization.
- **Built-in properties.** Umbraco's own member properties (login, email, password) are not declared in
  code and are left alone.
- **Compositions.** A Member Type can only compose Member Types ([UCF110](../../analyzers/ucf110.md)).

## Diagnostics

- [UCF100](../../analyzers/ucf100.md) Invalid alias
- [UCF101](../../analyzers/ucf101.md) Duplicate alias
- [UCF110](../../analyzers/ucf110.md) Incompatible composition type
- [UCF116](../../analyzers/ucf116.md) Property alias constants conflict
- [UCF126](../../analyzers/ucf126.md) Invalid variations value
- [UCF129](../../analyzers/ucf129.md) Member property outside member type
- [UCF135](../../analyzers/ucf135.md) Unsupported declaration class

## Example

```csharp snippet="Reference/Models/Customer.cs#member" title="Models/Customer.cs"
```
