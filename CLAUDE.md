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
```

## Local Development

```powershell
# Start the Aspire AppHost (provisions SQL Server, storage, Redis, backoffice client)
dotnet run --project src/Shorthand.UmbracoCodeFirst.AppHost
# Or: aspire start

# Local Umbraco backoffice available at https://localhost:44363/umbraco/
# Test credentials in test/Shorthand.UmbracoCodeFirst.Umbraco.Tests/UmbracoIntegrationFixture.cs
```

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
- `Shorthand.UmbracoCodeFirst.Analyzers` - Compile-time diagnostics (UCF100-UCF119)
- `Shorthand.UmbracoCodeFirst.Backoffice` - Umbraco persistence, synchronizer, Management API, TypeScript/Lit client

**Synchronization order:** Data Types first, then Document Types (compositions before dependents).

**Key invariant:** Synchronization is non-destructive. It creates/updates code-first-owned definitions but never deletes. Manual definitions are preserved. Explicit cleanup is a separate backoffice action with preview.

## Key Conventions

- **Central package management:** All versions in `Directory.Packages.props`; no ad hoc versions in .csproj files
- **Solution file:** `.slnx` (modern format), not traditional `.sln`
- **SDK:** .NET SDK 11.0.100 with rollforward to latest feature (see `global.json`)
- **Target framework:** `net10.0`
- **Build enforcement:** `Nullable` enabled, `TreatWarningsAsErrors` enabled, `EnforceCodeStyleInBuild` enabled
- **Partial classes required:** Declaration classes and properties must be `partial`
- **Compositions:** Use `UCFComposite(typeof(OtherType))` instead of C# inheritance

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
4. Add analyzer rule + `docs/analyzers/UCFxxx.md` if input can be invalid
5. Surface in status DTOs/client if useful for diagnostics
