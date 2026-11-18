using Mango.Services.OrderAPI.Tests.TestSupport;
using Stripe;
using Stripe.Checkout;
using Xunit;

namespace Mango.Services.OrderAPI.Tests.Unit;

[Collection("Stripe serial")]
[Trait("Category", "Unit")]
public class StripeTransportTests
{
    [Fact]
    public void SdkUsesLocalTransportAndDeserializesSession()
    {
        using var scope = new StripeScope();
        scope.Transport.Expect("POST", "/v1/checkout/sessions",
            "{\"id\":\"cs_local\",\"object\":\"checkout.session\",\"url\":\"https://checkout.invalid/local\"}");
        var session = new SessionService().Create(new SessionCreateOptions
        {
            Mode = "payment", SuccessUrl = "https://app.invalid/approved", CancelUrl = "https://app.invalid/cancelled"
        });
        Assert.Equal("cs_local", session.Id);
        Assert.Equal("https://checkout.invalid/local", session.Url);
        var request = Assert.Single(scope.Transport.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/v1/checkout/sessions", request.Path);
        Assert.Contains("mode=payment", request.Body);
        Assert.Contains("success_url=https%3A%2F%2Fapp.invalid%2Fapproved", request.Body);
        Assert.Equal(0, scope.Transport.Pending);
    }

    [Fact]
    public void UnexpectedRequestFailsLocallyAndFinallyRestoresGlobalClient()
    {
        var previous = StripeConfiguration.StripeClient;
        var scope = new StripeScope();
        try
        {
            var error = Assert.Throws<InvalidOperationException>(() => new SessionService().Get("unexpected"));
            Assert.Equal("Unexpected local Stripe request", error.Message);
            Assert.Single(scope.Transport.Requests);
        }
        finally
        {
            scope.Dispose();
        }
        Assert.Same(previous, StripeConfiguration.StripeClient);
    }
}
