---
sidebar_position: 15
title: "UCFProperty"
---

# UCFProperty

`UCFPropertyAttribute` declares a property on a Document Type, Element Type, Media Type or Member Type
and links it to a Data Type. On Document and Element Types the property is `partial` and the generator
implements it as a published model property; on Media and Member Types it is an ordinary property that
only provides the alias constant.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public class UCFPropertyAttribute : Attribute
```

- Targets: properties of a class with a type attribute ([UCF105](../../analyzers/ucf105.md) otherwise).
- `AllowMultiple`: `false`. Inherited: no.
- Not sealed. The generator and analyzers accept derived attributes;
  [`UCFMemberProperty`](ucf-member-property.md) is the built-in one.

## Constructors

```csharp
public UCFPropertyAttribute(string name, string dataTypeAlias)
public UCFPropertyAttribute(string name)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The property name shown in the backoffice. |
| `dataTypeAlias` | The alias of a code-first Data Type, usually the generated constant (`TextDataType.Alias`). |

Use the single-argument constructor together with `DataTypeKey` to reference a Data Type that is not
declared in code.

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The property name. |
| `Alias` | `string?` | derived from `Name` | The property alias. |
| `DataTypeAlias` | `string` | `""` | The code-first Data Type alias, from the constructor. |
| `DataTypeKey` | `string?` | `null` | The key (GUID) of an existing Data Type, such as one of Umbraco's built-in Data Types. |
| `SortOrder` | `int` | `0` | The position within the property's group or tab. |
| `Mandatory` | `bool` | `false` | Whether a value is required. |
| `MandatoryMessage` | `string?` | `null` | A custom message shown when a mandatory value is missing. Only used when `Mandatory` is `true`. |
| `LabelOnTop` | `bool` | `false` | Shows the label above the editor instead of beside it. |
| `Variations` | `string?` | `null` | `Invariant`, `Culture`, `Segment`, `CultureAndSegment` or a comma-separated combination. `null` leaves it unchanged. |

## Behaviour

- **Alias.** Derived from `Name` unless `Alias` is set. Aliases must be unique within a type, including
  properties from compositions ([UCF101](../../analyzers/ucf101.md)). The alias is emitted as
  `PropertyAliases.<PropertyName>`.
- **Data Type reference.** Exactly one of `dataTypeAlias` and `DataTypeKey` must be given, and the key
  must be a non-empty GUID ([UCF123](../../analyzers/ucf123.md)). An alias must belong to a
  `UCFDataType` in the same project ([UCF142](../../analyzers/ucf142.md)). A key is resolved at
  synchronization time and must exist.
- **Layout.** [`UCFTab`](ucf-tab.md) and [`UCFGroup`](ucf-group.md) place the property. Without them the
  property sits in the type's generic properties area. A property moves when its tab or group changes.
- **Sort order.** Resolved per group, ordered by `SortOrder` (ties keep declaration order): each property gets its declared sort order,
  but never less than one more than the previous code-first property in the group, and sort orders used
  by manual properties in the group are skipped. Manual properties keep their place. Repeated sort orders
  ([UCF153](../../analyzers/ucf153.md)) and properties declared out of sort order
  ([UCF154](../../analyzers/ucf154.md)) are reported at compile time.
- **What is synchronized.** Name, description, sort order, mandatory, mandatory message, validation
  (from [`UCFValidation`](ucf-validation.md)) and label-on-top are set on every run. Variations are set
  when declared and must be allowed by the type ([UCF127](../../analyzers/ucf127.md)).
- **Changing the Data Type.** Allowed when the new Data Type stores values the same way. A change of
  storage type (for example from text to integer) fails the item, because Umbraco would have to convert
  existing values.
- **Removing a property.** Synchronization never deletes properties. The backoffice cleanup action lists
  every property on a code-first type that is not declared in code, including properties added in the
  backoffice, and deletes them (with their values) only when you apply it.
- **Published model.** The property becomes
  `public partial T Name => this.Value<T>(_publishedValueFallback, "alias")`. Variant properties also
  get `GetName(string? culture = null, string? segment = null, Fallback fallback = default)`. The
  analyzers compare `T` with the editor's return type ([UCF109](../../analyzers/ucf109.md)).

## Diagnostics

- [UCF001](../../analyzers/ucf001.md) Unsupported published model property type
- [UCF100](../../analyzers/ucf100.md) Invalid alias
- [UCF101](../../analyzers/ucf101.md) Duplicate alias
- [UCF104](../../analyzers/ucf104.md) Unsupported property type
- [UCF105](../../analyzers/ucf105.md) Property outside content type
- [UCF109](../../analyzers/ucf109.md) Incompatible editor type
- [UCF123](../../analyzers/ucf123.md) Invalid property data type reference
- [UCF153](../../analyzers/ucf153.md) Duplicate property sort order
- [UCF154](../../analyzers/ucf154.md) Property not declared in sort order
- [UCF126](../../analyzers/ucf126.md) Invalid variations value
- [UCF127](../../analyzers/ucf127.md) Property varies in a way its type does not
- [UCF130](../../analyzers/ucf130.md) Mandatory message without mandatory property
- [UCF142](../../analyzers/ucf142.md) Unknown Data Type alias

## Example

```csharp snippet="Reference/Models/ProductPage.cs#property" title="Models/ProductPage.cs"
```
