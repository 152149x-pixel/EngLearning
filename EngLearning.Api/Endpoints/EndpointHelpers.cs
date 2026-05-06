using EngLearning.Api.Models;

namespace EngLearning.Api.Endpoints;

public static class EndpointHelpers
{
    public const string AuthenticatedUserKey = "authenticated-user";

    public static string? ReadBearerToken(HttpRequest request)
    {
        var authorization = request.Headers.Authorization.ToString();
        if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return authorization["Bearer ".Length..].Trim();
        }

        return null;
    }

    public static AuthenticatedUser? GetUser(HttpContext context)
    {
        return context.Items.TryGetValue(AuthenticatedUserKey, out var user) ? user as AuthenticatedUser : null;
    }

    public static bool TryGetUser(HttpContext context, out AuthenticatedUser user)
    {
        var currentUser = GetUser(context);
        user = currentUser!;
        return currentUser is not null;
    }

    public static IResult Unauthorized()
    {
        return Results.Json(new { message = "Authentication required." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    public static object ToProblemPayload(Exception exception)
    {
        if (exception is AppException appException)
        {
            return new
            {
                message = appException.Message,
                status = appException.StatusCode
            };
        }

        return new
        {
            message = "Unexpected server error.",
            status = StatusCodes.Status500InternalServerError
        };
    }
}
