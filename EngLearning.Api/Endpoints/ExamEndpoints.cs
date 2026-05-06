using EngLearning.Api.Contracts;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class ExamEndpoints
{
    public static IEndpointRouteBuilder MapExamEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/exams")
            .WithTags("Exams")
            .WithMetadata(new RequireBearerAuthAttribute());

        group.MapPost("/daily", async (HttpContext httpContext, CreateDailyExamRequest request, ExamService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetOrCreateDailyExamAsync(user.Id, request, cancellationToken));
        })
        .WithSummary("Create or get today's daily exam");

        group.MapGet("/today", async (HttpContext httpContext, int? timezoneOffsetMinutes, ExamService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            var exam = await service.GetTodayExamAsync(user.Id, timezoneOffsetMinutes ?? 480, cancellationToken);
            return exam is null ? Results.NotFound(new { message = "No exam has been created for today." }) : Results.Ok(exam);
        })
        .WithSummary("Get today's daily exam if it exists");

        group.MapGet("/{examId:long}", async (HttpContext httpContext, long examId, ExamService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.GetExamAsync(user.Id, examId, cancellationToken));
        })
        .WithSummary("Get a specific exam");

        group.MapPost("/{examId:long}/submit", async (HttpContext httpContext, long examId, SubmitExamRequest request, ExamService service, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(await service.SubmitAsync(user.Id, examId, request, cancellationToken));
        })
        .WithSummary("Submit answers and score an exam");

        return endpoints;
    }
}
