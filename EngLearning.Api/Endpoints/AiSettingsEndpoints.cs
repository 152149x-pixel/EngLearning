using EngLearning.Api.Contracts;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class AiSettingsEndpoints
{
    public static IEndpointRouteBuilder MapAiSettingsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/ai/settings")
            .WithTags("AI Settings")
            .WithMetadata(new RequireBearerAuthAttribute());

        group.MapGet("/", async (HttpContext httpContext, UserOpenAiSettingsService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetAsync(user.Id, cancellationToken));
        })
        .WithSummary("Get current user's OpenAI-compatible AI settings");

        group.MapPut("/", async (HttpContext httpContext, SaveUserOpenAiSettingsRequest request, UserOpenAiSettingsService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SaveAsync(user.Id, request, cancellationToken));
        })
        .WithSummary("Save current user's OpenAI-compatible AI settings");

        group.MapPost("/use-system", async (HttpContext httpContext, UserOpenAiSettingsService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.UseSystemAsync(user.Id, cancellationToken));
        })
        .WithSummary("Switch current user to the server-managed AI provider");

        group.MapPost("/test", async (HttpContext httpContext, TestAiModelRequest request, GenerationJobService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.TestAiModelLoggedAsync(user.Id, request, cancellationToken));
        })
        .WithSummary("Test official or personal AI settings with a short article generation request");

        return endpoints;
    }
}
