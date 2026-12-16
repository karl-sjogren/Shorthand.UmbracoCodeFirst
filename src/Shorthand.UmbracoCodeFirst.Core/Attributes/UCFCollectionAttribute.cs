namespace Shorthand.UmbracoCodeFirst.Attributes;

/// <summary>Configures an Umbraco collection for a code-first document or media type.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFCollectionAttribute : Attribute {
    /// <summary>Gets the CLR type containing the collection configuration.</summary>
    public Type CollectionConfiguration { get; }

    /// <summary>Initializes a new instance of the <see cref="UCFCollectionAttribute"/> class.</summary>
    /// <param name="collectionConfiguration">
    /// A concrete <see cref="Metadata.CodeFirstCollectionConfiguration"/> type with a public parameterless constructor.
    /// </param>
    public UCFCollectionAttribute(Type collectionConfiguration) {
        CollectionConfiguration = collectionConfiguration;
    }
}
