---
sidebar_position: 1
title: How it works
slug: /how-it-works
---

# How it works

This section explains what Code First does with your attributed C# classes: what the source
generator produces, how definitions are written to Umbraco, which definitions Code First considers
its own and what the backoffice page shows. Read it when you want to know why something behaves the
way it does. For a guided introduction, start with [Getting started](../getting-started/index.md).

## The problem it solves

In a standard Umbraco site, Data Types, Document Types and Templates live in the database. They are
created by clicking through the backoffice, so they are not reviewed, versioned or deployed with the
code that depends on them. Typed models come from Models Builder, which generates them from the
database, so the code follows the database instead of the other way round.

Code First reverses that. You declare definitions as C# partial classes with attributes, and they are
reviewed and versioned with the rest of your code:

- The class is the definition. Renaming a property, adding a tab or changing a Data Type's
  configuration is a code change that goes through pull requests like any other.
- The typed published models are generated at compile time from the same classes, so there is no
  Models Builder step and the models cannot drift from the definitions. Models Builder should be set
  to `Nothing` (`Umbraco:CMS:ModelsBuilder:ModelsMode`); Code First logs a warning at startup when
  it is not.
- When the site starts, the definitions are synchronized into Umbraco. Synchronization creates and
  updates what the code declares but never deletes anything, and it leaves definitions created in the
  backoffice alone.

## The big picture

```mermaid
flowchart TD
    code["<b>Your code</b><br/>partial classes with UCF attributes<br/>Razor views with @attribute [UCFTemplate]"]

    subgraph compile["Compile time: source generator + analyzers"]
        direction LR
        registry["<b>GeneratedCodeFirstDefinitionRegistry</b><br/>every definition as data"]
        models["<b>Published models</b><br/>typed models for Document and Element Types"]
        constants["<b>Constants</b><br/>Data Type Alias, PropertyAliases,<br/>UmbracoTemplates, IsoCode"]
        diagnostics["<b>Diagnostics</b><br/>UCF001, UCF100–UCF152<br/>(errors, warnings and info)"]
        registry ~~~ models ~~~ constants ~~~ diagnostics
    end

    subgraph startup["Startup: CodeFirstSynchronizer (when Umbraco reaches RuntimeLevel.Run)"]
        direction LR
        languages[Languages] --> templates[Templates] --> datatypes[Data Types] --> contenttypes["Document, Element,<br/>Media and Member Types"] --> webhooks[Webhooks]
    end

    umbraco["<b>Umbraco</b><br/>definitions created or updated<br/>ownership recorded in Umbraco's database"]
    backoffice["<b>Backoffice</b><br/>Settings > Advanced > Code First<br/>status, errors, explicit cleanup"]

    code --> compile
    compile --> startup
    startup --> umbraco
    umbraco --> backoffice
```

## Pages in this section

- [Architecture and data flow](architecture.md): the packages you install, what happens at compile
  time and at runtime, and how the registry is found when models live in another project.
- [The source generator](source-generator.md): every file the generator writes, how to look at them,
  template discovery and the generator's diagnostics.
- [Aliases and naming](aliases-and-naming.md): how aliases are derived from display names, template
  aliases, generated identifiers, derived keys and what a rename does.
- [Synchronization](synchronization.md): when it runs, in which order, what it changes for each kind of
  definition, the report, error handling and clustered deployments.
- [Ownership and cleanup](ownership-and-cleanup.md): how Code First knows what it may change, what
  happens to manual definitions and edits, and the explicit cleanup action.
- [The backoffice page and API](backoffice.md): the Code First page under Settings, its actions and
  the Management API behind it.
- [Limitations](limitations.md): what is not supported and known behaviours.
