using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RepeatedValidationCodeFixProvider)), Shared]
public sealed class RepeatedValidationCodeFixProvider : CodeFixProvider {
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CodeFirstDiagnosticIds.DuplicateValidation];

    public override FixAllProvider? GetFixAllProvider() => null;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context) {
        var diagnostic = context.Diagnostics.FirstOrDefault();
        if(diagnostic is null) {
            return;
        }

        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        var attribute = root?.FindNode(diagnostic.Location.SourceSpan)
            .FirstAncestorOrSelf<AttributeSyntax>();
        if(attribute is null) {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if(semanticModel is null || !TryGetValidationInfo(semanticModel, attribute, out var validation)) {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                "Create shared validation attribute",
                cancellationToken => CodeFixHelpers.ApplyAttributeRefactoringAsync(
                    context.Document,
                    validation.GeneratedName,
                    validation.GeneratedSource,
                    validation.ContainingType,
                    validation.MatchingAttributes,
                    "Shorthand.UmbracoCodeFirst.Attributes",
                    cancellationToken),
                nameof(RepeatedValidationCodeFixProvider)),
            diagnostic);
    }

    private static bool TryGetValidationInfo(
            SemanticModel semanticModel,
            AttributeSyntax attribute,
            out ValidationInfo validation) {
        validation = null!;
        var attributeType = semanticModel.GetTypeInfo(attribute).Type as INamedTypeSymbol;
        if(attributeType is null) {
            return false;
        }

        var attributeName = attributeType.Name;
        var baseTypeName = attributeType.BaseType?.Name;
        if(attributeName != "UCFValidationAttribute" && baseTypeName != "UCFValidationAttribute") {
            return false;
        }

        if(attribute.ArgumentList is null || attribute.ArgumentList.Arguments.Count == 0) {
            return false;
        }

        var arguments = attribute.ArgumentList.Arguments;
        var expressionArgument = arguments[0];
        var expressionValue = semanticModel.GetConstantValue(expressionArgument.Expression);
        if(!expressionValue.HasValue || expressionValue.Value is not string expression) {
            return false;
        }

        string message = string.Empty;
        if(arguments.Count > 1) {
            var messageValue = semanticModel.GetConstantValue(arguments[1].Expression);
            if(messageValue.HasValue && messageValue.Value is string msg) {
                message = msg;
            }
        }

        var generatedName = GenerateValidationClassName(expression, message);
        if(generatedName == "ValidationAttribute") {
            return false;
        }

        var containingType = attribute.FirstAncestorOrSelf<TypeDeclarationSyntax>();
        if(containingType is null) {
            return false;
        }

        var matchingAttributes = containingType
            .DescendantNodes()
            .OfType<AttributeSyntax>()
            .Where(candidate => IsMatchingValidation(semanticModel, candidate, expression, message))
            .ToImmutableArray();
        if(matchingAttributes.Length < 2) {
            return false;
        }

        var escapedExpression = CodeFixHelpers.EscapeStringLiteral(expression);
        var escapedMessage = CodeFixHelpers.EscapeStringLiteral(message);
        var constructorCall = string.IsNullOrEmpty(message)
            ? $"\"{escapedExpression}\""
            : $"\"{escapedExpression}\", \"{escapedMessage}\"";
        var source = $$"""
            [global::System.AttributeUsage(global::System.AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
            public sealed class {{generatedName}} : UCFValidationAttribute {
                public {{generatedName}}() : base({{constructorCall}}) {
                }
            }
            """;

        validation = new ValidationInfo(
            generatedName,
            source,
            containingType,
            matchingAttributes);
        return true;
    }

    private static bool IsMatchingValidation(
            SemanticModel semanticModel,
            AttributeSyntax candidate,
            string expectedExpression,
            string expectedMessage) {
        var candidateType = semanticModel.GetTypeInfo(candidate).Type as INamedTypeSymbol;
        if(candidateType is null) {
            return false;
        }

        var typeName = candidateType.Name;
        var baseTypeName = candidateType.BaseType?.Name;
        if(typeName != "UCFValidationAttribute" && baseTypeName != "UCFValidationAttribute") {
            return false;
        }

        if(candidate.ArgumentList is null || candidate.ArgumentList.Arguments.Count == 0) {
            return false;
        }

        var expressionValue = semanticModel.GetConstantValue(candidate.ArgumentList.Arguments[0].Expression);
        if(!expressionValue.HasValue || expressionValue.Value is not string expression) {
            return false;
        }

        if(expression != expectedExpression) {
            return false;
        }

        string message = string.Empty;
        if(candidate.ArgumentList.Arguments.Count > 1) {
            var messageValue = semanticModel.GetConstantValue(candidate.ArgumentList.Arguments[1].Expression);
            if(messageValue.HasValue && messageValue.Value is string msg) {
                message = msg;
            }
        }

        return message == expectedMessage;
    }

    private static string GenerateValidationClassName(string expression, string message) {
        var source = !string.IsNullOrEmpty(message) ? message : expression;
        return CodeFixHelpers.ToPascalIdentifier(source, "Custom") + "ValidationAttribute";
    }

    private sealed class ValidationInfo {
        public string GeneratedName { get; }
        public string GeneratedSource { get; }
        public TypeDeclarationSyntax ContainingType { get; }
        public ImmutableArray<AttributeSyntax> MatchingAttributes { get; }

        public ValidationInfo(
                string generatedName,
                string generatedSource,
                TypeDeclarationSyntax containingType,
                ImmutableArray<AttributeSyntax> matchingAttributes) {
            GeneratedName = generatedName;
            GeneratedSource = generatedSource;
            ContainingType = containingType;
            MatchingAttributes = matchingAttributes;
        }
    }
}
