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

    public bool IsEnabled => !string.IsNullOrWhiteSpace(ApiKey);
}

/// <summary>Lỗi khi nhờ Claude, thông báo viết sẵn cho người dùng đọc.</summary>
public class ClaudeException(int statusCode, string message, Exception? inner = null) : Exception(message, inner)
{
    public int StatusCode { get; } = statusCode;
}

public interface IClaudeClient
{
    bool IsEnabled { get; }
    Task<string> AskAsync(AiPrompt prompt, CancellationToken ct);
}

public class ClaudeClient(IOptions<ClaudeOptions> options, ILogger<ClaudeClient> logger) : IClaudeClient
{
    private const int MaxResumes = 5;
    private readonly ClaudeOptions _options = options.Value;
    private readonly Lazy<AnthropicClient> _client = new(() => new AnthropicClient { ApiKey = options.Value.ApiKey });

    public bool IsEnabled => _options.IsEnabled;

    public async Task<string> AskAsync(AiPrompt prompt, CancellationToken ct)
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

    private async Task<string> SendAsync(AiPrompt prompt, CancellationToken ct)
    {
        List<BetaMessageParam> messages = [new BetaUserMessageParam { Content = prompt.Prompt }];
        List<BetaToolUnion> tools = prompt.NeedsWeb ? [new BetaWebSearchTool20260318 { MaxUses = _options.MaxWebSearches }] : [];
        Container? container = null;

        for (var turn = 0; turn <= MaxResumes; turn++)
        {
            var response = await _client.Value.Beta.Messages.CreateStreaming(new MessageCreateParams
            {
                Model = _options.Model,
                MaxTokens = _options.MaxTokens,
                OutputConfig = new BetaOutputConfig { Effort = Effort.Medium },
                Messages = messages,
                Tools = tools,
                Container = container,
                // Khi bộ lọc an toàn từ chối, API tự chuyển sang model dự phòng nếu có.
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
            }, ct).Aggregate();

            if (response.Container is { } live) container = live.ID;

            var stop = response.StopReason?.Value();
            if (stop == BetaStopReason.PauseTurn)
            {
                // Tìm web lâu nên API tạm dừng, gửi lại nguyên lượt đó để chạy tiếp.
                messages.Add(new BetaAssistantMessageParam { Content = response.Content.Select(x => new BetaContentBlockParam(x.Json)).ToList() });
                continue;
            }
            if (stop == BetaStopReason.Refusal)
                throw new ClaudeException(StatusCodes.Status422UnprocessableEntity, "Claude không viết được nội dung này, thử đổi chủ đề");
            if (stop == BetaStopReason.MaxTokens)
                throw new ClaudeException(StatusCodes.Status502BadGateway, "Câu trả lời dài quá nên bị cắt, bạn thử lại nhé");

            return string.Concat(response.Content.Select(x => x.Value).OfType<BetaTextBlock>().Select(x => x.Text));
        }

        throw new ClaudeException(StatusCodes.Status502BadGateway, "Claude tìm lâu quá chưa xong, thử chủ đề hẹp hơn nhé");
    }
}
