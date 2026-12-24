using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Services;
using XuongKenh.Api.Services.Ai;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;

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
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ok" }) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
api.MapIdeas();
api.MapVideos();
api.MapChannel();
api.MapAi();

await DbInitializer.InitializeAsync(app.Services);
await app.RunAsync();

/// <summary>Cho XuongKenh.Tests dùng WebApplicationFactory.</summary>
public partial class Program;
