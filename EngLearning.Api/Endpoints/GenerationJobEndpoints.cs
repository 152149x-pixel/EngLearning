using EngLearning.Api.Contracts;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class GenerationJobEndpoints
{
    public static IEndpointRouteBuilder MapGenerationJobEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/generation-jobs")
            .WithTags("Generation Jobs")
            .WithMetadata(new RequireBearerAuthAttribute());

        group.MapPost("/article-preview", async (
            HttpContext httpContext,
            GenerateArticleRequest request,
            GenerationJobService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            var response = await service.EnqueueArticlePreviewAsync(user.Id, request, cancellationToken);
            return Results.Accepted($"/api/generation-jobs/{response.JobId}", response);
        })
        .WithSummary("Queue an article or dialogue preview generation job");

        group.MapPost("/ai-practice", async (
            HttpContext httpContext,
            GenerateAiPracticeRequest request,
            GenerationJobService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            var response = await service.EnqueueAiPracticeAsync(user.Id, request, cancellationToken);
            return Results.Accepted($"/api/generation-jobs/{response.JobId}", response);
        })
        .WithSummary("Queue a reading or cloze practice generation job");

        group.MapPost("/listening-practice", async (
            HttpContext httpContext,
            GenerateListeningPracticeRequest request,
            GenerationJobService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            var response = await service.EnqueueListeningPracticeAsync(user.Id, request, cancellationToken);
            return Results.Accepted($"/api/generation-jobs/{response.JobId}", response);
        })
        .WithSummary("Queue a listening material and audio generation job");

        group.MapPost("/writing-practice", async (
            HttpContext httpContext,
            GenerateWritingPracticeRequest request,
            GenerationJobService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            var response = await service.EnqueueWritingPracticeAsync(user.Id, request, cancellationToken);
            return Results.Accepted($"/api/generation-jobs/{response.JobId}", response);
        })
        .WithSummary("Queue a writing practice generation job");

        group.MapGet("/", async (
            HttpContext httpContext,
            string? jobType,
            string? status,
            int? limit,
            GenerationJobService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetListAsync(user.Id, jobType, status, limit ?? 50, cancellationToken));
        })
        .WithSummary("List current user's generation job logs");

        group.MapGet("/{jobId:long}", async (
            HttpContext httpContext,
            long jobId,
            bool? includePayload,
            GenerationJobService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetAsync(user.Id, jobId, includePayload ?? true, cancellationToken));
        })
        .WithSummary("Get a generation job log and result payload");

        return endpoints;
    }
}
