---
sidebar_position: 16
title: "Going to production"
---

# Going to production

The site is complete. This last step covers what changes when it runs outside your machine: when
synchronization runs, how several instances share a database, where the views live, and how to
remove things safely.

## Synchronization at startup

By default every instance synchronizes when Umbraco starts and reaches the `Run` state, including
right after an install or upgrade. Deploying a new version is therefore enough to update the Data
Types, Document Types and the rest: there is no separate migration step.

Synchronization is non-destructive. It creates what is missing and updates what Code First owns, but
it never deletes anything and never changes definitions created in the backoffice. Removing a
declaration leaves the definition and its content in place until someone runs the
[cleanup](backoffice-and-cleanup.md) from the Code First page and confirms the preview. That makes a
deployment safe to roll back: the previous version's definitions are still there.

The production settings of the site:

```json snippet="Site/appsettings.Production.json" title="appsettings.Production.json"
```

### Turning startup synchronization off

Set `Shorthand:UmbracoCodeFirst:DisableStartupSynchronization` to `true` to skip synchronization at
startup, for example on instances that should never write to the database. The registered
`ICodeFirstSynchronizer` service can still be called from your own code to synchronize explicitly;
call it outside any Umbraco scope.

## Several instances, one database

When more than one instance shares a database, as in a load-balanced setup or during a rolling
deployment, turn on cluster coordination on **every** instance:
`Shorthand:UmbracoCodeFirst:EnableClusterCoordination` set to `true`, as in the file above.

With coordination, instances take turns through a claim in Umbraco's key/value store. Instances with
the same definitions synchronize one after the other. An instance with different definitions, such as
a new version starting while an old one still runs, fails its synchronization without writing
anything as long as the other instance is registered. Drain the old instances before starting the new
version, and restart a new instance whose synchronization was blocked. Templates are part of the
definitions, so deploy identical views to every instance.

:::warning
Without coordination, synchronization is only serialized within one process. Do not run several
instances against the same database without it: they can synchronize at the same time or apply
different definitions. Restart the instances after changing the setting.
:::

A crashed instance can leave its claim behind; it is not taken over automatically. The recovery
procedure is described in [Synchronization](../how-it-works/synchronization.md).

## Views and templates

The package's build targets copy the views to the build and publish output, so a normal
`dotnet publish` deploys them to `Views` next to the site. Keep `RazorCompileOnPublish` on so the
views are compiled; the `.cshtml` files must still be deployed, because Template synchronization reads
them.

If the template views live somewhere other than the `Views` folder of the content root, for example
when you run the site from its project folder and the views are in a `Features` folder, set
`Shorthand:UmbracoCodeFirst:TemplateViewsDirectory` to that folder, relative to the content root:

```json title="appsettings.Development.json"
{
  "Shorthand": {
    "UmbracoCodeFirst": {
      "TemplateViewsDirectory": "Features"
    }
  }
}
```

The folder must exist inside the content root, and the setting also makes Umbraco render the templates
from there. Do not set it in deployments that use the default `Views` folder of the build output. The
matching build settings, `UmbracoCodeFirstViewsDirectory` and `UmbracoCodeFirstViewsTargetDirectory`,
are described in [MSBuild properties](../api/msbuild.md).

## Checklist

- Build and publish in **Release**. Debug builds embed the original and generated source for the
  backoffice source viewer.
- Keep `Umbraco:CMS:ModelsBuilder:ModelsMode` at `Nothing`.
- Configure the Webhook URLs and headers per environment, with secrets outside `appsettings.json`.
- Turn on `EnableClusterCoordination` on every instance when instances share a database.
- After deploying, check the Code First page for skipped or failed definitions.
- Run the cleanup only when you are sure, and back up the database first.

That completes the guide. The [How it works](../how-it-works/index.md) section explains the
generator, aliases, synchronization and ownership in depth, and the [API reference](../api/index.md)
lists every attribute and setting.
