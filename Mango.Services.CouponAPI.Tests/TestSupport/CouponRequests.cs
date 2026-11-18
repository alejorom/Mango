using System.Net.Http.Headers;
using System.Net.Http.Json;
using Mango.Services.CouponAPI.Models.Dto;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Mango.Services.CouponAPI.Tests.TestSupport;

internal static class CouponRequests
{
    public static CouponDto Payload(int id = 0, string code = "LOCAL", double discount = 1.25, int minimum = 0)
        => new() { CouponId = id, CouponCode = code, DiscountAmount = discount, MinAmount = minimum };

    public static async Task<HttpResponseMessage> SendAsync(CouponHttpHost host, string method,
        string path = "/api/coupon", string tokenKind = "admin", CouponDto? payload = null)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT") request.Content = JsonContent.Create(payload ?? Payload(method == "PUT" ? 1 : 0));
        var token = CouponJwt.Create(tokenKind);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await host.Client.SendAsync(request);
    }
}

internal sealed class CouponSaveFailure : SaveChangesInterceptor
{
    public const string Detail = "local-private-persistence-detail";
    public int Attempts { get; private set; }
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Attempts++;
        throw new InvalidOperationException(Detail);
    }
}
