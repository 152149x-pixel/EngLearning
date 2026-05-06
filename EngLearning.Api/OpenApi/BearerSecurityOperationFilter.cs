using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace EngLearning.Api.OpenApi;

public sealed class BearerSecurityOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var requiresBearer = context.ApiDescription.ActionDescriptor.EndpointMetadata
            .OfType<RequireBearerAuthAttribute>()
            .Any();

        if (!requiresBearer)
        {
            return;
        }

        operation.Security ??= [];
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [
                new OpenApiSecuritySchemeReference("Bearer", null, null)
            ] = []
        });
    }
}
