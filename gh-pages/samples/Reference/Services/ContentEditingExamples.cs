using MyProject.Models;
using Shorthand.UmbracoCodeFirst.Backoffice.Extensions;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Editing;

namespace MyProject.Services;

// <snippet:content-editor>
public sealed class ArticleImport {
    private readonly ICodeFirstContentEditor _editor;

    public ArticleImport(ICodeFirstContentEditor editor) {
        _editor = editor;
    }

    // Creates an article under a parent and publishes it in English.
    public CodeFirstSaveResult? Import(Guid parentKey, string title, DateTime publishDate) {
        var article = _editor.Create<ArticlePage.Writable>(title, parentKey, "en-US");
        if(article is null) {
            return null;
        }

        // Title varies by culture, so it is written in "en-US"; PublishDate is invariant.
        article.Title = title;
        article.PublishDate = publishDate;
        article.SetTitle($"{title} (sv)", "sv-SE");

        return _editor.SaveAndPublish(article);
    }

    // Updates an existing article; Get returns null when the key is not an Article Page.
    public CodeFirstSaveResult? Retitle(ArticlePage published, string title) {
        var article = _editor.Get<ArticlePage.Writable>(published, "en-US");
        if(article is null) {
            return null;
        }

        // SaveValidated checks mandatory and regex rules and saves only a valid article.
        article.Title = title;
        return _editor.SaveValidated(article);
    }
}
// </snippet:content-editor>
