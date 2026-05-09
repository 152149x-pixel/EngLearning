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
            var ip = GetClientIp(httpContext);

            // 注册也受同一 IP 限流保护，防止批量注册
            if (rateLimiter.IsBlocked(ip))
            {
                var remaining = rateLimiter.GetRemainingLockout(ip);
                return Results.Json(new
                {
                    message = $"Too many failed attempts. Please try again after {FormatRemaining(remaining)}.",
                    status = StatusCodes.Status429TooManyRequests
                }, statusCode: StatusCodes.Status429TooManyRequests);
            }

            return Results.Ok(await userService.RegisterAsync(request, cancellationToken));
        })
        .WithSummary("Register a new user");

        group.MapPost("/login", async (HttpContext httpContext, LoginRequest request, UserService userService, LoginRateLimiter rateLimiter, CancellationToken cancellationToken) =>
        {
            var ip = GetClientIp(httpContext);

            // 检查该 IP 是否已被锁定
            if (rateLimiter.IsBlocked(ip))
            {
                var remaining = rateLimiter.GetRemainingLockout(ip);
                return Results.Json(new
                {
                    message = $"Too many failed login attempts. Please try again after {FormatRemaining(remaining)}.",
                    status = StatusCodes.Status429TooManyRequests
                }, statusCode: StatusCodes.Status429TooManyRequests);
            }

            try
            {
                var result = await userService.LoginAsync(request, cancellationToken);
                // 登录成功，清除失败记录
                rateLimiter.RecordSuccess(ip);
                return Results.Ok(result);
            }
            catch (AppException ex) when (ex.StatusCode == StatusCodes.Status401Unauthorized)
            {
                // 密码错误，记录失败
                rateLimiter.RecordFailure(ip);

                // 重新抛出，让全局异常处理器返回 401
                throw;
            }
        })
        .WithSummary("Login and get a bearer token");

        group.MapPost("/refresh", async (RefreshTokenRequest request, UserService userService, CancellationToken cancellationToken) =>
        {
            return Results.Ok(await userService.RefreshAsync(request.RefreshToken, cancellationToken));
        })
        .WithSummary("Refresh access token using a refresh token");

        group.MapPost("/logout", async (HttpContext httpContext, UserService userService, CancellationToken cancellationToken) =>
        {
            // RequireBearerAuthFilter 已经确保用户已认证
            var user = EndpointHelpers.GetUser(httpContext)!;
            var token = EndpointHelpers.ReadBearerToken(httpContext.Request)!;

            await userService.LogoutAsync(user.Id, token, cancellationToken);
            return Results.Ok(new { message = "Logged out." });
        })
        .WithSummary("Logout the current user")
        .WithMetadata(new RequireBearerAuthAttribute());

        group.MapGet("/me", (HttpContext httpContext) =>
        {
            // RequireBearerAuthFilter 已经确保用户已认证
            var user = EndpointHelpers.GetUser(httpContext)!;
            return Results.Ok(new UserProfileResponse(user.Id, user.Username, user.DisplayName));
        })
        .WithSummary("Get the current user profile")
        .WithMetadata(new RequireBearerAuthAttribute());

        return endpoints;
    }

    private static string GetClientIp(HttpContext context)
    {
        // 优先从反向代理头获取真实 IP
        var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            // X-Forwarded-For 可能包含多个 IP，取第一个（最接近客户端的）
            var firstIp = forwarded.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(firstIp))
            {
                return firstIp;
            }
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private static string FormatRemaining(TimeSpan? remaining)
    {
        if (remaining is null or { TotalSeconds: <= 0 })
            return "a moment";

        var minutes = (int)Math.Ceiling(remaining.Value.TotalMinutes);
        return minutes <= 1 ? "1 minute" : $"{minutes} minutes";
    }
}
