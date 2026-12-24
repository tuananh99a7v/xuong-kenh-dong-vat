using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Refit;
using XuongKenh.Api.Data;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services;
using XuongKenh.Api.Services.Ai;
using XuongKenh.Api.Services.Footage;
using XuongKenh.Api.Services.Media;
using XuongKenh.Api.Services.Voice;

// Refit 18 mặc định cần JsonSerializerContext an toàn cho AOT; app này không cắt gọt/AOT nên dùng lại
// cách cũ (phản chiếu) cho đơn giản, khỏi viết JsonSerializerContext cho từng kiểu của ba kho cảnh.
Refit.ReflectionSupport.EnsureRegistered();

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;

// APP_ROLE: "api" nhận HTTP và chạy migration; "worker" chỉ chạy việc nền; "all" (mặc định dotnet run) làm cả hai.
var role = builder.Configuration["APP_ROLE"] ?? "all";
var runsApi = role is "api" or "all";
var runsWorker = role is "worker" or "all";

services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
services.AddSingleton(TimeProvider.System);
services.AddSingleton<VideoFactory>();
services.AddScoped<ScheduleService>();

services.AddOptions<ClaudeOptions>().Bind(builder.Configuration.GetSection("Claude")).Configure(options =>
{
    if (builder.Configuration["ANTHROPIC_API_KEY"] is { Length: > 0 } key) options.ApiKey = key;
    if (builder.Configuration["CLAUDE_MODEL"] is { Length: > 0 } model) options.Model = model;
});
services.AddSingleton<IClaudeClient, ClaudeClient>();

services.AddSingleton<IMediaStore, MediaStore>();

services.AddOptions<FootageOptions>().Configure(options =>
{
    if (builder.Configuration["PEXELS_API_KEY"] is { Length: > 0 } pexelsKey) options.PexelsApiKey = pexelsKey;
    if (builder.Configuration["PIXABAY_API_KEY"] is { Length: > 0 } pixabayKey) options.PixabayApiKey = pixabayKey;
    if (builder.Configuration["Footage:PexelsBaseUrl"] is { Length: > 0 } pexelsUrl) options.PexelsBaseUrl = pexelsUrl;
    if (builder.Configuration["Footage:PixabayBaseUrl"] is { Length: > 0 } pixabayUrl) options.PixabayBaseUrl = pixabayUrl;
    if (builder.Configuration["Footage:CommonsBaseUrl"] is { Length: > 0 } commonsUrl) options.CommonsBaseUrl = commonsUrl;
});
// Refit 18 đổi DI sang bản dùng source generator (AddRefitGeneratedClient); dùng lại cách cũ
// RestService.For<T> cho đơn giản, không cần cấu hình generator cho ba interface nội bộ này.
services.AddHttpClient("Pexels", (sp, client) =>
    client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<FootageOptions>>().Value.PexelsBaseUrl));
services.AddHttpClient("Pixabay", (sp, client) =>
    client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<FootageOptions>>().Value.PixabayBaseUrl));
services.AddHttpClient("Commons", (sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<FootageOptions>>().Value;
    client.BaseAddress = new Uri(options.CommonsBaseUrl);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
});
services.AddScoped<IPexelsApi>(sp => RestService.ForGenerated<IPexelsApi>(sp.GetRequiredService<IHttpClientFactory>().CreateClient("Pexels")));
services.AddScoped<IPixabayApi>(sp => RestService.ForGenerated<IPixabayApi>(sp.GetRequiredService<IHttpClientFactory>().CreateClient("Pixabay")));
services.AddScoped<ICommonsApi>(sp => RestService.ForGenerated<ICommonsApi>(sp.GetRequiredService<IHttpClientFactory>().CreateClient("Commons")));
// Tải tệp thật về (không qua Refit): dùng chung một HttpClient có User-Agent, đặt tên để ImportFootageHandler lấy ra.
services.AddHttpClient("Footage", (sp, client) =>
    client.DefaultRequestHeaders.UserAgent.ParseAdd(sp.GetRequiredService<IOptions<FootageOptions>>().Value.UserAgent));
services.AddScoped<IFootageProvider, PexelsProvider>();
services.AddScoped<IFootageProvider, PixabayProvider>();
services.AddScoped<IFootageProvider, CommonsProvider>();
services.AddScoped<FootageProviderRegistry>();

services.AddMemoryCache();
services.AddOptions<AzureTtsOptions>().Configure(options =>
{
    if (builder.Configuration["AZURE_SPEECH_KEY"] is { Length: > 0 } key) options.ApiKey = key;
    if (builder.Configuration["AZURE_SPEECH_REGION"] is { Length: > 0 } region) options.Region = region;
    if (builder.Configuration["Tts:AzureBaseUrl"] is { Length: > 0 } url) options.BaseUrl = url;
});
services.AddHttpClient("AzureTts", (sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<AzureTtsOptions>>().Value;
    client.BaseAddress = new Uri(string.IsNullOrEmpty(options.Region) && string.IsNullOrEmpty(options.BaseUrl)
        ? "https://unconfigured.invalid" : options.ResolvedBaseUrl);
    if (options.ApiKey.Length > 0) client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", options.ApiKey);
});
services.AddScoped<ITtsProvider, AzureTtsProvider>();

services.AddScoped<JobQueue>();
services.AddScoped<EchoHandler>();
services.AddScoped<CleanupHandler>();
services.AddScoped<ProcessMediaHandler>();
services.AddScoped<RenderVideoHandler>();
services.AddScoped<ImportFootageHandler>();
services.AddScoped<SynthesizeVoiceHandler>();
List<JobHandlerInfo> jobHandlers = [
    JobHandlers.Describe<CleanupHandler>(JobLane.Light),
    JobHandlers.Describe<ProcessMediaHandler>(JobLane.Light),
    JobHandlers.Describe<RenderVideoHandler>(JobLane.Heavy),
    JobHandlers.Describe<ImportFootageHandler>(JobLane.Light),
    JobHandlers.Describe<SynthesizeVoiceHandler>(JobLane.Light),
];
if (builder.Environment.IsDevelopment()) jobHandlers.Add(JobHandlers.Describe<EchoHandler>(JobLane.Light));
services.AddSingleton(new JobHandlerRegistry(jobHandlers));
if (runsWorker)
{
    services.AddHostedService<JobWorker>();
    services.AddHostedService<RecurringScheduler>();
}

services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.RespectNullableAnnotations = true;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
});
services.AddValidation();
services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = e => e switch
    {
        ClaudeException claude => claude.StatusCode,
        BadHttpRequestException bad => bad.StatusCode,
        _ => StatusCodes.Status500InternalServerError,
    },
    SuppressDiagnosticsCallback = context => context.Exception is ClaudeException or BadHttpRequestException,
    ExceptionHandler = async context =>
    {
        var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        await Results.Problem(
            title: error switch
            {
                ClaudeException => error.Message,
                BadHttpRequestException => "Dữ liệu gửi lên không hợp lệ",
                _ => "Máy chủ gặp lỗi, bạn thử lại nhé",
            },
            statusCode: context.Response.StatusCode).ExecuteAsync(context);
    },
});
app.UseStatusCodePages();

var api = app.MapGroup("/api");
api.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ok", role }) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

if (runsApi)
{
    api.MapIdeas();
    api.MapVideos();
    api.MapChannel();
    api.MapAi();
    api.MapJobs();
    api.MapMedia();
    api.MapVoice();
    api.MapEdit();
    api.MapRenders();
    api.MapFootage();
    api.MapTts();

    if (app.Environment.IsDevelopment())
        api.MapPost("/dev/echo", async (EchoHandler.Params request, JobQueue queue, CancellationToken ct) =>
            Results.Accepted(value: JobDto.From(await queue.EnqueueAsync(EchoHandler.Type, request, ct: ct))));

    await DbInitializer.InitializeAsync(app.Services);
}

await app.RunAsync();

/// <summary>Cho XuongKenh.Tests dùng WebApplicationFactory.</summary>
public partial class Program;
