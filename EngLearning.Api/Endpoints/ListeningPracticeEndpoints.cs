using EngLearning.Api.Contracts;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class ListeningPracticeEndpoints
{
    public static IEndpointRouteBuilder MapListeningPracticeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/listening-practices")
            .WithTags("Listening Practices")
            .WithMetadata(new RequireBearerAuthAttribute());

        group.MapPost("/generate", async (
            HttpContext httpContext,
            GenerateListeningPracticeRequest request,
            GenerationJobService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GenerateListeningPracticeLoggedAsync(user.Id, request, cancellationToken));
        })
        .WithSummary("Generate listening material, speech audio, and optional questions");

        group.MapGet("/", async (
            HttpContext httpContext,
            int? limit,
            ListeningPracticeService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetListAsync(user.Id, limit ?? 50, cancellationToken));
        })
        .WithSummary("List generated listening practices");

        group.MapGet("/{listeningId:long}", async (
            HttpContext httpContext,
            long listeningId,
            ListeningPracticeService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetAsync(user.Id, listeningId, cancellationToken));
        })
        .WithSummary("Get a listening practice");

        group.MapPost("/{listeningId:long}/submit", async (
            HttpContext httpContext,
            long listeningId,
            SubmitListeningPracticeRequest request,
            ListeningPracticeService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SubmitAsync(user.Id, listeningId, request, cancellationToken));
        })
        .WithSummary("Submit listening answers and score them");

        group.MapDelete("/{listeningId:long}", async (
            HttpContext httpContext,
            long listeningId,
            ListeningPracticeService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            await service.DeleteAsync(user.Id, listeningId, cancellationToken);
            return Results.NoContent();
        })
        .WithSummary("Delete a generated listening practice");

        return endpoints;
    }
}
