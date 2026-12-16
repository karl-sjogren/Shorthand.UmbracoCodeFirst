namespace Shorthand.UmbracoCodeFirst.Metadata;

/// <summary>
/// Places an editor configuration property at a specific path in the data type configuration JSON instead of
/// its camelCase property name, e.g. <c>validationLimit.min</c> for a minimum that Umbraco stores in a range object.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class CodeFirstConfigurationKeyAttribute : Attribute {
    public string Path { get; }

    /// <summary>Initializes a new instance of the <see cref="CodeFirstConfigurationKeyAttribute"/> class.</summary>
    /// <param name="path">A dot-separated path of JSON property names.</param>
    public CodeFirstConfigurationKeyAttribute(string path) {
        Path = path;
    }
}
