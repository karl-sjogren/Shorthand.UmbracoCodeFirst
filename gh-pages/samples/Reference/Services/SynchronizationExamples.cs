using MyProject.Models;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;

namespace MyProject.Services;

// <snippet:synchronize>
public sealed class DeploymentCheck {
    private readonly ICodeFirstSynchronizer _synchronizer;
    private readonly ISynchronizationReportStore _reports;

    public DeploymentCheck(ICodeFirstSynchronizer synchronizer, ISynchronizationReportStore reports) {
        _synchronizer = synchronizer;
        _reports = reports;
    }

    // Runs synchronization again, for example after a deployment step, and returns what failed.
    public async Task<IReadOnlyList<SynchronizationItem>> SynchronizeAsync(CancellationToken cancellationToken) {
        var report = await _synchronizer.SynchronizeAsync(cancellationToken);
        return report.Items.Where(item => item.Status == SynchronizationStatus.Failed).ToArray();
    }

    // The report of the most recent run, including the one at startup.
    public bool LastRunSucceeded() => _reports.Current.FailedCount == 0 && _reports.Current.Error is null;
}
// </snippet:synchronize>

// <snippet:registry>
public sealed class DefinitionList {
    private readonly ICodeFirstDefinitionRegistry _registry;

    public DefinitionList(ICodeFirstDefinitionRegistry registry) {
        _registry = registry;
    }

    public IEnumerable<string> GetDocumentTypeAliases() =>
        _registry.Definitions
            .Where(definition => definition.Kind == CodeFirstDefinitionKind.DocumentType)
            .Select(definition => definition.Alias);
}
// </snippet:registry>

// <snippet:helper>
public static class AliasExamples {
    // Reads the generated NewsItem.PropertyAliases.Teaser constant: "newsTeaser".
    public static string TeaserAlias => CodeFirstHelper<NewsItem>.Alias(item => item.Teaser);

    // The same value as a compile-time constant.
    public const string TeaserAliasConstant = NewsItem.PropertyAliases.Teaser;
}
// </snippet:helper>
