using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class FakeLogger<T> : ILogger<T>
{
    public List<FakeLogEntry> Entries { get; } = [];

    public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
    {
        Entries.Add(new FakeLogEntry(logLevel, exception, formatter(state, exception)));
    }

    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new();
        public void Dispose() { }
    }
}

internal sealed record FakeLogEntry(LogLevel Level, Exception Exception, string Message);
