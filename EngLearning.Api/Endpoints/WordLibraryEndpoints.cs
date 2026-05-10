using EngLearning.Api.Contracts;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class WordLibraryEndpoints
{
    public static IEndpointRouteBuilder MapWordLibraryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var libraries = endpoints.MapGroup("/api/libraries")
            .WithTags("Libraries")
            .WithMetadata(new RequireBearerAuthAttribute());

        libraries.MapGet("/", async (HttpContext httpContext, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetLibrariesAsync(user.Id, cancellationToken));
        })
        .WithSummary("List imported word libraries for the current user");

        libraries.MapPost("/import", async (HttpContext httpContext, ImportWordLibrariesRequest? request, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            var payload = request ?? new ImportWordLibrariesRequest(null, false);
            return Results.Ok(await service.ImportFolderAsync(payload.DirectoryPath, payload.ReplaceExisting, cancellationToken));
        })
        .WithSummary("Import JSON word libraries from a folder");

        libraries.MapPost("/aggregate/rebuild", async (HttpContext httpContext, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.RebuildAggregateLibraryAsync(user.Id, cancellationToken));
        })
        .WithSummary("Rebuild the deduplicated aggregate word library");

        libraries.MapGet("/{libraryId:long}/words", async (HttpContext httpContext, long libraryId, string? q, int? offset, int? limit, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out _))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetLibraryWordsAsync(libraryId, q, offset ?? 0, limit ?? 100, cancellationToken));
        })
        .WithSummary("List all words in a library with search and paging");

        libraries.MapPost("/{libraryId:long}/draw", async (HttpContext httpContext, long libraryId, DrawWordsRequest request, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.DrawWordsAsync(user.Id, libraryId, request, cancellationToken));
        })
        .WithSummary("Draw new words from a library");

        libraries.MapPost("/{libraryId:long}/ai-select", async (HttpContext httpContext, long libraryId, AiSelectWordsRequest request, GenerationJobService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.PreviewAiSelectWordsLoggedAsync(user.Id, libraryId, request, cancellationToken));
        })
        .WithSummary("Preview AI-selected words with generated example sentences without saving");

        libraries.MapPost("/{libraryId:long}/ai-select/save", async (HttpContext httpContext, long libraryId, SaveAiSelectedWordsRequest request, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SaveAiSelectedWordsAsync(user.Id, libraryId, request, cancellationToken));
        })
        .WithSummary("Save AI-selected words after the user approves the preview");

        endpoints.MapGet("/api/words/drawn", async (HttpContext httpContext, long? libraryId, int? limit, string? day, int? timezoneOffsetMinutes, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetDrawnWordsAsync(user.Id, libraryId, limit ?? 100, day, timezoneOffsetMinutes ?? 0, cancellationToken));
        })
        .WithTags("Words")
        .WithSummary("List words already drawn by the current user")
        .WithMetadata(new RequireBearerAuthAttribute());

        endpoints.MapGet("/api/words/personal", async (HttpContext httpContext, string? sort, int? limit, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetPersonalWordsAsync(user.Id, sort, limit ?? 500, cancellationToken));
        })
        .WithTags("Words")
        .WithSummary("List all drawn words in the current user's personal word library")
        .WithMetadata(new RequireBearerAuthAttribute());

        endpoints.MapPost("/api/words/test", async (HttpContext httpContext, WordTestWordsRequest request, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetWordTestWordsAsync(user.Id, request, cancellationToken));
        })
        .WithTags("Words")
        .WithSummary("Create a shuffled word test from words drawn on selected dates")
        .WithMetadata(new RequireBearerAuthAttribute());

        endpoints.MapPost("/api/words/test/submit", async (HttpContext httpContext, WordTestSubmitRequest request, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SubmitWordTestRoundAsync(user.Id, request, cancellationToken));
        })
        .WithTags("Words")
        .WithSummary("Save one word-test round and update word error counts")
        .WithMetadata(new RequireBearerAuthAttribute());

        endpoints.MapGet("/api/words/search", async (HttpContext httpContext, string q, int? limit, WordLibraryService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SearchWordsAsync(q, limit ?? 20, cancellationToken));
        })
        .WithTags("Words")
        .WithSummary("Search words by English or Chinese")
        .WithMetadata(new RequireBearerAuthAttribute());

        return endpoints;
    }
}
