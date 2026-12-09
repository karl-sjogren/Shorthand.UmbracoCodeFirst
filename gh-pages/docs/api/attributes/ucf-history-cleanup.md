---
sidebar_position: 10
title: "UCFHistoryCleanup"
---

# UCFHistoryCleanup

`UCFHistoryCleanupAttribute` sets the content version history cleanup policy of a Document Type or
Element Type: whether old versions are cleaned up at all, and how long versions are kept.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFHistoryCleanupAttribute : Attribute
```

- Targets: classes with [`UCFDocument`](ucf-document.md) or [`UCFElementType`](ucf-element-type.md).
- `AllowMultiple`: `false`. Inherited: no. Sealed: yes.

## Constructor

```csharp
public UCFHistoryCleanupAttribute()
```

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `PreventCleanup` | `bool` | `false` | Never clean up old versions of this type. |
| `KeepAllVersionsNewerThanDays` | `int` | not set | Keep every version newer than this many days. |
| `KeepLatestVersionPerDayForDays` | `int` | not set | After that, keep the latest version of each day for this many days. |

## Behaviour

- **Owned when present.** Without the attribute, the type's cleanup settings are not touched, so they can
  be managed in the backoffice. With the attribute, code owns all three values and resets them on every
  synchronization.
- **Unset days.** A day value is only written when you set it. An unset value is stored as empty, which
  means the global `Umbraco:CMS:Content:ContentVersionCleanupPolicy` setting applies. A bare
  `[UCFHistoryCleanup]` therefore pins the type to the global policy.
- **Registry.** The values are stored in `CodeFirstHistoryCleanupSettings` (`PreventCleanup`,
  `KeepAllVersionsNewerThanDays`, `KeepLatestVersionPerDayForDays`, the last two nullable) on
  `CodeFirstTypeSettings.HistoryCleanup`.
- **Validation.** [UCF131](../../analyzers/ucf131.md) reports the attribute on any class that is not a
  Document or Element Type (such as a Media or Member Type),
  day values together with `PreventCleanup = true` (they would have no effect), and negative day values.

## Diagnostics

- [UCF131](../../analyzers/ucf131.md) Invalid history cleanup

## Example

```csharp snippet="Reference/Models/PressRelease.cs#history-cleanup" title="Models/PressRelease.cs"
```
