using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Shorthand.UmbracoCodeFirst.Backoffice.Contracts;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;

internal sealed partial class UmbracoCodeFirstDefinitionStore : ICodeFirstDefinitionStore, ICodeFirstBlockDefinitionStore {
    private const string _ownershipKey = "shorthand.umbraco-codefirst";
    private const string _collectionOwnershipKey = "shorthand.umbraco-codefirst.collection";
    private readonly ConcurrentDictionary<string, IDataType> _ownedDataTypes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string> _nameConflictDataTypes = new(StringComparer.Ordinal);
    private readonly IDataTypeService _dataTypeService;
    private readonly IDataTypeContainerService _dataTypeContainerService;
    private readonly IContentTypeService _contentTypeService;
    private readonly IMediaTypeService _mediaTypeService;
    private readonly IMemberTypeService _memberTypeService;
    private readonly IContentTypeContainerService _contentTypeContainerService;
    private readonly IMediaTypeContainerService _mediaTypeContainerService;
    private readonly IMemberTypeContainerService _memberTypeContainerService;
    private readonly ITemplateService _templateService;
    private readonly PropertyEditorCollection _propertyEditors;
    private readonly IConfigurationEditorJsonSerializer _configurationSerializer;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly ICodeFirstOwnershipStore _ownershipStore;
    private readonly ICodeFirstTemplateDefinitionStore _templateDefinitionStore;
    private readonly ICodeFirstLanguageDefinitionStore _languageDefinitionStore;
    private readonly ICodeFirstWebhookDefinitionStore _webhookDefinitionStore;
    private readonly ILogger<UmbracoCodeFirstDefinitionStore> _logger;

    public UmbracoCodeFirstDefinitionStore(
            IDataTypeService dataTypeService,
            IDataTypeContainerService dataTypeContainerService,
            IContentTypeService contentTypeService,
            IMediaTypeService mediaTypeService,
            IMemberTypeService memberTypeService,
            IContentTypeContainerService contentTypeContainerService,
            IMediaTypeContainerService mediaTypeContainerService,
            IMemberTypeContainerService memberTypeContainerService,
            ITemplateService templateService,
            PropertyEditorCollection propertyEditors,
            IConfigurationEditorJsonSerializer configurationSerializer,
            IShortStringHelper shortStringHelper,
            ICodeFirstOwnershipStore ownershipStore,
            ICodeFirstTemplateDefinitionStore templateDefinitionStore,
            ICodeFirstLanguageDefinitionStore languageDefinitionStore,
            ICodeFirstWebhookDefinitionStore webhookDefinitionStore,
            ILogger<UmbracoCodeFirstDefinitionStore> logger) {
        _dataTypeService = dataTypeService;
        _dataTypeContainerService = dataTypeContainerService;
        _contentTypeService = contentTypeService;
        _mediaTypeService = mediaTypeService;
        _memberTypeService = memberTypeService;
        _contentTypeContainerService = contentTypeContainerService;
        _mediaTypeContainerService = mediaTypeContainerService;
        _memberTypeContainerService = memberTypeContainerService;
        _templateService = templateService;
        _propertyEditors = propertyEditors;
        _configurationSerializer = configurationSerializer;
        _shortStringHelper = shortStringHelper;
        _ownershipStore = ownershipStore;
        _templateDefinitionStore = templateDefinitionStore;
        _languageDefinitionStore = languageDefinitionStore;
        _webhookDefinitionStore = webhookDefinitionStore;
        _logger = logger;
    }

    public async Task<SynchronizationResult> PrepareBlockDataTypeAsync(
            CodeFirstDefinition definition,
            CancellationToken cancellationToken) {
        cancellationToken.ThrowIfCancellationRequested();
        var claim = await ClaimByKeyAsync(definition);
        if(claim.Skipped is not null) {
            return claim.Skipped;
        }

        if(await FindOwnedDataTypeAsync(definition.Alias) is not null) {
            return new(SynchronizationStatus.Unchanged);
        }

        _logger.LogDebug("Creating placeholder for block data type {DefinitionAlias}", definition.Alias);
        return await ApplyDataTypeAsync(definition with { EditorConfiguration = null, ConfigurationJson = null });
    }

    public async Task<SynchronizationResult> ApplyAsync(
            CodeFirstDefinition definition,
            CancellationToken cancellationToken) {
        cancellationToken.ThrowIfCancellationRequested();

        _logger.LogDebug(
            "Applying code-first {DefinitionKind} {DefinitionAlias} ({DefinitionName})",
            definition.Kind,
            definition.Alias,
            definition.Name);

        try {
            if(definition.Kind == CodeFirstDefinitionKind.Webhook) {
                var webhookResult = await _webhookDefinitionStore.ApplyAsync(definition, cancellationToken);
                _logger.LogDebug(
                    "Applied code-first {DefinitionKind} {DefinitionAlias}: {Status}",
                    definition.Kind,
                    definition.Alias,
                    webhookResult.Status);
                return webhookResult;
            }

            var claim = await ClaimByKeyAsync(definition);
            var result = claim.Skipped ?? definition.Kind switch {
                CodeFirstDefinitionKind.DataType => await ApplyDataTypeAsync(definition),
                CodeFirstDefinitionKind.DocumentType => ToResult(await ApplyDocumentTypeAsync(definition)),
                CodeFirstDefinitionKind.MediaType => ToResult(await ApplyMediaTypeAsync(definition)),
                CodeFirstDefinitionKind.MemberType => ToResult(await ApplyMemberTypeAsync(definition)),
                CodeFirstDefinitionKind.Template => ToResult(await _templateDefinitionStore.ApplyAsync(definition, cancellationToken)),
                CodeFirstDefinitionKind.Language => ToResult(await _languageDefinitionStore.ApplyAsync(definition, cancellationToken)),
                _ => throw new InvalidOperationException($"Unsupported definition kind '{definition.Kind}'."),
            };
            if(claim.Renamed && result.Status == SynchronizationStatus.Unchanged) {
                result = result with { Status = SynchronizationStatus.Updated };
            }

            result = await ReportKeyMismatchAsync(definition, result);

            if(result.Status == SynchronizationStatus.Skipped) {
                _logger.LogWarning(
                    "Skipped code-first {DefinitionKind} {DefinitionAlias}: {Reason}",
                    definition.Kind,
                    definition.Alias,
                    result.Message);
            } else {
                _logger.LogDebug(
                    "Applied code-first {DefinitionKind} {DefinitionAlias}: {Status}",
                    definition.Kind,
                    definition.Alias,
                    result.Status);
            }

            return result;
        } catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) {
            throw;
        } catch(Exception exception) {
            _logger.LogError(
                exception,
                "Failed to apply code-first {DefinitionKind} {DefinitionAlias}",
                definition.Kind,
                definition.Alias);
            throw;
        }
    }

    private static SynchronizationResult ToResult(SynchronizationStatus status) =>
        status == SynchronizationStatus.Skipped
            ? new(status, "An existing definition is not owned by code-first and was left unchanged.")
            : new(status);

    private Task<SynchronizationStatus> ApplyMediaTypeAsync(CodeFirstDefinition definition) =>
        ApplyNonDocumentTypeAsync(
            definition,
            _mediaTypeService,
            GetMediaTypeParentIdAsync,
            (parentId, alias) => new MediaType(_shortStringHelper, parentId) {
                Alias = alias,
            });

    private Task<SynchronizationStatus> ApplyMemberTypeAsync(CodeFirstDefinition definition) =>
        ApplyNonDocumentTypeAsync(
            definition,
            _memberTypeService,
            GetMemberTypeParentIdAsync,
            (parentId, alias) => new MemberType(_shortStringHelper, parentId) {
                Alias = alias,
            });

    private async Task<SynchronizationStatus> ApplyNonDocumentTypeAsync<T>(
            CodeFirstDefinition definition,
            IContentTypeBaseService<T> service,
            Func<string?, Task<int>> getParentId,
            Func<int, string, T> factory)
            where T : class, IContentTypeComposition {
        var existing = service.Get(definition.Alias);
        if(existing is null) {
            var parentId = await getParentId(definition.FolderPath);

            var created = factory(parentId, definition.Alias);
            created.Name = definition.Name;
            if(definition.Key is Guid key) {
                created.Key = key;
            }

            ApplyTypeSettings(created, definition.Settings);

            await ApplyCollectionAsync(created, definition);

            ApplyCompositions(created, definition, service.Get, ownedCompositionAliases: null, out _);

            ApplyAllowedChildren(created, definition.Settings, service.Get);

            await ApplyGroupsAndPropertiesAsync(created, definition);

            var result = await service.CreateAsync(created, UmbracoConstants.Security.SuperUserKey);
            if(!result.Success) {
                throw new InvalidOperationException(
                    $"Could not create the {definition.Kind} '{definition.Alias}': {result.Result}.");
            }

            var createdType = service.Get(definition.Alias)
                ?? throw new InvalidOperationException(
                    $"The created {definition.Kind} '{definition.Alias}' could not be loaded.");

            _ownershipStore.Set(definition.Alias, createdType.Key, definition.CompositionAliases ?? []);

            return SynchronizationStatus.Created;
        }

        var ownership = _ownershipStore.Get(definition.Alias, existing.Key);
        if(ownership is null) {
            return SynchronizationStatus.Skipped;
        }

        var changed = await ApplyCollectionAsync(existing, definition);
        changed |= existing.Name != definition.Name;
        existing.Name = definition.Name;

        var parentIdForExisting = await getParentId(definition.FolderPath);
        if(existing.ParentId != parentIdForExisting) {
            existing.ParentId = parentIdForExisting;
            changed = true;
        }

        changed |= ApplyTypeSettings(existing, definition.Settings);
        changed |= ApplyAllowedChildren(existing, definition.Settings, service.Get);
        changed |= ApplyCompositions(existing, definition, service.Get, ownership.CompositionAliases, out var ownedCompositions);
        changed |= await ApplyGroupsAndPropertiesAsync(existing, definition);

        if(!changed) {
            _ownershipStore.Set(definition.Alias, existing.Key, ownedCompositions);

            return SynchronizationStatus.Unchanged;
        }

        var update = await service.UpdateAsync(existing, UmbracoConstants.Security.SuperUserKey);
        if(!update.Success) {
            throw new InvalidOperationException(
                $"Could not update the {definition.Kind} '{definition.Alias}': {update.Result}.");
        }

        _ownershipStore.Set(definition.Alias, existing.Key, ownedCompositions);

        return SynchronizationStatus.Updated;
    }

    private async Task<SynchronizationResult> ApplyDataTypeAsync(CodeFirstDefinition definition) {
        var configurationJson = definition.EditorConfiguration is { } editorConfiguration
            && (editorConfiguration.BlockTypes is not null || editorConfiguration.BlockGroups is not null
                || editorConfiguration.TypedSettings is not null
                || CodeFirstElementPickerConfiguration.HasSettings(editorConfiguration))
                ? BlockEditorConfigurationResolver.Resolve(definition, _contentTypeService, _ownershipStore)
                : definition.EffectiveConfigurationJson;
        var existing = await FindOwnedDataTypeAsync(definition.Alias);
        if(existing is not null) {
            IDataEditor? replacementEditor = null;
            if(existing.EditorAlias != definition.EditorAlias
                && (definition.EditorAlias is null || !_propertyEditors.TryGet(definition.EditorAlias, out replacementEditor))) {
                throw new InvalidOperationException(
                    $"The data type '{definition.Alias}' references unknown editor '{definition.EditorAlias}'.");
            }

            _ownedDataTypes[definition.Alias] = existing;
            var oldName = existing.Name;
            var oldParentId = existing.ParentId;
            var oldEditorUiAlias = existing.EditorUiAlias;
            var oldEditor = existing.Editor;
            var oldConfiguration = new Dictionary<string, object>(existing.ConfigurationData);
            try {
                var nameMatches = await DataTypeNameMatchesAsync(existing, definition.Name);
                var changed = !nameMatches;
                if(!nameMatches) {
                    existing.Name = definition.Name;
                }

                var parentId = await GetDataTypeParentIdAsync(definition.FolderPath);
                if(existing.ParentId != parentId) {
                    existing.ParentId = parentId;
                    changed = true;
                }

                if(existing.EditorUiAlias != definition.EditorUiAlias) {
                    _logger.LogDebug(
                        "Changing UI editor alias for data type {DefinitionAlias} from {PreviousEditorUiAlias} to {EditorUiAlias}",
                        definition.Alias,
                        existing.EditorUiAlias,
                        definition.EditorUiAlias);
                    existing.EditorUiAlias = definition.EditorUiAlias;
                    changed = true;
                }

                if(replacementEditor is not null) {
                    _logger.LogDebug(
                        "Changing editor alias for data type {DefinitionAlias} from {PreviousEditorAlias} to {EditorAlias}",
                        definition.Alias,
                        existing.EditorAlias,
                        definition.EditorAlias);
                    existing.Editor = replacementEditor;
                    changed = true;
                }

                if(!string.IsNullOrWhiteSpace(configurationJson)) {
                    _logger.LogDebug("Applying configuration for data type {DefinitionAlias}", definition.Alias);
                }

                changed |= ApplyConfiguration(existing, configurationJson);
                return new(!changed
                    ? SynchronizationStatus.Unchanged
                    : await UpdateDataTypeAsync(existing, definition));
            } catch {
                existing.Name = oldName;
                existing.ParentId = oldParentId;
                existing.EditorUiAlias = oldEditorUiAlias;
                existing.Editor = oldEditor;
                existing.ConfigurationData = oldConfiguration;

                throw;
            }
        }

        if(await HasNameConflictAsync(definition)) {
            _nameConflictDataTypes[definition.Alias] = definition.Name;
            return new(
                SynchronizationStatus.Skipped,
                $"A Data Type named '{definition.Name}' that is not owned by Code First already exists. "
                + "Rename the declaration or delete the manual Data Type.");
        }

        if(definition.EditorAlias is null || !_propertyEditors.TryGet(definition.EditorAlias, out var editor)) {
            throw new InvalidOperationException(
                $"The data type '{definition.Alias}' references unknown editor '{definition.EditorAlias}'.");
        }

        var dataTypeParentId = await GetDataTypeParentIdAsync(definition.FolderPath);
        var dataType = new DataType(editor, _configurationSerializer, dataTypeParentId) {
            Name = definition.Name,
            EditorUiAlias = definition.EditorUiAlias,
            ConfigurationData = new Dictionary<string, object> {
                [_ownershipKey] = definition.Alias,
            },
        };
        if(definition.Key is Guid key) {
            dataType.Key = key;
        }

        if(!string.IsNullOrWhiteSpace(configurationJson)) {
            _logger.LogDebug("Applying configuration for data type {DefinitionAlias}", definition.Alias);
        }

        ApplyConfiguration(dataType, configurationJson);
        if(editor.Alias == UmbracoConstants.PropertyEditors.Aliases.DateTime) {
            // Preserve existing storage choices for other editors; date sorting requires date storage.
            dataType.DatabaseType = ValueTypes.ToStorageType(editor.GetValueEditor().ValueType);
        }

        var result = await _dataTypeService.CreateAsync(dataType, UmbracoConstants.Security.SuperUserKey);
        if(!result.Success) {
            throw new InvalidOperationException(
                $"Could not create the data type '{definition.Alias}': {result.Status}.");
        }

        _ownedDataTypes[definition.Alias] = result.Result;
        _nameConflictDataTypes.TryRemove(definition.Alias, out _);

        return new(SynchronizationStatus.Created);
    }

    // A Data Type is found by its ownership marker, so without this check a manual Data Type with the same name
    // would get a code-first twin that Umbraco names "X (1)". Umbraco's built-in Data Types are the exception:
    // their names are common, and a declaration reusing one is created next to it as before.
    private async Task<bool> HasNameConflictAsync(CodeFirstDefinition definition) {
        var sameName = (await _dataTypeService.GetAllAsync())
            .Where(dataType => !IsOwned(dataType)
                && string.Equals(dataType.Name, definition.Name, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if(sameName.Length == 0) {
            return false;
        }

        if(sameName.All(dataType => UmbracoBuiltInDataTypes.IsBuiltIn(dataType.Key))) {
            _logger.LogInformation(
                "Creating code-first data type {DefinitionAlias} next to Umbraco's built-in data type {DataTypeName}",
                definition.Alias,
                definition.Name);
            return false;
        }

        return true;
    }

    private async Task<SynchronizationStatus> UpdateDataTypeAsync(IDataType dataType, CodeFirstDefinition definition) {
        var result = await _dataTypeService.UpdateAsync(dataType, UmbracoConstants.Security.SuperUserKey);
        if(!result.Success) {
            throw new InvalidOperationException(
                $"Could not update the data type '{definition.Alias}': {result.Status}.");
        }

        _ownedDataTypes[definition.Alias] = result.Result;

        return SynchronizationStatus.Updated;
    }

    private async Task<bool> DataTypeNameMatchesAsync(IDataType dataType, string desiredName) {
        if(string.Equals(dataType.Name, desiredName, StringComparison.Ordinal)) {
            return true;
        }

        var prefix = desiredName + " (";
        if(dataType.Name is null || !dataType.Name.StartsWith(prefix, StringComparison.Ordinal)
            || !dataType.Name.EndsWith(")", StringComparison.Ordinal)
            || !int.TryParse(dataType.Name.AsSpan(prefix.Length, dataType.Name.Length - prefix.Length - 1), out var suffix)
            || suffix < 1 || dataType.Name != $"{desiredName} ({suffix})") {
            return false;
        }

        return (await _dataTypeService.GetAllAsync()).Any(other =>
            other.Key != dataType.Key && string.Equals(other.Name, desiredName, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<SynchronizationStatus> ApplyDocumentTypeAsync(CodeFirstDefinition definition) {
        var contentType = _contentTypeService.Get(definition.Alias);
        if(contentType is null) {
            var contentTypeParentId = await GetContentTypeParentIdAsync(definition.FolderPath);

            ContentType created = new(_shortStringHelper, contentTypeParentId) {
                Alias = definition.Alias,
                Name = definition.Name,
                Description = definition.Settings?.Description,
            };
            if(definition.Key is Guid key) {
                created.Key = key;
            }

            ApplyTypeSettings(created, definition.Settings);

            await ApplyCollectionAsync(created, definition);

            ApplyCompositions(created, definition, _contentTypeService.Get, ownedCompositionAliases: null, out _);

            ApplyAllowedChildren(created, definition.Settings, _contentTypeService.Get);

            await ApplyTemplatesAsync(created, definition.Settings);

            ApplyHistoryCleanup(created, definition.Settings);

            await ApplyGroupsAndPropertiesAsync(created, definition);

            return await CreateContentTypeAsync(created, definition);
        }

        var ownership = _ownershipStore.Get(definition.Alias, contentType.Key);
        var migrated = MigrateLegacyOwnership(contentType, definition.Alias, out var legacyCompositions);
        if(ownership is null && !migrated) {
            return SynchronizationStatus.Skipped;
        }

        var changed = await ApplyCollectionAsync(contentType, definition);
        changed |= contentType.Name != definition.Name;
        contentType.Name = definition.Name;

        var parentId = await GetContentTypeParentIdAsync(definition.FolderPath);
        if(contentType.ParentId != parentId) {
            contentType.ParentId = parentId;
            changed = true;
        }

        changed |= ApplyTypeSettings(contentType, definition.Settings);
        changed |= ApplyAllowedChildren(contentType, definition.Settings, _contentTypeService.Get);
        changed |= ApplyPropertyGroups(contentType, definition);
        changed |= ApplyCompositions(
            contentType,
            definition,
            _contentTypeService.Get,
            ownership?.CompositionAliases ?? legacyCompositions,
            out var ownedCompositions);
        changed |= await ApplyTemplatesAsync(contentType, definition.Settings);
        changed |= ApplyHistoryCleanup(contentType, definition.Settings);
        changed |= await ApplyGroupsAndPropertiesAsync(contentType, definition);

        if(!changed) {
            _ownershipStore.Set(definition.Alias, contentType.Key, ownedCompositions);

            return SynchronizationStatus.Unchanged;
        }

        var result = await UpdateContentTypeAsync(contentType);
        _ownershipStore.Set(definition.Alias, contentType.Key, ownedCompositions);

        return result;
    }

    private async Task<SynchronizationStatus> CreateContentTypeAsync(
            ContentType contentType,
            CodeFirstDefinition definition) {
        var result = await _contentTypeService.CreateAsync(contentType, UmbracoConstants.Security.SuperUserKey);
        if(!result.Success) {
            throw new InvalidOperationException(
                $"Could not create the document type '{definition.Alias}': {result.Result}.");
        }

        _ownershipStore.Set(
            definition.Alias,
            contentType.Key,
            definition.CompositionAliases ?? []);

        return SynchronizationStatus.Created;
    }

    private async Task<SynchronizationStatus> UpdateContentTypeAsync(IContentType contentType) {
        var result = await _contentTypeService.UpdateAsync(contentType, UmbracoConstants.Security.SuperUserKey);
        if(!result.Success) {
            throw new InvalidOperationException(
                $"Could not update the document type '{contentType.Alias}': {result.Result}.");
        }

        return SynchronizationStatus.Updated;
    }

    private static bool IsOwned(IDataType dataType) =>
        dataType.ConfigurationData.TryGetValue(_ownershipKey, out var value) && value is string;

    private async Task<bool> ApplyCollectionAsync(IContentTypeComposition contentType, CodeFirstDefinition definition) {
        if(definition.Kind is not CodeFirstDefinitionKind.DocumentType and not CodeFirstDefinitionKind.MediaType) {
            return false;
        }

        var collection = definition.Settings?.Collection;
        if(collection is null && contentType.ListView is null) {
            return false;
        }

        var alias = CodeFirstCollectionSettings.GetDataTypeAlias(definition.Kind, definition.Alias);
        var existing = await FindOwnedDataTypeAsync(alias);
        var isManaged = existing is not null
            && existing.ConfigurationData.TryGetValue(_collectionOwnershipKey, out var owner)
            && string.Equals(owner as string, alias, StringComparison.Ordinal);

        if(collection is null) {
            if(isManaged && contentType.ListView == existing!.Key) {
                contentType.ListView = null;
                return true;
            }

            return false;
        }

        if(collection.Error is not null) {
            throw new InvalidOperationException(
                $"The collection configuration for '{definition.Alias}' is invalid: {collection.Error}");
        }

        if(existing is not null && !isManaged) {
            throw new InvalidOperationException($"The collection data type identity '{alias}' is already in use.");
        }

        if(contentType.ListView is not null && contentType.ListView != existing?.Key) {
            throw new InvalidOperationException(
                $"The {definition.Kind} '{definition.Alias}' already has a manually managed collection; it was left unchanged.");
        }

        var configuration = JsonNode.Parse(collection.Json)?.AsObject()
            ?? throw new InvalidOperationException($"The collection configuration for '{definition.Alias}' is invalid.");
        configuration[_collectionOwnershipKey] = alias;
        var dataTypeDefinition = new CodeFirstDefinition(
            CodeFirstDefinitionKind.DataType,
            alias,
            $"Code First {definition.Kind} {definition.Alias} collection",
            "Umbraco.ListView",
            [],
            ConfigurationJson: configuration.ToJsonString(),
            EditorUiAlias: "Umb.PropertyEditorUi.Collection");
        var dataTypeResult = await ApplyDataTypeAsync(dataTypeDefinition);
        if(dataTypeResult.Status == SynchronizationStatus.Skipped) {
            throw new InvalidOperationException(
                $"The collection Data Type for '{definition.Alias}' was skipped: {dataTypeResult.Message}");
        }

        var status = dataTypeResult.Status;
        var dataType = await FindOwnedDataTypeAsync(alias)
            ?? throw new InvalidOperationException($"Could not find the collection data type for '{definition.Alias}'.");
        var changed = contentType.ListView != dataType.Key;
        contentType.ListView = dataType.Key;
        return changed || status is SynchronizationStatus.Created or SynchronizationStatus.Updated;
    }

    private async Task<IDataType?> FindOwnedDataTypeAsync(string alias) {
        if(_ownedDataTypes.TryGetValue(alias, out var cached)) {
            return cached;
        }

        var existing = (await _dataTypeService.GetAllAsync())
            .FirstOrDefault(dataType =>
                dataType.ConfigurationData.TryGetValue(_ownershipKey, out var value) &&
                string.Equals(value as string, alias, StringComparison.Ordinal));

        if(existing is not null) {
            _ownedDataTypes[alias] = existing;
        }

        return existing;
    }

    private async Task<int> GetDataTypeParentIdAsync(string? folderPath) {
        var parentId = -1;
        Guid? parentKey = null;

        foreach(var segment in GetFolderSegments(folderPath)) {
            var container = (await _dataTypeContainerService.GetAllAsync())
                .FirstOrDefault(candidate =>
                    candidate.ParentId == parentId
                    && string.Equals(candidate.Name, segment, StringComparison.Ordinal));
            if(container is null) {
                var result = await _dataTypeContainerService.CreateAsync(
                    null,
                    segment,
                    parentKey,
                    UmbracoConstants.Security.SuperUserKey);

                if(!result.Success || result.Result is null) {
                    throw new InvalidOperationException(
                        $"Could not create the Data Type folder '{segment}': {result.Status}.");
                }

                container = result.Result;
                _logger.LogDebug(
                    "Created data type folder {FolderName} under parent {ParentId}",
                    segment,
                    parentId);
            }

            parentId = container.Id;
            parentKey = container.Key;
        }

        return parentId;
    }

    private async Task<int> GetContentTypeParentIdAsync(string? folderPath) {
        return await GetContentTypeParentIdAsync(folderPath, _contentTypeContainerService);
    }

    private async Task<int> GetContentTypeParentIdAsync(
            string? folderPath,
            IContentTypeContainerService containerService) {
        var parentId = -1;
        Guid? parentKey = null;

        foreach(var segment in GetFolderSegments(folderPath)) {
            var container = (await containerService.GetAllAsync())
                .FirstOrDefault(candidate =>
                    candidate.ParentId == parentId
                    && string.Equals(candidate.Name, segment, StringComparison.Ordinal));

            if(container is null) {
                var result = await containerService.CreateAsync(
                    null,
                    segment,
                    parentKey,
                    UmbracoConstants.Security.SuperUserKey);

                if(!result.Success || result.Result is null) {
                    throw new InvalidOperationException(
                        $"Could not create the Document Type folder '{segment}': {result.Status}.");
                }

                container = result.Result;
                _logger.LogDebug(
                    "Created document type folder {FolderName} under parent {ParentId}",
                    segment,
                    parentId);
            }

            parentId = container.Id;
            parentKey = container.Key;
        }

        return parentId;
    }

    private async Task<int> GetMediaTypeParentIdAsync(string? folderPath) {
        var parentId = -1;
        Guid? parentKey = null;

        foreach(var segment in GetFolderSegments(folderPath)) {
            var container = (await _mediaTypeContainerService.GetAllAsync())
                .FirstOrDefault(candidate =>
                    candidate.ParentId == parentId
                    && string.Equals(candidate.Name, segment, StringComparison.Ordinal));

            if(container is null) {
                var result = await _mediaTypeContainerService.CreateAsync(
                    null,
                    segment,
                    parentKey,
                    UmbracoConstants.Security.SuperUserKey);

                if(!result.Success || result.Result is null) {
                    throw new InvalidOperationException(
                        $"Could not create the Media Type folder '{segment}': {result.Result}.");
                }

                container = result.Result;
                _logger.LogDebug(
                    "Created media type folder {FolderName} under parent {ParentId}",
                    segment,
                    parentId);
            }

            parentId = container.Id;
            parentKey = container.Key;
        }

        return parentId;
    }

    private async Task<int> GetMemberTypeParentIdAsync(string? folderPath) {
        var parentId = -1;
        Guid? parentKey = null;

        foreach(var segment in GetFolderSegments(folderPath)) {
            var container = (await _memberTypeContainerService.GetAllAsync())
                .FirstOrDefault(candidate =>
                    candidate.ParentId == parentId
                    && string.Equals(candidate.Name, segment, StringComparison.Ordinal));

            if(container is null) {
                var result = await _memberTypeContainerService.CreateAsync(
                    null,
                    segment,
                    parentKey,
                    UmbracoConstants.Security.SuperUserKey);

                if(!result.Success || result.Result is null) {
                    throw new InvalidOperationException(
                        $"Could not create the Member Type folder '{segment}': {result.Result}.");
                }

                container = result.Result;
                _logger.LogDebug(
                    "Created member type folder {FolderName} under parent {ParentId}",
                    segment,
                    parentId);
            }

            parentId = container.Id;
            parentKey = container.Key;
        }

        return parentId;
    }

    private static IEnumerable<string> GetFolderSegments(string? folderPath) {
        folderPath ??= string.Empty;

        return folderPath
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(segment => segment is not "." and not "..");
    }

    /// <summary>
    /// Adds declared compositions. Compositions that code-first owns but that are no longer declared are kept,
    /// because removing a composition deletes the stored values of its properties (Umbraco 19+). They stay in
    /// <paramref name="ownedAliases"/> so the explicit cleanup action can list and remove them.
    /// </summary>
    private bool ApplyCompositions(
            IContentTypeComposition contentType,
            CodeFirstDefinition definition,
            Func<string, IContentTypeComposition?> getComposition,
            IReadOnlyList<string>? ownedCompositionAliases,
            out IReadOnlyList<string> ownedAliases) {
        var changed = false;
        var desiredAliases = definition.CompositionAliases ?? [];
        var desired = desiredAliases.ToHashSet(StringComparer.Ordinal);
        var previouslyOwned = (ownedCompositionAliases ?? []).ToHashSet(StringComparer.Ordinal);

        var obsoleteAliases = contentType.CompositionAliases()
            .Where(alias => previouslyOwned.Contains(alias) && !desired.Contains(alias))
            .OrderBy(alias => alias, StringComparer.Ordinal)
            .ToArray();
        foreach(var obsoleteAlias in obsoleteAliases) {
            _logger.LogInformation(
                "Composition {CompositionAlias} is no longer declared on {DefinitionKind} {DefinitionAlias}; it is kept until it is removed with the code-first cleanup action",
                obsoleteAlias,
                definition.Kind,
                definition.Alias);
        }

        ownedAliases = [.. desiredAliases, .. obsoleteAliases];

        foreach(var compositionAlias in desiredAliases) {
            var composition = getComposition(compositionAlias);
            if(composition is null) {
                throw new InvalidOperationException(
                    $"The {definition.Kind} '{definition.Alias}' references unknown composition '{compositionAlias}'. " +
                    "A composition must be of the same kind as the type that uses it.");
            }

            if(!contentType.ContentTypeCompositionExists(compositionAlias)) {
                contentType.AddContentType(composition);
                _logger.LogDebug(
                    "Adding composition {CompositionAlias} to {DefinitionKind} {DefinitionAlias}",
                    compositionAlias,
                    definition.Kind,
                    definition.Alias);
                changed = true;
            }
        }

        return changed;
    }

    private bool MigrateLegacyOwnership(
            IContentType contentType,
            string alias,
            out IReadOnlyList<string> compositionAliases) {
        var lines = (contentType.Description ?? string.Empty)
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        var ownershipMarker = $"{_ownershipKey}:{alias}";
        if(!lines.Contains(ownershipMarker, StringComparer.Ordinal)) {
            compositionAliases = [];
            return false;
        }

        compositionAliases = lines
            .Where(line => line.StartsWith(
                $"{_ownershipKey}:composition:",
                StringComparison.Ordinal))
            .Select(line => line[$"{_ownershipKey}:composition:".Length..])
            .ToArray();

        var descriptionLines = lines
            .Where(line => !string.Equals(line, ownershipMarker, StringComparison.Ordinal)
                && !line.StartsWith($"{_ownershipKey}:composition:", StringComparison.Ordinal));

        contentType.Description = string.Join(Environment.NewLine, descriptionLines);
        _ownershipStore.Set(alias, contentType.Key, compositionAliases);
        _logger.LogDebug("Migrated legacy ownership for document type {DefinitionAlias}", alias);
        return true;
    }

    private static bool ApplyConfiguration(
            IDataType dataType,
            string? configurationJson) {
        if(string.IsNullOrWhiteSpace(configurationJson)) {
            return false;
        }

        var configuration = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(configurationJson);
        if(configuration is null) {
            throw new InvalidOperationException("The Data Type configuration JSON must be a JSON object.");
        }

        var changed = false;
        foreach(var item in configuration) {
            if(dataType.ConfigurationData.TryGetValue(item.Key, out var existing)
                && (JsonNode.DeepEquals(
                    JsonSerializer.SerializeToNode(existing),
                    JsonNode.Parse(item.Value.GetRawText()))
                    || (existing is null && item.Key is "blocks" or "blockGroups"
                        && item.Value.ValueKind == JsonValueKind.Array && item.Value.GetArrayLength() == 0))) {
                continue;
            }

            dataType.ConfigurationData[item.Key] = IsValidatedAsJsonText(dataType.EditorAlias, item.Key)
                ? item.Value.Clone()
                : ConvertJsonElement(item.Value);
            changed = true;
        }

        return changed;
    }

    // Umbraco validates these settings by parsing value.ToString() as JSON, as it receives them from
    // the Management API, so they are stored as a JsonElement instead of converted CLR values.
    private static bool IsValidatedAsJsonText(string editorAlias, string key) =>
        editorAlias == "Umbraco.ColorPicker" && key == "items";

    private static object ConvertJsonElement(JsonElement element) =>
        element.ValueKind switch {
            JsonValueKind.Object => element.EnumerateObject().ToDictionary(property => property.Name, property => ConvertJsonElement(property.Value)),
            JsonValueKind.Array when element.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String)
                => element.EnumerateArray().Select(item => item.GetString()!).ToArray(),
            JsonValueKind.Array => element.EnumerateArray()
                .Select(item => ConvertJsonElement(item))
                .ToArray(),
            JsonValueKind.String => element.GetString()!,
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when element.TryGetInt32(out var intValue) => intValue,
            JsonValueKind.Number when element.TryGetInt64(out var longValue) => longValue,
            JsonValueKind.Number when element.TryGetDecimal(out var decimalValue) => decimalValue,
            JsonValueKind.Number => element.GetDouble(),
            JsonValueKind.Null => null!,
            _ => throw new InvalidOperationException($"Unsupported JSON value kind '{element.ValueKind}' in Data Type configuration."),
        };

    private async Task<bool> ApplyGroupsAndPropertiesAsync(
            IContentTypeComposition contentType,
            CodeFirstDefinition definition) {
        var changed = ApplyPropertyGroups(contentType, definition);
        var sortOrders = new Dictionary<string, int>(StringComparer.Ordinal);
        var ownedAliases = definition.Properties.Select(property => property.Alias).ToHashSet(StringComparer.Ordinal);
        foreach(var group in definition.Properties.GroupBy(property => property.EffectiveGroupAlias, StringComparer.Ordinal)) {
            var groupProperties = group.Key is null
                ? contentType.PropertyTypes.Where(property => !contentType.PropertyGroups.Any(existingGroup =>
                    existingGroup.PropertyTypes?.Any(candidate => candidate.Alias == property.Alias) == true))
                : contentType.PropertyGroups.FirstOrDefault(existingGroup => existingGroup.Alias == group.Key)?.PropertyTypes
                    ?.AsEnumerable() ?? [];
            var reserved = groupProperties.Where(property => !ownedAliases.Contains(property.Alias))
                .Select(property => property.SortOrder).ToHashSet();
            int? previous = null;
            foreach(var property in group.OrderBy(property => property.SortOrder)) {
                var sortOrder = previous is null ? property.SortOrder : Math.Max(property.SortOrder, checked(previous.Value + 1));
                while(reserved.Contains(sortOrder)) {
                    sortOrder = checked(sortOrder + 1);
                }

                sortOrders[property.Alias] = sortOrder;
                previous = sortOrder;
            }
        }

        foreach(var property in definition.Properties) {
            var sortOrder = sortOrders[property.Alias];
            IDataType? dataType;
            if(property.DataTypeKey is not null) {
                if(!string.IsNullOrWhiteSpace(property.DataTypeAlias)
                    || !Guid.TryParse(property.DataTypeKey, out var key)
                    || key == Guid.Empty) {
                    throw new InvalidOperationException(
                        $"The {definition.Kind} '{definition.Alias}' property '{property.Alias}' must specify either a data type alias or a valid data type key.");
                }

                dataType = (await _dataTypeService.GetAllAsync()).FirstOrDefault(candidate => candidate.Key == key);
            } else {
                dataType = await FindOwnedDataTypeAsync(property.DataTypeAlias);
            }

            if(dataType is null) {
                if(property.DataTypeKey is null
                    && _nameConflictDataTypes.TryGetValue(property.DataTypeAlias, out var conflictingName)) {
                    throw new InvalidOperationException(
                        $"The {definition.Kind} '{definition.Alias}' property '{property.Alias}' references data type '{property.DataTypeAlias}', "
                        + $"which was skipped because a manual Data Type named '{conflictingName}' already exists.");
                }

                throw new InvalidOperationException(
                    $"The {definition.Kind} '{definition.Alias}' property '{property.Alias}' references unknown data type '{property.DataTypeKey ?? property.DataTypeAlias}'.");
            }

            var existingProperty = contentType.PropertyTypes.FirstOrDefault(candidate => candidate.Alias == property.Alias);

            var desiredGroupAlias = property.EffectiveGroupAlias;
            if(existingProperty is not null) {
                if(existingProperty.DataTypeKey != dataType.Key) {
                    if(existingProperty.ValueStorageType != dataType.DatabaseType) {
                        throw new InvalidOperationException(
                            $"The {definition.Kind} '{definition.Alias}' property '{property.Alias}' cannot change " +
                            $"to data type '{property.DataTypeAlias}' because its storage type would change from " +
                            $"'{existingProperty.ValueStorageType}' to '{dataType.DatabaseType}'. Migrate existing values and change the data type manually.");
                    }

                    existingProperty.DataTypeId = dataType.Id;
                    existingProperty.DataTypeKey = dataType.Key;
                    existingProperty.PropertyEditorAlias = dataType.EditorAlias;
                    existingProperty.ValueStorageType = dataType.DatabaseType;
                    _logger.LogDebug(
                        "Changing data type of property {PropertyAlias} on {DefinitionKind} {DefinitionAlias} to {DataTypeAlias}",
                        property.Alias,
                        definition.Kind,
                        definition.Alias,
                        property.DataTypeAlias);
                    changed = true;
                }

                if(ApplyPropertySettings(existingProperty, property, sortOrder)) {
                    _logger.LogDebug(
                        "Updating property {PropertyAlias} on {DefinitionKind} {DefinitionAlias}",
                        property.Alias,
                        definition.Kind,
                        definition.Alias);
                    changed = true;
                }

                var currentGroupAlias = contentType
                    .PropertyGroups
                    .FirstOrDefault(group => group.PropertyTypes?.Any(candidate => candidate.Alias == property.Alias) == true)
                    ?.Alias;

                if(!string.Equals(currentGroupAlias, desiredGroupAlias, StringComparison.Ordinal)) {
                    if(!contentType.MovePropertyType(existingProperty.Alias, desiredGroupAlias)) {
                        throw new InvalidOperationException(
                            $"The document type '{definition.Alias}' could not move property '{property.Alias}' " +
                            $"to group '{desiredGroupAlias ?? "<none>"}'.");
                    }

                    _logger.LogDebug(
                        "Moving property {PropertyAlias} on {DefinitionKind} {DefinitionAlias} from group {PreviousGroupAlias} to {GroupAlias}",
                        property.Alias,
                        definition.Kind,
                        definition.Alias,
                        currentGroupAlias,
                        desiredGroupAlias);
                    changed = true;
                }

                if(ApplyMemberPropertySettings(contentType, property)) {
                    _logger.LogDebug(
                        "Updating member settings of property {PropertyAlias} on {DefinitionKind} {DefinitionAlias}",
                        property.Alias,
                        definition.Kind,
                        definition.Alias);
                    changed = true;
                }

                continue;
            }

            PropertyType propertyType = new(_shortStringHelper, dataType) {
                Alias = property.Alias,
                Name = property.Name,
            };

            ApplyPropertySettings(propertyType, property, sortOrder);

            if(string.IsNullOrWhiteSpace(desiredGroupAlias)) {
                contentType.AddPropertyType(propertyType);
            } else {
                contentType.AddPropertyType(
                    propertyType,
                    desiredGroupAlias,
                    property.GroupAlias is not null
                        ? property.GroupName ?? property.GroupAlias
                        : property.TabName ?? desiredGroupAlias);
            }

            var addedProperty = contentType.PropertyTypes.FirstOrDefault(candidate => candidate.Alias == property.Alias);
            if(addedProperty is not null) {
                ApplyPropertySettings(addedProperty, property, sortOrder);
            }

            ApplyMemberPropertySettings(contentType, property);

            _logger.LogDebug(
                "Adding property {PropertyAlias} using data type {DataTypeAlias} to {DefinitionKind} {DefinitionAlias} in group {GroupAlias}",
                property.Alias,
                property.DataTypeAlias,
                definition.Kind,
                definition.Alias,
                desiredGroupAlias);
            changed = true;
        }

        return changed;
    }

    private static bool ApplyPropertyGroups(
            IContentTypeComposition contentType,
            CodeFirstDefinition definition) {
        ValidatePropertyGroups(definition);
        var changed = false;
        var ownedPropertyAliases = definition.Properties.Select(property => property.Alias)
            .ToHashSet(StringComparer.Ordinal);

        foreach(var tab in definition.EffectiveTabs) {
            changed |= ApplyPropertyGroup(contentType, definition.Alias, tab, PropertyGroupType.Tab, ownedPropertyAliases);
        }

        foreach(var group in definition.EffectiveGroups) {
            changed |= ApplyPropertyGroup(contentType, definition.Alias, group, PropertyGroupType.Group, ownedPropertyAliases);
        }

        return changed;
    }

    private static void ValidatePropertyGroups(CodeFirstDefinition definition) {
        foreach(var group in definition.Properties
                    .Where(property => property.GroupAlias is not null)
                    .GroupBy(property => property.EffectiveGroupAlias!, StringComparer.Ordinal)) {
            if(group.Select(property => (property.GroupName ?? property.GroupAlias, property.GroupSortOrder))
                .Distinct().Skip(1).Any()) {
                throw new InvalidOperationException(
                    $"The {definition.Kind} '{definition.Alias}' has conflicting declarations for group '{group.Key}'.");
            }
        }

        foreach(var tab in definition.Properties
                    .Where(property => property.TabAlias is not null)
                    .GroupBy(property => property.TabAlias!, StringComparer.Ordinal)) {
            if(tab.Select(property => (property.TabName ?? property.TabAlias, property.TabSortOrder))
                .Distinct().Skip(1).Any()
                || definition.EffectiveGroups.Any(group => group.Alias == tab.Key)) {
                throw new InvalidOperationException(
                    $"The {definition.Kind} '{definition.Alias}' has conflicting declarations for tab '{tab.Key}'.");
            }
        }
    }

    private static bool ApplyPropertyGroup(
            IContentTypeComposition contentType,
            string definitionAlias,
            CodeFirstGroupDefinition definition,
            PropertyGroupType type,
            IReadOnlySet<string> ownedPropertyAliases) {
        var changed = false;

        var existingGroup = contentType.PropertyGroups.FirstOrDefault(candidate => candidate.Alias == definition.Alias);
        if(existingGroup is null) {
            var legacyAlias = ToLegacyAlias(definition.Name);
            existingGroup = contentType.PropertyGroups
                .FirstOrDefault(candidate =>
                    candidate.Type == type
                    && candidate.GetParentAlias() == GetParentAlias(definition.Alias)
                    && (string.Equals(candidate.GetLocalAlias(), legacyAlias, StringComparison.Ordinal)
                        || (string.Equals(candidate.Name, definition.Name, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(
                                candidate.GetLocalAlias(),
                                definition.Name,
                                StringComparison.OrdinalIgnoreCase))));

            if(existingGroup is not null && existingGroup.Alias != definition.Alias) {
                existingGroup.Alias = definition.Alias;
                changed = true;
            }
        }

        if(existingGroup is null) {
            if(!contentType.AddPropertyGroup(definition.Alias, definition.Name)) {
                throw new InvalidOperationException(
                    $"The document type '{definitionAlias}' could not add property group '{definition.Alias}'.");
            }

            existingGroup = contentType
                .PropertyGroups
                .First(candidate => candidate.Alias == definition.Alias);

            changed = true;
        }

        if(existingGroup.Type != type
            && (existingGroup.PropertyTypes?.Any(property => !ownedPropertyAliases.Contains(property.Alias)) == true
                || contentType.PropertyGroups.Any(candidate => candidate.GetParentAlias() == existingGroup.Alias))) {
            throw new InvalidOperationException(
                $"The document type '{definitionAlias}' cannot change the type of group '{definition.Alias}' because it contains manual properties or nested groups.");
        }

        if(existingGroup.Name != definition.Name) {
            existingGroup.Name = definition.Name;
            changed = true;
        }

        if(existingGroup.SortOrder != definition.SortOrder) {
            existingGroup.SortOrder = definition.SortOrder;
            changed = true;
        }

        if(existingGroup.Type != type) {
            existingGroup.Type = type;
            changed = true;
        }

        return changed;
    }

    private static string? GetParentAlias(string alias) {
        var index = alias.LastIndexOf("/", StringComparison.Ordinal);
        return index < 0 ? null : alias[..index];
    }

    private static string ToLegacyAlias(string value) {
        if(value.Length == 0) {
            return value;
        }

        return char.ToLowerInvariant(value[0]) + value[1..];
    }

    private static bool ApplyTypeSettings(
            IContentTypeComposition contentType,
            CodeFirstTypeSettings? settings) {
        if(settings is null) {
            return false;
        }

        var changed = false;

        var description = settings.Description;
        if(contentType.Description != description) {
            contentType.Description = description;
            changed = true;
        }

        if(contentType.Icon != settings.Icon) {
            contentType.Icon = settings.Icon;
            changed = true;
        }

        if(contentType.IsElement != settings.IsElement) {
            contentType.IsElement = settings.IsElement;
            changed = true;
        }

        if(contentType.AllowedAsRoot != settings.AllowAsRoot) {
            contentType.AllowedAsRoot = settings.AllowAsRoot;
            changed = true;
        }

        if(contentType.AllowedInLibrary != settings.AllowInLibrary) {
            contentType.AllowedInLibrary = settings.AllowInLibrary;
            changed = true;
        }

        if(settings.Variations is not null) {
            var variations = ParseVariations(settings.Variations, "content type");
            if(contentType.Variations != variations) {
                contentType.Variations = variations;
                changed = true;
            }
        }

        return changed;
    }

    private static bool ApplyAllowedChildren<T>(
            IContentTypeComposition contentType,
            CodeFirstTypeSettings? settings,
            Func<string, T?> resolve) where T : class, IContentTypeComposition {
        var aliases = settings?.AllowedChildAliases ?? [];

        var desired = aliases
            .Select((alias, index) => {
                var child = resolve(alias) ?? throw new InvalidOperationException($"The content type '{contentType.Alias}' references unknown allowed child '{alias}'.");
                return new ContentTypeSort(child.Key, index, child.Alias);
            })
            .ToArray();

        var existing = contentType.AllowedContentTypes ?? [];
        if(existing.Select(item => item.Alias).SequenceEqual(desired.Select(item => item.Alias))) {
            return false;
        }

        contentType.AllowedContentTypes = desired;

        return true;
    }

    /// <summary>
    /// Applies declared history cleanup settings. Without a declaration Umbraco's value is left alone, so it can be
    /// managed in the backoffice; with one, code first owns all three values.
    /// </summary>
    private static bool ApplyHistoryCleanup(IContentType contentType, CodeFirstTypeSettings? settings) {
        if(settings?.HistoryCleanup is not { } desired) {
            return false;
        }

        var current = contentType.HistoryCleanup;
        if(current is not null
            && current.PreventCleanup == desired.PreventCleanup
            && current.KeepAllVersionsNewerThanDays == desired.KeepAllVersionsNewerThanDays
            && current.KeepLatestVersionPerDayForDays == desired.KeepLatestVersionPerDayForDays) {
            return false;
        }

        contentType.HistoryCleanup = new Umbraco.Cms.Core.Models.ContentEditing.HistoryCleanup {
            PreventCleanup = desired.PreventCleanup,
            KeepAllVersionsNewerThanDays = desired.KeepAllVersionsNewerThanDays,
            KeepLatestVersionPerDayForDays = desired.KeepLatestVersionPerDayForDays,
        };

        return true;
    }

    private async Task<bool> ApplyTemplatesAsync(
            IContentType contentType,
            CodeFirstTypeSettings? settings) {
        if(settings is null) {
            return false;
        }

        var allowedAliases = settings.AllowedTemplateAliases ?? [];
        var templates = new List<ITemplate>(allowedAliases.Count);
        foreach(var alias in allowedAliases) {
            var template = await _templateService.GetAsync(alias)
                ?? throw new InvalidOperationException($"The document type '{contentType.Alias}' references unknown template '{alias}'.");
            templates.Add(template);
        }

        var changed = !(contentType.AllowedTemplates ?? [])
            .Select(template => template.Alias)
            .SequenceEqual(templates.Select(template => template.Alias));

        if(changed) {
            contentType.AllowedTemplates = templates;
        }

        if(settings.DefaultTemplateAlias is null) {
            return changed;
        }

        var defaultTemplate = await _templateService.GetAsync(settings.DefaultTemplateAlias)
            ?? throw new InvalidOperationException($"The document type '{contentType.Alias}' references unknown default template '{settings.DefaultTemplateAlias}'.");

        if(!templates.Any(template => string.Equals(template.Alias, defaultTemplate.Alias, StringComparison.Ordinal))) {
            throw new InvalidOperationException(
                $"The default template '{defaultTemplate.Alias}' must be included in the allowed templates for document type '{contentType.Alias}'.");
        }

        if(!string.Equals(
                contentType.DefaultTemplate?.Alias,
                defaultTemplate.Alias,
                StringComparison.Ordinal)) {
            contentType.SetDefaultTemplate(defaultTemplate);
            changed = true;
        }

        return changed;
    }

    private static bool ApplyPropertySettings(
            IPropertyType propertyType,
            CodeFirstPropertyDefinition definition,
            int sortOrder) {
        var changed = false;

        if(propertyType.Name != definition.Name) {
            propertyType.Name = definition.Name;
            changed = true;
        }

        if(propertyType.Description != definition.Description) {
            propertyType.Description = definition.Description;
            changed = true;
        }

        if(propertyType.SortOrder != sortOrder) {
            propertyType.SortOrder = sortOrder;
            changed = true;
        }

        if(propertyType.Mandatory != definition.Mandatory) {
            propertyType.Mandatory = definition.Mandatory;
            changed = true;
        }

        if(propertyType.MandatoryMessage != definition.MandatoryMessage) {
            propertyType.MandatoryMessage = definition.MandatoryMessage;
            changed = true;
        }

        if(propertyType.ValidationRegExp != definition.ValidationExpression) {
            propertyType.ValidationRegExp = definition.ValidationExpression;
            changed = true;
        }

        if(propertyType.ValidationRegExpMessage != definition.ValidationMessage) {
            propertyType.ValidationRegExpMessage = definition.ValidationMessage;
            changed = true;
        }

        if(propertyType.LabelOnTop != definition.LabelOnTop) {
            propertyType.LabelOnTop = definition.LabelOnTop;
            changed = true;
        }

        if(definition.Variations is not null) {
            var variations = ParseVariations(definition.Variations, $"property '{definition.Alias}'");
            if(propertyType.Variations != variations) {
                propertyType.Variations = variations;
                changed = true;
            }
        }

        return changed;
    }

    // Member types keep the sensitive and member access flags on the type itself, keyed by property alias.
    private static bool ApplyMemberPropertySettings(
            IContentTypeComposition contentType,
            CodeFirstPropertyDefinition definition) {
        if(contentType is not IMemberType memberType) {
            return false;
        }

        var changed = false;

        if(memberType.IsSensitiveProperty(definition.Alias) != definition.IsSensitive) {
            memberType.SetIsSensitiveProperty(definition.Alias, definition.IsSensitive);
            changed = true;
        }

        if(memberType.MemberCanEditProperty(definition.Alias) != definition.MemberCanEdit) {
            memberType.SetMemberCanEditProperty(definition.Alias, definition.MemberCanEdit);
            changed = true;
        }

        if(memberType.MemberCanViewProperty(definition.Alias) != definition.MemberCanView) {
            memberType.SetMemberCanViewProperty(definition.Alias, definition.MemberCanView);
            changed = true;
        }

        return changed;
    }

    // Accepts Umbraco's ContentVariation names, plus "Invariant" for ContentVariation.Nothing, alone or as a
    // comma-separated combination such as "Culture, Segment". Must match the generator's UCF126 check.
    internal static ContentVariation ParseVariations(string value, string target) {
        var variations = ContentVariation.Nothing;
        foreach(var part in value.Split(',')) {
            variations |= part.Trim().ToUpperInvariant() switch {
                "INVARIANT" or "NOTHING" => ContentVariation.Nothing,
                "CULTURE" => ContentVariation.Culture,
                "SEGMENT" => ContentVariation.Segment,
                "CULTUREANDSEGMENT" => ContentVariation.CultureAndSegment,
                _ => throw new InvalidOperationException($"The {target} variations value '{value}' is invalid."),
            };
        }

        return variations;
    }
}
