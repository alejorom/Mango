using Mango.Services.OrderAPI.Models.Dto;
using Mango.Services.OrderAPI.Tests.TestSupport;
using Xunit;

namespace Mango.Services.OrderAPI.Tests.Integration;

[Collection("Stripe serial")]
[Trait("Category", "Integration")]
public class OrderPaymentTests
{
    [Theory]
    [InlineData(1.25, "reader")]
    [InlineData(0, "admin")]
    public async Task CreateSessionSendsCheckoutDataAndPersistsSessionId(double discount, string kind)
    {
        using var stripe = new StripeScope();
        stripe.Transport.Expect("POST", "/v1/checkout/sessions",
            "{\"id\":\"cs_created\",\"object\":\"checkout.session\",\"url\":\"https://checkout.invalid/created\"}");
        await using var host = await OrderHttpHost.StartAsync();
        var before = await host.RowsAsync();
        using var response = await host.SendAsync("/api/order/CreateStripeSession", OrderData.StripeRequest(discount), kind);
        var result = (await OrderHttpContractTests.SuccessAsync(response)).GetProperty("result");
        Assert.Equal("https://checkout.invalid/created", result.GetProperty("stripeSessionUrl").GetString());
        Assert.Equal(1, result.GetProperty("orderHeader").GetProperty("orderHeaderId").GetInt32());
        var rows = await host.RowsAsync();
        Assert.Equal(3, rows.Length);
        Assert.Equal("cs_created", rows[0].StripeSessionId);
        Assert.Equal(before[0].PaymentIntentId, rows[0].PaymentIntentId);
        Assert.Equal("Pending", rows[0].Status);
        Assert.Equal(before[0].OrderTotal, rows[0].OrderTotal);
        Assert.Equal(before[1].StripeSessionId, rows[1].StripeSessionId);
        Assert.Equal(before[2].StripeSessionId, rows[2].StripeSessionId);
        var request = Assert.Single(stripe.Transport.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/v1/checkout/sessions", request.Path);
        var form = Form(request.Body);
        Assert.Equal("https://app.invalid/approved", form["success_url"]);
        Assert.Equal("https://app.invalid/cancelled", form["cancel_url"]);
        Assert.Equal("payment", form["mode"]);
        Assert.Equal("1275", form["line_items[0][price_data][unit_amount]"]);
        Assert.Equal("usd", form["line_items[0][price_data][currency]"]);
        Assert.Equal("Local Mango", form["line_items[0][price_data][product_data][name]"]);
        Assert.Equal("2", form["line_items[0][quantity]"]);
        if (discount > 0) Assert.Equal("LOCAL", form["discounts[0][coupon]"]);
        else Assert.DoesNotContain(form.Keys, key => key.StartsWith("discounts"));
        Assert.Equal(1, host.SaveAttempts);
        Assert.Empty(host.Bus.Messages);
        AssertFinished(host, stripe);
    }

    [Theory]
    [InlineData("succeeded", "reader")]
    [InlineData("requires_payment_method", "admin")]
    public async Task ValidateSessionPublishesRewardsOnlyForSucceededPayment(string paymentStatus, string kind)
    {
        using var stripe = new StripeScope();
        stripe.Transport.Expect("GET", "/v1/checkout/sessions/cs_local",
            "{\"id\":\"cs_local\",\"object\":\"checkout.session\",\"payment_intent\":\"pi_paid\"}");
        stripe.Transport.Expect("GET", "/v1/payment_intents/pi_paid",
            "{\"id\":\"pi_paid\",\"object\":\"payment_intent\",\"status\":\"" + paymentStatus + "\"}");
        await using var host = await OrderHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        using var response = await host.SendAsync("/api/order/ValidateStripeSession", 1, kind);
        var envelope = await OrderHttpContractTests.SuccessAsync(response);
        var rows = await host.RowsAsync();
        Assert.Equal(3, rows.Length);
        Assert.Equal("cs_local", rows[0].StripeSessionId);
        Assert.Equal(24.5, rows[0].OrderTotal);
        if (paymentStatus == "succeeded")
        {
            Assert.Equal("Approved", rows[0].Status);
            Assert.Equal("pi_paid", rows[0].PaymentIntentId);
            Assert.Equal("Approved", envelope.GetProperty("result").GetProperty("status").GetString());
            Assert.Equal("pi_paid", envelope.GetProperty("result").GetProperty("paymentIntentId").GetString());
            var message = Assert.Single(host.Bus.Messages);
            Assert.Equal("local-order-created", message.Destination);
            var rewards = Assert.IsType<RewardsDto>(message.Payload);
            Assert.Equal(1, rewards.OrderId);
            Assert.Equal("local-user", rewards.UserId);
            Assert.Equal(24, rewards.RewardsActivity);
            Assert.Equal(1, host.SaveAttempts);
        }
        else
        {
            Assert.Equal(before, await host.SnapshotAsync());
            Assert.Equal(System.Text.Json.JsonValueKind.Null, envelope.GetProperty("result").ValueKind);
            Assert.Empty(host.Bus.Messages);
            Assert.Equal(0, host.SaveAttempts);
        }
        Assert.Equal(new[] { "/v1/checkout/sessions/cs_local", "/v1/payment_intents/pi_paid" }, stripe.Transport.Requests.Select(r => r.Path));
        Assert.All(stripe.Transport.Requests, r => Assert.Equal("GET", r.Method));
        AssertFinished(host, stripe);
    }

    [Fact]
    public async Task CancellationSendsRefundAndPersistsCancelledWithoutRewards()
    {
        using var stripe = new StripeScope();
        stripe.Transport.Expect("POST", "/v1/refunds",
            "{\"id\":\"re_local\",\"object\":\"refund\",\"payment_intent\":\"pi_local\",\"status\":\"succeeded\"}");
        await using var host = await OrderHttpHost.StartAsync();
        using var response = await host.SendAsync("/api/order/UpdateOrderStatus/1", "Cancelled");
        await OrderHttpContractTests.SuccessAsync(response);
        var rows = await host.RowsAsync();
        Assert.Equal(3, rows.Length);
        Assert.Equal("Cancelled", rows[0].Status);
        Assert.Equal("pi_local", rows[0].PaymentIntentId);
        Assert.Equal("cs_local", rows[0].StripeSessionId);
        Assert.Equal("Pending", rows[1].Status);
        Assert.Equal("Pending", rows[2].Status);
        var request = Assert.Single(stripe.Transport.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/v1/refunds", request.Path);
        var form = Form(request.Body);
        Assert.Equal("requested_by_customer", form["reason"]);
        Assert.Equal("pi_local", form["payment_intent"]);
        Assert.Equal(1, host.SaveAttempts);
        Assert.Empty(host.Bus.Messages);
        AssertFinished(host, stripe);
    }

    private static Dictionary<string, string> Form(string body) => body.Split('&').Select(pair => pair.Split('=', 2))
        .ToDictionary(pair => Uri.UnescapeDataString(pair[0].Replace('+', ' ')), pair => Uri.UnescapeDataString(pair[1].Replace('+', ' ')));

    private static void AssertFinished(OrderHttpHost host, StripeScope stripe)
    {
        Assert.Equal(0, stripe.Transport.Pending);
        Assert.Equal(0, host.Products.Calls);
    }
}
