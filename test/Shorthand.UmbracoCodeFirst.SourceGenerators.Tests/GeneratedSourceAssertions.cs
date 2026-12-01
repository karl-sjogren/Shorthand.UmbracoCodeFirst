namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

internal static class GeneratedSourceAssertions {
    /// <summary>
    /// Asserts that generated source contains a (possibly multi-line) snippet, ignoring line
    /// endings and the indentation of each line.
    /// </summary>
    public static void ShouldContainCode(this string actual, string expected) =>
        NormalizeLines(actual).ShouldContain(NormalizeLines(expected));

    private static string NormalizeLines(string value) =>
        string.Join("\n", value.ReplaceLineEndings("\n").Split('\n').Select(static line => line.Trim()));

    /// <summary>
    /// Splits the generated registry source into one chunk per definition entry. Each entry
    /// starts with its <c>// [index]</c> comment.
    /// </summary>
    public static string[] GetRegistryEntries(string registrySource) =>
        registrySource.ReplaceLineEndings("\n")
            .Split("        // [", StringSplitOptions.None)
            .Skip(1)
            .ToArray();
}
