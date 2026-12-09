---
sidebar_position: 20
title: "UCFWebhook"
---

# UCFWebhook

`UCFWebhookAttribute` declares a Webhook: which events it fires on and, optionally, which content types
it is limited to. The URL and headers usually differ per environment, so they come from configuration
instead of code.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFWebhookAttribute : Attribute
```

- Targets: classes. The class must be `partial`, otherwise the generator ignores it, and should declare
  nothing else (no content type, Data Type or Language).
- `AllowMultiple`: `false`. Inherited: no. Sealed: yes.

## Constructor

```csharp
public UCFWebhookAttribute(string name)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The Webhook name shown in the backoffice. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The Webhook name. |
| `Alias` | `string?` | derived from `Name` | The Webhook alias, used for ownership and as the configuration key. Letters, digits, `_` and `-`, starting with a letter or digit. |
| `Description` | `string?` | `null` | The Webhook description. |
| `Events` | `string[]?` | `null` | The event aliases, required. Use the [`UmbracoWebhookEvents`](../generated-constants.md#umbracowebhookevents) constants. |
| `ContentTypes` | `Type[]?` | `null` | Limits the Webhook to these code-first Document, Element or Media Types. `null` or empty fires for all. |
| `Enabled` | `bool` | `true` | Whether the Webhook is enabled. Configuration can override it. |

## Configuration

Under `Shorthand:UmbracoCodeFirst:Webhooks:<alias>` (see [Configuration](../configuration.md#webhooks)):

| Key | Description |
| --- | ----------- |
| `Url` | The URL to call. Without it the Webhook is created disabled, with the placeholder `https://webhook-url-not-configured.invalid/`, and the synchronization report says why. |
| `Headers` | Request headers, as an object of name/value pairs. Replaces the headers set in the backoffice. |
| `Enabled` | Overrides the attribute's `Enabled`. Ignored when no URL is configured. |

## Behaviour

- **Ordering.** Webhooks synchronize last, after the content types they filter on.
- **Ownership.** The Webhook key is recorded in Umbraco's key/value store under
  `shorthand.umbraco-codefirst:webhook:<alias in lowercase>`. A Webhook
  created in the backoffice is never adopted, and a code-first Webhook deleted in the backoffice is
  recreated on the next start.
- **Events.** All events must be of one kind: content, element, media or other. Only some events are
  registered by Umbraco by default (content publish/unpublish/delete, media save/delete, element
  publish/unpublish/delete); register others with `builder.WebhookEvents()` in your composer. Custom event
  aliases are accepted and not checked.
- **Content type filter.** Allowed only for events that support filtering, and the types must match the
  events (Media Types for media events, Document or Element Types for content and element events). When a
  filtered content type failed or was skipped in the same run, or cannot be found, the Webhook fails to
  synchronize; see [Synchronization](../../how-it-works/synchronization.md#webhooks).
- **Removing.** Synchronization never deletes Webhooks. Undeclared code-first Webhooks are listed by the
  backoffice cleanup action.

## Diagnostics

[UCF133](../../analyzers/ucf133.md) Invalid webhook declaration covers:

- an empty name or invalid alias, or a duplicate alias (case-insensitive);
- a class that also declares a content type, Data Type or Language;
- no events, an empty event, or events of different kinds;
- a `ContentTypes` entry that is not a `partial` `UCFDocument`, `UCFElementType` or `UCFMedia` class in
  the project, a filter on events that do not support one, or types of the wrong kind for the events.

[UCF135](../../analyzers/ucf135.md) Unsupported declaration class reports a webhook class that is not public, is nested or is generic.

## Example

```csharp snippet="Reference/Models/ArticlePublishedWebhook.cs#webhook" title="Models/ArticlePublishedWebhook.cs"
```

```json title="appsettings.Production.json"
{
  "Shorthand": {
    "UmbracoCodeFirst": {
      "Webhooks": {
        "articlePublished": {
          "Url": "https://search.example.com/hooks/umbraco",
          "Headers": { "X-Api-Key": "..." }
        },
        "mediaAudit": {
          "Url": "https://audit.example.com/umbraco",
          "Enabled": true
        }
      }
    }
  }
}
```
