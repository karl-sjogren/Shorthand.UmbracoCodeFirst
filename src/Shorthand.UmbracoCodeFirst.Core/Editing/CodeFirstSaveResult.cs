namespace Shorthand.UmbracoCodeFirst.Editing;

/// <summary>The outcome of saving or publishing a writable model.</summary>
/// <param name="Success">Whether the content was saved (and published, when requested).</param>
/// <param name="Status">Umbraco's result type, such as <c>Success</c> or <c>FailedPublishContentInvalid</c>.</param>
/// <param name="Messages">Event messages and invalid property aliases reported by Umbraco.</param>
public sealed record CodeFirstSaveResult(bool Success, string Status, IReadOnlyList<string> Messages);
