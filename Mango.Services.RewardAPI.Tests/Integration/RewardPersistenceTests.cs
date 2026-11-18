using Mango.Services.RewardAPI.Message;
using Mango.Services.RewardAPI.Models;
using Mango.Services.RewardAPI.Tests.TestSupport;
using Xunit;

namespace Mango.Services.RewardAPI.Tests.Integration;

[Trait("Category", "Integration")]
public class RewardPersistenceTests
{
    [Theory]
    [InlineData(73, "local-user", 25)]
    [InlineData(74, "another-user", 40)]
    public async Task UpdateRewardsPersistsMessageFieldsAndBoundedLocalDate(int orderId, string userId, int activity)
    {
        await using var fixture = new RewardFixture();
        Assert.Empty(await fixture.RowsAsync());
        var message = new RewardsMessage { OrderId = orderId, UserId = userId, RewardsActivity = activity };
        var before = DateTime.Now;
        await fixture.Service.UpdateRewards(message);
        var after = DateTime.Now;

        var row = Assert.Single(await fixture.RowsAsync());
        AssertReward(row, message, before, after);
    }

    [Fact]
    public async Task DistinctEventsAppendRowsAndFixturesRemainIsolated()
    {
        await using var fixture = new RewardFixture();
        await using var isolated = new RewardFixture();
        Assert.Empty(await fixture.RowsAsync());
        Assert.Empty(await isolated.RowsAsync());
        var first = new RewardsMessage { OrderId = 73, UserId = "local-user", RewardsActivity = 25 };
        var second = new RewardsMessage { OrderId = 74, UserId = "another-user", RewardsActivity = 40 };
        var firstBefore = DateTime.Now;
        await fixture.Service.UpdateRewards(first);
        var firstAfter = DateTime.Now;
        AssertReward(Assert.Single(await fixture.RowsAsync()), first, firstBefore, firstAfter);
        var secondBefore = DateTime.Now;
        await fixture.Service.UpdateRewards(second);
        var secondAfter = DateTime.Now;

        var rows = await fixture.RowsAsync();
        Assert.Equal(2, rows.Length);
        Assert.NotEqual(rows[0].Id, rows[1].Id);
        AssertReward(rows[0], first, firstBefore, firstAfter);
        AssertReward(rows[1], second, secondBefore, secondAfter);
        Assert.Empty(await isolated.RowsAsync());
    }

    private static void AssertReward(Rewards row, RewardsMessage message, DateTime before, DateTime after)
    {
        Assert.True(row.Id > 0);
        Assert.Equal(message.OrderId, row.OrderId);
        Assert.Equal(message.UserId, row.UserId);
        Assert.Equal(message.RewardsActivity, row.RewardsActivity);
        Assert.InRange(row.RewardsDate, before, after);
    }
}
