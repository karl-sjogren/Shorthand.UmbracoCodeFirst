using System.Linq.Expressions;
using System.Reflection;
using Shorthand.UmbracoCodeFirst.Attributes;

namespace Shorthand.UmbracoCodeFirst.Metadata;

public static class CodeFirstHelper<T> {
    public static string Alias<TProperty>(Expression<Func<T, TProperty>> selector) {
        ArgumentNullException.ThrowIfNull(selector);

        Expression body = selector.Body;
        while(body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion
            && (conversion.Type.IsAssignableFrom(conversion.Operand.Type)
                || Nullable.GetUnderlyingType(conversion.Type) == conversion.Operand.Type)) {
            body = conversion.Operand;
        }

        if(body is not MemberExpression { Member: PropertyInfo property } member
            || member.Expression != selector.Parameters[0]
            || property.GetIndexParameters().Length != 0
            || !IsCodeFirstProperty(property)) {
            throw new ArgumentException("Select a direct property marked with UCFProperty, or one generated from a composition.", nameof(selector));
        }

        var field = property.DeclaringType?
            .GetNestedType("PropertyAliases", BindingFlags.Public)
            ?.GetField(property.Name, BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        if(field is not { IsLiteral: true, FieldType: var fieldType }
            || fieldType != typeof(string)
            || field.GetRawConstantValue() is not string alias
            || string.IsNullOrWhiteSpace(alias)) {
            throw new InvalidOperationException(
                $"Property '{property.DeclaringType?.FullName}.{property.Name}' has no generated code-first property alias.");
        }

        return alias;
    }

    // A property declared with UCFProperty, or one the generator added to a composing model, which carries Umbraco's
    // ImplementPropertyType attribute instead. Matched by name because Core does not reference Umbraco.
    private static bool IsCodeFirstProperty(PropertyInfo property) =>
        property.GetCustomAttribute<UCFPropertyAttribute>(inherit: false) is not null
        || property.GetCustomAttributes(inherit: false).Any(static attribute =>
            attribute.GetType().FullName == "Umbraco.Cms.Infrastructure.ModelsBuilder.ImplementPropertyTypeAttribute");
}
