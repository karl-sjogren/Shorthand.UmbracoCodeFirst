using Microsoft.Extensions.Configuration;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;

internal interface ICodeFirstWebhookDefinitionStore {
    Task<SynchronizationResult> ApplyAsync(CodeFirstDefinition definition, CancellationToken cancellationToken);
}

/// <summary>
/// Creates and updates code-first webhooks. The declaration gives the name, description, events and content
/// types; the URL, headers and an optional enabled override come from configuration under
/// <c>Shorthand:UmbracoCodeFirst:Webhooks:&lt;alias&gt;</c>, because they differ per environment. Without a
/// configured URL the webhook is kept disabled with a placeholder URL.
/// </summary>
/// <remarks>
/// Webhooks have no alias in Umbraco, so ownership is tracked by key in the key/value store. A webhook created
/// in the backoffice is never adopted, and an owned webhook deleted in the backoffice is created again.
/// Webhooks are never deleted here; the cleanup action removes undeclared ones.
/// </remarks>
internal sealed class CodeFirstWebhookDefinitionStore : ICodeFirstWebhookDefinitionStore {
    internal const string OwnershipKeyPrefix = "shorthand.umbraco-codefirst:webhook:";

    internal const string ConfigurationSectionPrefix = "Shorthand:UmbracoCodeFirst:Webhooks:";

    /// <summary>The URL of a webhook without a configured URL; the <c>.invalid</c> top-level domain never resolves.</summary>
    internal const string PlaceholderUrl = "https://webhook-url-not-configured.invalid/";
    private readonly IWebhookService _webhookService;
    private readonly IKeyValueService _keyValueService;
    private readonly IContentTypeService _contentTypeService;
    private readonly IMediaTypeService _mediaTypeService;
    private readonly IConfiguration _configuration;

    public CodeFirstWebhookDefinitionStore(
            IWebhookService webhookService,
            IKeyValueService keyValueService,
            IContentTypeService contentTypeService,
            IMediaTypeService mediaTypeService,
            IConfiguration configuration) {
        _webhookService = webhookService;
        _keyValueService = keyValueService;
        _contentTypeService = contentTypeService;
        _mediaTypeService = mediaTypeService;
        _configuration = configuration;
    }

    public async Task<SynchronizationResult> ApplyAsync(
            CodeFirstDefinition definition,
            CancellationToken cancellationToken) {
        cancellationToken.ThrowIfCancellationRequested();
        var settings = definition.Webhook
            ?? throw new InvalidOperationException($"Webhook '{definition.Alias}' has no webhook settings.");
        var desired = ReadDesiredState(definition, settings);
        var ownershipKey = OwnershipKey(definition.Alias);

        var existing = Guid.TryParse(_keyValueService.GetValue(ownershipKey), out var key)
            ? await _webhookService.GetAsync(key)
            : null;
        if(existing is null) {
            var webhook = new Webhook(desired.Url, desired.Enabled, desired.ContentTypeKeys, desired.Events, desired.Headers) {
                Name = definition.Name,
                Description = settings.Description,
            };
            var created = await _webhookService.CreateAsync(webhook);
            if(!created.Success || created.Result is null) {
                throw new InvalidOperationException($"Could not create webhook '{definition.Alias}': {created.Status}.");
            }

            _keyValueService.SetValue(ownershipKey, created.Result.Key.ToString());
            return new(SynchronizationStatus.Created, desired.Message);
        }

        if(!Apply(existing, definition, settings, desired)) {
            return new(SynchronizationStatus.Unchanged, desired.Message);
        }

        var updated = await _webhookService.UpdateAsync(existing);
        if(!updated.Success) {
            throw new InvalidOperationException($"Could not update webhook '{definition.Alias}': {updated.Status}.");
        }

        return new(SynchronizationStatus.Updated, desired.Message);
    }

    internal static string OwnershipKey(string alias) => OwnershipKeyPrefix + alias.ToLowerInvariant();

    internal static string ConfigurationSection(string alias) => ConfigurationSectionPrefix + alias;

    private static bool Apply(
            IWebhook existing,
            CodeFirstDefinition definition,
            CodeFirstWebhookSettings settings,
            DesiredWebhook desired) {
        var changed = false;
        if(!string.Equals(existing.Name, definition.Name, StringComparison.Ordinal)) {
            existing.Name = definition.Name;
            changed = true;
        }

        if(!string.Equals(NullIfEmpty(existing.Description), NullIfEmpty(settings.Description), StringComparison.Ordinal)) {
            existing.Description = settings.Description;
            changed = true;
        }

        if(!string.Equals(existing.Url, desired.Url, StringComparison.Ordinal)) {
            existing.Url = desired.Url;
            changed = true;
        }

        if(existing.Enabled != desired.Enabled) {
            existing.Enabled = desired.Enabled;
            changed = true;
        }

        if(!SameSet(existing.Events, desired.Events)) {
            existing.Events = desired.Events;
            changed = true;
        }

        if(!SameSet(existing.ContentTypeKeys, desired.ContentTypeKeys)) {
            existing.ContentTypeKeys = desired.ContentTypeKeys;
            changed = true;
        }

        if(!SameHeaders(existing.Headers, desired.Headers)) {
            existing.Headers = desired.Headers;
            changed = true;
        }

        return changed;
    }

    private DesiredWebhook ReadDesiredState(CodeFirstDefinition definition, CodeFirstWebhookSettings settings) {
        var sectionPath = ConfigurationSection(definition.Alias);
        var section = _configuration.GetSection(sectionPath);
        var url = section["Url"]?.Trim();
        var headers = section.GetSection("Headers").GetChildren()
            .Where(static header => header.Value is not null)
            .ToDictionary(static header => header.Key, static header => header.Value!, StringComparer.OrdinalIgnoreCase);
        var contentTypeKeys = settings.ContentTypeAliases.Select(ResolveContentTypeKey).Distinct().ToArray();
        var events = settings.Events.Distinct(StringComparer.Ordinal).ToArray();

        if(string.IsNullOrEmpty(url)) {
            return new(PlaceholderUrl, false, events, contentTypeKeys, headers,
                $"No URL is configured ({sectionPath}:Url), so the webhook is disabled.");
        }

        var enabled = section.GetValue<bool?>("Enabled") ?? settings.Enabled;
        return new(url, enabled, events, contentTypeKeys, headers, null);
    }

    private Guid ResolveContentTypeKey(string alias) =>
        _contentTypeService.Get(alias)?.Key
        ?? _mediaTypeService.Get(alias)?.Key
        ?? throw new InvalidOperationException($"Content type '{alias}' does not exist.");

    private static bool SameSet<T>(IEnumerable<T>? existing, IReadOnlyCollection<T> desired) {
        var existingSet = (existing ?? []).ToHashSet();
        return existingSet.SetEquals(desired);
    }

    private static bool SameHeaders(IDictionary<string, string>? existing, IReadOnlyDictionary<string, string> desired) {
        existing ??= new Dictionary<string, string>();
        return existing.Count == desired.Count
            && desired.All(header => existing.Any(candidate =>
                string.Equals(candidate.Key, header.Key, StringComparison.OrdinalIgnoreCase)
                && string.Equals(candidate.Value, header.Value, StringComparison.Ordinal)));
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private sealed record DesiredWebhook(
        string Url,
        bool Enabled,
        string[] Events,
        Guid[] ContentTypeKeys,
        Dictionary<string, string> Headers,
        string? Message);
}
