# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Shorthand.UmbracoCodeFirst is a code-first infrastructure library for Umbraco CMS. It enables declaring document types, media types, member types, and data types as C# partial classes with attributes instead of configuring them manually in the backoffice. A Roslyn source generator creates definition registries and typed published models at compile time, and synchronization runs when the Umbraco application starts.

## Build Commands

```powershell
# Restore and build
dotnet restore
dotnet build --configuration Release --no-restore

# Format verification (no standalone lint script - analyzers enforce during build)
dotnet format --verify-no-changes
```

## Test Commands

```powershell
# Individual test suites
dotnet test test/Shorthand.UmbracoCodeFirst.Tests/Shorthand.UmbracoCodeFirst.Tests.csproj --configuration Release
dotnet test test/Shorthand.UmbracoCodeFirst.SourceGenerators.Tests/Shorthand.UmbracoCodeFirst.SourceGenerators.Tests.csproj --configuration Release
dotnet test test/Shorthand.UmbracoCodeFirst.Analyzers.Tests/Shorthand.UmbracoCodeFirst.Analyzers.Tests.csproj --configuration Release
dotnet test test/Shorthand.UmbracoCodeFirst.Backoffice.Tests/Shorthand.UmbracoCodeFirst.Backoffice.Tests.csproj --configuration Release
dotnet test test/Shorthand.UmbracoCodeFirst.InternalSourceGenerators.Tests/Shorthand.UmbracoCodeFirst.InternalSourceGenerators.Tests.csproj --configuration Release

# Single test run (filter by name)
dotnet test test/Shorthand.UmbracoCodeFirst.Tests/Shorthand.UmbracoCodeFirst.Tests.csproj --filter "FullyQualifiedName~TestClassName.TestMethodName"

# Discover available tests
dotnet test test/Shorthand.UmbracoCodeFirst.Tests/Shorthand.UmbracoCodeFirst.Tests.csproj --list-tests

# Opt-in Umbraco integration tests (require Docker)
$env:RUN_UMBRACO_INTEGRATION_TESTS='true'
dotnet test test/Shorthand.UmbracoCodeFirst.Umbraco.Tests/Shorthand.UmbracoCodeFirst.Umbraco.Tests.csproj --configuration Release

# Package consumer tests
pwsh -File scripts/test-package-consumer.ps1
pwsh -File scripts/test-package-dependencies.ps1
```

## Backoffice Client

```powershell
cd src/Shorthand.UmbracoCodeFirst.Backoffice/Client
npm install
npm test      # Vitest
npm run build
npm run watch # Development mode

# Regenerate the API client in src/api after changing the backoffice controllers.
# Needs the site running (aspire run); the generator lives in scripts/openapi with its own
# TypeScript 6 install because @hey-api/openapi-ts cannot use TypeScript 7.
npm run generate-client
```

The backoffice OpenAPI document (`/umbraco/openapi/shorthandumbracocodefirstbackoffice.json`) includes endpoints whose API explorer group is `Constants.ApiName`; keep new controllers in that group.

## Documentation Site

The user documentation is a Docusaurus site in `gh-pages/`, deployed to GitHub Pages from `develop` by `.github/workflows/docs.yml` (https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/). `docs/` holds repository and contributor documentation and is not part of the site.

```powershell
cd gh-pages
npm install
npm start          # Dev server with hot reload
npm run build      # Production build; fails on broken links and missing snippets
npm run typecheck
```

- Sections live in `gh-pages/docs/{getting-started,how-it-works,api,analyzers}`, one sidebar each; order pages with `sidebar_position` front matter.
- C# code in the docs is not written inline. It lives in the compiled sample projects `gh-pages/samples/Site` (the Getting started example site) and `gh-pages/samples/Reference` (API examples) between `// <snippet:name>` and `// </snippet:name>` markers (`@* <snippet:name> *@` in Razor) and is pulled in with a fence such as ```` ```csharp snippet="Site/Models/DataTypes/HeadingDataType.cs#heading-data-type" ````. Omit `#name` to include a whole file. Build the sample project after changing a snippet. `DocumentationCoverageTests` (trait `Category=Documentation`) checks that every public attribute property, public type, appsettings key, MSBuild property and diagnostic id is documented. See `gh-pages/README.md` for the writing conventions.

## Local Development

```powershell
# Start the Aspire AppHost (provisions SQL Server, storage, Redis, backoffice client)
dotnet run --project src/Shorthand.UmbracoCodeFirst.AppHost
# Or: aspire start

# Local Umbraco backoffice available at https://localhost:44363/umbraco/
# Test credentials in test/Shorthand.UmbracoCodeFirst.Umbraco.Tests/UmbracoIntegrationFixture.cs
```

### Verifying backoffice changes in the browser

Claude can start the Aspire host itself with `aspire run` (run it in the background; it needs Docker for SQL Server, storage and Redis). Once the sample site is up, use the Playwright MCP to open `https://localhost:44363/umbraco/`, sign in with the unattended-install credentials defined in `src/Shorthand.UmbracoCodeFirst.AppHost/Extensions/IDistributedApplicationBuilder.AddUmbracoProject.cs` (`Umbraco__CMS__Unattended__UnattendedUserEmail` / `...Password`), and check the backoffice views, e.g. the Code First dashboard under Settings > Advanced > Code First and the synchronized Data Types, Document Types and Templates. Use this to confirm UI or Management API changes actually work, not just that tests pass. Stop the Aspire host when done.

## Architecture

**Data flow:**
```
C# partial classes with attributes
            ↓
Roslyn source generator + analyzers (compile time)
    ├─ GeneratedCodeFirstDefinitionRegistry
    ├─ Typed published models (.PublishedModel.g.cs)
    └─ Data Type alias constants (.DataType.g.cs)
            ↓
CodeFirstSynchronizer (at Umbraco startup)
            ↓
Umbraco Data Types and Document Types
            ↓
Backoffice UI (Settings > Advanced > Code First)
```

**Key projects:**
- `Shorthand.UmbracoCodeFirst.Core` - Attributes, metadata contracts, editor aliases (Umbraco-independent)
- `Shorthand.UmbracoCodeFirst.SourceGenerators` - Incremental Roslyn generator
- `Shorthand.UmbracoCodeFirst.Analyzers` - Compile-time diagnostics (UCF1xx; the generator reports UCF001 and the remaining UCF1xx ids)
- `Shorthand.UmbracoCodeFirst.Backoffice` - Umbraco persistence, synchronizer, Management API, TypeScript/Lit client

**Synchronization order:** Languages first (fallback targets first), then templates (masters first), Data Types, then content types (compositions and allowed children before the types that reference them), then webhooks.

**Key invariant:** Synchronization is non-destructive. It creates/updates code-first-owned definitions but never deletes. Manual definitions are preserved. Explicit cleanup is a separate backoffice action with preview.

## Key Conventions

- **Central package management:** All versions in `Directory.Packages.props`; no ad hoc versions in .csproj files
- **Solution file:** `.slnx` (modern format), not traditional `.sln`
- **SDK:** .NET SDK 11.0.100 with rollforward to latest feature (see `global.json`)
- **Umbraco version line:** every build targets one Umbraco major via the `UmbracoMajor` MSBuild property (default `19`, override with `-p:UmbracoMajor=NN`). It selects the target framework (`19` → `net11.0`, `18` → `net10.0`), the Umbraco and Microsoft package versions in `Directory.Packages.props`, and the package version (`$(UmbracoMajor).0.0`, so packages ship as 19.x for Umbraco 19). CI builds, tests and packs each line in the `umbraco` matrix of `.github/workflows/build.yml` (currently `[19]`, passed as the `UmbracoMajor` environment variable); the `18` line is kept as a template. Adding a line means a `Directory.Build.props`/`Directory.Packages.props` block, a matrix entry and dependency-script cases. Analyzer, generator and internal generator projects stay `netstandard2.0`.
- **Version-specific code:** use the `UMBRACO_NN` / `UMBRACO_NN_OR_GREATER` symbols, keep `#if` blocks small, and isolate Umbraco API differences behind internal helpers in the Backoffice project rather than scattering them through the synchronizer. Prefer APIs available on every supported framework (e.g. the `string` + `StringComparison` overloads instead of the .NET 11-only `char` + `StringComparison` overloads).
- **Build enforcement:** `Nullable` enabled, `TreatWarningsAsErrors` enabled, `EnforceCodeStyleInBuild` enabled
- **Partial classes required:** Declaration classes and properties must be `partial`. Declaration classes must also be public, top-level and non-generic (the shape Umbraco's Models Builder generates); the generator reports UCF135 and drops any other shape before emitting anything, so emitters can assume a plain `public partial class` in a namespace
- **Attribute shape:** every code-first attribute takes its display name as the first constructor argument; an explicit alias is only ever the settable named `Alias` property (never positional). The generator and analyzers rely on this instead of counting arguments; derived layout attributes set `Alias` in their constructor body. `UCFLanguage` is the one exception: its first argument is the ISO code.
- **Compositions:** Use `UCFComposite(typeof(OtherType))` instead of C# inheritance
- **Property attributes:** `UCFPropertyAttribute` is unsealed so kind-specific settings live on derived attributes (`UCFMemberPropertyAttribute`) instead of cluttering it. The generator (`FindPropertyAttribute`) and analyzers (`CodeFirstAnalyzerHelpers.IsPropertyAttribute`) match it and its subclasses; never look it up by exact name

## Test Conventions

- Test names: `MethodUnderTest_ScenarioBeingTested_ExpectedResult`
- Each test has `// Arrange`, `// Act`, `// Assert` sections (or `// Act & Assert` when combined)
- Integration tests: `[Trait("Category", "Integration")]`
- Layered coverage: fast core/generator/analyzer/backoffice tests (no services), SQL-backed Umbraco tests (opt-in)

## Analyzer Release Tracking

Maintain `AnalyzerReleases.Unshipped.md` when adding/changing diagnostics. Use numeric prerelease version mapping (e.g., `0.0.2.80` for `0.0.2-alpha-80`). Do not suppress RS2008.

## Adding a Feature

1. Extend the attribute and/or metadata record in `Shorthand.UmbracoCodeFirst.Core`
2. Emit from the generator and add generator tests
3. Apply in `UmbracoCodeFirstDefinitionStore` and extend integration tests
4. Add analyzer rule + `gh-pages/docs/analyzers/ucfxxx.md` if input can be invalid (the help link comes from `CodeFirstDiagnosticConstants.HelpLinkUri`)
5. Document it on the documentation site (`gh-pages/docs`, API and Getting started); `DocumentationCoverageTests` fails when a public attribute property, type, setting or diagnostic has no docs
6. Surface in status DTOs/client if useful for diagnostics
