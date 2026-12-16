using System.Security.Cryptography;
using System.Text;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;

internal interface ICodeFirstTemplateDefinitionStore {
    Task<SynchronizationStatus> ApplyAsync(CodeFirstDefinition definition, CancellationToken cancellationToken);
}

internal sealed class CodeFirstTemplateDefinitionStore : ICodeFirstTemplateDefinitionStore {
    private readonly ITemplateService _templateService;
    private readonly IKeyValueService _keyValueService;
    private readonly FileSystems _fileSystems;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly ICodeFirstTemplatePaths _templatePaths;
    private readonly CodeFirstTemplateLayouts _templateLayouts;

    public CodeFirstTemplateDefinitionStore(
            ITemplateService templateService,
            IKeyValueService keyValueService,
            FileSystems fileSystems,
            IShortStringHelper shortStringHelper,
            ICodeFirstTemplatePaths templatePaths,
            CodeFirstTemplateLayouts templateLayouts) {
        _templateService = templateService;
        _keyValueService = keyValueService;
        _fileSystems = fileSystems;
        _shortStringHelper = shortStringHelper;
        _templatePaths = templatePaths;
        _templateLayouts = templateLayouts;
    }

    public async Task<SynchronizationStatus> ApplyAsync(
            CodeFirstDefinition definition,
            CancellationToken cancellationToken) {
        cancellationToken.ThrowIfCancellationRequested();
        var existing = await _templateService.GetAsync(definition.Alias);
        var ownershipKey = CodeFirstTemplatePaths.OwnershipKey(definition.Alias);
        if(existing is not null && !string.Equals(
            _keyValueService.GetValue(ownershipKey), existing.Key.ToString("D"), StringComparison.OrdinalIgnoreCase)) {
            return SynchronizationStatus.Skipped;
        }

        if(existing is not null && !string.Equals(existing.Alias, definition.Alias, StringComparison.Ordinal)) {
            throw new InvalidOperationException($"Template alias '{existing.Alias}' does not match the view filename '{definition.Alias}'.");
        }

        var candidate = new Template(_shortStringHelper, definition.Name, definition.Alias);
        if(!string.Equals(candidate.Alias, definition.Alias, StringComparison.Ordinal)) {
            throw new InvalidOperationException($"Template alias '{definition.Alias}' is not a valid Umbraco template alias.");
        }

        var defaultViews = _fileSystems.MvcViewsFileSystem
            ?? throw new InvalidOperationException("The Umbraco views filesystem is unavailable.");
        var views = _templatePaths.Views;
        var path = definition.TemplateViewPath
            ?? (definition.Alias + ".cshtml");
        var mapped = _templatePaths.UsesCustomViews || CodeFirstTemplatePaths.IsNested(path);
        if(mapped && defaultViews.FileExists(definition.Alias + ".cshtml")) {
            throw new InvalidOperationException(
                $"The root view '{definition.Alias}.cshtml' conflicts with code-first template view '{path}'. Inspect and remove the root view before synchronization.");
        }

        if(!views.FileExists(path)) {
            throw new InvalidOperationException($"The view '{path}' for template '{definition.Alias}' does not exist.");
        }

        string content;
        using(var stream = views.OpenFile(path))
        using(var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true)) {
            content = await reader.ReadToEndAsync(cancellationToken);
        }

        if(string.IsNullOrWhiteSpace(content)) {
            throw new InvalidOperationException($"The view '{path}' for template '{definition.Alias}' is empty.");
        }

        _templatePaths.Register(definition);
        using var sha256 = SHA256.Create();
        var contentHash = Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(content)));
        var contentHashKey = ownershipKey + ":content-hash";
        // Umbraco re-parses the layout on save and cannot read a layout path, so the parser looks it up by content.
        _templateLayouts.Register(contentHash, definition.TemplateLayoutAlias);
        if(existing is null) {
            // Marked as new so the view helper reads the existing view instead of letting Umbraco rewrite it.
            var created = new CodeFirstNewTemplate(_shortStringHelper, definition.Name, definition.Alias) {
                Key = Guid.NewGuid(),
                Content = content,
            };
            Umbraco.Cms.Core.Attempt<ITemplate, Umbraco.Cms.Core.Services.OperationStatus.TemplateOperationStatus> result;
            try {
                result = await _templateService.CreateAsync(created, UmbracoConstants.Security.SuperUserKey);
            } finally {
                created.IsCreating = false;
            }

            if(!result.Success) {
                throw new InvalidOperationException($"Could not create template '{definition.Alias}': {result.Status}.");
            }

            if(!string.Equals(result.Result.Alias, definition.Alias, StringComparison.Ordinal)) {
                throw new InvalidOperationException($"Umbraco created template '{result.Result.Alias}' instead of '{definition.Alias}'.");
            }

            _keyValueService.SetValue(ownershipKey, result.Result.Key.ToString("D"));
            if(mapped) {
                _keyValueService.SetValue(contentHashKey, contentHash);
                _templatePaths.GetOwnedPath(result.Result);
            }

            return SynchronizationStatus.Created;
        }

        if(mapped) {
            existing = await _templateService.GetAsync(definition.Alias)
                ?? throw new InvalidOperationException($"Template '{definition.Alias}' no longer exists.");
        }

        var existingContentHash = mapped
            ? _keyValueService.GetValue(contentHashKey)
            : existing.Content is null
                ? null
                : Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(existing.Content)));
        if(string.Equals(existing.Name, definition.Name, StringComparison.Ordinal)
            && string.Equals(existingContentHash, contentHash, StringComparison.Ordinal)) {
            return SynchronizationStatus.Unchanged;
        }

        existing.Name = definition.Name;
        existing.Content = content;
        var updated = await _templateService.UpdateAsync(existing, UmbracoConstants.Security.SuperUserKey);
        if(!updated.Success) {
            throw new InvalidOperationException($"Could not update template '{definition.Alias}': {updated.Status}.");
        }

        if(mapped) {
            _keyValueService.SetValue(contentHashKey, contentHash);
        }

        return SynchronizationStatus.Updated;
    }
}
