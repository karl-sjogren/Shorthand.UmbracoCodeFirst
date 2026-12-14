using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DuplicatePropertySortOrderCodeFixProvider)), Shared]
public sealed class DuplicatePropertySortOrderCodeFixProvider : CodeFixProvider {
    internal const string RenumberKey = nameof(DuplicatePropertySortOrderCodeFixProvider) + ".Renumber";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CodeFirstDiagnosticIds.DuplicatePropertySortOrder];

    public override FixAllProvider? GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context) {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if(root is null) {
            return;
        }

        foreach(var diagnostic in context.Diagnostics) {
            var group = await PropertySortOrderCodeFixHelpers.FindGroupAsync(context.Document, diagnostic, context.CancellationToken)
                .ConfigureAwait(false);
            if(group is null || !PropertySortOrderCodeFixHelpers.IsInDocument(group, root)) {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    PropertySortOrderCodeFixHelpers.RenumberTitle,
                    cancellationToken => PropertySortOrderCodeFixHelpers.RenumberAsync(context.Document, group, cancellationToken),
                    RenumberKey),
                diagnostic);
        }
    }
}
