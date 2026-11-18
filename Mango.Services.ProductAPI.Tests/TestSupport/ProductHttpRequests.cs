using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Mango.Services.ProductAPI.Tests.TestSupport;

internal static class ProductHttpRequests
{
    public static string Token(string kind = "admin")
    {
        var settings = LocalAdminJwt.Settings();
        return ProductTestData.Token(
            role: kind == "non-admin" ? "CUSTOMER" : "ADMIN",
            secret: kind == "signature" ? ProductTestData.Secret : settings["ApiSettings:Secret"]!,
            issuer: kind == "issuer" ? "invalid-issuer" : settings["ApiSettings:Issuer"]!,
            audience: kind == "audience" ? "invalid-audience" : settings["ApiSettings:Audience"]!,
            expired: kind == "expired");
    }

    public static async Task<HttpResponseMessage> SendAsync(PriceApiFixture fixture, string method,
        int id = PriceBoundaryData.TargetId, string? token = null)
    {
        var path = method is "GET" or "DELETE" ? $"/api/product/{id}" : "/api/product";
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT") request.Content = JsonContent.Create(PriceBoundaryData.Request(id: method == "PUT" ? id : 0));
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await fixture.Client.SendAsync(request);
    }
}
