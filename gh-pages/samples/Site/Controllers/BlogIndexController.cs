// <snippet:blog-index-controller>
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using MySite.Models.Documents;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Web.Common.Controllers;

namespace MySite.Controllers;

// Umbraco routes requests for "blogIndex" pages here because the controller is named after the
// Document Type alias. BlogIndex.ModelTypeAlias holds that alias.
public sealed class BlogIndexController : RenderController {
    private readonly INavigationQueryService _navigationQueryService;
    private readonly IPublishedStatusFilteringService _publishedStatusFilteringService;

    public BlogIndexController(
            ILogger<BlogIndexController> logger,
            ICompositeViewEngine compositeViewEngine,
            IUmbracoContextAccessor umbracoContextAccessor,
            INavigationQueryService navigationQueryService,
            IPublishedStatusFilteringService publishedStatusFilteringService)
        : base(logger, compositeViewEngine, umbracoContextAccessor) {
        _navigationQueryService = navigationQueryService;
        _publishedStatusFilteringService = publishedStatusFilteringService;
    }

    public override IActionResult Index() {
        // CurrentPage is an instance of the generated model for the requested page.
        if(CurrentPage is not BlogIndex blogIndex) {
            return NotFound();
        }

        var posts = blogIndex
            .Children<BlogPost>(_navigationQueryService, _publishedStatusFilteringService)
            .Where(post => !post.HideFromListing)
            .OrderByDescending(post => post.PublishDate)
            .ToList();

        return CurrentTemplate(new BlogIndexViewModel(blogIndex, posts));
    }
}

public sealed class BlogIndexViewModel : ContentModel {
    public BlogIndex Page { get; }

    public IReadOnlyList<BlogPost> Posts { get; }

    public BlogIndexViewModel(BlogIndex page, IReadOnlyList<BlogPost> posts) : base((Umbraco.Cms.Core.Models.PublishedContent.IPublishedContent?)page) {
        Page = page;
        Posts = posts;
    }
}
// </snippet:blog-index-controller>
