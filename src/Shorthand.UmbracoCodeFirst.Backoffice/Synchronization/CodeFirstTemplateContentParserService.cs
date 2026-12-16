using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Shorthand.UmbracoCodeFirst.Metadata;
using Umbraco.Cms.Core.Services;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;

/// <summary>
/// Layout aliases of code-first template views, keyed by a hash of the view content. Seeded from the generated registry
/// and refreshed by the template store before each save, so the parser can resolve a layout path the way the
/// generator resolved it.
/// </summary>
internal sealed class CodeFirstTemplateLayouts {
    private readonly ConcurrentDictionary<string, string?> _layouts;

    public CodeFirstTemplateLayouts(ICodeFirstDefinitionRegistry registry) {
        _layouts = new(registry.Definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.Template && definition.TemplateContentHash is not null)
            .GroupBy(definition => definition.TemplateContentHash!, StringComparer.Ordinal)
            .Where(group => group.Select(definition => definition.TemplateLayoutAlias).Distinct(StringComparer.Ordinal).Count() == 1)
            .Select(group => new KeyValuePair<string, string?>(group.Key, group.First().TemplateLayoutAlias)),
            StringComparer.Ordinal);
        Aliases = new HashSet<string>(registry.Definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.Template)
            .Select(definition => definition.Alias), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The aliases of the templates in the generated registry.</summary>
    public IReadOnlySet<string> Aliases { get; }

    public void Register(string contentHash, string? layoutAlias) => _layouts[contentHash] = layoutAlias;

    public bool TryGetLayoutAlias(string content, out string? layoutAlias) =>
        _layouts.TryGetValue(Hash(content), out layoutAlias);

    /// <summary>Hashes view content the same way the generator and the template store do.</summary>
    public static string Hash(string content) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
}

/// <summary>
/// Resolves a layout given as a path, such as <c>Shared/Layout.cshtml</c> or <c>~/Views/Shared/Layout.cshtml</c>, to the
/// code-first template alias of that view. Umbraco's parser only understands bare names and returns null for paths,
/// and Umbraco re-parses the layout on every template save.
/// </summary>
internal sealed partial class CodeFirstTemplateContentParserService : ITemplateContentParserService {
    private readonly string[] _viewsRootSegments;
    private readonly ITemplateContentParserService _inner;
    private readonly CodeFirstTemplateLayouts _layouts;
    private readonly IKeyValueService _keyValueService;

    public CodeFirstTemplateContentParserService(
            ITemplateContentParserService inner,
            CodeFirstTemplateLayouts layouts,
            IKeyValueService keyValueService,
            string viewsRoot) {
        _inner = inner;
        _layouts = layouts;
        _keyValueService = keyValueService;
        _viewsRootSegments = viewsRoot.Replace('\\', '/')
        .Split('/', StringSplitOptions.RemoveEmptyEntries);
    }

    public string? LayoutTemplateAlias(string? viewContent) {
        var layoutAlias = _inner.LayoutTemplateAlias(viewContent);
        if(!string.IsNullOrWhiteSpace(layoutAlias) || string.IsNullOrWhiteSpace(viewContent)) {
            return layoutAlias;
        }

        var match = LayoutPathRegex().Match(CommentRegex().Replace(viewContent, string.Empty));
        if(!match.Success) {
            return null;
        }

        if(_layouts.TryGetLayoutAlias(viewContent, out var known)) {
            return known;
        }

        // The view was changed outside the build, e.g. in the backoffice, so the calling view's folder is unknown and a
        // relative path is resolved from the views root. Only code-first templates are returned, so an unrelated layout
        // keeps Umbraco's behaviour.
        var alias = ToAlias(match.Groups["layout"].Value.Trim());
        return alias is not null && IsCodeFirstTemplate(alias) ? alias : null;
    }

#pragma warning disable CS0618 // Umbraco still calls the obsolete member on older code paths.
    public string? MasterTemplateAlias(string? viewContent) => LayoutTemplateAlias(viewContent);
#pragma warning restore CS0618

    internal string? ToAlias(string layout) {
        var path = layout.Replace('\\', '/');
        var fromRoot = path.StartsWith("~/", StringComparison.Ordinal) || path.StartsWith("/", StringComparison.Ordinal);
        var segments = new List<string>();
        if(!fromRoot) {
            segments.AddRange(_viewsRootSegments);
        }

        foreach(var segment in (path.StartsWith("~/", StringComparison.Ordinal) ? path[2..] : path).Split('/', StringSplitOptions.RemoveEmptyEntries)) {
            if(segment == ".") {
                continue;
            }

            if(segment == "..") {
                if(segments.Count == 0) {
                    return null;
                }

                segments.RemoveAt(segments.Count - 1);
                continue;
            }

            segments.Add(segment);
        }

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if(segments.Count <= _viewsRootSegments.Length
            || !_viewsRootSegments.Select((segment, index) => string.Equals(segment, segments[index], comparison)).All(equal => equal)) {
            return null;
        }

        var relative = segments.Skip(_viewsRootSegments.Length).ToList();
        var leaf = relative[^1];
        if(leaf.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase)) {
            relative[^1] = leaf[..^".cshtml".Length];
        }

        return relative[^1].Length == 0 ? null : string.Join('_', relative);
    }

    private bool IsCodeFirstTemplate(string alias) =>
        _layouts.Aliases.Contains(alias)
        || !string.IsNullOrEmpty(_keyValueService.GetValue(CodeFirstTemplatePaths.OwnershipKey(alias)));

    [GeneratedRegex(@"@\*.*?\*@|<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"\bLayout\s*=\s*""(?<layout>[^""\r\n]*/[^""\r\n]*)""\s*;")]
    private static partial Regex LayoutPathRegex();
}
