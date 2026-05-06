using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class StudyStatsEndpoints
{
    public static IEndpointRouteBuilder MapStudyStatsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/stats/daily", async (
            HttpContext httpContext,
            int? days,
            int? timezoneOffsetMinutes,
            StudyStatsService service,
            CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            var result = await service.GetDailyStatsAsync(
                user.Id,
                days ?? 30,
                timezoneOffsetMinutes ?? 480,
                cancellationToken);

            return Results.Ok(result);
        })
        .WithTags("Stats")
        .WithSummary("Get daily learning statistics")
        .WithMetadata(new RequireBearerAuthAttribute());

        return endpoints;
    }
}
