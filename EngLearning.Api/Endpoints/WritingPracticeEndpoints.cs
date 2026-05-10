using EngLearning.Api.Contracts;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class WritingPracticeEndpoints
{
    public static IEndpointRouteBuilder MapWritingPracticeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/writing-practices")
            .WithTags("Writing Practices")
            .WithMetadata(new RequireBearerAuthAttribute());

        group.MapPost("/generate", async (
            HttpContext httpContext,
            GenerateWritingPracticeRequest request,
            GenerationJobService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GenerateWritingPracticeLoggedAsync(user.Id, request, cancellationToken));
        })
        .WithSummary("Generate a writing prompt, model essay, and analysis");

        group.MapGet("/", async (
            HttpContext httpContext,
            int? limit,
            WritingPracticeService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetListAsync(user.Id, limit ?? 50, cancellationToken));
        })
        .WithSummary("List generated writing practices");

        group.MapGet("/{writingId:long}", async (
            HttpContext httpContext,
            long writingId,
            WritingPracticeService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetAsync(user.Id, writingId, cancellationToken));
        })
        .WithSummary("Get a writing practice");

        group.MapPost("/{writingId:long}/submit", async (
            HttpContext httpContext,
            long writingId,
            SubmitWritingPracticeRequest request,
            GenerationJobService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SubmitWritingPracticeLoggedAsync(user.Id, writingId, request, cancellationToken));
        })
        .WithSummary("Submit an essay, score it, and mark errors");

        group.MapDelete("/{writingId:long}", async (
            HttpContext httpContext,
            long writingId,
            WritingPracticeService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            await service.DeleteAsync(user.Id, writingId, cancellationToken);
            return Results.NoContent();
        })
        .WithSummary("Delete a generated writing practice");

        return endpoints;
    }
}
