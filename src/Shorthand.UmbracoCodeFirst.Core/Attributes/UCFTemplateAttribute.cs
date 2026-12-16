namespace Shorthand.UmbracoCodeFirst.Attributes;

/// <summary>Declares a code-first Umbraco template on a Razor view in the configured views directory.</summary>
/// <remarks>The relative path supplies a flattened template alias and a hierarchical generated constant.</remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFTemplateAttribute : Attribute {
    /// <summary>Gets the display name of the template.</summary>
    public string Name { get; }

    /// <summary>Initializes a new instance of the <see cref="UCFTemplateAttribute"/> class.</summary>
    /// <param name="name">The non-empty display name of the template.</param>
    public UCFTemplateAttribute(string name) {
        Name = name;
    }
}
