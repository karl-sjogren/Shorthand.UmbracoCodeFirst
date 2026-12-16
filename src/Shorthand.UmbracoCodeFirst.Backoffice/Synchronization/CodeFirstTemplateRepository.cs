using System.Text;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Persistence.Querying;
using Umbraco.Cms.Core.Persistence.Repositories;
using Umbraco.Cms.Core.Scoping;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;

internal sealed class CodeFirstTemplateRepository : ITemplateRepository {
    private readonly ITemplateRepository _inner;
    private readonly ICodeFirstTemplatePaths _paths;
    private readonly ICoreScopeProvider _scopeProvider;

    public CodeFirstTemplateRepository(ITemplateRepository inner, ICodeFirstTemplatePaths paths, ICoreScopeProvider scopeProvider) {
        _inner = inner;
        _paths = paths;
        _scopeProvider = scopeProvider;
    }

    public ITemplate? Get(int id) => Map(_inner.Get(id));
    public ITemplate? Get(Guid id) => Map(_inner.Get(id));
    public ITemplate? Get(string? alias) => Map(_inner.Get(alias));
    public IEnumerable<ITemplate> GetMany(params int[]? ids) => _inner.GetMany(ids).Select(MapRequired).ToArray();

    IEnumerable<ITemplate> Umbraco.Cms.Core.Persistence.IReadRepository<Guid, ITemplate>.GetMany(params Guid[]? ids) =>
        ((Umbraco.Cms.Core.Persistence.IReadRepository<Guid, ITemplate>)_inner).GetMany(ids).Select(MapRequired).ToArray();

    public bool Exists(int id) => _inner.Exists(id);
    public bool Exists(Guid id) => _inner.Exists(id);
    public IEnumerable<ITemplate> GetAll(params string[] aliases) => _inner.GetAll(aliases).Select(MapRequired).ToArray();
    public IEnumerable<ITemplate> GetChildren(int layoutTemplateId) => _inner.GetChildren(layoutTemplateId).Select(MapRequired).ToArray();
    public IEnumerable<ITemplate> GetDescendants(int layoutTemplateId) => _inner.GetDescendants(layoutTemplateId).Select(MapRequired).ToArray();
    public IEnumerable<ITemplate> Get(IQuery<ITemplate> query) => _inner.Get(query).Select(MapRequired).ToArray();
    public int Count(IQuery<ITemplate>? query) => _inner.Count(query);
    public void Save(ITemplate entity) => _inner.Save(entity);

    public void Delete(ITemplate entity) {
        if(_paths.GetOwnedPath(entity) is not null && _paths.GetOwnedFilePath(entity.Alias + ".cshtml", _ => entity) is null) {
            throw new InvalidOperationException($"A root view conflicts with code-first template '{entity.Alias}'.");
        }

        _inner.Delete(entity);
        _paths.Forget(entity.Alias);
    }

    public Stream GetFileContentStream(string filepath) =>
        MapPath(filepath) is { } path ? _paths.Views.OpenFile(path) : _inner.GetFileContentStream(filepath);

    public void SetFileContent(string filepath, Stream content) {
        if(MapPath(filepath) is { } path) {
            _paths.Views.AddFile(path, content, true);
        } else {
            _inner.SetFileContent(filepath, content);
        }
    }

    public long GetFileSize(string filepath) =>
        MapPath(filepath) is { } path ? _paths.Views.GetSize(path) : _inner.GetFileSize(filepath);

    private string? MapPath(string filepath) => _paths.GetOwnedFilePath(filepath, alias => {
        using var scope = _scopeProvider.CreateCoreScope(autoComplete: true);
        return _inner.Get(alias);
    });

    private ITemplate MapRequired(ITemplate template) => Map(template)!;

    private ITemplate? Map(ITemplate? template) {
        if(template is not Template concrete || _paths.GetOwnedPath(template) is not { } path) {
            return template;
        }

        concrete.GetFileContent = _ => {
            using var reader = new StreamReader(_paths.Views.OpenFile(path), Encoding.UTF8, true);
            return reader.ReadToEnd();
        };
        concrete.VirtualPath = _paths.Views.GetUrl(path);
        return template;
    }
}
