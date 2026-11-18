using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Mango.Services.RewardAPI.Tests.TestSupport;

internal sealed class FailingRewardSave : SaveChangesInterceptor
{
    public InvalidOperationException Failure { get; } = new("Synthetic reward persistence failure");
    public int AsyncAttempts { get; private set; }
    public int SyncAttempts { get; private set; }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        SyncAttempts++;
        throw Failure;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        AsyncAttempts++;
        throw Failure;
    }
}
