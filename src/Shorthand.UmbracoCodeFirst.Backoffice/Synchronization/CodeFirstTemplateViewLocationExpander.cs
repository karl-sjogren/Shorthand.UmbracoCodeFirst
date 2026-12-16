using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Persistence.Repositories;
using Umbraco.Cms.Core.Scoping;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;

internal sealed class CodeFirstTemplateViewLocationExpander : IViewLocationExpander {
    private readonly ICodeFirstTemplatePaths _paths;
    private readonly ITemplateRepository _templates;
    private readonly ICoreScopeProvider _scopeProvider;

    public CodeFirstTemplateViewLocationExpander(ICodeFirstTemplatePaths paths, ITemplateRepository templates, ICoreScopeProvider scopeProvider) {
        _paths = paths;
        _templates = templates;
        _scopeProvider = scopeProvider;
    }

    public void PopulateValues(ViewLocationExpanderContext context) {
        string? path = null;
        if(_paths.ContainsAlias(context.ViewName)) {
            using var scope = _scopeProvider.CreateCoreScope(autoComplete: true);
            var template = _templates.Get(context.ViewName);
            path = template is null ? null : _paths.GetOwnedPath(template);
        }

        if(path is not null) {
            context.Values["Shorthand.UmbracoCodeFirst.TemplatePath"] = _paths.Views.GetUrl(path);
        }
    }

    public IEnumerable<string> ExpandViewLocations(
            ViewLocationExpanderContext context,
            IEnumerable<string> viewLocations) =>
        context.Values.TryGetValue("Shorthand.UmbracoCodeFirst.TemplatePath", out var path) && path is not null
            ? new[] { path.Replace('\\', '/') }.Concat(viewLocations)
            : viewLocations;
}

internal sealed class ConfigureCodeFirstTemplateViews : IConfigureOptions<RazorViewEngineOptions> {
    private readonly ICodeFirstTemplatePaths _paths;
    private readonly ITemplateRepository _templates;
    private readonly ICoreScopeProvider _scopeProvider;

    public ConfigureCodeFirstTemplateViews(ICodeFirstTemplatePaths paths, ITemplateRepository templates, ICoreScopeProvider scopeProvider) {
        _paths = paths;
        _templates = templates;
        _scopeProvider = scopeProvider;
    }

    public void Configure(RazorViewEngineOptions options) =>
        options.ViewLocationExpanders.Add(new CodeFirstTemplateViewLocationExpander(_paths, _templates, _scopeProvider));
}
