---
sidebar_position: 2
title: "Installation"
---

# Installation

This step creates an empty Umbraco 19 site, adds Code First to it and sets the few configuration
values it needs. At the end the site starts with an empty **Code First** page in the backoffice.

## Requirements

- **Umbraco 19** and the .NET SDK it requires (.NET 11).
- The **Shorthand.UmbracoCodeFirst** package with the same major version as Umbraco. The package
  major always follows the Umbraco major, so use 19.x packages with Umbraco 19.

## Create the site

Create an Umbraco site with the Umbraco templates, then add the package:

```powershell
dotnet new install Umbraco.Templates::19.*
dotnet new umbraco --name MySite
cd MySite
dotnet add package Shorthand.UmbracoCodeFirst --prerelease
```

While Code First is experimental, packages are published as prereleases (such as `19.0.0-alpha-123`),
so `dotnet add package` needs `--prerelease` or an explicit `--version`.

`Shorthand.UmbracoCodeFirst` is the only package you need. It brings the attributes and metadata
(`Shorthand.UmbracoCodeFirst.Core`), the synchronization and backoffice page
(`Shorthand.UmbracoCodeFirst.Backoffice`), the source generator and the analyzers, and it adds
MSBuild targets to your project through `buildTransitive`.

## Project settings

Set these properties in `MySite.csproj`:

```xml
<PropertyGroup>
  <RazorCompileOnBuild>true</RazorCompileOnBuild>
  <RazorCompileOnPublish>true</RazorCompileOnPublish>
  <!-- Only needed if the build fails in ApplyCompressionNegotiation, see below. -->
  <CompressionEnabled>false</CompressionEnabled>
</PropertyGroup>
```

- **Razor compilation.** Templates are Razor views that use the generated models, so they must be
  compiled with the project. The .NET SDK defaults both properties to `true`, but Umbraco's project
  template sets them to `false` so views can be edited at runtime; change them to `true`. The package
  reports warning `UCFB001` when `RazorCompileOnBuild` is `false` and `UCFB002` when
  `RazorCompileOnPublish` is `false`. Turning build-time compilation off also breaks Razor
  IntelliSense for the generated models. See [MSBuild properties](../api/msbuild.md).
- **`CompressionEnabled`.** With Umbraco 19 and .NET SDK 11.0.100, building any Umbraco site can
  fail in the static web asset `ApplyCompressionNegotiation` task with
  "Endpoints not found for related asset". This is not caused by Code First. Until it is fixed
  upstream, turn compression of static web assets off. Remove the line once your Umbraco version
  builds without it.

## Turn off Models Builder

Code First generates the published models itself, so Umbraco's Models Builder must not generate
its own. Set the mode to `Nothing` in `appsettings.json`:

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

Umbraco 19 already defaults to `Nothing`, so this only matters when a configuration file or an
environment variable sets another mode. Code First logs a warning at startup when the effective
mode is not `Nothing`.

When you build, the package also adds its settings to Umbraco's `appsettings-schema.json`, so your
editor can complete the `Shorthand:UmbracoCodeFirst` keys used later in this guide.

## Program.cs

Nothing needs to be added to `Program.cs`. The package registers itself through an Umbraco
composer, so the template's `AddComposers()` call is enough:

```csharp snippet="Site/Program.cs#program" title="Program.cs"
```

Synchronization runs automatically when Umbraco starts. If you used an earlier version that asked
you to call the synchronizer yourself, remove that call, or the definitions are synchronized twice.

## Rules for declarations

Everything in the rest of this guide is a C# class with an attribute. A few rules apply to all of
them:

- **Classes are `partial`.** The source generator adds constants and model code to your classes.
- **Properties of Document and Element Types are `partial` properties with only a getter**, such as
  `public partial string? Title { get; }`. You declare the property; the generator supplies the
  implementation that reads the value from Umbraco. Do not implement it yourself.
- **Properties of Media and Member Types are ordinary properties**, because no published model is
  generated for them (see [Media Types and Member Types](media-and-member-types.md)).
- **The display name is always the first constructor argument.** An alias is derived from it. When
  you need a different alias, set the named `Alias` property, for example
  `[UCFDocument("Blog", Alias = "blogIndex")]`. The only exception is `UCFLanguage`, whose first
  argument is the ISO code.
- **Use `UCFComposite`, not C# inheritance,** to share properties between types.
- **Attribute arguments must be constants.** That is why Data Types and Templates are referenced by
  generated alias constants rather than by type, for example `HeadingDataType.Alias`.

The alias rules are described in [Aliases and naming](../how-it-works/aliases-and-naming.md).

## Optional: a separate models project

You can keep the declarations in a class library instead of the site. The models project references
the package and points the generator at the site's views, so it can generate the template
constants too:

```xml title="MySite.Models.csproj"
<Project Sdk="Microsoft.NET.Sdk.Razor">
  <PropertyGroup>
    <AddRazorSupportForMvc>true</AddRazorSupportForMvc>
    <UmbracoCodeFirstViewsDirectory>..\MySite\Views</UmbracoCodeFirstViewsDirectory>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Shorthand.UmbracoCodeFirst" />
    <PackageReference Include="Umbraco.Cms" />
  </ItemGroup>
</Project>
```

The site references the package and the models project, and turns off template discovery so that
only the models project owns the templates:

```xml title="MySite.csproj"
<PropertyGroup>
  <UmbracoCodeFirstGenerateTemplates>false</UmbracoCodeFirstGenerateTemplates>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="Shorthand.UmbracoCodeFirst" />
  <ProjectReference Include="..\MySite.Models\MySite.Models.csproj" />
</ItemGroup>
```

Keep **all** code-first declarations in the models project. At runtime one generated registry is
used; registries are not merged across projects, and [UCF124](../analyzers/ucf124.md) reports a
site with definitions or template views of its own that would generate a competing one. The views stay in the site, which compiles them. See
[MSBuild properties](../api/msbuild.md) for the views directory settings.

This guide keeps everything in one project.

## Run the site

Run the site and complete the Umbraco installer:

```powershell
dotnet run
```

Sign in to the backoffice and open **Settings**. Under **Advanced** there is a new **Code First**
entry. It says that no code-first definitions were found, which is expected: you have not declared
any yet.

:::tip
Synchronization runs on every start of the site. After you change a declaration, rebuild and restart
the site to apply it.
:::

Next: [Data Types](data-types.md).
