using Shorthand.UmbracoCodeFirst.Contracts;

namespace Shorthand.UmbracoCodeFirst.Editing;

/// <summary>
/// Base class of the generated <c>Writable</c> models. Reads and writes the stored values of one content item
/// through <see cref="ICodeFirstContentValues"/>; save it with <see cref="ICodeFirstContentEditor"/>.
/// </summary>
public abstract class CodeFirstWritableContent {
    protected CodeFirstWritableContent(ICodeFirstContentValues values, string? culture) {
        Values = values;
        Culture = culture;
    }

    /// <summary>The stored values this model reads and writes.</summary>
    public ICodeFirstContentValues Values { get; }

    /// <summary>The culture that culture-variant properties and the name are read and written in.</summary>
    public string? Culture { get; }

    public Guid Key => Values.Key;

    /// <summary>The name, in <see cref="Culture"/> when the content type varies by culture.</summary>
    public string? Name {
        get => Values.GetName(Values.VariesByCulture ? GetRequiredCulture("the name") : null);
        set => Values.SetName(value, Values.VariesByCulture ? GetRequiredCulture("the name") : null);
    }

    protected T? GetValue<T>(string alias, bool variesByCulture) =>
        Values.GetValue<T>(alias, variesByCulture ? GetRequiredCulture(alias) : null, null);

    protected T? GetValue<T>(string alias, string? culture, string? segment) =>
        Values.GetValue<T>(alias, culture, segment);

    protected void SetValue(string alias, object? value, bool variesByCulture) =>
        Values.SetValue(alias, value, variesByCulture ? GetRequiredCulture(alias) : null, null);

    protected void SetValue(string alias, object? value, string? culture, string? segment) =>
        Values.SetValue(alias, value, culture, segment);

    // A property can't return a failure, and writing a variant value without a culture is a programming error,
    // so this throws with a clearer message than Umbraco would.
    private string GetRequiredCulture(string target) {
        if(Culture is null) {
            throw new InvalidOperationException(
                $"Cannot access {target} on '{Values.ContentTypeAlias}' without a culture because it varies by culture. "
                + "Pass a culture when getting or creating the writable model, or use the overload that takes one.");
        }

        return Culture;
    }
}
