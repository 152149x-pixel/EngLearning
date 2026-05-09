using EngLearning.Api.Models;

namespace EngLearning.Api.Endpoints;

public static class EndpointHelpers
{
    public const string AuthenticatedUserKey = "authenticated-user";
    public const string AccessTokenCookieName = "access_token";
    public const string RefreshTokenCookieName = "refresh_token";
    public const string XsrfTokenCookieName = "XSRF-TOKEN";
    public const string XsrfHeaderName = "X-XSRF-TOKEN";

    /// <summary>
    /// 从 httpOnly cookie 或 Authorization header 中读取 access token。
    /// 优先使用 cookie（浏览器场景），fallback 到 Bearer header（API 客户端场景）。
    /// </summary>
    public static string? ReadAccessToken(HttpRequest request)
    {
        // 优先从 httpOnly cookie 读取
        if (request.Cookies.TryGetValue(AccessTokenCookieName, out var cookieToken) && !string.IsNullOrWhiteSpace(cookieToken))
        {
            return cookieToken;
        }

        // Fallback: Bearer header（兼容 API 客户端）
        return ReadBearerToken(request);
    }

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

    /// <summary>
    /// 设置认证 cookie（httpOnly + Secure + SameSite=Strict）。
    /// </summary>
    public static void SetAuthCookies(HttpResponse response, string accessToken, DateTimeOffset accessExpiresAt, string refreshToken, DateTimeOffset refreshExpiresAt)
    {
        var secureCookie = response.HttpContext.Request.IsHttps;
        var accessCookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = secureCookie,
            SameSite = SameSiteMode.Strict,
            Path = "/api",
            Expires = accessExpiresAt,
            IsEssential = true
        };

        var refreshCookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = secureCookie,
            SameSite = SameSiteMode.Strict,
            Path = "/api/auth/refresh",
            Expires = refreshExpiresAt,
            IsEssential = true
        };

        response.Cookies.Append(AccessTokenCookieName, accessToken, accessCookieOptions);
        response.Cookies.Append(RefreshTokenCookieName, refreshToken, refreshCookieOptions);

        // 设置 XSRF-TOKEN（非 httpOnly，前端 JS 可读取并放入请求头）
        var xsrfCookieOptions = new CookieOptions
        {
            HttpOnly = false,
            Secure = secureCookie,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = refreshExpiresAt,
            IsEssential = true
        };
        response.Cookies.Append(XsrfTokenCookieName, Guid.NewGuid().ToString("N"), xsrfCookieOptions);
    }

    /// <summary>
    /// 清除认证 cookie。
    /// </summary>
    public static void ClearAuthCookies(HttpResponse response)
    {
        response.Cookies.Delete(AccessTokenCookieName, new CookieOptions { Path = "/api" });
        response.Cookies.Delete(RefreshTokenCookieName, new CookieOptions { Path = "/api/auth/refresh" });
        response.Cookies.Delete(XsrfTokenCookieName, new CookieOptions { Path = "/" });
    }

    /// <summary>
    /// 验证 XSRF token（double-submit cookie 模式）。
    /// 仅对使用 cookie 认证的请求验证（Bearer header 请求不需要）。
    /// </summary>
    public static bool ValidateXsrfToken(HttpRequest request)
    {
        // 如果请求使用 Bearer header 认证，不需要 XSRF 验证
        var authorization = request.Headers.Authorization.ToString();
        if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // GET/HEAD/OPTIONS 请求不需要 XSRF 验证
        var method = request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
        {
            return true;
        }

        // 对使用 cookie 的状态变更请求，验证 XSRF token
        if (!request.Cookies.TryGetValue(XsrfTokenCookieName, out var cookieXsrf) || string.IsNullOrWhiteSpace(cookieXsrf))
        {
            return true; // 没有 XSRF cookie 说明未登录，让后续认证逻辑处理
        }

        var headerXsrf = request.Headers[XsrfHeaderName].FirstOrDefault();
        return !string.IsNullOrWhiteSpace(headerXsrf) && string.Equals(cookieXsrf, headerXsrf, StringComparison.Ordinal);
    }

    /// <summary>
    /// 获取客户端 IP，仅在配置了可信代理时信任 X-Forwarded-For。
    /// </summary>
    public static string GetClientIp(HttpContext context)
    {
        // 仅当请求来自 loopback（反向代理通常部署在同一机器或内网）时信任 X-Forwarded-For
        var remoteIp = context.Connection.RemoteIpAddress;
        if (remoteIp is not null && (remoteIp.IsIPv6LinkLocal || System.Net.IPAddress.IsLoopback(remoteIp) || IsPrivateNetwork(remoteIp)))
        {
            var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(forwarded))
            {
                var firstIp = forwarded.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(firstIp))
                {
                    return firstIp;
                }
            }
        }

        return remoteIp?.ToString() ?? "unknown";
    }

    private static bool IsPrivateNetwork(System.Net.IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        return bytes.Length == 4 && (
            bytes[0] == 10 ||
            (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
            (bytes[0] == 192 && bytes[1] == 168));
    }
}
