using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Mango.Services.CouponAPI.Models.Dto;
using Mango.Services.CouponAPI.Tests.TestSupport;
using Xunit;

namespace Mango.Services.CouponAPI.Tests.Integration;

[Collection("Stripe serial")]
[Trait("Category", "Integration")]
public class CouponHttpContractTests
{
    [Theory]
    [InlineData("/api/coupon", true)]
    [InlineData("/api/coupon/1", false)]
    [InlineData("/api/coupon/GetByCode/MiXeD", false)]
    [InlineData("/api/coupon/GetByCode/mIxEd", false)]
    public async Task ReaderRetrievesMappedCoupons(string path, bool list)
    {
        using var stripe = new StripeScope();
        await using var host = await CouponHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        using var response = await CouponRequests.SendAsync(host, "GET", path, "reader");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = (await response.Content.ReadFromJsonAsync<ResponseDto>())!;
        Assert.True(envelope.IsSuccess);
        var json = (JsonElement)envelope.Result!;
        if (list) Assert.Equal(2, json.GetArrayLength());
        var dto = (list ? json[0] : json).Deserialize<CouponDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(1, dto.CouponId);
        Assert.Equal("MiXeD", dto.CouponCode);
        Assert.Equal(12.75, dto.DiscountAmount);
        Assert.Equal(50, dto.MinAmount);
        Assert.Equal(before, await host.SnapshotAsync());
        Assert.Equal(0, host.SaveAttempts);
        Assert.Empty(stripe.Transport.Requests);
    }

    [Theory]
    [InlineData("GET", "/api/coupon/999")]
    [InlineData("GET", "/api/coupon/GetByCode/absent")]
    [InlineData("DELETE", "/api/coupon/999")]
    public async Task MissingCouponReturns404WithoutEffects(string method, string path)
    {
        using var stripe = new StripeScope();
        await using var host = await CouponHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        using var response = await CouponRequests.SendAsync(host, method, path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ResponseDto>())!;
        Assert.False(body.IsSuccess);
        Assert.Equal("Coupon not found", body.Message);
        Assert.Null(body.Result);
        Assert.Equal(before, await host.SnapshotAsync());
        Assert.Equal(0, host.SaveAttempts);
        Assert.Empty(stripe.Transport.Requests);
    }

    [Fact]
    public async Task AdminCreatesUpdatesDeletesWithExactLocalStripeRequests()
    {
        using var stripe = new StripeScope();
        await using var host = await CouponHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        stripe.Transport.Expect("POST", "/v1/coupons", "{\"id\":\"LOCAL\",\"object\":\"coupon\",\"amount_off\":125,\"currency\":\"usd\"}");
        using var created = await CouponRequests.SendAsync(host, "POST");
        var dto = await SuccessfulCoupon(created);
        Assert.True(dto.CouponId > 2);
        Assert.Equal("LOCAL", dto.CouponCode);
        Assert.Equal(1.25, dto.DiscountAmount);
        Assert.Equal(0, dto.MinAmount);
        var persisted = Assert.Single(await host.RowsAsync(), row => row.CouponId == dto.CouponId);
        Assert.Equal(dto.CouponCode, persisted.CouponCode);
        Assert.Equal(dto.DiscountAmount, persisted.DiscountAmount);
        Assert.Equal(dto.MinAmount, persisted.MinAmount);
        var request = Assert.Single(stripe.Transport.Requests);
        Assert.Equal(new[] { "amount_off=125", "currency=usd", "id=LOCAL", "name=LOCAL" }, request.Body.Split('&').Order().ToArray());
        using var updated = await CouponRequests.SendAsync(host, "PUT", payload: CouponRequests.Payload(dto.CouponId, discount: 2.5, minimum: 10));
        var changed = await SuccessfulCoupon(updated);
        Assert.Equal(dto.CouponId, changed.CouponId);
        Assert.Equal("LOCAL", changed.CouponCode);
        Assert.Equal(2.5, changed.DiscountAmount);
        Assert.Equal(10, changed.MinAmount);
        persisted = Assert.Single(await host.RowsAsync(), row => row.CouponId == dto.CouponId);
        Assert.Equal(2.5, persisted.DiscountAmount);
        Assert.Equal(10, persisted.MinAmount);
        Assert.Single(stripe.Transport.Requests);
        stripe.Transport.Expect("DELETE", "/v1/coupons/LOCAL", "{\"id\":\"LOCAL\",\"object\":\"coupon\",\"deleted\":true}");
        using var deleted = await CouponRequests.SendAsync(host, "DELETE", $"/api/coupon/{dto.CouponId}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.True((await deleted.Content.ReadFromJsonAsync<ResponseDto>())!.IsSuccess);
        Assert.Equal(before, await host.SnapshotAsync());
        Assert.Equal(3, host.SaveAttempts);
        Assert.Equal(2, stripe.Transport.Requests.Count);
        Assert.Equal(("DELETE", "/v1/coupons/LOCAL", ""), stripe.Transport.Requests[1]);
        Assert.Equal(0, stripe.Transport.Pending);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task PersistenceFailureReturnsGeneric500WithoutEffects(string method)
    {
        using var stripe = new StripeScope();
        var failure = new CouponSaveFailure();
        await using var host = await CouponHttpHost.StartAsync(failure);
        var before = await host.SnapshotAsync();
        using var response = await CouponRequests.SendAsync(host, method, method == "DELETE" ? "/api/coupon/1" : "/api/coupon");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        var body = JsonSerializer.Deserialize<ResponseDto>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.False(body.IsSuccess);
        Assert.Equal("An unexpected error occurred", body.Message);
        Assert.Null(body.Result);
        Assert.DoesNotContain(CouponSaveFailure.Detail, raw);
        Assert.DoesNotContain(nameof(InvalidOperationException), raw);
        Assert.DoesNotContain("stackTrace", raw, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, failure.Attempts);
        Assert.Equal(1, host.SaveAttempts);
        Assert.Equal(before, await host.SnapshotAsync());
        Assert.Empty(stripe.Transport.Requests);
    }

    private static async Task<CouponDto> SuccessfulCoupon(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = (await response.Content.ReadFromJsonAsync<ResponseDto>())!;
        Assert.True(envelope.IsSuccess);
        return ((JsonElement)envelope.Result!).Deserialize<CouponDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }
}
