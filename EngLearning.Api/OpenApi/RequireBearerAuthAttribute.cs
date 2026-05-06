namespace EngLearning.Api.OpenApi;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class RequireBearerAuthAttribute : Attribute
{
}
