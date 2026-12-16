namespace Shorthand.UmbracoCodeFirst.Attributes;

/// <summary>Specifies the description of a code-first type or property.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class UCFDescriptionAttribute : Attribute {
    /// <summary>Gets the description displayed in Umbraco.</summary>
    public string Description { get; }

    /// <summary>Initializes a new instance of the <see cref="UCFDescriptionAttribute"/> class.</summary>
    /// <param name="description">The description displayed in Umbraco.</param>
    public UCFDescriptionAttribute(string description) {
        Description = description;
    }
}
