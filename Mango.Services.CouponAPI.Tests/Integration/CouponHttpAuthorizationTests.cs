using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Mango.Services.CouponAPI.Models.Dto;
using Mango.Services.CouponAPI.Tests.TestSupport;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Mango.Services.CouponAPI.Tests.Integration;

[Collection("Stripe serial")]
[Trait("Category", "Integration")]
public class CouponHttpAuthorizationTests
{
    public static IEnumerable<object[]> UnauthorizedCases()
    {
        (string Method, string Path)[] endpoints =
        [
            ("GET", "/api/coupon"), ("GET", "/api/coupon/1"), ("GET", "/api/coupon/GetByCode/MiXeD"),
            ("POST", "/api/coupon"), ("PUT", "/api/coupon"), ("DELETE", "/api/coupon/1")
        ];
        foreach (var endpoint in endpoints)
        foreach (var kind in new[] { "absent", "signature", "issuer", "audience", "expired" })
            yield return [endpoint.Method, endpoint.Path, kind];
    }

    [Theory]
    [MemberData(nameof(UnauthorizedCases))]
    public async Task EveryEndpointRejectsMissingOrInvalidJwtWithoutEffects(string method, string path, string kind)
    {
        using var stripe = new StripeScope();
        await using var host = await CouponHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        using var response = await CouponRequests.SendAsync(host, method, path, kind);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
        Assert.Equal(before, await host.SnapshotAsync());
        Assert.Equal(0, host.SaveAttempts);
        Assert.Empty(stripe.Transport.Requests);
    }

    [Theory]
    [InlineData("POST", "/api/coupon")]
    [InlineData("PUT", "/api/coupon")]
    [InlineData("DELETE", "/api/coupon/1")]
    public async Task ReaderCannotWriteAndCausesNoEffects(string method, string path)
    {
        using var stripe = new StripeScope();
        await using var host = await CouponHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        using var response = await CouponRequests.SendAsync(host, method, path, "reader");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(before, await host.SnapshotAsync());
        Assert.Equal(0, host.SaveAttempts);
        Assert.Empty(stripe.Transport.Requests);
    }

    public static IEnumerable<object[]> InvalidPayloads()
    {
        foreach (var method in new[] { "POST", "PUT" })
        {
            yield return [method, "missing-code", "CouponCode"];
            yield return [method, "empty-code", "CouponCode"];
            yield return [method, "blank-code", "CouponCode"];
            yield return [method, "zero-discount", "DiscountAmount"];
            yield return [method, "negative-discount", "DiscountAmount"];
            yield return [method, "below-minimum", "DiscountAmount"];
            yield return [method, "negative-minimum", "MinAmount"];
        }
    }

    [Theory]
    [MemberData(nameof(InvalidPayloads))]
    public async Task InvalidAdminPayloadReturnsValidation400WithoutEffects(string method, string invalid, string member)
    {
        using var stripe = new StripeScope();
        await using var host = await CouponHttpHost.StartAsync();
        var before = await host.SnapshotAsync();
        var payload = CouponRequests.Payload(method == "PUT" ? 1 : 0);
        switch (invalid)
        {
            case "missing-code": payload.CouponCode = null!; break;
            case "empty-code": payload.CouponCode = ""; break;
            case "blank-code": payload.CouponCode = " "; break;
            case "zero-discount": payload.DiscountAmount = 0; break;
            case "negative-discount": payload.DiscountAmount = -1; break;
            case "below-minimum": payload.DiscountAmount = 0.009; break;
            case "negative-minimum": payload.MinAmount = -1; break;
            default: throw new ArgumentOutOfRangeException(nameof(invalid));
        }
        using var response = await CouponRequests.SendAsync(host, method, payload: payload);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal(400, problem.Status);
        Assert.True(problem.Errors.ContainsKey(member));
        Assert.NotEmpty(problem.Errors[member]);
        Assert.Equal(before, await host.SnapshotAsync());
        Assert.Equal(0, host.SaveAttempts);
        Assert.Empty(stripe.Transport.Requests);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    public async Task AnnotatedLowerBoundsAreAcceptedAndPersisted(string method)
    {
        using var stripe = new StripeScope();
        await using var host = await CouponHttpHost.StartAsync();
        var before = await host.RowsAsync();
        if (method == "POST") stripe.Transport.Expect("POST", "/v1/coupons", "{\"id\":\"BOUNDARY\",\"object\":\"coupon\",\"amount_off\":1,\"currency\":\"usd\"}");
        var payload = CouponRequests.Payload(method == "PUT" ? 1 : 0, "BOUNDARY", 0.01, 0);
        using var response = await CouponRequests.SendAsync(host, method, payload: payload);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ResponseDto>())!;
        Assert.True(body.IsSuccess);
        var dto = ((JsonElement)body.Result!).Deserialize<CouponDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal("BOUNDARY", dto.CouponCode);
        Assert.Equal(0.01, dto.DiscountAmount);
        Assert.Equal(0, dto.MinAmount);
        var after = await host.RowsAsync();
        Assert.Equal(before.Length + (method == "POST" ? 1 : 0), after.Length);
        var row = Assert.Single(after, row => row.CouponId == dto.CouponId);
        Assert.Equal(dto.CouponCode, row.CouponCode);
        Assert.Equal(0.01, row.DiscountAmount);
        Assert.Equal(0, row.MinAmount);
        foreach (var original in before.Where(row => method == "POST" || row.CouponId != 1))
            Assert.Equal(JsonSerializer.Serialize(original), JsonSerializer.Serialize(Assert.Single(after, row => row.CouponId == original.CouponId)));
        Assert.Equal(1, host.SaveAttempts);
        if (method == "POST")
        {
            var request = Assert.Single(stripe.Transport.Requests);
            Assert.Equal(new[] { "amount_off=1", "currency=usd", "id=BOUNDARY", "name=BOUNDARY" }, request.Body.Split('&').Order().ToArray());
        }
        else Assert.Empty(stripe.Transport.Requests);
        Assert.Equal(0, stripe.Transport.Pending);
    }
}
