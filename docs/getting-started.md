# Getting started

## Requirements

- .NET SDK 11.0.100 (`global.json`), `net11.0`
- Umbraco 19 (use the 19.x Code First packages; the package major matches the Umbraco major)
- The site references the `Shorthand.UmbracoCodeFirst` package, which brings everything else:
  Core, the Backoffice synchronization and page, the source generator and the analyzers
  (`dotnet add package Shorthand.UmbracoCodeFirst`). A separate models project references the same
  package. In this repository the sample site uses project references instead.

Declaration classes must be `partial` and the code-first properties must be `partial` properties
(the generator supplies their implementation).

Set `Umbraco:CMS:ModelsBuilder:ModelsMode` to `Nothing` in the site's effective configuration
to avoid conflicts with generated code-first models:

```json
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

Umbraco 19 defaults to `Nothing`, so this only matters when a configuration file or environment
override sets another mode. The package logs a startup warning when the effective Models Builder
mode is not `Nothing`.

With Umbraco 19 (including 19.0.0) and .NET SDK 11.0.100, building any Umbraco site can fail in the static
web asset `ApplyCompressionNegotiation` task ("Endpoints not found for related asset"). Until this
is fixed upstream, set `<CompressionEnabled>false</CompressionEnabled>` in the site project.

Keep `RazorCompileOnBuild` and `RazorCompileOnPublish` enabled in the web project. Explicitly
setting either to `false` produces build warnings UCFB001 and UCFB002 respectively. Disabling
build-time Razor compilation can also prevent Razor IntelliSense from working.

## 1. Declare a Data Type

A Data Type is a partial class with `UCFDataType`. Use the `UmbracoEditors` constants rather than
raw alias strings.

```csharp
using Shorthand.UmbracoCodeFirst.Attributes;
using Shorthand.UmbracoCodeFirst.PropertyEditors;

[UCFDataType(
    "codeFirstDecimal",
    typeof(UmbracoEditors.Decimal),
    ConfigurationJson = """{"step":0.01}""")]
public partial class CodeFirstDecimalDataType;
```

The generator derives the internal alias from the name and adds `public const string Alias` to the
class, so properties can reference it as `CodeFirstDecimalDataType.Alias`. Use the optional named
`Alias` property when the derived alias is not suitable.

## 2. Declare a Document Type

```csharp
[UCFDocument("Article", Icon = "icon-document", AllowAsRoot = true)]
[UCFDescription("An article managed by the code-first sample model.")]
public partial class Article {
    [UCFProperty("Title", CodeFirstTextDataType.Alias,
        SortOrder = 0, Mandatory = true, LabelOnTop = true)]
    [UCFDescription("The article headline.")]
    [UCFTab("Content")]
    public partial string Title { get; }

    [UCFProperty("Body text", CodeFirstLongTextDataType.Alias, SortOrder = 1)]
    [UCFTab("Content")]
    public partial string BodyText { get; }
}
```

Aliases are optional. When omitted they are derived from the name (`"Body text"` → `bodyText`); see
[naming rules](source-generator.md#alias-derivation).

## 3. Reuse layout and validation with derived attributes

`UCFTab`, `UCFGroup` and `UCFValidation` are not sealed. Derive from them once and reuse the result
instead of repeating arguments (analyzers UCF102/UCF103 suggest this):

```csharp
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class PricingTabAttribute() : UCFTabAttribute("Pricing", 1);

[UCFProperty("Price", CodeFirstDecimalDataType.Alias)]
[PricingTab]
public partial decimal Price { get; }
```

## 4. Compose Document Types

```csharp
[UCFDocument("Product Page")]
[UCFComposite(typeof(Article))]
public partial class ProductPage { /* ... */ }
```

See [Compositions](compositions.md).

## 5. Run the site

On startup the package synchronizer creates/updates the Data Types and Document Types; no manual
call from `Program.cs` is needed. Remove any previous explicit startup call to avoid running twice.
Open
**Settings > Advanced > Code First** in the backoffice to inspect the outcome of the last run.
To disable automatic startup synchronization, set
`Shorthand:UmbracoCodeFirst:DisableStartupSynchronization` to `true`. See
[clustered deployment and recovery](synchronization.md#clustered-deployments-and-recovery)
before deploying to multiple instances; cluster coordination is opt-in. The NuGet package adds
its settings to Umbraco's appsettings schema when the project is built.

The generated published model is the partial class itself, so after startup you can use it like a
ModelsBuilder model:

```csharp
Article article = new(publishedContent, publishedValueFallback);
string title = article.Title;
```

## Sample models

The sample site (`src/Shorthand.UmbracoCodeFirst.Umbraco/Models`) contains:

- Document Types: `Article`, `LandingPage`, `ProductPage` (50+ properties across product, pricing,
  inventory, marketing, SEO, support and lifecycle tabs; composes `Article`).
- Data Types: text, long text, email, integer, decimal, date and boolean.
- `ProductPageGroupAttributes.cs` – the derived tab/group attributes used above.
- `MediaTypes/ImageAsset.cs` and `MemberTypes/MemberProfile.cs` – empty placeholders; they have no
  attribute and produce nothing yet.
