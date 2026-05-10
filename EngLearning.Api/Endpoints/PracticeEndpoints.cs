using EngLearning.Api.Contracts;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class PracticeEndpoints
{
    public static IEndpointRouteBuilder MapPracticeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/practices")
            .WithTags("Practices")
            .WithMetadata(new RequireBearerAuthAttribute());

        group.MapPost("/generate", async (HttpContext httpContext, GenerateAiPracticeRequest request, GenerationJobService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GenerateAiPracticeLoggedAsync(user.Id, request, cancellationToken));
        })
        .WithSummary("Generate an AI reading comprehension or cloze practice");

        group.MapGet("/", async (HttpContext httpContext, string? practiceType, string? status, int? limit, AiPracticeService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetListAsync(user.Id, practiceType, status, limit ?? 50, cancellationToken));
        })
        .WithSummary("List recorded reading comprehension and cloze practices");

        group.MapGet("/{practiceId:long}", async (HttpContext httpContext, long practiceId, AiPracticeService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetAsync(user.Id, practiceId, cancellationToken));
        })
        .WithSummary("Get a generated practice");

        group.MapPost("/{practiceId:long}/submit", async (HttpContext httpContext, long practiceId, SubmitAiPracticeRequest request, GenerationJobService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SubmitAiPracticeLoggedAsync(user.Id, practiceId, request, cancellationToken));
        })
        .WithSummary("Submit a practice, score it, and return explanations");

        group.MapDelete("/{practiceId:long}", async (HttpContext httpContext, long practiceId, AiPracticeService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            await service.DeleteAsync(user.Id, practiceId, cancellationToken);
            return Results.NoContent();
        })
        .WithSummary("Delete a generated practice");

        group.MapGet("/current-affairs/today", async (HttpContext httpContext, CurrentAffairsReadingService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out _))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetTodayAsync(cancellationToken));
        })
        .WithSummary("Get today's auto-generated current-affairs reading practice");

        group.MapGet("/current-affairs/today/list", async (HttpContext httpContext, CurrentAffairsReadingService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out _))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetTodayListAsync(cancellationToken));
        })
        .WithSummary("Get today's auto-generated current-affairs reading practices");

        group.MapPost("/current-affairs/today/submit", async (HttpContext httpContext, SubmitCurrentAffairsReadingRequest request, CurrentAffairsReadingService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out _))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SubmitTodayAsync(request, cancellationToken));
        })
        .WithSummary("Score today's current-affairs reading practice");

        group.MapPost("/current-affairs/{readingId:long}/submit", async (HttpContext httpContext, long readingId, SubmitCurrentAffairsReadingRequest request, CurrentAffairsReadingService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out _))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SubmitAsync(readingId, request, cancellationToken));
        })
        .WithSummary("Score a selected current-affairs reading practice");

        return endpoints;
    }
}
