using EngLearning.Api.Contracts;
using EngLearning.Api.Models;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Security;
using EngLearning.Api.Services;

namespace EngLearning.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", async (HttpContext httpContext, RegisterRequest request, UserService userService, LoginRateLimiter rateLimiter, CancellationToken cancellationToken) =>
        {
            var ip = EndpointHelpers.GetClientIp(httpContext);

            if (await rateLimiter.IsBlockedAsync(ip, cancellationToken))
            {
                var remaining = await rateLimiter.GetRemainingLockoutAsync(ip, cancellationToken);
                return Results.Json(new
                {
                    message = $"Too many attempts. Please try again after {FormatRemaining(remaining)}.",
                    status = StatusCodes.Status429TooManyRequests
                }, statusCode: StatusCodes.Status429TooManyRequests);
            }

            var result = await userService.RegisterAsync(request, cancellationToken);
            EndpointHelpers.SetAuthCookies(httpContext.Response, result.AccessToken, result.AccessTokenExpiresAt, result.RefreshToken, result.RefreshTokenExpiresAt);
            return Results.Ok(new AuthPublicResponse(result.AccessTokenExpiresAt, result.RefreshTokenExpiresAt, result.User));
        })
        .WithSummary("Register a new user");

        group.MapPost("/login", async (HttpContext httpContext, LoginRequest request, UserService userService, LoginRateLimiter rateLimiter, CancellationToken cancellationToken) =>
        {
            var ip = EndpointHelpers.GetClientIp(httpContext);

            if (await rateLimiter.IsBlockedAsync(ip, cancellationToken))
            {
                var remaining = await rateLimiter.GetRemainingLockoutAsync(ip, cancellationToken);
                return Results.Json(new
                {
                    message = $"Too many failed login attempts. Please try again after {FormatRemaining(remaining)}.",
                    status = StatusCodes.Status429TooManyRequests
                }, statusCode: StatusCodes.Status429TooManyRequests);
            }

            try
            {
                var result = await userService.LoginAsync(request, cancellationToken);
                await rateLimiter.RecordSuccessAsync(ip, cancellationToken);
                EndpointHelpers.SetAuthCookies(httpContext.Response, result.AccessToken, result.AccessTokenExpiresAt, result.RefreshToken, result.RefreshTokenExpiresAt);
                return Results.Ok(new AuthPublicResponse(result.AccessTokenExpiresAt, result.RefreshTokenExpiresAt, result.User));
            }
            catch (AppException ex) when (ex.StatusCode == StatusCodes.Status401Unauthorized)
            {
                await rateLimiter.RecordFailureAsync(ip, cancellationToken);
                throw;
            }
        })
        .WithSummary("Login and get auth cookies");

        group.MapPost("/refresh", async (HttpContext httpContext, UserService userService, CancellationToken cancellationToken) =>
        {
            // 从 httpOnly cookie 读取 refresh token
            var refreshToken = httpContext.Request.Cookies[EndpointHelpers.RefreshTokenCookieName];
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                return EndpointHelpers.Unauthorized();
            }

            var result = await userService.RefreshAsync(refreshToken, cancellationToken);
            EndpointHelpers.SetAuthCookies(httpContext.Response, result.AccessToken, result.AccessTokenExpiresAt, result.RefreshToken, result.RefreshTokenExpiresAt);
            return Results.Ok(new AuthPublicResponse(result.AccessTokenExpiresAt, result.RefreshTokenExpiresAt, result.User));
        })
        .WithSummary("Refresh session using refresh token cookie");

        group.MapPost("/logout", async (HttpContext httpContext, UserService userService, CancellationToken cancellationToken) =>
        {
            var user = EndpointHelpers.GetUser(httpContext)!;
            var token = EndpointHelpers.ReadAccessToken(httpContext.Request);

            if (!string.IsNullOrWhiteSpace(token))
            {
                await userService.LogoutAsync(user.Id, token, cancellationToken);
            }

            EndpointHelpers.ClearAuthCookies(httpContext.Response);
            return Results.Ok(new { message = "Logged out." });
        })
        .WithSummary("Logout and clear auth cookies")
        .WithMetadata(new RequireBearerAuthAttribute());

        group.MapGet("/me", (HttpContext httpContext) =>
        {
            var user = EndpointHelpers.GetUser(httpContext)!;
            return Results.Ok(new UserProfileResponse(user.Id, user.Username, user.DisplayName));
        })
        .WithSummary("Get the current user profile")
        .WithMetadata(new RequireBearerAuthAttribute());

        return endpoints;
    }

    private static string FormatRemaining(TimeSpan? remaining)
    {
        if (remaining is null or { TotalSeconds: <= 0 })
            return "a moment";

        var minutes = (int)Math.Ceiling(remaining.Value.TotalMinutes);
        return minutes <= 1 ? "1 minute" : $"{minutes} minutes";
    }
}
