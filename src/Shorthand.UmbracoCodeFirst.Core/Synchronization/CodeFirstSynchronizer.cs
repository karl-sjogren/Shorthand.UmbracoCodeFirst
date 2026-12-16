using System.Text.Json;
using Microsoft.Extensions.Logging;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;

namespace Shorthand.UmbracoCodeFirst.Synchronization;

public sealed class CodeFirstSynchronizer : ICodeFirstSynchronizer {
    private readonly ICodeFirstDefinitionRegistry _registry;
    private readonly ICodeFirstDefinitionStore _store;
    private readonly ISynchronizationReportStore _reportStore;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CodeFirstSynchronizer> _logger;

    public CodeFirstSynchronizer(
            ICodeFirstDefinitionRegistry registry,
            ICodeFirstDefinitionStore store,
            ISynchronizationReportStore reportStore,
            TimeProvider timeProvider,
            ILogger<CodeFirstSynchronizer> logger) {
        _registry = registry;
        _store = store;
        _reportStore = reportStore;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<SynchronizationReport> SynchronizeAsync(CancellationToken cancellationToken = default) {
        List<SynchronizationItem> items = [];
        List<(CodeFirstDefinition Definition, int Index)> deferred = [];

        var (duplicates, duplicateDataTypes, duplicateCaseInsensitive) = DetectDuplicates();
        ReportDuplicateFailures(items, duplicates, duplicateDataTypes, duplicateCaseInsensitive);

        var definitions = OrderDefinitions(GetNonDuplicateDefinitions(duplicates, duplicateDataTypes, duplicateCaseInsensitive));

        foreach(var definition in definitions) {
            await ProcessDefinitionAsync(definition, items, deferred, cancellationToken);
        }

        await ProcessDeferredDefinitionsAsync(items, deferred, cancellationToken);

        SynchronizationReport report = new(_timeProvider.GetUtcNow(), items);
        _reportStore.Set(report);
        return report;
    }

    // Templates, languages and webhooks are identified case-insensitively (view filenames, ISO codes and
    // configuration keys), each in its own namespace; data types have their own case-sensitive namespace;
    // content types share one.
    private static bool HasOwnCaseInsensitiveAliases(CodeFirstDefinitionKind kind) =>
        kind is CodeFirstDefinitionKind.Template or CodeFirstDefinitionKind.Language or CodeFirstDefinitionKind.Webhook;

    private static bool IsContentType(CodeFirstDefinitionKind kind) =>
        kind is not CodeFirstDefinitionKind.DataType && !HasOwnCaseInsensitiveAliases(kind);

    private (HashSet<string> Duplicates, HashSet<string> DuplicateDataTypes, HashSet<(CodeFirstDefinitionKind Kind, string Alias)> DuplicateCaseInsensitive) DetectDuplicates() {
        var duplicates = _registry.Definitions
            .Where(definition => IsContentType(definition.Kind))
            .GroupBy(definition => definition.Alias, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);

        var duplicateDataTypes = _registry.Definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.DataType)
            .GroupBy(definition => definition.Alias, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);

        var duplicateCaseInsensitive = _registry.Definitions
            .Where(definition => HasOwnCaseInsensitiveAliases(definition.Kind))
            .GroupBy(definition => (definition.Kind, Alias: definition.Alias.ToUpperInvariant()))
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet();

        return (duplicates, duplicateDataTypes, duplicateCaseInsensitive);
    }

    private static bool IsDuplicate(
            CodeFirstDefinition definition,
            HashSet<string> duplicates,
            HashSet<string> duplicateDataTypes,
            HashSet<(CodeFirstDefinitionKind Kind, string Alias)> duplicateCaseInsensitive) =>
        definition.Kind == CodeFirstDefinitionKind.DataType
            ? duplicateDataTypes.Contains(definition.Alias)
            : HasOwnCaseInsensitiveAliases(definition.Kind)
                ? duplicateCaseInsensitive.Contains((definition.Kind, definition.Alias.ToUpperInvariant()))
                : duplicates.Contains(definition.Alias);

    private void ReportDuplicateFailures(
            List<SynchronizationItem> items,
            HashSet<string> duplicates,
            HashSet<string> duplicateDataTypes,
            HashSet<(CodeFirstDefinitionKind Kind, string Alias)> duplicateCaseInsensitive) {
        foreach(var definition in _registry.Definitions.Where(definition =>
            IsDuplicate(definition, duplicates, duplicateDataTypes, duplicateCaseInsensitive))) {
            var message = definition.Kind switch {
                CodeFirstDefinitionKind.DataType =>
                    $"Multiple code-first data types have alias '{definition.Alias}'. Give each data type a unique name or set its Alias explicitly.",
                CodeFirstDefinitionKind.Template => $"Multiple code-first templates have alias '{definition.Alias}'.",
                CodeFirstDefinitionKind.Language => $"Multiple code-first languages have ISO code '{definition.Alias}'.",
                CodeFirstDefinitionKind.Webhook => $"Multiple code-first webhooks have alias '{definition.Alias}'.",
                _ => $"Multiple code-first definitions have alias '{definition.Alias}'.",
            };
            items.Add(new(definition.Kind, definition.Alias, definition.Name, SynchronizationStatus.Failed, message));
        }
    }

    private IReadOnlyList<CodeFirstDefinition> GetNonDuplicateDefinitions(
            HashSet<string> duplicates,
            HashSet<string> duplicateDataTypes,
            HashSet<(CodeFirstDefinitionKind Kind, string Alias)> duplicateCaseInsensitive) {
        return _registry.Definitions
            .Where(definition => !IsDuplicate(definition, duplicates, duplicateDataTypes, duplicateCaseInsensitive))
            .ToArray();
    }

    private async Task ProcessDefinitionAsync(
            CodeFirstDefinition definition,
            List<SynchronizationItem> items,
            List<(CodeFirstDefinition Definition, int Index)> deferred,
            CancellationToken cancellationToken) {
        try {
            var blockConfiguration = definition.EditorConfiguration;
            var hasTypedBlocks = definition.Kind == CodeFirstDefinitionKind.DataType
                && (blockConfiguration?.BlockTypes is not null || blockConfiguration?.BlockGroups is not null
                    || blockConfiguration?.TypedSettings is not null
                    || CodeFirstElementPickerConfiguration.HasSettings(blockConfiguration));

            if(hasTypedBlocks) {
                await ProcessBlockDataTypeAsync(definition, blockConfiguration!, items, deferred, cancellationToken);
                return;
            }

            if(definition.Kind == CodeFirstDefinitionKind.Webhook) {
                ValidateWebhookDependencies(definition, items);
            }

            var result = await SynchronizeDefinitionAsync(definition, cancellationToken);
            items.Add(ToItem(definition, result));
        } catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) {
            throw;
        } catch(Exception exception) {
            _logger.LogError(exception, "Failed to synchronize code-first definition {Alias}", definition.Alias);
            items.Add(new(definition.Kind, definition.Alias, definition.Name, SynchronizationStatus.Failed, exception.Message));
        }
    }

    private async Task ProcessBlockDataTypeAsync(
            CodeFirstDefinition definition,
            CodeFirstEditorConfiguration blockConfiguration,
            List<SynchronizationItem> items,
            List<(CodeFirstDefinition Definition, int Index)> deferred,
            CancellationToken cancellationToken) {
        ValidateBlockReferences(definition, _registry.Definitions);

        // Element picker with no block references can be applied directly
        if(CodeFirstElementPickerConfiguration.HasSettings(blockConfiguration)
            && blockConfiguration.BlockTypes is null && blockConfiguration.BlockGroups is null
            && blockConfiguration.TypedSettings is null
            && !CodeFirstBlockReferences.GetReferences(blockConfiguration).Any()) {
            var directResult = await SynchronizeDefinitionAsync(definition, cancellationToken);
            items.Add(ToItem(definition, directResult));
            return;
        }

        if(_store is not ICodeFirstBlockDefinitionStore blockStore) {
            throw new InvalidOperationException("The definition store does not support typed block configuration.");
        }

        // Block types with no element references can be applied directly
        if(!CodeFirstBlockReferences.GetReferences(blockConfiguration).Any()) {
            var directResult = await SynchronizeDefinitionAsync(definition, cancellationToken);
            items.Add(ToItem(definition, directResult));
            return;
        }

        // Prepare the block data type and defer final application until element dependencies are resolved
        var prepared = await blockStore.PrepareBlockDataTypeAsync(definition, cancellationToken);
        items.Add(ToItem(definition, prepared));
        if(prepared.Status is not SynchronizationStatus.Skipped and not SynchronizationStatus.Failed) {
            deferred.Add((definition, items.Count - 1));
        }
    }

    private async Task ProcessDeferredDefinitionsAsync(
            List<SynchronizationItem> items,
            List<(CodeFirstDefinition Definition, int Index)> deferred,
            CancellationToken cancellationToken) {
        foreach(var (definition, index) in deferred) {
            try {
                ValidateDeferredDependencies(definition, items);

                var result = await SynchronizeDefinitionAsync(definition, cancellationToken);
                result = AdjustDeferredResult(result, items[index]);
                items[index] = ToItem(definition, result);
            } catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) {
                throw;
            } catch(Exception exception) {
                _logger.LogError(exception, "Failed to synchronize code-first definition {Alias}", definition.Alias);
                items[index] = new(definition.Kind, definition.Alias, definition.Name, SynchronizationStatus.Failed, exception.Message);
            }
        }
    }

    private static void ValidateDeferredDependencies(CodeFirstDefinition definition, List<SynchronizationItem> items) {
        foreach(var reference in CodeFirstBlockReferences.GetReferences(definition.EditorConfiguration!)) {
            var alias = CodeFirstBlockReferences.GetAlias(reference);
            var dependency = items.FirstOrDefault(item =>
                item.Kind == CodeFirstDefinitionKind.DocumentType && item.Alias == alias);
            if(dependency is null) {
                throw new InvalidOperationException(
                    $"Block element '{alias}' for data type '{definition.Alias}' was not found in synchronized items.");
            }

            if(dependency.Status is SynchronizationStatus.Failed or SynchronizationStatus.Skipped) {
                throw new InvalidOperationException(
                    $"Block element '{alias}' for data type '{definition.Alias}' was not synchronized ({dependency.Status}).");
            }
        }
    }

    // Webhooks are ordered after every content type, so each content type they filter on has its result already.
    private static void ValidateWebhookDependencies(CodeFirstDefinition definition, List<SynchronizationItem> items) {
        foreach(var alias in definition.Webhook?.ContentTypeAliases ?? []) {
            var dependency = items.FirstOrDefault(item =>
                item.Kind is CodeFirstDefinitionKind.DocumentType or CodeFirstDefinitionKind.MediaType
                && item.Alias == alias);
            if(dependency?.Status is SynchronizationStatus.Failed or SynchronizationStatus.Skipped) {
                throw new InvalidOperationException(
                    $"Content type '{alias}' for webhook '{definition.Alias}' was not synchronized ({dependency.Status}).");
            }
        }
    }

    private static SynchronizationResult AdjustDeferredResult(SynchronizationResult result, SynchronizationItem preparedItem) {
        // Preserve Created status from preparation phase
        if(preparedItem.Status == SynchronizationStatus.Created
            && result.Status is SynchronizationStatus.Updated or SynchronizationStatus.Unchanged) {
            result = result with { Status = SynchronizationStatus.Created };
        }

        // Preserve message from preparation phase if no new message
        if(result.Status is SynchronizationStatus.Created or SynchronizationStatus.Updated or SynchronizationStatus.Unchanged
            && result.Message is null) {
            result = result with { Message = preparedItem.Message };
        }

        return result;
    }

    private static void ValidateBlockReferences(
            CodeFirstDefinition definition,
            IReadOnlyList<CodeFirstDefinition> definitions) {
        var configuration = definition.EditorConfiguration!;
        var pickerFilter = false;
        var pickerAllowedTypes = false;
        var pickerLimits = false;
        var pickerValidationLimit = false;
        foreach(var json in new[] { configuration.Json, definition.ConfigurationJson }.Where(value => !string.IsNullOrWhiteSpace(value))) {
            using var document = JsonDocument.Parse(json!);
            if(CodeFirstElementPickerConfiguration.HasSettings(configuration)) {
                var root = document.RootElement;
                pickerFilter |= root.TryGetProperty("filter", out _);
                pickerAllowedTypes |= root.TryGetProperty("allowedContentTypes", out _);
                pickerLimits |= root.TryGetProperty("minNumber", out _) || root.TryGetProperty("maxNumber", out _);
                pickerValidationLimit |= root.TryGetProperty("validationLimit", out _);
            }

            if(configuration.BlockTypes is not null && document.RootElement.TryGetProperty("blocks", out _)) {
                throw new InvalidOperationException($"Data type '{definition.Alias}' specifies both typed blocks and raw blocks JSON.");
            }

            if(configuration.BlockGroups is not null && document.RootElement.TryGetProperty("blockGroups", out _)) {
                throw new InvalidOperationException($"Data type '{definition.Alias}' specifies both typed groups and raw block groups JSON.");
            }

            foreach(var setting in configuration.TypedSettings ?? new Dictionary<string, JsonElement>()) {
                if(document.RootElement.TryGetProperty(setting.Key, out _)) {
                    throw new InvalidOperationException($"Data type '{definition.Alias}' specifies both typed and raw '{setting.Key}' configuration.");
                }
            }
        }

        if(pickerFilter && pickerAllowedTypes) {
            throw new InvalidOperationException($"Data type '{definition.Alias}' specifies both 'filter' and 'allowedContentTypes'.");
        }

        if(pickerLimits && pickerValidationLimit) {
            throw new InvalidOperationException($"Data type '{definition.Alias}' specifies both picker limits and 'validationLimit'.");
        }

        foreach(var reference in CodeFirstBlockReferences.GetReferences(configuration)) {
            var alias = CodeFirstBlockReferences.GetAlias(reference);
            var candidates = definitions.Where(candidate =>
                candidate.Kind == CodeFirstDefinitionKind.DocumentType && candidate.Alias == alias).ToArray();
            if(candidates.Length != 1 || candidates[0].Settings?.IsElement != true) {
                throw new InvalidOperationException(
                    $"Block reference '{alias}' for data type '{definition.Alias}' must identify one code-first element type.");
            }
        }
    }

    private static IReadOnlyList<CodeFirstDefinition> OrderDefinitions(IReadOnlyList<CodeFirstDefinition> definitions) {
        // Languages first (each after its fallback language), then templates (each after its layout), data types,
        // content types and webhooks.
        var ordered = OrderLanguages(definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.Language)
            .ToArray());
        ordered.AddRange(OrderTemplates(definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.Template)
            .ToArray()));
        ordered.AddRange(definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.DataType)
            .OrderBy(definition => definition.Alias, StringComparer.Ordinal)
            .ToArray());

        var documentTypes = definitions
            .Where(definition => IsContentType(definition.Kind))
            .ToDictionary(definition => definition.Alias, StringComparer.Ordinal);

        HashSet<string> visiting = new(StringComparer.Ordinal);
        HashSet<string> visited = new(StringComparer.Ordinal);

        foreach(var definition in documentTypes.Values.OrderBy(definition => definition.Alias, StringComparer.Ordinal)) {
            Visit(definition);
        }

        ordered.AddRange(definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.Webhook)
            .OrderBy(definition => definition.Alias, StringComparer.Ordinal));

        return ordered;

        void Visit(CodeFirstDefinition definition) {
            if(visited.Contains(definition.Alias)) {
                return;
            }

            if(!visiting.Add(definition.Alias)) {
                return;
            }

            foreach(var compositionAlias in definition.CompositionAliases ?? []) {
                if(documentTypes.TryGetValue(compositionAlias, out var composition)) {
                    Visit(composition);
                }
            }

            foreach(var childAlias in definition.Settings?.AllowedChildAliases ?? []) {
                if(documentTypes.TryGetValue(childAlias, out var child)) {
                    Visit(child);
                }
            }

            visiting.Remove(definition.Alias);
            visited.Add(definition.Alias);
            ordered.Add(definition);
        }
    }

    private static List<CodeFirstDefinition> OrderLanguages(IReadOnlyList<CodeFirstDefinition> languages) {
        var byIsoCode = languages.ToDictionary(language => language.Alias, StringComparer.OrdinalIgnoreCase);
        HashSet<string> visited = new(StringComparer.OrdinalIgnoreCase);
        List<CodeFirstDefinition> ordered = [];
        foreach(var language in languages.OrderBy(language => language.Alias, StringComparer.Ordinal)) {
            Visit(language);
        }

        return ordered;

        // A fallback cycle is reported by the generator; here it only stops the recursion.
        void Visit(CodeFirstDefinition language) {
            if(!visited.Add(language.Alias)) {
                return;
            }

            if(language.Language?.FallbackIsoCode is { } fallback
                && byIsoCode.TryGetValue(fallback, out var fallbackLanguage)) {
                Visit(fallbackLanguage);
            }

            ordered.Add(language);
        }
    }

    private static List<CodeFirstDefinition> OrderTemplates(IReadOnlyList<CodeFirstDefinition> templates) {
        // Umbraco refuses to save a template whose layout does not exist yet, so masters are applied first.
        var byAlias = templates
            .GroupBy(template => template.Alias, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        HashSet<CodeFirstDefinition> visited = new(ReferenceEqualityComparer.Instance);
        List<CodeFirstDefinition> ordered = [];
        foreach(var template in templates.OrderBy(template => template.Alias, StringComparer.Ordinal)) {
            Visit(template);
        }

        return ordered;

        // A layout cycle cannot be saved by Umbraco either; here it only stops the recursion.
        void Visit(CodeFirstDefinition template) {
            if(!visited.Add(template)) {
                return;
            }

            if(template.TemplateLayoutAlias is { } layoutAlias
                && byAlias.TryGetValue(layoutAlias, out var layout)) {
                Visit(layout);
            }

            ordered.Add(template);
        }
    }

    private static SynchronizationItem ToItem(CodeFirstDefinition definition, SynchronizationResult result) =>
        new(definition.Kind, definition.Alias, definition.Name, result.Status,
            result.Status == SynchronizationStatus.Skipped && string.IsNullOrWhiteSpace(result.Message)
                ? "The definition store skipped this definition without providing a reason."
                : result.Message);

    private async Task<SynchronizationResult> SynchronizeDefinitionAsync(
            CodeFirstDefinition definition,
            CancellationToken cancellationToken) {
        return await _store.ApplyAsync(definition, cancellationToken);
    }
}
