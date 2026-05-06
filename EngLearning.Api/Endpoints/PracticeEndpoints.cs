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

        group.MapPost("/generate", async (HttpContext httpContext, GenerateAiPracticeRequest request, AiPracticeService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GenerateAsync(user.Id, request, cancellationToken));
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

        group.MapPost("/{practiceId:long}/submit", async (HttpContext httpContext, long practiceId, SubmitAiPracticeRequest request, AiPracticeService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SubmitAsync(user.Id, practiceId, request, cancellationToken));
        })
        .WithSummary("Submit a practice, score it, and return explanations");

        return endpoints;
    }
}
