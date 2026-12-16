using Microsoft.Extensions.Logging;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;

internal sealed partial class UmbracoCodeFirstDefinitionStore {
    // A declared key finds the item even after its alias changed. When Code First owns it, the alias is updated
    // before the regular synchronization runs, so the item is renamed instead of a new one being created next to it.
    private async Task<KeyClaim> ClaimByKeyAsync(CodeFirstDefinition definition) {
        if(definition.Key is not Guid key) {
            return KeyClaim.None;
        }

        return definition.Kind switch {
            CodeFirstDefinitionKind.DataType => await ClaimDataTypeAsync(definition, key),
            CodeFirstDefinitionKind.DocumentType => await ClaimContentTypeAsync(definition, key, _contentTypeService),
            CodeFirstDefinitionKind.MediaType => await ClaimContentTypeAsync(definition, key, _mediaTypeService),
            CodeFirstDefinitionKind.MemberType => await ClaimContentTypeAsync(definition, key, _memberTypeService),
            _ => KeyClaim.None
        };
    }

    private async Task<KeyClaim> ClaimContentTypeAsync<T>(CodeFirstDefinition definition, Guid key, IContentTypeBaseService<T> service)
            where T : class, IContentTypeComposition {
        var existing = await service.GetAsync(key);
        if(existing is null || string.Equals(existing.Alias, definition.Alias, StringComparison.Ordinal)) {
            return KeyClaim.None;
        }

        var ownership = _ownershipStore.FindByKey(key);
        if(ownership is null) {
            return KeyClaim.Skip($"The declared key {key} belongs to '{existing.Alias}', which is not owned by Code First.");
        }

        if(service.Get(definition.Alias) is not null) {
            return KeyClaim.Skip($"The declared key {key} belongs to '{existing.Alias}', but another type already uses the alias '{definition.Alias}'.");
        }

        var previousAlias = existing.Alias;
        existing.Alias = definition.Alias;
        var result = await service.UpdateAsync(existing, UmbracoConstants.Security.SuperUserKey);
        if(!result.Success) {
            throw new InvalidOperationException(
                $"Could not rename the {definition.Kind} '{previousAlias}' to '{definition.Alias}': {result.Result}.");
        }

        _ownershipStore.Set(definition.Alias, key, ownership.CompositionAliases);
        _ownershipStore.Remove(ownership.Alias);
        LogRenamed(definition, previousAlias, key);

        return KeyClaim.Rename;
    }

    private async Task<KeyClaim> ClaimDataTypeAsync(CodeFirstDefinition definition, Guid key) {
        var existing = await _dataTypeService.GetAsync(key);
        if(existing is null) {
            return KeyClaim.None;
        }

        if(!existing.ConfigurationData.TryGetValue(_ownershipKey, out var owner) || owner is not string previousAlias) {
            return KeyClaim.Skip($"The declared key {key} belongs to the Data Type '{existing.Name}', which is not owned by Code First.");
        }

        if(string.Equals(previousAlias, definition.Alias, StringComparison.Ordinal)) {
            return KeyClaim.None;
        }

        if(await FindOwnedDataTypeAsync(definition.Alias) is not null) {
            return KeyClaim.Skip(
                $"The declared key {key} belongs to the Data Type '{existing.Name}', but another code-first Data Type already uses the alias '{definition.Alias}'.");
        }

        existing.ConfigurationData = new Dictionary<string, object>(existing.ConfigurationData) {
            [_ownershipKey] = definition.Alias
        };
        var result = await _dataTypeService.UpdateAsync(existing, UmbracoConstants.Security.SuperUserKey);
        if(!result.Success) {
            throw new InvalidOperationException(
                $"Could not rename the data type '{previousAlias}' to '{definition.Alias}': {result.Status}.");
        }

        _ownedDataTypes.TryRemove(previousAlias, out _);
        _ownedDataTypes[definition.Alias] = result.Result;
        LogRenamed(definition, previousAlias, key);

        return KeyClaim.Rename;
    }

    // Umbraco cannot change the key of a saved item, so an item created before the key was declared keeps its own.
    private async Task<SynchronizationResult> ReportKeyMismatchAsync(CodeFirstDefinition definition, SynchronizationResult result) {
        if(definition.Key is not Guid key || result.Status is SynchronizationStatus.Skipped or SynchronizationStatus.Failed) {
            return result;
        }

        var existingKey = definition.Kind switch {
            CodeFirstDefinitionKind.DataType => (await FindOwnedDataTypeAsync(definition.Alias))?.Key,
            CodeFirstDefinitionKind.DocumentType => _contentTypeService.Get(definition.Alias)?.Key,
            CodeFirstDefinitionKind.MediaType => _mediaTypeService.Get(definition.Alias)?.Key,
            CodeFirstDefinitionKind.MemberType => _memberTypeService.Get(definition.Alias)?.Key,
            _ => null
        };
        if(existingKey is null || existingKey == key) {
            return result;
        }

        _logger.LogWarning(
            "Code-first {DefinitionKind} {DefinitionAlias} has key {ExistingKey}, not the declared {DeclaredKey}. The declared key is only applied when the item is created.",
            definition.Kind,
            definition.Alias,
            existingKey,
            key);
        var message = $"Has key {existingKey}, not the declared key {key}. The declared key is only applied when the item is created.";

        return result with { Message = result.Message is null ? message : $"{result.Message} {message}" };
    }

    private void LogRenamed(CodeFirstDefinition definition, string previousAlias, Guid key) =>
        _logger.LogInformation(
            "Renamed code-first {DefinitionKind} {PreviousAlias} to {DefinitionAlias} because its declared key {Key} matches.",
            definition.Kind,
            previousAlias,
            definition.Alias,
            key);

    private sealed record KeyClaim(bool Renamed, SynchronizationResult? Skipped) {
        public static KeyClaim None { get; } = new(false, null);

        public static KeyClaim Rename { get; } = new(true, null);

        public static KeyClaim Skip(string message) =>
            new(false, new SynchronizationResult(SynchronizationStatus.Skipped, message));
    }
}
