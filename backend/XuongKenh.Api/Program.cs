using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Refit;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services;
using XuongKenh.Api.Services.Ai;
using XuongKenh.Api.Services.Footage;
using XuongKenh.Api.Services.Gbif;
using XuongKenh.Api.Services.Media;
using XuongKenh.Api.Services.Metrics;
using XuongKenh.Api.Services.Platforms;
using XuongKenh.Api.Services.Reports;
using XuongKenh.Api.Services.Security;
using XuongKenh.Api.Services.Voice;

// Lệnh cứu khi quên mật khẩu, gọi qua `docker compose exec api dotnet XuongKenh.Api.dll dat-lai-mat-khau <tên>`.
// Nằm trước khi dựng web host để không cần mở cổng HTTP cho việc này.
if (args is ["dat-lai-mat-khau", var resetUsername]) return await ResetPasswordAsync(resetUsername);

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
services.AddScoped<AiBudgetService>();

// Trang nguồn do bạn hay AI đưa vào chỉ mở bằng PublicWebOnly (docs/08 mục 6), chặn mạng nội bộ ngay lúc nối.
services.AddHttpClient("SourceReader", client =>
{
    client.DefaultRequestHeaders.UserAgent.ParseAdd("XuongKenhDongVat/1.0 (kiem-chung-nguon)");
    client.Timeout = TimeSpan.FromSeconds(20);
}).ConfigurePrimaryHttpMessageHandler(PublicWebOnly.CreateHandler);
services.AddScoped<SourceReader>();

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

services.AddOptions<GoogleOptions>().Configure(options =>
{
    if (builder.Configuration["GOOGLE_CLIENT_ID"] is { Length: > 0 } id) options.ClientId = id;
    if (builder.Configuration["GOOGLE_CLIENT_SECRET"] is { Length: > 0 } secret) options.ClientSecret = secret;
    if (builder.Configuration["Google:AuthorizeUrl"] is { Length: > 0 } authUrl) options.AuthorizeUrl = authUrl;
    if (builder.Configuration["Google:OAuthBaseUrl"] is { Length: > 0 } oauthUrl) options.OAuthBaseUrl = oauthUrl;
    if (builder.Configuration["Google:DataApiBaseUrl"] is { Length: > 0 } dataUrl) options.DataApiBaseUrl = dataUrl;
    if (builder.Configuration["Google:AnalyticsBaseUrl"] is { Length: > 0 } analyticsUrl) options.AnalyticsBaseUrl = analyticsUrl;
    if (builder.Configuration["Google:RedirectUri"] is { Length: > 0 } redirectUri) options.RedirectUri = redirectUri;
});
services.AddHttpClient("GoogleOAuth", (sp, client) =>
    client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<GoogleOptions>>().Value.OAuthBaseUrl));
services.AddHttpClient("YouTubeData", (sp, client) =>
    client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<GoogleOptions>>().Value.DataApiBaseUrl));
services.AddHttpClient("YouTubeAnalytics", (sp, client) =>
    client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<GoogleOptions>>().Value.AnalyticsBaseUrl));
services.AddScoped<IGoogleOAuthApi>(sp => RestService.ForGenerated<IGoogleOAuthApi>(sp.GetRequiredService<IHttpClientFactory>().CreateClient("GoogleOAuth")));
services.AddScoped<IYouTubeDataApi>(sp => RestService.ForGenerated<IYouTubeDataApi>(sp.GetRequiredService<IHttpClientFactory>().CreateClient("YouTubeData")));
services.AddScoped<IYouTubeVideoStatsApi>(sp => RestService.ForGenerated<IYouTubeVideoStatsApi>(sp.GetRequiredService<IHttpClientFactory>().CreateClient("YouTubeData")));
services.AddScoped<IYouTubeAnalyticsApi>(sp => RestService.ForGenerated<IYouTubeAnalyticsApi>(sp.GetRequiredService<IHttpClientFactory>().CreateClient("YouTubeAnalytics")));
services.AddScoped<YouTubeMetricsClient>();
services.AddScoped<IPlatformAuth, YouTubeAuth>();
services.AddScoped<IVideoPublisher, YouTubePublisher>();
services.AddSingleton<TokenVault>();
services.AddScoped<PlatformTokenService>();
services.AddScoped<MetricsWriter>();

services.AddOptions<GbifOptions>().Configure(options =>
{
    if (builder.Configuration["Gbif:BaseUrl"] is { Length: > 0 } baseUrl) options.BaseUrl = baseUrl;
});
services.AddHttpClient("Gbif", (sp, client) =>
    client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<GbifOptions>>().Value.BaseUrl));
services.AddScoped<IGbifApi>(sp => RestService.ForGenerated<IGbifApi>(sp.GetRequiredService<IHttpClientFactory>().CreateClient("Gbif")));
services.AddScoped<SpeciesMatcher>();

services.AddMemoryCache();
// Dùng chung TimeProvider đã đăng ký (quy ước của dự án), để test điều khiển được đồng hồ của bộ nhớ đệm
// phiên đăng nhập (OnValidatePrincipal nhớ kết quả 1 phút) mà không phải chờ thật một phút.
services.AddOptions<Microsoft.Extensions.Caching.Memory.MemoryCacheOptions>()
    .Configure<TimeProvider>((options, tp) => options.Clock = new TimeProviderSystemClock(tp));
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
services.AddScoped<RefreshTokensHandler>();
services.AddScoped<PublishYouTubeHandler>();
services.AddScoped<CheckPublicationHandler>();
services.AddScoped<SyncMetricsHandler>();
services.AddScoped<WeeklyReportHandler>();
services.AddScoped<ReportService>();
List<JobHandlerInfo> jobHandlers = [
    JobHandlers.Describe<CleanupHandler>(JobLane.Light),
    JobHandlers.Describe<ProcessMediaHandler>(JobLane.Light),
    JobHandlers.Describe<RenderVideoHandler>(JobLane.Heavy),
    JobHandlers.Describe<ImportFootageHandler>(JobLane.Light),
    JobHandlers.Describe<SynthesizeVoiceHandler>(JobLane.Light),
    JobHandlers.Describe<RefreshTokensHandler>(JobLane.Light),
    JobHandlers.Describe<PublishYouTubeHandler>(JobLane.Heavy),
    JobHandlers.Describe<CheckPublicationHandler>(JobLane.Light),
    JobHandlers.Describe<SyncMetricsHandler>(JobLane.Light),
    JobHandlers.Describe<WeeklyReportHandler>(JobLane.Light),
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

// Bộ khóa Data Protection nằm cạnh kho (du-lieu/khoa/), dùng chung cho api và worker; mất thư mục này
// thì mọi cookie phiên và khóa nền tảng đã mã hóa (từ prompt 13) đều phải làm lại từ đầu.
var mediaRootFull = Path.GetFullPath(builder.Configuration["MediaRoot"]!, builder.Environment.ContentRootPath);
var keysDirectory = Path.Combine(Directory.GetParent(mediaRootFull)!.FullName, "khoa");
Directory.CreateDirectory(keysDirectory);
services.AddDataProtection().SetApplicationName("xuong-kenh").PersistKeysToFileSystem(new DirectoryInfo(keysDirectory));

services.AddSingleton<OwnerSetupCode>();
services.AddSingleton<LoginAttempts>();

services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Chỉ tin mạng nội bộ của Docker: nginx là proxy duy nhất đứng trước api, luôn ở trong các dải riêng này.
    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("172.16.0.0"), 12));
    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("10.0.0.0"), 8));
    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("192.168.0.0"), 16));
});

services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "xuong-kenh-phien";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // Secure khi mở qua HTTPS, nhờ ForwardedHeaders báo đúng Scheme.
    options.ExpireTimeSpan = TimeSpan.FromDays(30);
    options.SlidingExpiration = true;
    // API trả JSON, không chuyển hướng HTML tới trang đăng nhập.
    options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
    options.Events.OnValidatePrincipal = async context =>
    {
        var stamp = context.Principal?.FindFirstValue("session_stamp");
        var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (stamp is null || id is null) { context.RejectPrincipal(); return; }

        // So session_stamp với database, nhớ kết quả 1 phút để không phải hỏi database mỗi yêu cầu.
        var cache = context.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
        var cacheKey = $"session-ok:{id}:{stamp}";
        if (cache.TryGetValue(cacheKey, out bool _)) return;

        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Guid.Parse(id));
        if (user is null || user.DisabledAt is not null || user.SessionStamp.ToString() != stamp)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }
        cache.Set(cacheKey, true, TimeSpan.FromMinutes(1));
    };
});
services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy("Owner", p => p.RequireRole(nameof(UserRole.Owner)));

var app = builder.Build();

app.UseForwardedHeaders();

// Chống lệnh giả từ trang khác: Origin phải trùng địa chỉ đang mở cho mọi lệnh ghi.
app.Use(async (context, next) =>
{
    if (!SameOrigin.IsAllowed(context.Request))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    await next(context);
});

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

app.UseAuthentication();
app.UseAuthorization();

var api = app.MapGroup("/api");
api.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ok", role }) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous();

if (runsApi)
{
    api.MapAuth();
    api.MapUsers();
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
    api.MapSystem();
    api.MapAccounts();
    api.MapPublications();
    api.MapSpecies();
    api.MapClaims();
    api.MapMetrics();
    api.MapReports();
    api.MapSeries();

    if (app.Environment.IsDevelopment())
        api.MapPost("/dev/echo", async (EchoHandler.Params request, JobQueue queue, CancellationToken ct) =>
            Results.Accepted(value: JobDto.From(await queue.EnqueueAsync(EchoHandler.Type, request, ct: ct))));

    await DbInitializer.InitializeAsync(app.Services);
}

await app.RunAsync();
return 0;

/// <summary>Đọc mật khẩu mới từ bàn phím (không hiện chữ) rồi đổi thẳng trong database, không qua HTTP.</summary>
static async Task<int> ResetPasswordAsync(string username)
{
    var cliConfig = new ConfigurationBuilder()
        .AddJsonFile("appsettings.json", optional: true)
        .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production"}.json", optional: true)
        .AddEnvironmentVariables()
        .Build();
    var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cliConfig.GetConnectionString("Default")).Options;
    await using var db = new AppDbContext(options);

    var normalized = username.Trim().ToLowerInvariant();
    var user = await db.Users.FirstOrDefaultAsync(x => x.Username == normalized);
    if (user is null)
    {
        Console.WriteLine($"Không thấy người dùng \"{username}\"");
        return 1;
    }

    Console.Write("Mật khẩu mới (ít nhất 10 ký tự): ");
    var password = ReadMaskedLine();
    if (password.Length < 10)
    {
        Console.WriteLine("Mật khẩu phải ít nhất 10 ký tự, chưa đổi gì.");
        return 1;
    }

    user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
    user.SessionStamp = Guid.NewGuid();
    await db.SaveChangesAsync();
    Console.WriteLine($"Đã đổi mật khẩu cho \"{normalized}\". Các phiên đăng nhập cũ đã hết hiệu lực.");
    return 0;
}

static string ReadMaskedLine()
{
    // Console.ReadKey cần một terminal thật; đầu vào bị chuyển hướng (chạy qua script, docker exec -T...)
    // thì đọc thường, không che được chữ nhưng vẫn chạy được thay vì vỡ hẳn.
    if (Console.IsInputRedirected) return Console.ReadLine() ?? "";

    var result = new StringBuilder();
    ConsoleKeyInfo key;
    while ((key = Console.ReadKey(intercept: true)).Key != ConsoleKey.Enter)
    {
        if (key.Key == ConsoleKey.Backspace)
        {
            if (result.Length == 0) continue;
            result.Length--;
            Console.Write("\b \b");
        }
        else if (!char.IsControl(key.KeyChar))
        {
            result.Append(key.KeyChar);
            Console.Write('*');
        }
    }
    Console.WriteLine();
    return result.ToString();
}

/// <summary>Cho XuongKenh.Tests dùng WebApplicationFactory.</summary>
public partial class Program;
