---
sidebar_position: 3
title: "Configuration (appsettings)"
---

# Configuration (appsettings)

Code First reads a few settings from .NET configuration (`appsettings.json`, environment variables, user
secrets and so on) under `Shorthand:UmbracoCodeFirst`. Everything else is declared in code. The package
ships a JSON schema (`appsettings-schema.Shorthand.UmbracoCodeFirst.json`) that Umbraco merges into the
project's `appsettings-schema.json`, so the keys are completed in the editor.

| Key | Type | Default | Effect |
| --- | ---- | ------- | ------ |
| `Shorthand:UmbracoCodeFirst:DisableStartupSynchronization` | `bool` | `false` | Skips the automatic synchronization at startup. |
| `Shorthand:UmbracoCodeFirst:EnableClusterCoordination` | `bool` | `false` | Coordinates synchronization between instances that share a database. |
| `Shorthand:UmbracoCodeFirst:TemplateViewsDirectory` | `string` | `Views` | The directory, relative to the content root, that Template views are read from at runtime. |
| `Shorthand:UmbracoCodeFirst:Webhooks:<alias>:Url` | `string` | none | The URL of a code-first Webhook. |
| `Shorthand:UmbracoCodeFirst:Webhooks:<alias>:Headers` | object | none | The request headers of a code-first Webhook. |
| `Shorthand:UmbracoCodeFirst:Webhooks:<alias>:Enabled` | `bool` | the attribute's value | Enables or disables a code-first Webhook. |

## DisableStartupSynchronization

By default synchronization runs when Umbraco raises `UmbracoApplicationStartingNotification`, but only
when the runtime level is `Run` (not during install or upgrade). Set `DisableStartupSynchronization` to
`true` to skip it, for example on read-only front-end servers or in a deployment where a separate step
runs synchronization through [`ICodeFirstSynchronizer`](services.md). The rest of Code First, including
the backoffice dashboard, keeps working.

```json title="appsettings.json"
{
  "Shorthand": {
    "UmbracoCodeFirst": {
      "DisableStartupSynchronization": true
    }
  }
}
```

## EnableClusterCoordination

When several instances share a database and start at the same time, each would synchronize. With
`EnableClusterCoordination` set to `true` on **every** instance:

- Instances claim synchronization through a write lock on Umbraco's key/value store, so only one instance
  synchronizes at a time. The others wait for up to two minutes and then fail with a timeout. Umbraco's
  distributed locking mechanism must be enabled.
- Each instance registers a fingerprint of its definitions under the key/value entry
  `shorthand.umbraco-codefirst:synchronization-coordination`, and removes it when it shuts down. If
  another registered instance has different definitions (a rolling deployment with old and new code),
  synchronization is blocked with an error instead of the two versions overwriting each other. Drain old
  instances before deploying new definitions. An instance that stopped without shutting down can leave a
  stale registration that has to be removed by hand.

When coordination fails, the [`SynchronizationReport`](registry-and-metadata.md#synchronization-results)
marks every item as failed and sets its `Error`.

Whether or not coordination is enabled, synchronization cannot run inside an existing Umbraco scope.
Calling `ICodeFirstSynchronizer.SynchronizeAsync` from code that has an open scope does not throw: it
writes nothing and returns a report that marks every item as failed, with the `Error` "Code-first
synchronization cannot run inside an existing Umbraco scope."

## TemplateViewsDirectory

Template views are found at runtime under `Views` in the content root by default. If the views live
elsewhere at runtime (for example because `UmbracoCodeFirstViewsTargetDirectory` copies them to another
folder), set `TemplateViewsDirectory` to that directory, relative to the content root:

```json title="appsettings.json"
{
  "Shorthand": {
    "UmbracoCodeFirst": {
      "TemplateViewsDirectory": "Themes/Default/Views"
    }
  }
}
```

The value must be a relative path to a subdirectory of the content root. An absolute path, a path that
leads outside the content root, or the content root itself (`.`) is rejected, and the directory must exist
(unless it is `Views`); otherwise startup fails with an `InvalidOperationException`. The compile-time side is the
[`UmbracoCodeFirstViewsDirectory`](msbuild.md) MSBuild property.

## Webhooks

`Webhooks` holds per-environment settings of [`UCFWebhook`](attributes/ucf-webhook.md) declarations, keyed
by Webhook alias:

- `Url`: the URL the Webhook posts to. Without it, the Webhook is created disabled with the placeholder
  URL `https://webhook-url-not-configured.invalid/`, and the synchronization report explains why.
- `Headers`: an object of header names and values. They replace any headers set in the backoffice; header
  names are compared case-insensitively.
- `Enabled`: overrides the `Enabled` value on the attribute. Ignored while no `Url` is configured.

```json title="appsettings.Production.json"
{
  "Shorthand": {
    "UmbracoCodeFirst": {
      "Webhooks": {
        "articlePublished": {
          "Url": "https://search.example.com/hooks/umbraco",
          "Headers": { "X-Api-Key": "..." },
          "Enabled": true
        }
      }
    }
  }
}
```

Keep secrets such as API keys in user secrets, environment variables
(`Shorthand__UmbracoCodeFirst__Webhooks__articlePublished__Headers__X-Api-Key`) or a key vault rather than
in `appsettings.json`.

## Models Builder mode

Code First generates the published models itself, so Umbraco's Models Builder must not generate them as
well. Set the mode to `Nothing`:

```json title="appsettings.json"
{
  "Umbraco": {
    "CMS": {
      "ModelsBuilder": {
        "ModelsMode": "Nothing"
      }
    }
  }
}
```

With any other mode, Code First logs a warning at startup: "Umbraco Models Builder mode is ... Set
Umbraco:CMS:ModelsBuilder:ModelsMode to Nothing to avoid conflicts with Code First models."

## Related Umbraco settings

- `Umbraco:CMS:Content:ContentVersionCleanupPolicy` is the global history cleanup policy that applies to
  types without [`UCFHistoryCleanup`](attributes/ucf-history-cleanup.md) day values.
