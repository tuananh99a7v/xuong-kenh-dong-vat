using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace XuongKenh.Tests;

/// <summary>Gom mọi dòng log (bất kể mức) vào một danh sách dùng chung, để test kiểm tra không có khóa hay
/// mã OAuth nào lọt vào log (docs/08 mục 4).</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    public readonly ConcurrentBag<string> Lines = [];

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Lines);
    public void Dispose() { }

    private sealed class CapturingLogger(string category, ConcurrentBag<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lines.Add($"{category}: {formatter(state, exception)} {exception}");
        }
    }
}
