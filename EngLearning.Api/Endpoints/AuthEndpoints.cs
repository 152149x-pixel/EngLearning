using EngLearning.Api.Contracts;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", async (RegisterRequest request, UserService userService, CancellationToken cancellationToken) =>
        {
            return Results.Ok(await userService.RegisterAsync(request, cancellationToken));
        })
        .WithSummary("Register a new user");

        group.MapPost("/login", async (LoginRequest request, UserService userService, CancellationToken cancellationToken) =>
        {
            return Results.Ok(await userService.LoginAsync(request, cancellationToken));
        })
        .WithSummary("Login and get a bearer token");

        group.MapPost("/logout", async (HttpContext httpContext, UserService userService, CancellationToken cancellationToken) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            var token = EndpointHelpers.ReadBearerToken(httpContext.Request);
            if (string.IsNullOrWhiteSpace(token))
            {
                return EndpointHelpers.Unauthorized();
            }

            await userService.LogoutAsync(user.Id, token, cancellationToken);
            return Results.Ok(new { message = "Logged out." });
        })
        .WithSummary("Logout the current user")
        .WithMetadata(new RequireBearerAuthAttribute());

        group.MapGet("/me", (HttpContext httpContext) =>
        {
            if (!EndpointHelpers.TryGetUser(httpContext, out var user))
            {
                return EndpointHelpers.Unauthorized();
            }

            return Results.Ok(new UserProfileResponse(user.Id, user.Username, user.DisplayName));
        })
        .WithSummary("Get the current user profile")
        .WithMetadata(new RequireBearerAuthAttribute());

        return endpoints;
    }
}
