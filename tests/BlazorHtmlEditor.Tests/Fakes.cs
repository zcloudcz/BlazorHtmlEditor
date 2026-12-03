using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace BlazorHtmlEditor.Tests;

internal sealed class FakeStreamReference : IJSStreamReference
{
    private readonly byte[] _bytes;

    public FakeStreamReference(byte[] bytes)
    {
        _bytes = bytes;
    }

    public long Length => _bytes.Length;

    public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
    {
        if (_bytes.Length > maxAllowedSize)
        {
            throw new InvalidOperationException("too large");
        }

        return ValueTask.FromResult<Stream>(new MemoryStream(_bytes));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

internal sealed class FakeJSObjectReference : IJSObjectReference
{
    public ConcurrentQueue<string> Calls { get; } = new();

    public TaskCompletionSource Disposed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        Calls.Enqueue(identifier);
        return ValueTask.FromResult(default(TValue)!);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);

    public ValueTask DisposeAsync()
    {
        Disposed.TrySetResult();
        return ValueTask.CompletedTask;
    }
}

internal sealed class FakePlaceholderProvider : IPlaceholderProvider
{
    private readonly IReadOnlyList<PlaceholderInfo> _items;

    public FakePlaceholderProvider(params PlaceholderInfo[] items)
    {
        _items = items;
    }

    public Task<IReadOnlyList<PlaceholderInfo>> GetPlaceholdersAsync(CancellationToken ct) => Task.FromResult(_items);
}

internal sealed class ListLoggerProvider : ILoggerProvider
{
    public ConcurrentQueue<(string Category, LogLevel Level, string Message)> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => new ListLogger(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class ListLogger(ListLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            owner.Entries.Enqueue((category, logLevel, formatter(state, exception)));
    }
}

internal sealed class ScriptedJSRuntime : IJSRuntime
{
    private readonly Func<string, object?[]?, object?> _handler;

    public ScriptedJSRuntime(Func<string, object?[]?, object?> handler)
    {
        _handler = handler;
    }

    public ConcurrentQueue<string> Calls { get; } = new();

    public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        Calls.Enqueue(identifier);
        var result = _handler(identifier, args);
        if (result is Exception ex)
        {
            throw ex;
        }

        if (result is Task<IJSObjectReference> pending)
        {
            return (TValue)(object)await pending;
        }

        return (TValue)result!;
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
}

internal sealed class ScriptedModule : IJSObjectReference
{
    private readonly Func<string, object?[]?, object?> _handler;

    public ScriptedModule(Func<string, object?[]?, object?> handler)
    {
        _handler = handler;
    }

    public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        var result = _handler(identifier, args);
        if (result is Task<IJSObjectReference> pending)
        {
            return (TValue)(object)await pending;
        }

        return (TValue)result!;
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
