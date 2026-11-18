using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Mango.Services.OrderAPI.Tests.TestSupport;
using Xunit;

namespace Mango.Services.OrderAPI.Tests.Integration;

[Collection("Stripe serial")]
[Trait("Category", "Integration")]
public class OrderHttpAuthorizationTests
{
    public static IEnumerable<object[]> UnauthorizedCases()
    {
        foreach (var action in new[] { "GetOrders", "GetOrder/1", "CreateOrder", "CreateStripeSession", "ValidateStripeSession", "UpdateOrderStatus/1" })
        foreach (var kind in new[] { "absent", "signature", "issuer", "audience", "expired" })
            yield return [action, kind];
    }

    [Theory]
    [MemberData(nameof(UnauthorizedCases))]
    public async Task EveryActionRejectsMissingOrInvalidJwtWithoutEffects(string action, string kind)
    {
        using var stripe = new StripeScope();
        await using var host = await OrderHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        object? body = action switch
        {
            "CreateOrder" => OrderData.Cart(),
            "CreateStripeSession" => OrderData.StripeRequest(),
            "ValidateStripeSession" => 1,
            "UpdateOrderStatus/1" => "Cancelled",
            _ => null
        };
        using var response = await host.SendAsync("/api/order/" + action, body, kind, action.StartsWith("Get") ? "GET" : "POST");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
        await AssertNoEffectsAsync(host, stripe, before);
    }

    [Theory]
    [InlineData("CreateOrder", "{\"cartHeader\":{\"cartTotal\":\"invalid-number\"}}")]
    [InlineData("CreateStripeSession", "{\"orderHeader\":{\"orderHeaderId\":\"invalid-id\"}}")]
    [InlineData("ValidateStripeSession", "\"invalid-id\"")]
    [InlineData("UpdateOrderStatus/1", "{}")]
    public async Task InvalidBindingReturns400WithoutEffects(string action, string json)
    {
        using var stripe = new StripeScope();
        await using var host = await OrderHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/order/" + action)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", OrderJwt.Create("reader"));
        using var response = await host.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, document.RootElement.GetProperty("status").GetInt32());
        Assert.NotEmpty(document.RootElement.GetProperty("errors").EnumerateObject());
        await AssertNoEffectsAsync(host, stripe, before);
    }

    private static async Task AssertNoEffectsAsync(OrderHttpHost host, StripeScope stripe, string[] before)
    {
        Assert.Equal(before, await host.SnapshotAsync());
        Assert.Equal(0, host.SaveAttempts);
        Assert.Empty(stripe.Transport.Requests);
        Assert.Empty(host.Bus.Messages);
        Assert.Equal(0, host.Products.Calls);
    }
}
