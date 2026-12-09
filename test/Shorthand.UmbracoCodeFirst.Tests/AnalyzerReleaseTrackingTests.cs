using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Shorthand.UmbracoCodeFirst.Tests;

/// <summary>
/// Keeps the Notes column of the AnalyzerReleases files in step with the diagnostic descriptors. The Roslyn
/// release tracking analyzer only checks the id, category and severity, so a renamed title is not caught there.
/// </summary>
public partial class AnalyzerReleaseTrackingTests {
    private static readonly string _repositoryRoot = FindRepositoryRoot();

    public static TheoryData<string> Projects => [
        "Shorthand.UmbracoCodeFirst.Analyzers",
        "Shorthand.UmbracoCodeFirst.SourceGenerators",
    ];

    [Theory]
    [MemberData(nameof(Projects))]
    public void ReleaseFiles_EveryRule_MatchesItsDescriptorTitle(string project) {
        // Arrange
        var descriptors = GetDescriptors(Assembly.Load(project));
        var removed = ReadReleaseRules(project, removedRules: true).Select(rule => rule.Id).ToHashSet(StringComparer.Ordinal);
        var rules = ReadReleaseRules(project, removedRules: false).Where(rule => !removed.Contains(rule.Id)).ToList();

        // Act
        var mismatched = rules
            .Where(rule => !descriptors.TryGetValue(rule.Id, out var descriptor)
                || !string.Equals(descriptor.Title.ToString(), rule.Title, StringComparison.Ordinal))
            .Select(rule => descriptors.TryGetValue(rule.Id, out var descriptor)
                ? $"{rule.Id}: '{rule.Title}' should be '{descriptor.Title}'"
                : $"{rule.Id}: no descriptor")
            .ToList();
        var unlisted = descriptors.Keys
            .Where(id => rules.All(rule => rule.Id != id))
            .ToList();

        // Assert
        rules.ShouldNotBeEmpty();
        mismatched.ShouldBeEmpty();
        unlisted.ShouldBeEmpty();
    }

    // Analyzer descriptors come from SupportedDiagnostics; the generator reports its descriptors from static fields.
    private static Dictionary<string, DiagnosticDescriptor> GetDescriptors(Assembly assembly) {
        var types = assembly.GetTypes();
        var supported = types
            .Where(type => typeof(DiagnosticAnalyzer).IsAssignableFrom(type) && !type.IsAbstract)
            .SelectMany(type => ((DiagnosticAnalyzer)Activator.CreateInstance(type, nonPublic: true)!).SupportedDiagnostics);
        var fields = types
            .SelectMany(type => type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            .Where(field => field.FieldType == typeof(DiagnosticDescriptor))
            .Select(field => (DiagnosticDescriptor)field.GetValue(null)!);

        return supported.Concat(fields)
            .DistinctBy(descriptor => descriptor.Id)
            .ToDictionary(descriptor => descriptor.Id, StringComparer.Ordinal);
    }

    // A rule listed under a "Removed Rules" heading no longer has a descriptor, so it is checked separately from
    // the rules that are still reported.
    private static List<(string Id, string Title)> ReadReleaseRules(string project, bool removedRules) =>
        Directory.GetFiles(Path.Combine(_repositoryRoot, "src", project), "AnalyzerReleases.*.md")
            .SelectMany(file => SectionRegex().Split(File.ReadAllText(file)))
            .Where(section => section.StartsWith("Removed Rules", StringComparison.Ordinal) == removedRules)
            .SelectMany(section => RuleRegex().Matches(section))
            .Select(match => (match.Groups["id"].Value, match.Groups["title"].Value.Trim()))
            .ToList();

    private static string FindRepositoryRoot() {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while(directory is not null && !File.Exists(Path.Combine(directory.FullName, "Shorthand.UmbracoCodeFirst.slnx"))) {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Could not find the repository root.");
    }

    // Rule ID | Category | Severity | Notes
    [GeneratedRegex(@"^(?<id>UCF\d+)\s*\|[^|]*\|[^|]*\|(?<title>[^\r\n]*)", RegexOptions.Multiline)]
    private static partial Regex RuleRegex();

    // "### New Rules", "### Removed Rules", ...; the captured text after each heading starts with its title.
    [GeneratedRegex(@"^###\s+", RegexOptions.Multiline)]
    private static partial Regex SectionRegex();
}
