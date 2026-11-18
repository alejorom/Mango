using Mango.Services.RewardAPI.Data;
using Mango.Services.RewardAPI.Models;
using Mango.Services.RewardAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace Mango.Services.RewardAPI.Tests.TestSupport;

internal sealed class RewardFixture : IAsyncDisposable
{
    private readonly DbContextOptions<AppDbContext> _options;
    public RewardService Service { get; }

    public RewardFixture(params IInterceptor[] interceptors)
    {
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase("reward-tests-" + Guid.NewGuid(), new InMemoryDatabaseRoot())
            .AddInterceptors(interceptors).Options;
        Service = new RewardService(_options);
    }

    public async Task<Rewards[]> RowsAsync()
    {
        await using var db = new AppDbContext(_options);
        return await db.Rewards.AsNoTracking().OrderBy(row => row.Id).ToArrayAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = new AppDbContext(_options);
        await db.Database.EnsureDeletedAsync();
    }
}
