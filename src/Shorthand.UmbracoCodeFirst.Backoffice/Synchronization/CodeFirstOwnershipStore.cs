using System.Text.Json;
using System.Text.Json.Serialization;
using Shorthand.UmbracoCodeFirst.Backoffice.Contracts;
using Umbraco.Cms.Core.Services;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;

internal sealed class CodeFirstOwnershipStore : ICodeFirstOwnershipStore {
    private const string _keyPrefix = "shorthand.umbraco-codefirst:content-type:";
    private readonly IKeyValueService _keyValueService;

    public CodeFirstOwnershipStore(IKeyValueService keyValueService) {
        _keyValueService = keyValueService;
    }

    public CodeFirstDocumentTypeOwnership? Get(string alias, Guid documentTypeKey) {
        var value = _keyValueService.GetValue(GetKey(alias));
        if(string.IsNullOrWhiteSpace(value)) {
            return null;
        }

        var ownership = JsonSerializer.Deserialize<CodeFirstDocumentTypeOwnership>(value);
        return ownership?.DocumentTypeKey == documentTypeKey
            ? ownership
            : null;
    }

    public void Set(
            string alias,
            Guid documentTypeKey,
            IEnumerable<string> compositionAliases) {
        var ownership = new CodeFirstDocumentTypeOwnership(
            documentTypeKey,
            alias,
            compositionAliases.ToArray());
        _keyValueService.SetValue(GetKey(alias), JsonSerializer.Serialize(ownership));
    }

    public CodeFirstDocumentTypeOwnership? FindByKey(Guid documentTypeKey) {
        var values = _keyValueService.FindByKeyPrefix(_keyPrefix);
        if(values is null) {
            return null;
        }

        return values.Values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => JsonSerializer.Deserialize<CodeFirstDocumentTypeOwnership>(value!))
            .FirstOrDefault(ownership => ownership?.DocumentTypeKey == documentTypeKey);
    }

    // The key/value store has no delete, and Get treats an empty value as no ownership.
    public void Remove(string alias) =>
        _keyValueService.SetValue(GetKey(alias), string.Empty);

    private static string GetKey(string alias) => $"{_keyPrefix}{alias}";
}

public sealed record CodeFirstDocumentTypeOwnership(
    [property: JsonPropertyName("ContentTypeKey")]
    Guid DocumentTypeKey,
    string Alias,
    IReadOnlyList<string> CompositionAliases);
