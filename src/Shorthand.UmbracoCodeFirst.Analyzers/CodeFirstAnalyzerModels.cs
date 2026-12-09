using Microsoft.CodeAnalysis;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

internal sealed class AliasOccurrence(
    string alias,
    ISymbol symbol,
    AliasScope scope,
    Location? location,
    bool isValid,
    string? layoutKind = null,
    string? layoutName = null,
    int sortOrder = 0,
    bool isDerived = false) {
    public string Alias { get; } = alias;
    public ISymbol Symbol { get; } = symbol;
    public AliasScope Scope { get; } = scope;
    public Location? Location { get; } = location;
    public bool IsValid { get; } = isValid;
    public string? LayoutKind { get; } = layoutKind;
    public string? LayoutName { get; } = layoutName;
    public int SortOrder { get; } = sortOrder;

    /// <summary>Gets whether the attribute derives from UCFTab, UCFGroup or UCFValidation instead of being one.</summary>
    public bool IsDerived { get; } = isDerived;
}

internal sealed class ValidationOccurrence(
    string expression,
    string message,
    INamedTypeSymbol containingType,
    Location? location,
    bool isDerived = false) {
    public string Expression { get; } = expression;
    public string Message { get; } = message;
    public INamedTypeSymbol ContainingType { get; } = containingType;
    public Location? Location { get; } = location;
    public bool IsDerived { get; } = isDerived;
}

internal sealed class CompositionOccurrence(
    INamedTypeSymbol source,
    INamedTypeSymbol target,
    Location? location,
    string? sourceKind,
    string? targetKind) {
    public INamedTypeSymbol Source { get; } = source;
    public INamedTypeSymbol Target { get; } = target;
    public Location? Location { get; } = location;

    /// <summary>Gets the content kind of the composing type (see <see cref="CodeFirstAnalyzerHelpers.GetContentKind"/>).</summary>
    public string? SourceKind { get; } = sourceKind;

    /// <summary>Gets the content kind of the composition target, or <see langword="null"/> when it is not a code-first content type.</summary>
    public string? TargetKind { get; } = targetKind;

    public bool TargetHasDocumentType => TargetKind is not null;
}

internal sealed class DataTypeOccurrence(string alias, string editorAlias, ISymbol symbol, AttributeData attribute) {
    public string Alias { get; } = alias;
    public string EditorAlias { get; } = editorAlias;
    public ISymbol Symbol { get; } = symbol;
    public AttributeData Attribute { get; } = attribute;
}

internal sealed class EditorPropertyOccurrence(IPropertySymbol property, string dataTypeAlias, string? dataTypeKey, AttributeData attribute) {
    public IPropertySymbol Property { get; } = property;
    public string DataTypeAlias { get; } = dataTypeAlias;
    public string? DataTypeKey { get; } = dataTypeKey;
    public AttributeData Attribute { get; } = attribute;
}

internal enum AliasScope {
    // Document, Element, Media and Member Types share one alias namespace in Umbraco.
    Global,
    // Data Types have their own alias namespace, separate from content types.
    DataType,
    ContainingType,
}
