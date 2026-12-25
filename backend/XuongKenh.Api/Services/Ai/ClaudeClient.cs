using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;

namespace XuongKenh.Api.Services.Ai;

public class ClaudeOptions
{
    /// <summary>Đọc từ biến môi trường ANTHROPIC_API_KEY. Không ghi khóa vào appsettings hay mã nguồn.</summary>
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "claude-opus-5-6";
    public int MaxTokens { get; set; } = 16000;
    public int MaxWebSearches { get; set; } = 8;
    /// <summary>Giá theo tên model, đọc từ appsettings.json. Model không có trong danh sách thì "chưa rõ giá".</summary>
    public List<ModelPricing> Pricing { get; set; } = [];

    public bool IsEnabled => !string.IsNullOrWhiteSpace(ApiKey);

    public ModelPricing? PricingFor(string model) => Pricing.Find(x => x.Model == model);
}

/// <summary>Giá của một model, tất cả tính theo mỗi 1 triệu token (riêng tìm web theo mỗi 1.000 lượt).</summary>
public class ModelPricing
{
    public string Model { get; set; } = "";
    public decimal InputPerMillion { get; set; }
    public decimal OutputPerMillion { get; set; }
    public decimal CacheWritePerMillion { get; set; }
    public decimal CacheReadPerMillion { get; set; }
    public decimal WebSearchPerThousand { get; set; }
}

public static class AiCost
{
    /// <summary>Null khi model chưa có giá cấu hình — gọi vẫn chạy, chỉ là không tính được tiền thật.</summary>
    public static decimal? Calculate(ModelPricing? pricing, ClaudeUsage usage)
    {
        if (pricing is null) return null;
        return usage.InputTokens / 1_000_000m * pricing.InputPerMillion
            + usage.OutputTokens / 1_000_000m * pricing.OutputPerMillion
            + usage.CacheWriteTokens / 1_000_000m * pricing.CacheWritePerMillion
            + usage.CacheReadTokens / 1_000_000m * pricing.CacheReadPerMillion
            + usage.WebSearches / 1000m * pricing.WebSearchPerThousand;
    }
}

/// <summary>Số token và lượt tìm web của một lần gọi (hay cộng dồn nhiều lượt tạm dừng).</summary>
public record ClaudeUsage(long InputTokens, long CacheWriteTokens, long CacheReadTokens, long OutputTokens, int WebSearches)
{
    public static readonly ClaudeUsage Zero = new(0, 0, 0, 0, 0);

    public ClaudeUsage Add(ClaudeUsage other) => new(
        InputTokens + other.InputTokens, CacheWriteTokens + other.CacheWriteTokens,
        CacheReadTokens + other.CacheReadTokens, OutputTokens + other.OutputTokens, WebSearches + other.WebSearches);
}

public record ClaudeReply(string Text, ClaudeUsage Usage);

/// <summary>Lỗi khi nhờ Claude, thông báo viết sẵn cho người dùng đọc.</summary>
public class ClaudeException(int statusCode, string message, Exception? inner = null, ClaudeUsage? usage = null) : Exception(message, inner)
{
    public int StatusCode { get; } = statusCode;

    /// <summary>Có giá trị khi Claude đã trả lời xong (tốn tiền thật) nhưng app coi là lỗi — bị cắt vì dài
    /// quá hay từ chối viết. Vẫn phải ghi đúng số token đã dùng, không phải 0 (prompt 17 mục 6).</summary>
    public ClaudeUsage? Usage { get; } = usage;
}

public interface IClaudeClient
{
    bool IsEnabled { get; }
    Task<ClaudeReply> AskAsync(AiPrompt prompt, CancellationToken ct);
}

public class ClaudeClient(IOptions<ClaudeOptions> options, ILogger<ClaudeClient> logger) : IClaudeClient
{
    private const int MaxResumes = 5;
    private readonly ClaudeOptions _options = options.Value;
    private readonly Lazy<AnthropicClient> _client = new(() => new AnthropicClient { ApiKey = options.Value.ApiKey });

    public bool IsEnabled => _options.IsEnabled;

    public async Task<ClaudeReply> AskAsync(AiPrompt prompt, CancellationToken ct)
    {
        if (!IsEnabled) throw new ClaudeException(StatusCodes.Status503ServiceUnavailable, "Chưa có khóa API của Claude");

        try
        {
            return await SendAsync(prompt, ct);
        }
        catch (AnthropicUnauthorizedException e)
        {
            throw new ClaudeException(StatusCodes.Status502BadGateway, "Khóa API của Claude không đúng hoặc đã bị thu hồi", e);
        }
        catch (AnthropicNotFoundException e)
        {
            throw new ClaudeException(StatusCodes.Status502BadGateway, $"Không tìm thấy model {_options.Model}, xem lại CLAUDE_MODEL", e);
        }
        catch (AnthropicRateLimitException e)
        {
            throw new ClaudeException(StatusCodes.Status429TooManyRequests, "Đã chạm giới hạn của Claude, bạn thử lại sau nhé", e);
        }
        catch (AnthropicServiceException e)
        {
            logger.LogWarning(e, "Claude trả về lỗi");
            throw new ClaudeException(StatusCodes.Status502BadGateway, "Claude chưa trả lời được, bạn thử lại nhé", e);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new ClaudeException(StatusCodes.Status504GatewayTimeout, "Claude trả lời lâu quá, bạn thử lại nhé", e);
        }
        catch (AnthropicException e)
        {
            logger.LogWarning(e, "Không nối được tới Claude");
            throw new ClaudeException(StatusCodes.Status502BadGateway, "Không nối được tới Claude, kiểm tra mạng rồi thử lại nhé", e);
        }
    }

    private async Task<ClaudeReply> SendAsync(AiPrompt prompt, CancellationToken ct)
    {
        List<BetaMessageParam> messages = [new BetaUserMessageParam { Content = prompt.Prompt }];
        List<BetaToolUnion> tools = prompt.NeedsWeb ? [new BetaWebSearchTool20260318 { MaxUses = _options.MaxWebSearches }] : [];
        Container? container = null;
        var usage = ClaudeUsage.Zero;

        for (var turn = 0; turn <= MaxResumes; turn++)
        {
            var response = await _client.Value.Beta.Messages.CreateStreaming(new MessageCreateParams
            {
                Model = _options.Model,
                MaxTokens = _options.MaxTokens,
                OutputConfig = BuildOutputConfig(prompt),
                Messages = messages,
                Tools = tools,
                Container = container,
                // Khi bộ lọc an toàn từ chối, API tự chuyển sang model dự phòng nếu có.
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
            }, ct).Aggregate();

            // Mỗi lượt tạm dừng là một lần gọi API riêng, Usage chỉ tính cho lượt đó — cộng dồn qua các lượt.
            usage = usage.Add(FromSdk(response.Usage));
            if (response.Container is { } live) container = live.ID;

            var stop = response.StopReason?.Value();
            if (stop == BetaStopReason.PauseTurn)
            {
                // Tìm web lâu nên API tạm dừng, gửi lại nguyên lượt đó để chạy tiếp.
                messages.Add(new BetaAssistantMessageParam { Content = response.Content.Select(x => new BetaContentBlockParam(x.Json)).ToList() });
                continue;
            }
            if (stop == BetaStopReason.Refusal)
                throw new ClaudeException(StatusCodes.Status422UnprocessableEntity, "Claude không viết được nội dung này, thử đổi chủ đề", usage: usage);
            if (stop == BetaStopReason.MaxTokens)
                throw new ClaudeException(StatusCodes.Status502BadGateway, "Câu trả lời dài quá nên bị cắt, bạn thử lại nhé", usage: usage);

            var text = string.Concat(response.Content.Select(x => x.Value).OfType<BetaTextBlock>().Select(x => x.Text));
            return new ClaudeReply(text, usage);
        }

        throw new ClaudeException(StatusCodes.Status502BadGateway, "Claude tìm lâu quá chưa xong, thử chủ đề hẹp hơn nhé", usage: usage);
    }

    private static ClaudeUsage FromSdk(BetaUsage u) =>
        new(u.InputTokens, u.CacheCreationInputTokens ?? 0, u.CacheReadInputTokens ?? 0, u.OutputTokens, (int)(u.ServerToolUse?.WebSearchRequests ?? 0));

    /// <summary>Có OutputSchema thì ép Claude trả đúng khuôn JSON đó (docs/18 mục 5) — đường chép dán
    /// không đi qua đây nên vẫn phải đọc khoan dung qua AiAnswers như cũ.</summary>
    private static BetaOutputConfig BuildOutputConfig(AiPrompt prompt) => prompt.OutputSchema is { } schema
        ? new BetaOutputConfig { Effort = Effort.Medium, Format = new BetaJsonOutputFormat { Type = JsonSerializer.SerializeToElement("json_schema"), Schema = schema } }
        : new BetaOutputConfig { Effort = Effort.Medium };
}
