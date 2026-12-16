using Microsoft.CodeAnalysis;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

internal sealed class AliasOccurrence {
    public string Alias { get; }
    public ISymbol Symbol { get; }
    public AliasScope Scope { get; }
    public Location? Location { get; }
    public bool IsValid { get; }
    public string? LayoutKind { get; }
    public string? LayoutName { get; }
    public int SortOrder { get; }

    /// <summary>Gets whether the attribute derives from UCFTab, UCFGroup or UCFValidation instead of being one.</summary>
    public bool IsDerived { get; }

    public AliasOccurrence(
            string alias,
            ISymbol symbol,
            AliasScope scope,
            Location? location,
            bool isValid,
            string? layoutKind = null,
            string? layoutName = null,
            int sortOrder = 0,
            bool isDerived = false) {
        Alias = alias;
        Symbol = symbol;
        Scope = scope;
        Location = location;
        IsValid = isValid;
        LayoutKind = layoutKind;
        LayoutName = layoutName;
        SortOrder = sortOrder;
        IsDerived = isDerived;
    }
}

internal sealed class ValidationOccurrence {
    public string Expression { get; }
    public string Message { get; }
    public INamedTypeSymbol ContainingType { get; }
    public Location? Location { get; }
    public bool IsDerived { get; }

    public ValidationOccurrence(
            string expression,
            string message,
            INamedTypeSymbol containingType,
            Location? location,
            bool isDerived = false) {
        Expression = expression;
        Message = message;
        ContainingType = containingType;
        Location = location;
        IsDerived = isDerived;
    }
}

internal sealed class CompositionOccurrence {
    public INamedTypeSymbol Source { get; }
    public INamedTypeSymbol Target { get; }
    public Location? Location { get; }

    /// <summary>Gets the content kind of the composing type (see <see cref="CodeFirstAnalyzerHelpers.GetContentKind"/>).</summary>
    public string? SourceKind { get; }

    /// <summary>Gets the content kind of the composition target, or <see langword="null"/> when it is not a code-first content type.</summary>
    public string? TargetKind { get; }

    public bool TargetHasDocumentType => TargetKind is not null;

    public CompositionOccurrence(
            INamedTypeSymbol source,
            INamedTypeSymbol target,
            Location? location,
            string? sourceKind,
            string? targetKind) {
        Source = source;
        Target = target;
        Location = location;
        SourceKind = sourceKind;
        TargetKind = targetKind;
    }
}

internal sealed class DataTypeOccurrence {
    public string Alias { get; }
    public string EditorAlias { get; }
    public ISymbol Symbol { get; }
    public AttributeData Attribute { get; }

    public DataTypeOccurrence(
            string alias,
            string editorAlias,
            ISymbol symbol,
            AttributeData attribute) {
        Alias = alias;
        EditorAlias = editorAlias;
        Symbol = symbol;
        Attribute = attribute;
    }
}

internal sealed class EditorPropertyOccurrence {
    public IPropertySymbol Property { get; }
    public string DataTypeAlias { get; }
    public string? DataTypeKey { get; }
    public AttributeData Attribute { get; }

    public EditorPropertyOccurrence(
            IPropertySymbol property,
            string dataTypeAlias,
            string? dataTypeKey,
            AttributeData attribute) {
        Property = property;
        DataTypeAlias = dataTypeAlias;
        DataTypeKey = dataTypeKey;
        Attribute = attribute;
    }
}

internal enum AliasScope {
    // Document, Element, Media and Member Types share one alias namespace in Umbraco.
    Global,
    // Data Types have their own alias namespace, separate from content types.
    DataType,
    ContainingType,
}
