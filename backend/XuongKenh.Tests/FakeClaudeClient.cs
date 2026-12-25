using XuongKenh.Api.Services.Ai;

namespace XuongKenh.Tests;

/// <summary>Máy chủ Claude giả: không bao giờ gọi API thật (docs/09 mục 1).</summary>
public sealed class FakeClaudeClient : IClaudeClient
{
    public bool IsEnabled { get; set; } = true;
    public int Calls { get; private set; }
    public Func<AiPrompt, ClaudeReply> Respond { get; set; } = _ => new ClaudeReply("[]", new ClaudeUsage(100, 0, 0, 50, 0));

    /// <summary>Giữ lại lời gọi tới khi test tự mở, để ép hai yêu cầu cùng lúc thật sự chồng lên nhau.</summary>
    public TaskCompletionSource<bool>? Gate { get; set; }

    public async Task<ClaudeReply> AskAsync(AiPrompt prompt, CancellationToken ct)
    {
        Calls++;
        if (Gate is not null) await Gate.Task;
        return Respond(prompt);
    }

    public void Reset()
    {
        Calls = 0;
        Respond = _ => new ClaudeReply("[]", new ClaudeUsage(100, 0, 0, 50, 0));
        Gate = null;
    }
}
