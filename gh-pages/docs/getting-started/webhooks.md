---
sidebar_position: 14
title: "Webhooks"
---

# Webhooks

The company's search service indexes the blog. It needs to know when a post is published or
unpublished, and Umbraco Webhooks can tell it: Umbraco posts a JSON payload to a URL when the event
happens. This step declares that Webhook. The URL and its API key differ per environment, so they come
from configuration.

## Declare the Webhook

A Webhook is a partial class with `UCFWebhook`:

```csharp snippet="Site/Models/Webhooks/BlogPostPublishedWebhook.cs#blog-post-published-webhook" title="Models/Webhooks/BlogPostPublishedWebhook.cs"
```

- **`Events`** are the events that trigger it. `UmbracoWebhookEvents` (namespace
  `Shorthand.UmbracoCodeFirst.Metadata`) has constants for Umbraco's event aliases.
- **`ContentTypes`** limits it to items of some types; here only Blog Posts trigger it. Without it,
  every item does.
- **`Description`** is shown in the backoffice.
- **`Enabled`** (default `true`) says whether the Webhook is enabled once it has a URL.

The alias, `blogPostPublished`, is derived from the name like every other alias. It identifies the
Webhook and names its configuration section.

The code only declares what is the same in every environment. The URL and the headers are not part
of the attribute: they differ per environment, and headers often carry secrets.

## Configure the URL and headers

Each environment sets the URL and headers under `Shorthand:UmbracoCodeFirst:Webhooks:<alias>`. The
site's `appsettings.json`:

```json snippet="Site/appsettings.json" title="appsettings.json"
```

| Key | Description |
| --- | ----------- |
| `Url` | The URL Umbraco posts to. |
| `Headers` | The HTTP headers sent with every request. |
| `Enabled` | Optional. Overrides the declared `Enabled` in this environment. |

A staging environment can point at another service and keep the Webhook switched off:

```json snippet="Site/appsettings.Staging.json" title="appsettings.Staging.json"
```

Any configuration source works, so keep secrets such as the API key out of `appsettings.json` and set
them with user secrets, environment variables or a key vault. As environment variables the keys use
`__`:

```text
Shorthand__UmbracoCodeFirst__Webhooks__blogPostPublished__Url=https://search.example.com/hooks/umbraco
Shorthand__UmbracoCodeFirst__Webhooks__blogPostPublished__Headers__X-Api-Key=...
```

The values are read every time synchronization runs, normally when the site starts.

## Run the site

Restart the site. **Settings > Webhooks** has **Blog post published**, enabled, with the URL, the two
events, the Blog Post content type and the header.

![The Blog post published Webhook under Settings, Webhooks](/img/screenshots/webhooks.png)

The **Webhooks** tab of the Code First page lists it with its events, content types, enabled state
and status. URLs and header values are never shown there.

Publish a blog post: Umbraco calls the URL, and **Settings > Webhooks** shows the delivery in the
Webhook's logs.

## Without a URL

When an environment has no URL configured, the Webhook is still created, so it exists everywhere, but
it is **disabled** and its URL is the placeholder `https://webhook-url-not-configured.invalid/`.
The Code First page says the URL is missing. Once a URL is configured, the next synchronization sets
it and applies the declared or configured `Enabled` value. An `Enabled` override has no effect while
there is no URL.

## Gotchas

- **Configuration owns the headers.** Headers added or changed in the backoffice are replaced on the
  next synchronization. The URL and enabled state are kept in step with configuration too.
- **One event type per Webhook.** Every event is of one type: content, element, media or other. The
  backoffice can only show a Webhook whose events share a type, so declare one Webhook per type.
- **Not every event filters by content type.** Content and element events take Document or Element
  Types, media events take Media Types, and only some events support the filter at all. The
  documentation of each `UmbracoWebhookEvents` constant says which.
- **Some events must be registered.** By default Umbraco only raises a few events, such as content
  publish, unpublish and delete. Other events in `UmbracoWebhookEvents` only fire once the site
  registers them in a composer with `builder.WebhookEvents()`.
- **Webhooks created in the backoffice are never adopted**, and an owned Webhook that was deleted in
  the backoffice is created again. Removing the declaration does not delete the Webhook; the
  [cleanup](backoffice-and-cleanup.md) action does.
- **Header values are stored in Umbraco's database**, exactly like headers entered in the backoffice.
- [UCF133](../analyzers/ucf133.md) reports a Webhook without events, a bad or duplicate alias, mixed
  event types and content types that do not fit the events.

See [`UCFWebhook`](../api/attributes/ucf-webhook.md) and
[Configuration (appsettings)](../api/configuration.md).

Next: [The backoffice page and cleanup](backoffice-and-cleanup.md).
