using EngLearning.Api.Data;
using EngLearning.Api.Endpoints;
using EngLearning.Api.Models;
using EngLearning.Api.OpenApi;
using EngLearning.Api.Security;
using EngLearning.Api.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
builder.Services.Configure<OpenAiOptions>(builder.Configuration.GetSection(OpenAiOptions.SectionName));
builder.Services.Configure<OpenAiOfficialPresetOptions>(builder.Configuration.GetSection(OpenAiOfficialPresetOptions.SectionName));
builder.Services.Configure<CurrentAffairsSearchOpenAiOptions>(builder.Configuration.GetSection(CurrentAffairsSearchOpenAiOptions.SectionName));
builder.Services.Configure<SpeechOptions>(builder.Configuration.GetSection(SpeechOptions.SectionName));
builder.Services.Configure<WordBankImportOptions>(builder.Configuration.GetSection(WordBankImportOptions.SectionName));
var dataProtectionKeysPath = Path.Combine(builder.Environment.ContentRootPath, ".keys");
Directory.CreateDirectory(dataProtectionKeysPath);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
    .SetApplicationName("EngLearning.Api");
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "EngLearning API",
        Version = "v1",
        Description = "Backend API for vocabulary study, AI articles, AI practices, speech reading, daily exams, and learning stats."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Input a bearer token in the format: Bearer {token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.OperationFilter<BearerSecurityOperationFilter>();
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        policy.AllowAnyHeader().AllowAnyMethod();

        // 必须显式配置允许的来源，不再允许通配符回退
        if (origins.Length == 0 || origins.All(o => o == "*"))
        {
            // 未配置有效来源时，仅允许同源请求（不设置任何 origin）
            policy.SetIsOriginAllowed(_ => false);
            return;
        }

        // 过滤掉通配符，只保留具体的来源地址
        var validOrigins = origins.Where(o => o != "*").ToArray();
        if (validOrigins.Length > 0)
        {
            policy.WithOrigins(validOrigins).AllowCredentials();
        }
        else
        {
            policy.SetIsOriginAllowed(_ => false);
        }
    });
});

builder.Services.AddSingleton<DatabaseInitializationState>();
builder.Services.AddSingleton<MySqlConnectionFactory>();
builder.Services.AddSingleton<PasswordHasher>();
builder.Services.AddSingleton<SessionTokenService>();
builder.Services.AddScoped<LoginRateLimiter>();
builder.Services.AddHostedService<DatabaseInitializationHostedService>();
builder.Services.AddHostedService<CurrentAffairsReadingHostedService>();
builder.Services.AddHostedService<GenerationJobWorker>();
builder.Services.AddHostedService<WordSpeechGenerationWorker>();
builder.Services.AddHostedService<SessionCleanupHostedService>();
builder.Services.AddScoped<DatabaseInitializer>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<UserOpenAiSettingsService>();
builder.Services.AddSingleton<SpeechProviderCatalogService>();
builder.Services.AddScoped<UserSpeechSettingsService>();
builder.Services.AddScoped<WordLibraryService>();
builder.Services.AddScoped<ArticleService>();
builder.Services.AddScoped<StudyStatsService>();
builder.Services.AddScoped<ExamService>();
builder.Services.AddScoped<AiPracticeService>();
builder.Services.AddScoped<ListeningPracticeService>();
builder.Services.AddScoped<WritingPracticeService>();
builder.Services.AddScoped<CurrentAffairsReadingService>();
builder.Services.AddSingleton<GenerationJobQueue>();
builder.Services.AddSingleton<GenerationConcurrencyLimiter>();
builder.Services.AddSingleton<WordSpeechGenerationQueue>();
builder.Services.AddScoped<GenerationJobService>();
builder.Services.AddHttpClient<CurrentAffairsSearchSkill>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(90);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("EngLearning.Api/1.0");
});
builder.Services.AddHttpClient<AiModelTestService>(client =>
{
    client.Timeout = Timeout.InfiniteTimeSpan;
});
builder.Services.AddHttpClient<OpenAiArticleService>(client =>
{
    client.Timeout = Timeout.InfiniteTimeSpan;
});
builder.Services.AddHttpClient<SpeechService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(90);
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.DocumentTitle = "EngLearning API Docs";
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "EngLearning API v1");
    options.DisplayRequestDuration();
});

app.UseCors("frontend");
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseExceptionHandler(exceptionApp =>
{
    exceptionApp.Run(async context =>
    {
        var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
        var statusCode = exception is AppException appException
            ? appException.StatusCode
            : StatusCodes.Status500InternalServerError;

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(EndpointHelpers.ToProblemPayload(exception ?? new Exception("Unknown error.")));
    });
});

var speechFolder = app.Configuration.GetSection(SpeechOptions.SectionName).Get<SpeechOptions>()?.StorageFolder ?? "wwwroot/audio";
Directory.CreateDirectory(Path.Combine(app.Environment.ContentRootPath, speechFolder.Replace('/', Path.DirectorySeparatorChar)));

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        var databaseState = context.RequestServices.GetRequiredService<DatabaseInitializationState>().GetSnapshot();
        if (!databaseState.IsReady)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                message = "Database is not ready. Check MySQL availability and connection settings.",
                status = StatusCodes.Status503ServiceUnavailable,
                database = new
                {
                    ready = false,
                    connectionTarget = databaseState.ConnectionTarget,
                    attemptCount = databaseState.AttemptCount,
                    lastAttemptUtc = databaseState.LastAttemptUtc,
                    lastError = databaseState.LastError
                }
            });
            return;
        }

        // XSRF 验证（double-submit cookie 模式）
        if (!EndpointHelpers.ValidateXsrfToken(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { message = "XSRF token validation failed.", status = 403 });
            return;
        }

        // 从 cookie 或 Bearer header 读取 access token
        var token = EndpointHelpers.ReadAccessToken(context.Request);
        if (!string.IsNullOrWhiteSpace(token))
        {
            var userService = context.RequestServices.GetRequiredService<UserService>();
            var user = await userService.ValidateSessionAsync(token, context.RequestAborted);
            if (user is not null)
            {
                context.Items[EndpointHelpers.AuthenticatedUserKey] = user;
            }
        }
    }

    await next(context);
});

app.MapGet("/api/info", (DatabaseInitializationState databaseState) =>
{
    var snapshot = databaseState.GetSnapshot();

    return Results.Ok(new
    {
        name = "EngLearning.Api",
        description = "Backend for vocabulary drawing, article generation, AI practices, speech, and user login.",
        health = "/health",
        swagger = "/swagger",
        database = new
        {
            ready = snapshot.IsReady,
            connectionTarget = snapshot.ConnectionTarget
        }
    });
})
.WithTags("System")
.WithSummary("Get API overview");

app.MapGet("/health", (DatabaseInitializationState databaseState) =>
{
    var snapshot = databaseState.GetSnapshot();
    var statusCode = snapshot.IsReady
        ? StatusCodes.Status200OK
        : StatusCodes.Status503ServiceUnavailable;

    return Results.Json(new
    {
        status = snapshot.IsReady ? "ok" : "degraded",
        time = DateTimeOffset.UtcNow,
        database = new
        {
            ready = snapshot.IsReady,
            connectionTarget = snapshot.ConnectionTarget,
            attemptCount = snapshot.AttemptCount,
            lastAttemptUtc = snapshot.LastAttemptUtc,
            lastSuccessUtc = snapshot.LastSuccessUtc,
            lastError = snapshot.LastError
        }
    }, statusCode: statusCode);
})
    .WithTags("System")
    .WithSummary("Get health status");

// 全局 RequireBearerAuthFilter：自动拦截标记了 RequireBearerAuthAttribute 的端点
var apiGroup = app.MapGroup("").AddEndpointFilter<RequireBearerAuthFilter>();

apiGroup.MapAuthEndpoints();
apiGroup.MapAiSettingsEndpoints();
apiGroup.MapWordLibraryEndpoints();
apiGroup.MapArticleEndpoints();
apiGroup.MapStudyStatsEndpoints();
apiGroup.MapAudioEndpoints();
apiGroup.MapExamEndpoints();
apiGroup.MapPracticeEndpoints();
apiGroup.MapListeningPracticeEndpoints();
apiGroup.MapWritingPracticeEndpoints();
apiGroup.MapGenerationJobEndpoints();

app.MapFallbackToFile("index.html");

await app.RunAsync();
