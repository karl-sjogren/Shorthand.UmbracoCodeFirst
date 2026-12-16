using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

#pragma warning disable IDE0055

namespace Shorthand.UmbracoCodeFirst.SourceGenerators;

public sealed partial class CodeFirstRegistryGenerator {
    private const string _webhookAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFWebhookAttribute";

    private const string _webhookSettingsTypeName = _metadataNamespace + "CodeFirstWebhookSettings";

    private static readonly DiagnosticDescriptor _invalidWebhook = new(
        "UCF133",
        "Invalid webhook declaration",
        "Webhook '{0}' is invalid: {1}",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF133"));

    private static readonly System.Text.RegularExpressions.Regex _webhookAliasPattern = new(
        "^[A-Za-z0-9][A-Za-z0-9_-]*$",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>The event type and content-type filter support of one of Umbraco's built-in webhook events.</summary>
    private sealed class WebhookEventInfo {
        public string EventType { get; }

        public bool SupportsContentTypes { get; }

        public WebhookEventInfo(string eventType, bool supportsContentTypes) {
            EventType = eventType;
            SupportsContentTypes = supportsContentTypes;
        }
    }

    // Umbraco's built-in events (Constants.WebhookEvents.Aliases), the same in Umbraco 18 and 19. The event type
    // comes from each event's [WebhookEvent] attribute; events deriving from WebhookEventContentBase can be limited
    // to content types. Custom events are allowed and not checked.
    private static readonly Dictionary<string, WebhookEventInfo> _knownWebhookEvents = new(StringComparer.Ordinal) {
        ["Umbraco.ContentDeletedVersions"] = new("Content", false),
        ["Umbraco.ContentSavedBlueprint"] = new("Content", true),
        ["Umbraco.ContentDeletedBlueprint"] = new("Content", true),
        ["Umbraco.ContentMovedToRecycleBin"] = new("Content", false),
        ["Umbraco.ContentSorted"] = new("Content", false),
        ["Umbraco.ContentMoved"] = new("Content", false),
        ["Umbraco.ContentCopied"] = new("Content", false),
        ["Umbraco.ContentEmptiedRecycleBin"] = new("Content", true),
        ["Umbraco.ContentRolledBack"] = new("Content", true),
        ["Umbraco.ContentSaved"] = new("Content", true),
        ["Umbraco.ContentPublish"] = new("Content", true),
        ["Umbraco.ContentDelete"] = new("Content", true),
        ["Umbraco.ContentUnpublish"] = new("Content", true),
        ["Umbraco.ElementSaved"] = new("Element", true),
        ["Umbraco.ElementPublish"] = new("Element", true),
        ["Umbraco.ElementDelete"] = new("Element", true),
        ["Umbraco.ElementUnpublish"] = new("Element", true),
        ["Umbraco.ElementCopied"] = new("Element", false),
        ["Umbraco.ElementMoved"] = new("Element", false),
        ["Umbraco.ElementMovedToRecycleBin"] = new("Element", false),
        ["Umbraco.ElementEmptiedRecycleBin"] = new("Element", false),
        ["Umbraco.ElementRolledBack"] = new("Element", true),
        ["Umbraco.ElementDeletedVersions"] = new("Element", false),
        ["Umbraco.MediaDelete"] = new("Media", true),
        ["Umbraco.MediaSave"] = new("Media", true),
        ["documentTypeChanged"] = new("Other", false),
        ["documentTypeDeleted"] = new("Other", false),
        ["documentTypeMoved"] = new("Other", false),
        ["documentTypeSaved"] = new("Other", false),
        ["mediaTypeChanged"] = new("Other", false),
        ["mediaTypeDeleted"] = new("Other", false),
        ["mediaTypeMoved"] = new("Other", false),
        ["mediaTypeSaved"] = new("Other", false),
        ["memberTypeChanged"] = new("Other", false),
        ["memberTypeDeleted"] = new("Other", false),
        ["memberTypeMoved"] = new("Other", false),
        ["memberTypeSaved"] = new("Other", false),
        ["dataTypeDeleted"] = new("Other", false),
        ["dataTypeMoved"] = new("Other", false),
        ["dataTypeSaved"] = new("Other", false),
        ["dictionaryItemDeleted"] = new("Other", false),
        ["dictionaryItemSaved"] = new("Other", false),
        ["domainDeleted"] = new("Other", false),
        ["domainSaved"] = new("Other", false),
        ["partialViewDeleted"] = new("Other", false),
        ["partialViewSaved"] = new("Other", false),
        ["scriptDeleted"] = new("Other", false),
        ["scriptSaved"] = new("Other", false),
        ["stylesheetDeleted"] = new("Other", false),
        ["stylesheetSaved"] = new("Other", false),
        ["templateDeleted"] = new("Other", false),
        ["templateSaved"] = new("Other", false),
        ["healthCheckCompleted"] = new("Other", false),
        ["languageDeleted"] = new("Other", false),
        ["languageSaved"] = new("Other", false),
        ["mediaEmptiedRecycleBin"] = new("Media", true),
        ["mediaMovedToRecycleBin"] = new("Media", true),
        ["mediaMoved"] = new("Media", true),
        ["assignedMemberRoles"] = new("Other", false),
        ["exportedMember"] = new("Other", false),
        ["memberDeleted"] = new("Other", false),
        ["memberGroupDeleted"] = new("Other", false),
        ["memberGroupSaved"] = new("Other", false),
        ["memberSaved"] = new("Other", false),
        ["removedMemberRoles"] = new("Other", false),
        ["packageImported"] = new("Other", false),
        ["publicAccessEntryDeleted"] = new("Other", false),
        ["publicAccessEntrySaved"] = new("Other", false),
        ["relationDeleted"] = new("Other", false),
        ["relationSaved"] = new("Other", false),
        ["relationTypeDeleted"] = new("Other", false),
        ["relationTypeSaved"] = new("Other", false),
        ["assignedUserGroupPermissions"] = new("Other", false),
        ["userDeleted"] = new("Other", false),
        ["userForgotPasswordRequested"] = new("Other", false),
        ["UserGroupDeleted"] = new("Other", false),
        ["userGroupSaved"] = new("Other", false),
        ["userLocked"] = new("Other", false),
        ["userLoginFailed"] = new("Other", false),
        ["userLoginRequiresVerification"] = new("Other", false),
        ["userLoginSuccess"] = new("Other", false),
        ["userLogoutSuccess"] = new("Other", false),
        ["userPasswordChanged"] = new("Other", false),
        ["userPasswordReset"] = new("Other", false),
        ["userSaved"] = new("Other", false),
        ["userTwoFactorRequested"] = new("Other", false),
        ["userUnlocked"] = new("Other", false),
    };

    private static AttributeData? FindWebhookAttribute(ISymbol symbol) =>
        FindAttribute(symbol, _webhookAttributeMetadataName);

    private static string GetWebhookAlias(AttributeData attribute) =>
        GetAliasArgument(attribute, GetNameArgument(attribute)).Trim();

    private static IReadOnlyList<string> GetWebhookEvents(AttributeData attribute) =>
        GetNamedArrayArgument(attribute, "Events")
            .Select(static value => value.Value as string)
            .Where(static value => value is not null)
            .Select(static value => value!.Trim())
            .ToArray();

    private static IReadOnlyList<ITypeSymbol?> GetWebhookContentTypes(AttributeData attribute) =>
        GetNamedArrayArgument(attribute, "ContentTypes")
            .Select(static value => value.Value as ITypeSymbol)
            .ToArray();

    private static ImmutableArray<TypedConstant> GetNamedArrayArgument(AttributeData attribute, string name) {
        var argument = attribute.NamedArguments.FirstOrDefault(candidate => candidate.Key == name);
        return argument.Key is not null && argument.Value.Kind == TypedConstantKind.Array && !argument.Value.IsNull
            ? argument.Value.Values
            : ImmutableArray<TypedConstant>.Empty;
    }

    // Enabled defaults to true, so an absent named argument is not the same as false.
    private static bool GetWebhookEnabled(AttributeData attribute) {
        var argument = attribute.NamedArguments.FirstOrDefault(static candidate => candidate.Key == "Enabled");
        return argument.Key is null || argument.Value.Value is not false;
    }

    private static RegistryEntry BuildWebhookEntry(INamedTypeSymbol definition, AttributeData attribute) {
        var name = GetNameArgument(attribute);
        var alias = GetWebhookAlias(attribute);
        var description = GetNamedStringOrNull(attribute, "Description");
        var contentTypeAliases = GetWebhookContentTypes(attribute)
            .Select(static type => type is null ? null : FindContentTypeAttribute(type))
            .Where(static contentTypeAttribute => contentTypeAttribute is not null)
            .Select(static contentTypeAttribute => GetAliasArgument(contentTypeAttribute!, GetNameArgument(contentTypeAttribute!)))
            .Distinct(StringComparer.Ordinal);
        var settings = new ConstructorCall(_webhookSettingsTypeName)
            .Argument("Description", FormatNullableLiteral(description))
            .Argument("Events", FormatStringList(GetWebhookEvents(attribute).Distinct(StringComparer.Ordinal)))
            .Argument("ContentTypeAliases", FormatStringList(contentTypeAliases))
            .OptionalArgument("Enabled", FormatLiteral(GetWebhookEnabled(attribute)), "true");
        var call = new ConstructorCall(_definitionTypeName)
            .Argument("Kind", _definitionKindTypeName + ".Webhook")
            .Argument("Alias", SymbolDisplay.FormatLiteral(alias, true))
            .Argument("Name", SymbolDisplay.FormatLiteral(name, true))
            .Argument("EditorAlias", "null")
            .Argument("Properties", "[]")
            .OptionalArgument("Webhook", settings);
        return new RegistryEntry("Webhook", alias, $"Declared by {definition.ToDisplayString()}", call);
    }

    private static void ReportWebhookProblems(
            SourceProductionContext context,
            ImmutableArray<INamedTypeSymbol> definitions) {
        var webhooks = definitions
            .Select(static definition => (Definition: definition, Attribute: FindWebhookAttribute(definition)))
            .Where(static webhook => webhook.Attribute is not null)
            .Select(static webhook => (webhook.Definition, Attribute: webhook.Attribute!))
            .ToArray();
        if (webhooks.Length == 0) {
            return;
        }

        void Report(INamedTypeSymbol definition, AttributeData attribute, string message) =>
            context.ReportDiagnostic(Diagnostic.Create(
                _invalidWebhook,
                attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation()
                    ?? definition.Locations.FirstOrDefault(),
                definition.Name,
                message));

        foreach (var (definition, attribute) in webhooks) {
            if (string.IsNullOrWhiteSpace(GetNameArgument(attribute))) {
                Report(definition, attribute, "the name must not be empty");
            }

            var alias = GetWebhookAlias(attribute);
            if (!_webhookAliasPattern.IsMatch(alias)) {
                Report(definition, attribute,
                    $"alias '{alias}' must start with a letter or digit and contain only letters, digits, '_' and '-', because it is part of its configuration key");
            }

            if (FindContentTypeAttribute(definition) is not null
                || FindAttribute(definition, _dataTypeAttributeMetadataName) is not null
                || FindLanguageAttribute(definition) is not null) {
                Report(definition, attribute, "a webhook class cannot also declare a content type, data type or language");
            }

            var events = GetWebhookEvents(attribute);
            if (events.Count == 0) {
                Report(definition, attribute, "set Events to at least one event, such as UmbracoWebhookEvents.ContentPublish");
                continue;
            }

            if (events.Any(static value => value.Length == 0)) {
                Report(definition, attribute, "an event alias must not be empty");
            }

            var known = events
                .Where(static value => _knownWebhookEvents.ContainsKey(value))
                .Select(static value => (Alias: value, Info: _knownWebhookEvents[value]))
                .ToArray();
            var eventTypes = known.Select(static value => value.Info.EventType).Distinct(StringComparer.Ordinal).ToArray();
            if (eventTypes.Length > 1) {
                Report(definition, attribute,
                    $"its events mix the event types {string.Join(", ", eventTypes)}; a webhook's events must share one type, so declare one webhook per type");
            }

            ReportWebhookContentTypeProblems(definitions, definition, attribute, known, Report);
        }

        foreach (var group in webhooks
            .Where(static webhook => GetWebhookAlias(webhook.Attribute).Length > 0)
            .GroupBy(static webhook => GetWebhookAlias(webhook.Attribute), StringComparer.OrdinalIgnoreCase)
            .Where(static group => group.Count() > 1)) {
            foreach (var (definition, attribute) in group) {
                Report(definition, attribute, $"alias '{group.Key}' is declared by more than one webhook");
            }
        }
    }

    private static void ReportWebhookContentTypeProblems(
            ImmutableArray<INamedTypeSymbol> definitions,
            INamedTypeSymbol definition,
            AttributeData attribute,
            IReadOnlyList<(string Alias, WebhookEventInfo Info)> knownEvents,
            Action<INamedTypeSymbol, AttributeData, string> report) {
        var contentTypes = GetWebhookContentTypes(attribute);
        if (contentTypes.Count == 0) {
            return;
        }

        foreach (var type in contentTypes) {
            // The content type must be synchronized too: a definition in this project, which the generator only
            // picks up when it is partial.
            if (type is not INamedTypeSymbol namedType
                || (FindDocumentTypeAttribute(namedType) is null && FindAttribute(namedType, _mediaTypeAttributeMetadataName) is null)
                || !definitions.Any(candidate => SymbolEqualityComparer.Default.Equals(candidate, namedType))) {
                report(definition, attribute,
                    $"ContentTypes entry '{type?.ToDisplayString() ?? "null"}' must be a partial class with [UCFDocument], [UCFElementType] or [UCFMedia] in this project");
            }
        }

        var unfiltered = knownEvents.Where(static value => !value.Info.SupportsContentTypes).Select(static value => value.Alias).ToArray();
        if (unfiltered.Length > 0) {
            report(definition, attribute,
                $"ContentTypes cannot be combined with {string.Join(", ", unfiltered)}, which cannot be limited to content types");
            return;
        }

        var eventType = knownEvents.Select(static value => value.Info.EventType).Distinct(StringComparer.Ordinal).ToArray();
        if (eventType.Length != 1) {
            return;
        }

        var isMedia = eventType[0] == "Media";
        foreach (var type in contentTypes.OfType<INamedTypeSymbol>()) {
            var typeIsMedia = FindAttribute(type, _mediaTypeAttributeMetadataName) is not null;
            var typeIsDocument = FindDocumentTypeAttribute(type) is not null;
            if ((isMedia && typeIsDocument) || (!isMedia && typeIsMedia)) {
                report(definition, attribute, isMedia
                    ? $"'{type.Name}' is not a media type; media events can only be limited to [UCFMedia] types"
                    : $"'{type.Name}' is a media type; {eventType[0].ToLowerInvariant()} events can only be limited to [UCFDocument] or [UCFElementType] types");
            }
        }
    }
}
