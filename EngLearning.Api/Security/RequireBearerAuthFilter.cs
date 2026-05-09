using EngLearning.Api.Endpoints;
using EngLearning.Api.OpenApi;

namespace EngLearning.Api.Security;

/// <summary>
/// Endpoint filter 实际强制认证。
/// 当端点标记了 RequireBearerAuthAttribute 时，如果请求未携带有效 token 则返回 401。
/// </summary>
public sealed class RequireBearerAuthFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;

        // 检查端点是否标记了 RequireBearerAuthAttribute
        var endpoint = httpContext.GetEndpoint();
        var requiresAuth = endpoint?.Metadata.GetMetadata<RequireBearerAuthAttribute>() is not null;

        if (requiresAuth && !EndpointHelpers.TryGetUser(httpContext, out _))
        {
            return Results.Json(
                new { message = "Authentication required.", status = StatusCodes.Status401Unauthorized },
                statusCode: StatusCodes.Status401Unauthorized);
        }

        return await next(context);
    }
}
