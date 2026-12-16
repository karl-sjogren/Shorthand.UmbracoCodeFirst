using Shorthand.UmbracoCodeFirst.Contracts;

namespace Shorthand.UmbracoCodeFirst.Editing;

/// <summary>
/// Implemented by every generated <c>Writable</c> model so <see cref="ICodeFirstContentEditor"/> can find its
/// content type and create it. The members are implemented explicitly so they never clash with property names.
/// </summary>
public interface ICodeFirstWritable<TSelf>
        where TSelf : CodeFirstWritableContent, ICodeFirstWritable<TSelf> {
    static abstract string ContentTypeAlias { get; }

    static abstract bool IsElement { get; }

    static abstract TSelf Create(ICodeFirstContentValues values, string? culture);
}
