---
sidebar_position: 19
title: "UCFValidation"
---

# UCFValidation

`UCFValidationAttribute` adds a regular expression that a property value must match, with an optional
message shown when it does not. Derive from it to reuse a rule on several properties.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
public class UCFValidationAttribute(
    [StringSyntax(StringSyntaxAttribute.Regex)] string expression,
    string? message = null) : Attribute
```

- Targets: properties marked with [`UCFProperty`](ucf-property.md).
- `AllowMultiple`: `false`, so a property has at most one rule. Inherited: yes.
- Not sealed.

## Constructor

```csharp
public UCFValidationAttribute(string expression, string? message = null)
```

| Parameter | Description |
| --------- | ----------- |
| `expression` | The regular expression. The `StringSyntax` annotation gives regex highlighting in the IDE. |
| `message` | The message shown when the value does not match. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Expression` | `string` | – | The regular expression. |
| `Message` | `string?` | `null` | The validation message; `null` uses Umbraco's default message. |

## Behaviour

- Synchronization writes the expression and message to the property's validation settings on every run,
  so a property without `UCFValidation` has its validation cleared.
- Umbraco evaluates the expression in the backoffice (JavaScript) and on save (.NET), so use syntax both
  engines understand.
- For a derived attribute the generator reads the arguments passed to the base constructor.
- The same expression and message written out on several properties of one class is reported as
  [UCF103](../../analyzers/ucf103.md) (information only), suggesting a shared derived attribute.

## Diagnostics

- [UCF103](../../analyzers/ucf103.md) Repeated validation

## Example

```csharp snippet="Reference/Models/StockItem.cs#validation" title="Models/StockItem.cs"
```
