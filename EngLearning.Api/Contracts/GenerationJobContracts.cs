using System.Text.Json;

namespace EngLearning.Api.Contracts;

public sealed record GenerationJobAcceptedResponse(
    long JobId,
    string JobType,
    string Status,
    string? Title,
    DateTimeOffset CreatedAt);

public sealed record GenerationJobSummaryResponse(
    long JobId,
    string JobType,
    string Status,
    string? Title,
    string? ModelSourceId,
    string? ModelSourceName,
    string? ModelName,
    string? ResultResourceType,
    long? ResultResourceId,
    string? ErrorMessage,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    long? DurationMs);

public sealed record GenerationJobDetailResponse(
    long JobId,
    string JobType,
    string Status,
    string? Title,
    string? ModelSourceId,
    string? ModelSourceName,
    string? ModelName,
    string? ResultResourceType,
    long? ResultResourceId,
    string? ErrorMessage,
    JsonElement? RequestPayload,
    JsonElement? ResultPayload,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    long? DurationMs);
