using Shorthand.UmbracoCodeFirst.Backoffice.Contracts;
using Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;
using Shorthand.UmbracoCodeFirst.Metadata;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Cleanup;

internal sealed class CodeFirstCleanupService(
        ICodeFirstDefinitionRegistry registry,
        IDataTypeService dataTypeService,
        IContentTypeService contentTypeService,
        IMediaTypeService mediaTypeService,
        IMemberTypeService memberTypeService,
        ICodeFirstOwnershipStore ownershipStore,
        IWebhookService webhookService,
        IKeyValueService keyValueService) : ICodeFirstCleanupService {
    private const string _ownershipKey = "shorthand.umbraco-codefirst";

    public async Task<CodeFirstCleanupResponse> PreviewAsync() {
        var dataTypes = (await dataTypeService.GetAllAsync()).ToArray();

        var documentTypes = contentTypeService.GetAll()
            .Concat(registry.Definitions
                .Where(definition => definition.Kind == CodeFirstDefinitionKind.DocumentType)
                .Select(definition => contentTypeService.Get(definition.Alias))
                .OfType<IContentType>())
            .GroupBy(contentType => contentType.Alias, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();

        var mediaTypes = mediaTypeService.GetAll().ToArray();

        var memberTypes = memberTypeService.GetAll().ToArray();

        var dataTypeAliases = registry.Definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.DataType)
            .Select(definition => definition.Alias)
            .Concat(registry.Definitions
                .Where(definition => definition.Settings?.Collection is not null)
                .Select(definition => CodeFirstCollectionSettings.GetDataTypeAlias(definition.Kind, definition.Alias)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var documentTypeAliases = registry.Definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.DocumentType)
            .Select(definition => definition.Alias)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var mediaTypeAliases = registry.Definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.MediaType)
            .Select(definition => definition.Alias)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var memberTypeAliases = registry.Definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.MemberType)
            .Select(definition => definition.Alias)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var items = new List<CodeFirstCleanupItem>();
        foreach(var dataType in dataTypes) {
            if(TryGetOwnedAlias(dataType.ConfigurationData, out var alias)
                && alias is not null
                && !dataTypeAliases.Contains(alias)) {
                items.Add(new("DataType", alias, dataType.Name ?? alias));
            }
        }

        foreach(var documentType in documentTypes) {
            if(!TryGetOwnedAlias(documentType.Description, out var alias)
                || alias is null) {
                alias = documentType.Alias;
                if(ownershipStore.Get(alias, documentType.Key) is null) {
                    continue;
                }
            }

            if(!documentTypeAliases.Contains(alias)) {
                items.Add(new("DocumentType", alias, documentType.Name ?? alias));
                continue;
            }

            var definition = registry.Definitions.Single(
                candidate => candidate.Kind == CodeFirstDefinitionKind.DocumentType
                    && string.Equals(candidate.Alias, alias, StringComparison.OrdinalIgnoreCase));

            AddObsoleteMembers(items, documentType, definition);
            AddObsoleteCompositions(items, documentType, definition);
        }

        foreach(var mediaType in mediaTypes) {
            AddTypeCleanupItems(items, mediaType, CodeFirstDefinitionKind.MediaType, mediaTypeAliases);
        }

        foreach(var memberType in memberTypes) {
            AddTypeCleanupItems(items, memberType, CodeFirstDefinitionKind.MemberType, memberTypeAliases);
        }

        await AddWebhookCleanupItemsAsync(items);

        return new(items);
    }

    // Owned webhooks are recorded in the key/value store by alias; one whose alias is no longer declared is
    // obsolete. A record whose webhook was already deleted in the backoffice has nothing left to clean up.
    private async Task AddWebhookCleanupItemsAsync(List<CodeFirstCleanupItem> items) {
        var webhookAliases = registry.Definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.Webhook)
            .Select(definition => definition.Alias)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach(var (key, value) in keyValueService.FindByKeyPrefix(CodeFirstWebhookDefinitionStore.OwnershipKeyPrefix)
                    ?? new Dictionary<string, string?>()) {
            var alias = key[CodeFirstWebhookDefinitionStore.OwnershipKeyPrefix.Length..];
            if(webhookAliases.Contains(alias) || !Guid.TryParse(value, out var webhookKey)) {
                continue;
            }

            if(await webhookService.GetAsync(webhookKey) is { } webhook) {
                items.Add(new("Webhook", alias, string.IsNullOrEmpty(webhook.Name) ? alias : webhook.Name));
            }
        }
    }

    private async Task<string?> RemoveWebhookAsync(CodeFirstCleanupItem item) {
        var ownershipKey = CodeFirstWebhookDefinitionStore.OwnershipKey(item.Alias);
        if(!Guid.TryParse(keyValueService.GetValue(ownershipKey), out var webhookKey)
            || await webhookService.GetAsync(webhookKey) is null) {
            return "The webhook no longer exists.";
        }

        var result = await webhookService.DeleteAsync(webhookKey);
        if(!result.Success) {
            throw new InvalidOperationException($"Could not delete the webhook '{item.Alias}': {result.Status}.");
        }

        return null;
    }

    public Task<CodeFirstCleanupResult> ApplyAsync() => ApplyCoreAsync(null);

    public Task<CodeFirstCleanupResult> ApplyAsync(IEnumerable<string> selectedKeys) {
        ArgumentNullException.ThrowIfNull(selectedKeys);
        return ApplyCoreAsync(selectedKeys.ToHashSet(StringComparer.Ordinal));
    }

    // The selection is only ever matched against a fresh preview, so the client cannot make the cleanup remove
    // anything that the current code still declares.
    private async Task<CodeFirstCleanupResult> ApplyCoreAsync(HashSet<string>? selectedKeys) {
        var preview = await PreviewAsync();
        var removed = new List<CodeFirstCleanupItem>();
        var failed = new List<CodeFirstCleanupFailure>();
        var skipped = new List<CodeFirstCleanupSkippedItem>();

        var items = preview.Items;
        if(selectedKeys is not null) {
            var previewKeys = preview.Items.Select(item => item.Key).ToHashSet(StringComparer.Ordinal);
            skipped.AddRange(selectedKeys
                .Where(key => !previewKeys.Contains(key))
                .Order(StringComparer.Ordinal)
                .Select(key => new CodeFirstCleanupSkippedItem(
                    key,
                    null,
                    "The item is no longer obsolete or no longer exists.")));
            items = [.. preview.Items.Where(item => selectedKeys.Contains(item.Key))];
        }

        // Compositions and members go first so obsolete types are no longer referenced when deleted, and
        // properties go before groups and tabs so a group holding only obsolete properties is empty by then.
        foreach(var item in items
                .OrderBy(item => item.Kind switch {
                    "Composition" or "Property" => 0,
                    "Group" or "Tab" => 1,
                    _ => 2,
                })
                .ThenBy(item => item.ParentAlias, StringComparer.Ordinal)
                .ThenBy(item => item.Alias, StringComparer.Ordinal)) {
            try {
                var skipReason = await RemoveAsync(item);
                if(skipReason is null) {
                    removed.Add(item);
                } else {
                    skipped.Add(new(item.Key, item, skipReason));
                }
            } catch(Exception exception) {
                failed.Add(new(item, exception.Message));
            }
        }

        return new(removed.Count, removed, failed, skipped);
    }

    /// <summary>
    /// Removes an item from the cleanup preview.
    /// </summary>
    /// <returns><see langword="null"/> when the item was removed, otherwise why it was left in place.</returns>
    private async Task<string?> RemoveAsync(CodeFirstCleanupItem item) {
        if(item.Kind == "Webhook") {
            return await RemoveWebhookAsync(item);
        }

        if(item.Kind == "DataType") {
            var dataTypes = await dataTypeService.GetAllAsync();
            var dataType = dataTypes
                .FirstOrDefault(candidate =>
                    TryGetOwnedAlias(candidate.ConfigurationData, out var alias)
                    && string.Equals(alias, item.Alias, StringComparison.Ordinal));

            if(dataType is null) {
                return "The Data Type no longer exists.";
            }

            var result = await dataTypeService.DeleteAsync(
                dataType.Key,
                UmbracoConstants.Security.SuperUserKey);
            if(!result.Success) {
                throw new InvalidOperationException(
                    $"Could not delete the data type '{item.Alias}': {result.Status}.");
            }

            return null;
        }

        if(item.Kind == "DocumentType") {
            var contentType = contentTypeService.Get(item.Alias);
            if(contentType is null || !IsOwned(contentType, item.Alias)) {
                return "The Document Type no longer exists or is not owned by code first.";
            }

            var result = await contentTypeService.DeleteAsync(
                contentType.Key,
                UmbracoConstants.Security.SuperUserKey);
            if(result != ContentTypeOperationStatus.Success) {
                throw new InvalidOperationException(
                    $"Could not delete the content type '{item.Alias}': {result}.");
            }

            return null;
        }

        if(item.Kind == "MediaType") {
            var mediaType = mediaTypeService.Get(item.Alias);
            if(mediaType is null || !IsOwned(mediaType, item.Alias)) {
                return "The Media Type no longer exists or is not owned by code first.";
            }

            var result = await mediaTypeService.DeleteAsync(
                mediaType.Key,
                UmbracoConstants.Security.SuperUserKey);
            if(result != ContentTypeOperationStatus.Success) {
                throw new InvalidOperationException(
                    $"Could not delete the media type '{item.Alias}': {result}.");
            }

            return null;
        }

        if(item.Kind == "MemberType") {
            var memberType = memberTypeService.Get(item.Alias);
            if(memberType is null || !IsOwned(memberType, item.Alias)) {
                return "The Member Type no longer exists or is not owned by code first.";
            }

            var result = await memberTypeService.DeleteAsync(
                memberType.Key,
                UmbracoConstants.Security.SuperUserKey);
            if(result != ContentTypeOperationStatus.Success) {
                throw new InvalidOperationException(
                    $"Could not delete the member type '{item.Alias}': {result}.");
            }

            return null;
        }

        if(item.ParentAlias is null) {
            return "The item has no parent type.";
        }

        if(item.Kind == "Composition") {
            return await RemoveCompositionAsync(item.ParentAlias, item.ParentKind, item.Alias);
        }

        IContentTypeComposition? parent = item.ParentKind switch {
            nameof(CodeFirstDefinitionKind.MediaType) => mediaTypeService.Get(item.ParentAlias),
            nameof(CodeFirstDefinitionKind.MemberType) => memberTypeService.Get(item.ParentAlias),
            _ => contentTypeService.Get(item.ParentAlias),
        };

        var owned = parent is IContentType typedContentType
            ? IsOwned(typedContentType, item.ParentAlias)
            : parent is not null && IsOwned(parent, item.ParentAlias);

        if(parent is null || !owned) {
            return "The parent type no longer exists or is not owned by code first.";
        }

        if(item.Kind == "Property") {
            if(!parent.PropertyTypes.Any(property => property.Alias == item.Alias)
                || GetInheritedPropertyAliases(parent).Contains(item.Alias)) {
                return "The property no longer exists on the type or comes from a composition.";
            }

            parent.RemovePropertyType(item.Alias);
        } else {
            var group = parent.PropertyGroups
                .FirstOrDefault(candidate => candidate.Alias == item.Alias);
            if(group is null || GetInheritedGroupAliases(parent).Contains(item.Alias)) {
                return "The group or tab no longer exists on the type or comes from a composition.";
            }

            if(parent.PropertyGroups.Any(candidate => candidate.GetParentAlias() == item.Alias)) {
                return "The tab still contains groups.";
            }

            // Removing a group that still holds properties would take properties the user did not select with
            // it, so it is left in place until its properties are removed as well.
            if(group.PropertyTypes?.Any() == true) {
                return "The group or tab still holds properties that were not removed. Select its properties to remove it.";
            }

            parent.RemovePropertyGroup(item.Alias);
        }

        var updateResult = item.ParentKind switch {
            nameof(CodeFirstDefinitionKind.MediaType) =>
                await mediaTypeService.UpdateAsync((IMediaType)parent, UmbracoConstants.Security.SuperUserKey),
            nameof(CodeFirstDefinitionKind.MemberType) =>
                await memberTypeService.UpdateAsync((IMemberType)parent, UmbracoConstants.Security.SuperUserKey),
            _ => await contentTypeService.UpdateAsync((IContentType)parent, UmbracoConstants.Security.SuperUserKey),
        };

        // Umbraco can refuse the update without throwing; the item is then still there, so it is a failure.
        if(!updateResult.Success) {
            throw new InvalidOperationException(
                $"Could not remove the {item.Kind.ToLowerInvariant()} '{item.Alias}' from '{item.ParentAlias}': {updateResult.Result}.");
        }

        return null;
    }

    private static void AddObsoleteMembers(
            ICollection<CodeFirstCleanupItem> items,
            IContentTypeComposition contentType,
            CodeFirstDefinition definition) {
        var propertiesByAlias = definition.Properties
            .ToDictionary(property => property.Alias, StringComparer.OrdinalIgnoreCase);
        var inheritedPropertyAliases = GetInheritedPropertyAliases(contentType);

        foreach(var property in contentType.PropertyTypes
                    .Where(property => !inheritedPropertyAliases.Contains(property.Alias))
                    .Where(property => !propertiesByAlias.TryGetValue(property.Alias, out var desiredProperty)
                        || !string.Equals(
                            property.Alias,
                            desiredProperty.Alias,
                            StringComparison.Ordinal))) {
            items.Add(new(
                "Property",
                property.Alias,
                property.Name,
                definition.Alias,
                definition.Kind == CodeFirstDefinitionKind.DocumentType
                    ? null
                    : definition.Kind.ToString()));
        }

        var desiredGroupAliases = definition.EffectiveGroups
            .Concat(definition.EffectiveTabs)
            .Select(group => group.Alias)
            .ToHashSet(StringComparer.Ordinal);
        var inheritedGroupAliases = GetInheritedGroupAliases(contentType);
        var obsoletePropertyAliases = contentType.PropertyTypes
            .Where(property => !inheritedPropertyAliases.Contains(property.Alias))
            .Where(property => !propertiesByAlias.TryGetValue(property.Alias, out var desiredProperty)
                || !string.Equals(
                    property.Alias,
                    desiredProperty.Alias,
                    StringComparison.Ordinal))
            .Select(property => property.Alias)
            .ToHashSet(StringComparer.Ordinal);

        foreach(var group in contentType.PropertyGroups
                    .Where(group => !inheritedGroupAliases.Contains(group.Alias))
                    .Where(group => !desiredGroupAliases.Contains(group.Alias))
                    .Where(group => !contentType.PropertyGroups.Any(candidate => candidate.GetParentAlias() == group.Alias))
                    .Where(group => group.PropertyTypes is null
                        || group.PropertyTypes.All(property => obsoletePropertyAliases.Contains(property.Alias)))) {
            items.Add(new(
                group.Type == PropertyGroupType.Tab ? "Tab" : "Group",
                group.Alias,
                group.Name ?? group.Alias,
                definition.Alias,
                definition.Kind == CodeFirstDefinitionKind.DocumentType
                    ? null
                    : definition.Kind.ToString()));
        }
    }

    // CompositionPropertyTypes and CompositionPropertyGroups include the type's own members,
    // so inherited members are read from the compositions instead.
    private static HashSet<string> GetInheritedPropertyAliases(IContentTypeComposition contentType) =>
        contentType.ContentTypeComposition
            .SelectMany(composition => composition.CompositionPropertyTypes)
            .Select(property => property.Alias)
            .ToHashSet(StringComparer.Ordinal);

    private static HashSet<string> GetInheritedGroupAliases(IContentTypeComposition contentType) =>
        contentType.ContentTypeComposition
            .SelectMany(composition => composition.CompositionPropertyGroups)
            .Select(group => group.Alias)
            .ToHashSet(StringComparer.Ordinal);

    private void AddObsoleteCompositions(
            ICollection<CodeFirstCleanupItem> items,
            IContentTypeComposition contentType,
            CodeFirstDefinition definition) {
        var owned = ownershipStore.Get(definition.Alias, contentType.Key)?.CompositionAliases;
        if(owned is null) {
            return;
        }

        var desired = (definition.CompositionAliases ?? []).ToHashSet(StringComparer.Ordinal);
        foreach(var composition in contentType.ContentTypeComposition
                    .Where(composition => owned.Contains(composition.Alias, StringComparer.Ordinal))
                    .Where(composition => !desired.Contains(composition.Alias))
                    .OrderBy(composition => composition.Alias, StringComparer.Ordinal)) {
            items.Add(new(
                "Composition",
                composition.Alias,
                composition.Name ?? composition.Alias,
                definition.Alias,
                definition.Kind == CodeFirstDefinitionKind.DocumentType
                    ? null
                    : definition.Kind.ToString()));
        }
    }

    /// <summary>
    /// Removes an obsolete code-first composition. On Umbraco 19+ this also deletes the stored values of the
    /// composition's properties, which is why it only happens through the explicit cleanup action.
    /// </summary>
    private async Task<string?> RemoveCompositionAsync(string parentAlias, string? parentKind, string compositionAlias) {
        IContentTypeComposition? contentType = parentKind switch {
            nameof(CodeFirstDefinitionKind.MediaType) => mediaTypeService.Get(parentAlias),
            nameof(CodeFirstDefinitionKind.MemberType) => memberTypeService.Get(parentAlias),
            _ => contentTypeService.Get(parentAlias),
        };
        var ownership = contentType is null ? null : ownershipStore.Get(parentAlias, contentType.Key);
        if(contentType is null
            || ownership is null
            || !ownership.CompositionAliases.Contains(compositionAlias, StringComparer.Ordinal)
            || !contentType.ContentTypeCompositionExists(compositionAlias)) {
            return "The composition is no longer on the type or is not owned by code first.";
        }

        contentType.RemoveContentType(compositionAlias);
        var result = contentType switch {
            IMediaType mediaType => await mediaTypeService.UpdateAsync(mediaType, UmbracoConstants.Security.SuperUserKey),
            IMemberType memberType => await memberTypeService.UpdateAsync(memberType, UmbracoConstants.Security.SuperUserKey),
            _ => await contentTypeService.UpdateAsync((IContentType)contentType, UmbracoConstants.Security.SuperUserKey),
        };
        if(!result.Success) {
            throw new InvalidOperationException(
                $"Could not remove the composition '{compositionAlias}' from '{parentAlias}': {result.Result}.");
        }

        ownershipStore.Set(
            parentAlias,
            contentType.Key,
            ownership.CompositionAliases.Where(alias => !string.Equals(alias, compositionAlias, StringComparison.Ordinal)));
        return null;
    }

    private void AddTypeCleanupItems<T>(
            ICollection<CodeFirstCleanupItem> items,
            T type,
            CodeFirstDefinitionKind kind,
            IReadOnlySet<string> aliases)
            where T : class, IContentTypeComposition {
        if(!IsOwned(type, type.Alias)) {
            return;
        }

        if(!aliases.Contains(type.Alias)) {
            items.Add(new(kind.ToString(), type.Alias, type.Name ?? type.Alias));
            return;
        }

        var definition = registry.Definitions.Single(candidate =>
            candidate.Kind == kind
            && string.Equals(candidate.Alias, type.Alias, StringComparison.OrdinalIgnoreCase));
        AddObsoleteMembers(items, type, definition);
        AddObsoleteCompositions(items, type, definition);
    }

    private bool IsOwned(IContentTypeComposition type, string alias) =>
        ownershipStore.Get(alias, type.Key) is not null;

    private bool IsOwned(IContentType contentType, string alias) =>
        ownershipStore.Get(alias, contentType.Key) is not null
        || contentType.Description?.Contains(
            $"{_ownershipKey}:{alias}",
            StringComparison.Ordinal) == true;

    private static bool TryGetOwnedAlias(
            IDictionary<string, object> configuration,
            out string? alias) {
        if(configuration.TryGetValue(_ownershipKey, out var value)
            && value is string stringValue) {
            alias = stringValue;
            return true;
        }

        alias = null;
        return false;
    }

    private static bool TryGetOwnedAlias(string? description, out string? alias) {
        var prefix = $"{_ownershipKey}:";
        var marker = description?
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal)
                && !line.StartsWith($"{_ownershipKey}:composition:", StringComparison.Ordinal));
        if(marker is not null) {
            alias = marker[prefix.Length..];
            return true;
        }

        alias = null;
        return false;
    }
}
