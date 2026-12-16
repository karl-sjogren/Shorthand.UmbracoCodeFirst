using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;

namespace MyProject.HowItWorks;

// <snippet:explicit-synchronization>
public sealed class RecipeSynchronizationJob {
    private readonly ICodeFirstSynchronizer _synchronizer;
    private readonly ILogger<RecipeSynchronizationJob> _logger;

    public RecipeSynchronizationJob(ICodeFirstSynchronizer synchronizer, ILogger<RecipeSynchronizationJob> logger) {
        _synchronizer = synchronizer;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken) {
        // Call this outside any Umbraco scope: inside one every definition is reported as failed.
        var report = await _synchronizer.SynchronizeAsync(cancellationToken);

        foreach(var item in report.Items.Where(item => item.Status == SynchronizationStatus.Failed)) {
            _logger.LogWarning("{Kind} {Alias} failed: {Message}", item.Kind, item.Alias, item.Message);
        }
    }
}
// </snippet:explicit-synchronization>

public static class RecipeCoordinationRecovery {
    // <snippet:coordination-recovery>
    // Temporary recovery code. Call it right after `await app.BootUmbracoAsync();` in Program.cs and return
    // when it returns true. Remove it again once the claim has been cleared.
    public static bool TryRecover(WebApplication app) {
        if(Environment.GetEnvironmentVariable("UCF_RECOVER") != "true") {
            return false;
        }

        using var scope = app.Services.GetRequiredService<ICoreScopeProvider>().CreateCoreScope();
        scope.EagerWriteLock(Umbraco.Cms.Core.Constants.Locks.KeyValues);
        app.Services.GetRequiredService<IKeyValueService>()
            .SetValue("shorthand.umbraco-codefirst:synchronization-coordination", "");
        scope.Complete();
        return true;
    }
    // </snippet:coordination-recovery>
}
