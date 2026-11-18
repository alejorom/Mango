using System.Net;
using System.Text.Json;
using Mango.Services.OrderAPI.Tests.TestSupport;
using Xunit;

namespace Mango.Services.OrderAPI.Tests.Integration;

[Collection("Stripe serial")]
[Trait("Category", "Integration")]
public class OrderHttpContractTests
{
    [Theory]
    [InlineData(24.126, 24.13)]
    [InlineData(1.125, 1.12)]
    public async Task CreateOrderRoundsTotalAndPersistsPendingHeaderAndDetails(double total, double rounded)
    {
        using var stripe = new StripeScope();
        await using var host = await OrderHttpHost.StartAsync();
        var before = DateTime.Now;
        using var response = await host.SendAsync("/api/order/CreateOrder", OrderData.Cart(total));
        var after = DateTime.Now;
        var json = await SuccessAsync(response);
        var result = json.GetProperty("result");
        var rows = await host.RowsAsync();
        Assert.Equal(4, rows.Length);
        var created = Assert.Single(rows, row => row.OrderHeaderId == result.GetProperty("orderHeaderId").GetInt32());
        Assert.Equal("local-user", created.UserId);
        Assert.Equal("Pending", created.Status);
        Assert.Equal(rounded, created.OrderTotal);
        Assert.Equal(rounded, result.GetProperty("orderTotal").GetDouble());
        Assert.InRange(created.OrderTime, before, after);
        Assert.Equal("LOCAL", created.CouponCode);
        Assert.Equal(1.25, created.Discount);
        Assert.Equal("Local Buyer", created.Name);
        Assert.Equal("000", created.Phone);
        Assert.Equal("buyer@example.invalid", created.Email);
        Assert.Null(created.StripeSessionId);
        Assert.Null(created.PaymentIntentId);
        var detail = Assert.Single(created.OrderDetails);
        Assert.True(detail.OrderDetailsId > 0);
        Assert.Equal(created.OrderHeaderId, detail.OrderHeaderId);
        Assert.Equal(7, detail.ProductId);
        Assert.Equal(2, detail.Count);
        Assert.Equal("Local Mango", detail.ProductName);
        Assert.Equal(12.75, detail.Price);
        Assert.Equal("Local Mango", Assert.Single(result.GetProperty("orderDetails").EnumerateArray()).GetProperty("productName").GetString());
        Assert.Equal(1, host.SaveAttempts);
        AssertNoDependencies(host, stripe);
    }

    [Theory]
    [InlineData("admin", "", 3)]
    [InlineData("reader", "local-user", 2)]
    public async Task GetOrdersUsesAdminBranchOrExplicitUserFilter(string kind, string user, int count)
    {
        using var stripe = new StripeScope();
        await using var host = await OrderHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        using var response = await host.SendAsync("/api/order/GetOrders?userId=" + user, kind: kind, method: "GET");
        var result = (await SuccessAsync(response)).GetProperty("result").EnumerateArray().ToArray();
        Assert.Equal(count, result.Length);
        Assert.Equal(kind == "admin" ? new[] { 3, 2, 1 } : new[] { 2, 1 }, result.Select(h => h.GetProperty("orderHeaderId").GetInt32()));
        if (kind == "reader") Assert.All(result, h => Assert.Equal("local-user", h.GetProperty("userId").GetString()));
        Assert.All(result, h => Assert.Single(h.GetProperty("orderDetails").EnumerateArray()));
        Assert.Equal(before, await host.SnapshotAsync());
        Assert.Equal(0, host.SaveAttempts);
        AssertNoDependencies(host, stripe);
    }

    [Fact]
    public async Task GetExistingOrderReturnsPersistedHeaderAndDetails()
    {
        using var stripe = new StripeScope();
        await using var host = await OrderHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        using var response = await host.SendAsync("/api/order/GetOrder/1", method: "GET");
        var result = (await SuccessAsync(response)).GetProperty("result");
        Assert.Equal(1, result.GetProperty("orderHeaderId").GetInt32());
        Assert.Equal("local-user", result.GetProperty("userId").GetString());
        Assert.Equal(24.5, result.GetProperty("orderTotal").GetDouble());
        Assert.Equal("Pending", result.GetProperty("status").GetString());
        var detail = Assert.Single(result.GetProperty("orderDetails").EnumerateArray());
        Assert.Equal(7, detail.GetProperty("productId").GetInt32());
        Assert.Equal(2, detail.GetProperty("count").GetInt32());
        Assert.Equal("Local Mango", detail.GetProperty("productName").GetString());
        Assert.Equal(12.75, detail.GetProperty("price").GetDouble());
        Assert.Equal(before, await host.SnapshotAsync());
        Assert.Equal(0, host.SaveAttempts);
        AssertNoDependencies(host, stripe);
    }

    internal static async Task<JsonElement> SuccessAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(document.RootElement.GetProperty("isSuccess").GetBoolean(), document.RootElement.GetProperty("message").GetString());
        return document.RootElement.Clone();
    }

    private static void AssertNoDependencies(OrderHttpHost host, StripeScope stripe)
    {
        Assert.Empty(host.Bus.Messages);
        Assert.Empty(stripe.Transport.Requests);
        Assert.Equal(0, host.Products.Calls);
    }
}
