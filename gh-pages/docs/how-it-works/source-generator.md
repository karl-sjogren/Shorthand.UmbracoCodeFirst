---
sidebar_position: 3
title: "The source generator"
---

# The source generator

`CodeFirstRegistryGenerator` in the `Shorthand.UmbracoCodeFirst.SourceGenerators` package reads your
partial classes and marked Razor views during compilation and writes C# into the same compilation.
Nothing is generated at runtime and nothing is written to your project folder.

The generator looks at every `partial` class that carries a definition attribute (`UCFDocument`,
`UCFElementType`, `UCFMedia`, `UCFMember`, `UCFDataType`, `UCFLanguage` or `UCFWebhook`) and at the
`.cshtml` files below the views directory. A class that is not `partial` is ignored, which is why the
classes and their properties must be `partial`: the generator completes them.

The classes must also be `public`, declared directly in a namespace (not nested in another type) and not
generic, because that is the shape Umbraco's own Models Builder generates. Any other declaration class gets
[UCF135](../analyzers/ucf135.md), and the generator leaves it out: nothing is generated or synchronized
for it.

The examples on this page use these declarations:

```csharp snippet="Reference/HowItWorks/RecipeDataTypes.cs#recipe-data-types" title="RecipeDataTypes.cs"
```

```csharp snippet="Reference/HowItWorks/Recipe.cs#recipe" title="Recipe.cs"
```

```csharp snippet="Reference/HowItWorks/Recipe.cs#recipe-metadata" title="Recipe.cs (continued)"
```

## What is generated

| File | For | Contents |
| ---- | --- | -------- |
| `CodeFirstRegistry.g.cs` | the project | `GeneratedCodeFirstDefinitionRegistry`, the list of every definition. |
| `<Type>.PublishedModel.g.cs` | each Document and Element Type | The published model, `PropertyAliases`, culture accessors and, for compositions, an interface. |
| `<Type>.PropertyAliases.g.cs` | each Media and Member Type with properties | `PropertyAliases` only; there is no published model. |
| `<Type>.DataType.g.cs` | each Data Type | `public const string Alias`. |
| `<Type>.Language.g.cs` | each Language | `public const string IsoCode`. |
| `UmbracoTemplates.g.cs` | the project, when there are marked views | `Shorthand.UmbracoCodeFirst.UmbracoTemplates` constants. |
| `CodeFirstSourceCatalog.g.cs` | the project, Debug builds only | Embedded copies of the generated and original sources for the backoffice viewer. |

`<Type>` is the fully qualified class name with every character that is not a letter or digit
replaced by `_`, for example `global__MyProject_HowItWorks_Recipe.PublishedModel.g.cs`.

### The registry

`Shorthand.UmbracoCodeFirst.Generated.GeneratedCodeFirstDefinitionRegistry` implements
`ICodeFirstDefinitionRegistry`. Its `Definitions` list holds one `CodeFirstDefinition` per Data Type,
Document Type (Element Types are Document Types with `IsElement: true`), Media Type, Member Type,
Template, Language and Webhook. The file is written to be read: each entry has a comment with its
index, kind, alias and declaring class, and arguments equal to the parameter default are left out.
This is the generated entry for `Recipe` (generated output, shortened):

```csharp
// [2] Document Type "recipe"
//     Declared by MyProject.HowItWorks.Recipe
new global::Shorthand.UmbracoCodeFirst.Metadata.CodeFirstDefinition(
    Kind: global::Shorthand.UmbracoCodeFirst.Metadata.CodeFirstDefinitionKind.DocumentType,
    Alias: "recipe",
    Name: "Recipe",
    EditorAlias: null,
    Properties: [
        // Declared by MyProject.HowItWorks.Recipe.RecipeTitle
        new global::Shorthand.UmbracoCodeFirst.Metadata.CodeFirstPropertyDefinition(
            Alias: "recipeTitle",
            Name: "Recipe title",
            DataTypeAlias: "recipeShortText",
            TabAlias: "content",
            TabName: "Content",
            Mandatory: true,
            Variations: "Culture"),
        // ...
    ],
    Settings: new global::Shorthand.UmbracoCodeFirst.Metadata.CodeFirstTypeSettings(
        Description: "A recipe with a title and a cooking time.",
        Icon: "icon-coffee",
        AllowedTemplateAliases: [],
        AllowedChildAliases: [],
        Variations: "Culture"),
    CompositionAliases: ["recipeMetadata"]),
```

The registry is plain data. References between definitions are aliases: a property's Data Type,
compositions (`typeof(RecipeMetadata)` became `"recipeMetadata"`), allowed children and templates.
Typed Data Type configuration is kept as a reference to the configuration class
(`CodeFirstEditorConfiguration.FromType(typeof(CookingTimeConfiguration), ...)`) and serialized when
the registry is created at runtime.

### Published models

Each Document Type gets a partial implementation deriving from `PublishedContentModel`, and each
Element Type one deriving from `PublishedElementModel`, in the class's own namespace. The shape
follows Umbraco's Models Builder output, so Umbraco's published content factory and your views treat
them like Models Builder models (generated output, shortened):

```csharp
[PublishedModel("recipe")]
public partial class Recipe : PublishedContentModel, global::MyProject.HowItWorks.IRecipeMetadata {
    public static class PropertyAliases {
        public const string CookingTimeMinutes = "cookingTimeMinutes";
        public const string RecipeTitle = "recipeTitle";
        public const string Serves = "servings";
    }

    public new const string ModelTypeAlias = "recipe";
    public new const PublishedItemType ModelItemType = PublishedItemType.Content;

    public Recipe(IPublishedContent content, IPublishedValueFallback publishedValueFallback)
        : base(content, publishedValueFallback) { ... }

    [ImplementPropertyType("recipeTitle")]
    public partial global::System.String RecipeTitle => this.Value<global::System.String>(_publishedValueFallback, "recipeTitle");

    public global::System.String GetRecipeTitle(string? culture = null, string? segment = null, Fallback fallback = default)
        => this.Value<global::System.String>(_publishedValueFallback, "recipeTitle", culture, segment, fallback);

    [ImplementPropertyType("servings")]
    public global::System.Int32 Serves => global::MyProject.HowItWorks.RecipeMetadata.GetServes(this, _publishedValueFallback);
}
```

- **Properties.** Each partial property you declared gets its implementation, which reads the value
  with `Value<T>`. The CLR type you declare is used as is; whether Umbraco can convert the stored value
  to it is decided at runtime by the property value converters. Pointer types and `void` are
  rejected with [UCF001](../analyzers/ucf001.md).
- **Culture accessors.** A property with `Variations` set to anything but `Invariant` also gets a
  `Get<Property>(culture, segment, fallback)` method, because the property itself only reads the
  current culture and segment.
- **Compositions.** A composition target in the same compilation gets an interface named after it
  with an `I` prefix (`IRecipeMetadata`), extending `IPublishedContent` or `IPublishedElement`, and
  static getters (`RecipeMetadata.GetServes(IRecipeMetadata, IPublishedValueFallback)`). Every type
  that composes it implements the interface and gets the composed properties, delegating to the
  getters. A composition from a referenced assembly contributes its alias to the registry, but no
  interface or properties. See [Compositions](../getting-started/compositions.md).
- **`ModelTypeAlias`, `ModelItemType`, `GetModelContentType` and `GetModelPropertyType`** match what
  Models Builder generates.

Media and Member Types do not get published models. Their classes only get `PropertyAliases`, with the
properties they declare themselves.

### Constants

The constants let you refer to aliases without repeating strings, and they change with the
declaration:

```csharp snippet="Reference/HowItWorks/RecipeAliasUsage.cs#generated-aliases" title="RecipeAliasUsage.cs"
```

- `<DataType>.Alias` is the Data Type's alias. Use it as the second argument of `UCFProperty`. The
  generator resolves these references itself, even before the constant exists, so file order does not
  matter.
- `<Type>.PropertyAliases.<Property>` is a property's alias, named after the C# property. Document and
  Element Types also list composed properties from the same compilation. `CodeFirstHelper<T>.Alias(x =>
  x.Property)` returns the same value through an expression, which follows rename refactorings.
- `UmbracoTemplates` holds one constant per marked view; see [template aliases](aliases-and-naming.md#template-aliases).
- `<Language>.IsoCode` is the ISO code of a `UCFLanguage` class.

The generator cannot read its own output while it runs, so a `PropertyAliases` constant from the same
compilation cannot be used inside a `UCF*` attribute ([UCF117](../analyzers/ucf117.md)). Data Type
`Alias` constants and `UmbracoTemplates` constants can, because the generator resolves them itself.

### The source catalog

When the `Configuration` MSBuild property is `Debug`, the generator also writes
`CodeFirstSourceCatalog.g.cs`. It embeds every generated file and the original files that declare the
definitions (including Razor views marked with `UCFTemplate`) as string literals, and maps each
definition to its files. The backoffice uses it to [show the generated code](backoffice.md#view-generated-code).

The catalog is a snapshot from the build and is compiled into the assembly. The original files are
embedded whole, including anything unrelated in them. It is not generated in Release or any other
configuration, and the backoffice only serves it when the host runs in the Development environment,
but a Debug assembly deployed elsewhere still contains it.

## Seeing the generated code

To write the generated files to disk, set `EmitCompilerGeneratedFiles` in the project that declares the
definitions:

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
</PropertyGroup>
```

or pass it on the command line once:

```powershell
dotnet build -p:EmitCompilerGeneratedFiles=true
```

The files appear under
`obj/<Configuration>/<TargetFramework>/generated/Shorthand.UmbracoCodeFirst.SourceGenerators/Shorthand.UmbracoCodeFirst.SourceGenerators.CodeFirstRegistryGenerator/`.
Set `CompilerGeneratedFilesOutputPath` to put them elsewhere, and exclude that folder from compilation
(`<Compile Remove="..." />`) if it is inside the project. In Visual Studio and Rider the files are also
listed under the project's Dependencies > Analyzers node, and Go to Definition on a generated member
opens them.

## Incremental and deterministic

The generator is an `IIncrementalGenerator`. It filters syntax to partial classes with definition
attributes and to `.cshtml` additional files, but the final step combines all of them with the whole
compilation, so any change in the project regenerates all output. The output is deterministic:

- Definitions are processed in order of their fully qualified class name, and templates in order of
  alias, so the registry and catalog do not change between builds of the same source.
- Composition aliases are sorted and de-duplicated; `PropertyAliases` constants are sorted by name.
- Generated code carries `[GeneratedCode("Shorthand.UmbracoCodeFirst.SourceGenerators", "<version>")]`
  with the generator's assembly version, so the output changes when you upgrade the package.

The generator produces nothing for a project with no definitions and no marked views.

## Template discovery

Templates are declared in Razor rather than C#: a view becomes a code-first Template when it contains
an `@attribute [UCFTemplate("Display name")]` line. The package's build targets pass every `.cshtml`
file below the views directory (by default the project's `Views` folder, or
`UmbracoCodeFirstViewsDirectory`) to the generator as additional files. The generator then, for each
file:

1. Blanks out Razor (`@* *@`) and HTML (`<!-- -->`) comments, so commented-out declarations do not count.
2. Looks for lines starting with `@attribute [UCFTemplate`, optionally written as `UCFTemplateAttribute`
   or with its namespace or `global::`. A file without one is not a template.
3. Requires exactly one such line, holding exactly one attribute with one non-empty string literal
   (the display name) on that line.
4. Derives the alias from the path relative to the views directory and checks it; see
   [template aliases](aliases-and-naming.md#template-aliases).
5. Stores a SHA-256 hash of the file content with the definition, so instances with different view
   content are told apart by [cluster coordination](synchronization.md#clustered-deployments).

Problems with any of these steps are reported as [UCF120](../analyzers/ucf120.md), duplicate aliases as
[UCF121](../analyzers/ucf121.md) and colliding constant names as [UCF122](../analyzers/ucf122.md). Views
are only read; the generator never changes them. Set `UmbracoCodeFirstGenerateTemplates` to `false` to
turn template discovery off. See [MSBuild properties](../api/msbuild.md) and
[Templates](../getting-started/templates.md).

## Generator diagnostics

Most rules are checked by the [analyzers](../analyzers/index.md) while you type. These are reported
by the generator during compilation instead, because they depend on what it generates or on the whole
set of definitions. All are errors.

| Id | Reports |
| -- | ------- |
| [UCF001](../analyzers/ucf001.md) | A published model property has a type that cannot be generated (a pointer or `void`). |
| [UCF111](../analyzers/ucf111.md) | A Data Type configuration type is invalid. |
| [UCF112](../analyzers/ucf112.md) | A configuration setting has an unsupported type. |
| [UCF113](../analyzers/ucf113.md) | An allowed child alias cannot be resolved. |
| [UCF114](../analyzers/ucf114.md) | A collection configuration is invalid. |
| [UCF116](../analyzers/ucf116.md) | The class already has a member named `PropertyAliases`. |
| [UCF117](../analyzers/ucf117.md) | A `UCF*` attribute uses a `PropertyAliases` constant from the same compilation. |
| [UCF120](../analyzers/ucf120.md) | A template declaration or view path is invalid. |
| [UCF121](../analyzers/ucf121.md) | Several views have the same template alias (case-insensitive). |
| [UCF122](../analyzers/ucf122.md) | Several template aliases produce the same `UmbracoTemplates` constant or class. |
| [UCF123](../analyzers/ucf123.md) | A property does not specify exactly one Data Type alias or valid Data Type key. |
| [UCF124](../analyzers/ucf124.md) | This project has definitions or template views and references a project that generates a registry. |
| [UCF125](../analyzers/ucf125.md) | A generated composition member or interface conflicts with an existing member or type. |
| [UCF126](../analyzers/ucf126.md) | A `Variations` value is not valid. |
| [UCF127](../analyzers/ucf127.md) | A property varies in a way its type does not. |
| [UCF128](../analyzers/ucf128.md) | A Language declaration is invalid. |
| [UCF133](../analyzers/ucf133.md) | A Webhook declaration is invalid. |
| [UCF135](../analyzers/ucf135.md) | A declaration class is not public, is file-local, is nested in another type or is generic. |
| [UCF136](../analyzers/ucf136.md) | A derived tab, group or validation attribute is declared in a referenced assembly or passes a value that is not a constant or a constructor parameter to its base. |
| [UCF137](../analyzers/ucf137.md) | A property has more than one tab, group or validation attribute, counting derived ones. |
| [UCF138](../analyzers/ucf138.md) | A Document or Element Type declares a constructor that conflicts with the generated published model constructor. |
| [UCF139](../analyzers/ucf139.md) | A typed Data Type configuration class is abstract, an open generic type or has no public parameterless constructor. |
| [UCF140](../analyzers/ucf140.md) | A Data Type editor type has no `Alias` or `UiAlias` constant. |
| [UCF146](../analyzers/ucf146.md) | An allowed child alias matches no code-first Document or Media Type of the right kind (warning). |
| [UCF147](../analyzers/ucf147.md) | An allowed or default template alias matches no code-first Template (warning). |
| [UCF148](../analyzers/ucf148.md) | A Template's `Layout` resolves to a view that is not a code-first Template (warning). |
| [UCF149](../analyzers/ucf149.md) | Template layouts form a cycle. |

A generator error can come with follow-up compiler errors, for example a partial property without an
implementation when its model could not be generated. Fix the `UCF` error first.
