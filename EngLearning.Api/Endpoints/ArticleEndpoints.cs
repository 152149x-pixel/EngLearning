using EngLearning.Api.Contracts;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class ArticleEndpoints
{
    public static IEndpointRouteBuilder MapArticleEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/articles")
            .WithTags("Articles")
            .WithMetadata(new RequireBearerAuthAttribute());

        group.MapGet("/", async (HttpContext httpContext, ArticleService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetArticlesAsync(user.Id, cancellationToken));
        })
        .WithSummary("List generated articles");

        group.MapGet("/{articleId:long}", async (HttpContext httpContext, long articleId, ArticleService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetArticleAsync(user.Id, articleId, cancellationToken));
        })
        .WithSummary("Get article details with translation and sentence analysis");

        group.MapPost("/generate", async (HttpContext httpContext, GenerateArticleRequest request, GenerationJobService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GenerateArticlePreviewLoggedAsync(user.Id, request, cancellationToken));
        })
        .WithSummary("Preview a short article, dialogue, or both from previously drawn words without saving");

        group.MapPost("/save", async (HttpContext httpContext, SaveGeneratedArticleRequest request, ArticleService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SaveGeneratedAsync(user.Id, request, cancellationToken));
        })
        .WithSummary("Save an approved generated article preview");

        group.MapDelete("/{articleId:long}", async (HttpContext httpContext, long articleId, ArticleService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            await service.DeleteAsync(user.Id, articleId, cancellationToken);
            return Results.NoContent();
        })
        .WithSummary("Delete a generated article");

        return endpoints;
    }
}
