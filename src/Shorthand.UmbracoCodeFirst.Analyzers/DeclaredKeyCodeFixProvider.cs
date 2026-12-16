using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>Replaces an invalid (UCF156) or duplicated (UCF157) <c>Key</c> with a newly generated GUID.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DeclaredKeyCodeFixProvider)), Shared]
public sealed class DeclaredKeyCodeFixProvider : CodeFixProvider {
    internal const string GenerateKeyKey = nameof(DeclaredKeyCodeFixProvider) + ".GenerateKey";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CodeFirstDiagnosticIds.InvalidKey, CodeFirstDiagnosticIds.DuplicateKey];

    // Lets tests replace the random key with a known one.
    internal static Func<Guid> CreateKey { get; set; } = Guid.NewGuid;

    // Fixing every UCF157 at once would also change the key of the declaration that is already deployed
    // with it, so each duplicate is fixed on its own.
    public override FixAllProvider? GetFixAllProvider() => null;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context) {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if(root is null) {
            return;
        }

        foreach(var diagnostic in context.Diagnostics) {
            var argument = FindKeyArgument(root.FindNode(diagnostic.Location.SourceSpan));
            if(argument is null) {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    "Generate a new key",
                    _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(
                        argument.Expression,
                        SyntaxFactory.LiteralExpression(
                                SyntaxKind.StringLiteralExpression,
                                SyntaxFactory.Literal(CreateKey().ToString("D")))
                            .WithTriviaFrom(argument.Expression)))),
                    GenerateKeyKey),
                diagnostic);
        }
    }

    // The diagnostic is on the key's value, or on the whole attribute when the value could not be located.
    private static AttributeArgumentSyntax? FindKeyArgument(SyntaxNode node) {
        var argument = node.FirstAncestorOrSelf<AttributeArgumentSyntax>();
        if(argument?.NameEquals?.Name.Identifier.ValueText == "Key") {
            return argument;
        }

        return node.FirstAncestorOrSelf<AttributeSyntax>()?
            .ArgumentList?
            .Arguments
            .FirstOrDefault(static candidate => candidate.NameEquals?.Name.Identifier.ValueText == "Key");
    }
}
