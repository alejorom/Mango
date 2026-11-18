using Mango.Services.CouponAPI.Tests.TestSupport;
using Stripe;
using Xunit;

namespace Mango.Services.CouponAPI.Tests.Unit;

[Collection("Stripe serial")]
[Trait("Category", "Unit")]
public class StripeTransportTests
{
    [Fact]
    public void SdkUsesLocalTransportAndDeserializesSyntheticCoupon()
    {
        using var scope = new StripeScope();
        scope.Transport.Expect("POST", "/v1/coupons", "{\"id\":\"LOCAL\",\"object\":\"coupon\",\"amount_off\":125,\"currency\":\"usd\",\"name\":\"LOCAL\"}");
        var coupon = new CouponService().Create(new CouponCreateOptions
        {
            Id = "LOCAL", Name = "LOCAL", AmountOff = 125, Currency = "usd"
        });
        Assert.Equal("LOCAL", coupon.Id);
        Assert.Equal("LOCAL", coupon.Name);
        Assert.Equal(125L, coupon.AmountOff);
        Assert.Equal("usd", coupon.Currency);
        var request = Assert.Single(scope.Transport.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/v1/coupons", request.Path);
        Assert.Equal(new[] { "amount_off=125", "currency=usd", "id=LOCAL", "name=LOCAL" }, request.Body.Split('&').Order().ToArray());
        Assert.Equal(0, scope.Transport.Pending);
    }

    [Fact]
    public void UnexpectedRequestFailsLocallyAndFinallyRestoresGlobalClient()
    {
        var previous = StripeConfiguration.StripeClient;
        var scope = new StripeScope();
        try
        {
            var error = Assert.Throws<InvalidOperationException>(() => new CouponService().Get("unexpected"));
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
