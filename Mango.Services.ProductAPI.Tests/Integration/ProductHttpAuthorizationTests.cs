using System.Net;
using System.Net.Http.Json;
using Mango.Services.ProductAPI.Models.Dto;
using Mango.Services.ProductAPI.Tests.TestSupport;
using Xunit;

namespace Mango.Services.ProductAPI.Tests.Integration;

[Trait("Category", "Integration")]
public class ProductHttpAuthorizationTests
{
    public static IEnumerable<object[]> WriteRejections()
    {
        foreach (var method in new[] { "POST", "PUT", "DELETE" })
        foreach (var kind in new[] { "signature", "issuer", "audience", "expired", "non-admin" })
            yield return [method, kind];
        yield return ["DELETE", "anonymous"];
    }

    [Theory]
    [MemberData(nameof(WriteRejections))]
    public async Task ProtectedWriteRejectsInvalidIdentityWithoutChangingState(string method, string kind)
    {
        await using var fixture = await PriceApiFixture.StartAsync();
        var before = await fixture.SnapshotAsync();
        var token = kind == "anonymous" ? null : ProductHttpRequests.Token(kind);

        using var response = await ProductHttpRequests.SendAsync(fixture, method, token: token);

        Assert.Equal(kind == "non-admin" ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized, response.StatusCode);
        if (kind != "non-admin") Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
        Assert.Equal(before, await fixture.SnapshotAsync());
        Assert.Equal(0, fixture.SaveAttempts);
    }

    [Theory]
    [InlineData("/api/product")]
    [InlineData("/api/product/221")]
    public async Task NonAdminCanReadCatalog(string path)
    {
        await using var fixture = await PriceApiFixture.StartAsync();
        var before = await fixture.SnapshotAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ProductHttpRequests.Token("non-admin"));

        using var response = await fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ResponseDto>();
        Assert.NotNull(body);
        Assert.True(body.IsSuccess);
        Assert.NotNull(body.Result);
        Assert.Equal(before, await fixture.SnapshotAsync());
        Assert.Equal(0, fixture.SaveAttempts);
    }
}
