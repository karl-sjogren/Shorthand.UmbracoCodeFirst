// Stands in for Umbraco's attribute, which CodeFirstHelper recognizes by its full name; this test project does
// not reference Umbraco, so the namespace has to match Umbraco's rather than the folder.
#pragma warning disable IDE0130
namespace Umbraco.Cms.Infrastructure.ModelsBuilder;
#pragma warning restore IDE0130

[AttributeUsage(AttributeTargets.Property)]
internal sealed class ImplementPropertyTypeAttribute : Attribute {
    public string Alias { get; }

    public ImplementPropertyTypeAttribute(string alias) {
        Alias = alias;
    }
}
