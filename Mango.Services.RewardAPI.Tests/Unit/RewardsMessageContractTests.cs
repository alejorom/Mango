using System.Text;
using Mango.Services.RewardAPI.Message;
using Newtonsoft.Json;
using Xunit;

namespace Mango.Services.RewardAPI.Tests.Unit;

[Trait("Category", "Unit")]
public class RewardsMessageContractTests
{
    [Fact]
    public void NewtonsoftPayloadDeserializesOrderUserAndActivity()
    {
        const string json = """{"OrderId":73,"UserId":"local-user","RewardsActivity":25}""";
        var body = Encoding.UTF8.GetBytes(json);
        var message = Assert.IsType<RewardsMessage>(
            JsonConvert.DeserializeObject<RewardsMessage>(Encoding.UTF8.GetString(body)));
        Assert.Equal(73, message.OrderId);
        Assert.Equal("local-user", message.UserId);
        Assert.Equal(25, message.RewardsActivity);
    }
}
