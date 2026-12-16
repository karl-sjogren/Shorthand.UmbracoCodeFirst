using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Groups the code-first properties of a type the way synchronization sorts them: per tab and group, since a
/// property's sort order only applies within its group.
/// </summary>
internal static class PropertySortOrderHelpers {
    public const string SortOrderArgumentName = "SortOrder";

    /// <summary>
    /// Gets the property groups of <paramref name="type"/> in which at least one property sets SortOrder, with the
    /// entries of each group in declaration order.
    /// </summary>
    public static ImmutableArray<PropertySortOrderGroup> GetCheckedGroups(
            INamedTypeSymbol type,
            Compilation compilation,
            CancellationToken cancellationToken) {
        var entries = new List<(string Key, string Description, PropertySortOrderEntry Entry)>();
        foreach(var property in type.GetMembers().OfType<IPropertySymbol>()) {
            var propertyAttribute = property.GetAttributes()
                .FirstOrDefault(static attribute => CodeFirstAnalyzerHelpers.IsPropertyAttribute(attribute.AttributeClass));
            if(propertyAttribute?.ApplicationSyntaxReference?.GetSyntax(cancellationToken) is not AttributeSyntax attributeSyntax) {
                continue;
            }

            var sortOrderArgument = propertyAttribute.NamedArguments
                .Where(static argument => argument.Key == SortOrderArgumentName)
                .ToArray();
            var hasExplicitSortOrder = sortOrderArgument.Length > 0;
            var sortOrder = hasExplicitSortOrder && sortOrderArgument[0].Value.Value is int value ? value : 0;
            var (key, description) = GetGroup(property, compilation);
            entries.Add((key, description, new PropertySortOrderEntry(property, attributeSyntax, sortOrder, hasExplicitSortOrder)));
        }

        return
        [
            .. entries
                .GroupBy(static entry => entry.Key, StringComparer.Ordinal)
                .Where(static group => group.Any(static entry => entry.Entry.HasExplicitSortOrder))
                .Select(static group => new PropertySortOrderGroup(
                    group.First().Description,
                    [
                        .. group
                            .Select(static entry => entry.Entry)
                            .OrderBy(static entry => entry.Attribute.SyntaxTree.FilePath, StringComparer.Ordinal)
                            .ThenBy(static entry => entry.Attribute.SpanStart)
                    ]))
        ];
    }

    /// <summary>Finds the checked group that <paramref name="property"/> belongs to.</summary>
    public static PropertySortOrderGroup? FindGroup(IPropertySymbol property, Compilation compilation, CancellationToken cancellationToken) =>
        GetCheckedGroups(property.ContainingType, compilation, cancellationToken)
            .FirstOrDefault(group => group.Entries.Any(entry => SymbolEqualityComparer.Default.Equals(entry.Property, property)));

    /// <summary>Gets the location to report a sort order diagnostic at: the SortOrder argument, or the whole attribute.</summary>
    public static Location GetLocation(PropertySortOrderEntry entry) =>
        (FindSortOrderArgument(entry.Attribute) as SyntaxNode ?? entry.Attribute).GetLocation();

    public static AttributeArgumentSyntax? FindSortOrderArgument(AttributeSyntax attribute) =>
        CodeFixHelpers.FindNamedArgument(attribute, SortOrderArgumentName);

    // A group is identified by the tab it is in, so the same group alias in two tabs is two groups. A derived layout
    // attribute that cannot be read (UCF136) is identified by its type instead.
    private static (string Key, string Description) GetGroup(IPropertySymbol property, Compilation compilation) {
        string? tabKey = null;
        string? tabName = null;
        string? groupKey = null;
        string? groupName = null;
        foreach(var attribute in property.GetAttributes()) {
            var baseName = CodeFirstAnalyzerHelpers.FindBaseAttributeName(attribute.AttributeClass, "UCFGroupAttribute", "UCFTabAttribute");
            if(baseName is null) {
                continue;
            }

            var hasLayout = CodeFirstAttributeParser.TryGetLayout(attribute, property, compilation, out var layout);
            var key = hasLayout ? layout.Alias : attribute.AttributeClass!.ToDisplayString();
            var name = hasLayout ? layout.LayoutName ?? layout.Alias : attribute.AttributeClass!.Name;
            if(baseName == "UCFTabAttribute") {
                tabKey = key;
                tabName = name;
            } else {
                groupKey = key;
                groupName = name;
            }
        }

        var description = (tabName, groupName) switch {
            (null, null) => "the type",
            (null, _) => $"group '{groupName}'",
            (_, null) => $"tab '{tabName}'",
            _ => $"group '{groupName}' on tab '{tabName}'"
        };
        return ($"{tabKey}/{groupKey}", description);
    }
}

internal sealed class PropertySortOrderGroup {
    /// <summary>Gets a description of the group for diagnostic messages, such as <c>group 'Contact'</c>.</summary>
    public string Description { get; }

    /// <summary>Gets the properties of the group in declaration order.</summary>
    public ImmutableArray<PropertySortOrderEntry> Entries { get; }

    /// <summary>Gets whether every property of the group is declared in the same file, so declaration order is defined.</summary>
    public bool IsInSingleFile =>
        Entries.All(entry => entry.Attribute.SyntaxTree == Entries[0].Attribute.SyntaxTree);

    public PropertySortOrderGroup(string description, ImmutableArray<PropertySortOrderEntry> entries) {
        Description = description;
        Entries = entries;
    }
}

internal sealed class PropertySortOrderEntry {
    public IPropertySymbol Property { get; }

    /// <summary>Gets the UCFProperty (or derived) attribute of the property.</summary>
    public AttributeSyntax Attribute { get; }

    /// <summary>Gets the effective sort order; an unset SortOrder counts as 0.</summary>
    public int SortOrder { get; }

    public bool HasExplicitSortOrder { get; }

    public PropertySortOrderEntry(
            IPropertySymbol property,
            AttributeSyntax attribute,
            int sortOrder,
            bool hasExplicitSortOrder) {
        Property = property;
        Attribute = attribute;
        SortOrder = sortOrder;
        HasExplicitSortOrder = hasExplicitSortOrder;
    }
}
