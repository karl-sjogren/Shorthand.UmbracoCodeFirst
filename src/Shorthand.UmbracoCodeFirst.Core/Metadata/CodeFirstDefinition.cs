namespace Shorthand.UmbracoCodeFirst.Metadata;

public enum CodeFirstDefinitionKind {
    DataType,
    DocumentType,
    MediaType,
    MemberType,
    Template,
    Language,
    Webhook,
}

public sealed record CodeFirstPropertyDefinition(
    string Alias,
    string Name,
    string DataTypeAlias,
    string? Description = null,
    string? GroupAlias = null,
    string? GroupName = null,
    int GroupSortOrder = 0,
    string? TabAlias = null,
    string? TabName = null,
    int TabSortOrder = 0,
    int SortOrder = 0,
    bool Mandatory = false,
    [property: StringSyntax(StringSyntaxAttribute.Regex)]
    [param: StringSyntax(StringSyntaxAttribute.Regex)]
    string? ValidationExpression = null,
    string? ValidationMessage = null,
    bool LabelOnTop = false,
    string? DataTypeKey = null,
    string? Variations = null,
    bool IsSensitive = false,
    bool MemberCanEdit = false,
    bool MemberCanView = false,
    string? MandatoryMessage = null) {
    public string? EffectiveGroupAlias => GroupAlias is null
        ? TabAlias
        : TabAlias is null ? GroupAlias : $"{TabAlias}/{GroupAlias}";
}

public sealed record CodeFirstGroupDefinition(
    string Alias,
    string Name,
    int SortOrder);

public sealed record CodeFirstTypeSettings(
    string? Description = null,
    string? Icon = null,
    bool IsElement = false,
    bool AllowAsRoot = false,
    bool AllowInLibrary = false,
    string? DefaultTemplateAlias = null,
    IReadOnlyList<string>? AllowedTemplateAliases = null,
    IReadOnlyList<string>? AllowedChildAliases = null,
    string? Variations = null,
    CodeFirstCollectionSettings? Collection = null,
    CodeFirstHistoryCleanupSettings? HistoryCleanup = null);

/// <summary>History cleanup settings of a code-first document type.</summary>
/// <param name="PreventCleanup">Whether old versions are never cleaned up; the day values are then ignored.</param>
/// <param name="KeepAllVersionsNewerThanDays">For how many days all versions are kept; null uses the global setting.</param>
/// <param name="KeepLatestVersionPerDayForDays">
/// For how many days the latest version of each day is kept; null uses the global setting.
/// </param>
public sealed record CodeFirstHistoryCleanupSettings(
    bool PreventCleanup = false,
    int? KeepAllVersionsNewerThanDays = null,
    int? KeepLatestVersionPerDayForDays = null);

/// <summary>Settings of a code-first language; the definition's alias is its ISO code.</summary>
/// <param name="IsDefault">Whether the language is the site's default language.</param>
/// <param name="IsMandatory">Whether content must be filled in for this language before it can be published.</param>
/// <param name="FallbackIsoCode">The ISO code of the language whose values are used when a value is missing.</param>
public sealed record CodeFirstLanguageSettings(
    bool IsDefault = false,
    bool IsMandatory = false,
    string? FallbackIsoCode = null);

/// <summary>
/// Settings of a code-first webhook. The URL and headers are not part of the declaration: they are read from
/// configuration when synchronization runs, because they usually differ per environment.
/// </summary>
/// <param name="Description">The description shown in the backoffice.</param>
/// <param name="Events">The aliases of the events that trigger the webhook.</param>
/// <param name="ContentTypeAliases">The aliases of the content or media types that trigger it; empty means all.</param>
/// <param name="Enabled">Whether the webhook is enabled once a URL is configured.</param>
public sealed record CodeFirstWebhookSettings(
    string? Description,
    IReadOnlyList<string> Events,
    IReadOnlyList<string> ContentTypeAliases,
    bool Enabled = true);

public sealed record CodeFirstDefinition(
    CodeFirstDefinitionKind Kind,
    string Alias,
    string Name,
    string? EditorAlias,
    IReadOnlyList<CodeFirstPropertyDefinition> Properties,
    CodeFirstTypeSettings? Settings = null,
    IReadOnlyList<CodeFirstGroupDefinition>? Groups = null,
    [property: StringSyntax(StringSyntaxAttribute.Json)]
    [param: StringSyntax(StringSyntaxAttribute.Json)]
    string? ConfigurationJson = null,
    string? EditorUiAlias = null,
    IReadOnlyList<string>? CompositionAliases = null,
    string? FolderPath = null,
    CodeFirstEditorConfiguration? EditorConfiguration = null,
    string? TemplateContentHash = null,
    string? TemplateViewPath = null,
    CodeFirstLanguageSettings? Language = null,
    CodeFirstWebhookSettings? Webhook = null,
    string? TemplateLayoutAlias = null,
    Guid? Key = null) {
    public string? EffectiveConfigurationJson =>
        EditorConfiguration?.Json ?? ConfigurationJson;

    public IReadOnlyList<CodeFirstGroupDefinition> EffectiveGroups {
        get {
            var groups = Properties
                .Where(property => property.GroupAlias is not null)
                .GroupBy(property => property.EffectiveGroupAlias!, StringComparer.Ordinal)
                .Select(group => new CodeFirstGroupDefinition(
                    group.Key,
                    group.First().GroupName ?? group.Key,
                    group.First().GroupSortOrder));

            if(Groups is not null) {
                var explicitAliases = Groups.Select(group => group.Alias).ToHashSet(StringComparer.Ordinal);
                return Groups.Concat(groups
                    .Where(group => group.Alias.Contains('/', StringComparison.Ordinal) && !explicitAliases.Contains(group.Alias))
                    .OrderBy(group => group.SortOrder)
                    .ThenBy(group => group.Alias, StringComparer.Ordinal))
                    .ToArray();
            }

            return groups
                .OrderBy(group => group.SortOrder)
                .ThenBy(group => group.Alias, StringComparer.Ordinal)
                .ToArray();
        }
    }

    public IReadOnlyList<CodeFirstGroupDefinition> EffectiveTabs =>
        Properties
            .Where(property => property.TabAlias is not null)
            .GroupBy(property => property.TabAlias!, StringComparer.Ordinal)
            .Select(tab => new CodeFirstGroupDefinition(
                tab.Key,
                tab.First().TabName ?? tab.Key,
                tab.First().TabSortOrder))
            .OrderBy(tab => tab.SortOrder)
            .ThenBy(tab => tab.Alias, StringComparer.Ordinal)
            .ToArray();
}
