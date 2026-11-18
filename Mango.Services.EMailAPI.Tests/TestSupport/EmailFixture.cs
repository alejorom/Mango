using Mango.Services.EMailAPI.Data;
using Mango.Services.EMailAPI.Models;
using Mango.Services.EMailAPI.Service;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Mango.Services.EMailAPI.Tests.TestSupport;

internal sealed class EmailFixture : IAsyncDisposable
{
    private readonly DbContextOptions<AppDbContext> _options;
    public EmailService Service { get; }
    public EmailLogSpy Logger { get; } = new();

    public EmailFixture(params IInterceptor[] interceptors)
    {
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase("email-tests-" + Guid.NewGuid(), new InMemoryDatabaseRoot())
            .AddInterceptors(interceptors).Options;
        Service = new EmailService(_options, Logger);
    }

    public async Task<EmailLogger[]> RowsAsync()
    {
        await using var db = new AppDbContext(_options);
        return await db.EmailLoggers.AsNoTracking().OrderBy(row => row.Id).ToArrayAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = new AppDbContext(_options);
        await db.Database.EnsureDeletedAsync();
    }
}

internal sealed record CapturedEmailLog(LogLevel Level, string Message, Exception? Exception,
    IReadOnlyDictionary<string, object?> Properties);

internal sealed class EmailLogSpy : ILogger<EmailService>
{
    public List<CapturedEmailLog> Entries { get; } = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var properties = state is IEnumerable<KeyValuePair<string, object?>> values
            ? values.ToDictionary(pair => pair.Key, pair => pair.Value)
            : new Dictionary<string, object?>();
        Entries.Add(new CapturedEmailLog(logLevel, formatter(state, exception), exception, properties));
    }
}
