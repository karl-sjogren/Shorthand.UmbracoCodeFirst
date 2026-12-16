using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shorthand.UmbracoCodeFirst.Contracts;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;

internal sealed class StartupSynchronizationHandler : INotificationAsyncHandler<UmbracoApplicationStartingNotification> {
    private readonly ICodeFirstSynchronizer _synchronizer;
    private readonly IConfiguration _configuration;
    private readonly IOptions<ModelsBuilderSettings> _modelsBuilderSettings;
    private readonly ILogger<StartupSynchronizationHandler> _logger;

    public StartupSynchronizationHandler(
            ICodeFirstSynchronizer synchronizer,
            IConfiguration configuration,
            IOptions<ModelsBuilderSettings> modelsBuilderSettings,
            ILogger<StartupSynchronizationHandler> logger) {
        _synchronizer = synchronizer;
        _configuration = configuration;
        _modelsBuilderSettings = modelsBuilderSettings;
        _logger = logger;
    }

    public async Task HandleAsync(UmbracoApplicationStartingNotification notification, CancellationToken cancellationToken) {
        var modelsMode = _modelsBuilderSettings.Value.ModelsMode;
        if(!string.Equals(modelsMode, UmbracoConstants.ModelsBuilder.ModelsModes.Nothing, StringComparison.Ordinal)) {
            _logger.LogWarning(
                "Umbraco Models Builder mode is {ModelsMode}. Set Umbraco:CMS:ModelsBuilder:ModelsMode to Nothing to avoid conflicts with Code First models.",
                modelsMode);
        }

        if(notification.RuntimeLevel == RuntimeLevel.Run
            && !_configuration.GetValue<bool>("Shorthand:UmbracoCodeFirst:DisableStartupSynchronization")) {
            await _synchronizer.SynchronizeAsync(cancellationToken);
        }
    }
}
