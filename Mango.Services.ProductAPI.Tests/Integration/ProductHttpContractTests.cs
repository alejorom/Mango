using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Mango.Services.ProductAPI.Models.Dto;
using Mango.Services.ProductAPI.Tests.TestSupport;
using Xunit;

namespace Mango.Services.ProductAPI.Tests.Integration;

[Trait("Category", "Integration")]
public class ProductHttpContractTests
{
    [Fact]
    public async Task AdminDeletesExistingProductAndPreservesOtherRows()
    {
        await using var fixture = await PriceApiFixture.StartAsync();
        var before = await fixture.RowsAsync();

        using var response = await ProductHttpRequests.SendAsync(fixture, "DELETE", token: ProductHttpRequests.Token());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ResponseDto>();
        Assert.NotNull(body);
        Assert.True(body.IsSuccess);
        var after = await fixture.RowsAsync();
        Assert.Equal(before.Length - 1, after.Length);
        Assert.DoesNotContain(after, row => row.ProductId == PriceBoundaryData.TargetId);
        foreach (var original in before.Where(row => row.ProductId != PriceBoundaryData.TargetId))
            Assert.Equal(JsonSerializer.Serialize(original), JsonSerializer.Serialize(Assert.Single(after, row => row.ProductId == original.ProductId)));
        Assert.Equal(1, fixture.SaveAttempts);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task MissingProductReturns404WithoutSaving(string method)
    {
        await using var fixture = await PriceApiFixture.StartAsync();
        var before = await fixture.SnapshotAsync();
        var token = method == "GET" ? null : ProductHttpRequests.Token();

        using var response = await ProductHttpRequests.SendAsync(fixture, method, ProductTestData.MissingId, token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ResponseDto>();
        Assert.NotNull(body);
        Assert.False(body.IsSuccess);
        Assert.Equal("Product not found", body.Message);
        Assert.Null(body.Result);
        Assert.Equal(before, await fixture.SnapshotAsync());
        Assert.Equal(0, fixture.SaveAttempts);
    }

    [Fact]
    public async Task PersistenceFailureReturnsGeneric500WithoutLeakingException()
    {
        var failure = new ProductSaveFailure();
        await using var fixture = await PriceApiFixture.StartAsync(failure);
        var before = await fixture.SnapshotAsync();

        using var response = await ProductHttpRequests.SendAsync(fixture, "POST", token: ProductHttpRequests.Token());

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        var body = JsonSerializer.Deserialize<ResponseDto>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(body);
        Assert.False(body.IsSuccess);
        Assert.Equal("An unexpected error occurred", body.Message);
        Assert.Null(body.Result);
        Assert.DoesNotContain(ProductSaveFailure.Detail, raw);
        Assert.DoesNotContain(nameof(InvalidOperationException), raw);
        Assert.DoesNotContain("stackTrace", raw, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, failure.Attempts);
        Assert.Equal(1, fixture.SaveAttempts);
        Assert.Equal(before, await fixture.SnapshotAsync());
    }
}
