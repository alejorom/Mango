using Mango.Services.RewardAPI.Message;
using Mango.Services.RewardAPI.Tests.TestSupport;
using Xunit;

namespace Mango.Services.RewardAPI.Tests.Integration;

[Trait("Category", "Integration")]
public class RewardPersistenceFailureTests
{
    [Fact]
    public async Task SaveFailureIsAbsorbedAndLeavesNoRewardRow()
    {
        var failure = new FailingRewardSave();
        await using var fixture = new RewardFixture(failure);
        Assert.Empty(await fixture.RowsAsync());
        var message = new RewardsMessage { OrderId = 73, UserId = "local-user", RewardsActivity = 25 };

        var error = await Record.ExceptionAsync(() => fixture.Service.UpdateRewards(message));

        Assert.Null(error);
        Assert.Equal(1, failure.AsyncAttempts);
        Assert.Equal(0, failure.SyncAttempts);
        Assert.Empty(await fixture.RowsAsync());
    }
}
