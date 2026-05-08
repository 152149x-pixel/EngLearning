using EngLearning.Api.Contracts;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class AudioEndpoints
{
    public static IEndpointRouteBuilder MapAudioEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/audio")
            .WithTags("Audio")
            .WithMetadata(new RequireBearerAuthAttribute());

        group.MapGet("/settings", async (HttpContext httpContext, UserSpeechSettingsService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetAsync(user.Id, cancellationToken));
        })
        .WithSummary("Get current user's speech provider and voice settings");

        group.MapPut("/settings", async (HttpContext httpContext, SaveUserSpeechSettingsRequest request, UserSpeechSettingsService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SaveAsync(user.Id, request, cancellationToken));
        })
        .WithSummary("Save current user's speech provider and voice settings");

        group.MapPost("/speech", async (HttpContext httpContext, GenerateSpeechRequest request, GenerationJobService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GenerateSpeechLoggedAsync(user.Id, request, cancellationToken));
        })
        .WithSummary("Generate speech audio for article content, translation, or custom text");

        group.MapGet("/speech/{audioId:long}", async (HttpContext httpContext, long audioId, SpeechService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetSpeechAsync(user.Id, audioId, cancellationToken));
        })
        .WithSummary("Get metadata for a generated audio file");

        return endpoints;
    }
}
