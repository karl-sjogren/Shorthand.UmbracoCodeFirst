namespace Shorthand.UmbracoCodeFirst;

/// <summary>
/// Shared constants for code-first diagnostic infrastructure.
/// </summary>
/// <remarks>
/// This file is shared between the Analyzers and SourceGenerators projects via linked compilation.
/// </remarks>
internal static class CodeFirstDiagnosticConstants {
    /// <summary>
    /// Base URL for diagnostic documentation on the documentation site (gh-pages/docs/analyzers).
    /// </summary>
    internal const string DocumentationBaseUrl =
        "https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/docs/analyzers";

    /// <summary>
    /// Returns the documentation page for a diagnostic, e.g. <c>.../docs/analyzers/ucf100</c> for UCF100.
    /// </summary>
    internal static string HelpLinkUri(string diagnosticId) =>
        DocumentationBaseUrl + "/" + diagnosticId.ToLowerInvariant();

    /// <summary>
    /// The UCF135 diagnostic property that names why a declaration class is unsupported; one of the
    /// <c>UnsupportedDeclaration*</c> values below.
    /// </summary>
    internal const string UnsupportedDeclarationReasonProperty = "Reason";

    internal const string UnsupportedDeclarationNotPublic = "NotPublic";

    internal const string UnsupportedDeclarationFileLocal = "FileLocal";

    internal const string UnsupportedDeclarationNested = "Nested";

    internal const string UnsupportedDeclarationGeneric = "Generic";
}
