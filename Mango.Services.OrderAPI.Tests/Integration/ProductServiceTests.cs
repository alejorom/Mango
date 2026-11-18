using System.Net;
using Mango.Services.OrderAPI.Service;
using Mango.Services.OrderAPI.Tests.TestSupport;
using Mango.Services.OrderAPI.Utility;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Xunit;

namespace Mango.Services.OrderAPI.Tests.Integration;

[Trait("Category", "Integration")]
public class ProductServiceTests
{
    [Theory]
    [InlineData("local-access-token", HttpStatusCode.OK)]
    [InlineData(null, HttpStatusCode.OK)]
    [InlineData("local-access-token", HttpStatusCode.BadGateway)]
    public async Task ProductServiceAndHandlerUseNamedClientBearerAndNewtonsoftEnvelope(string? token, HttpStatusCode status)
    {
        using var transport = new LocalProductTransport
        {
            StatusCode = status,
            Json = "{\"IsSuccess\":true,\"Result\":[{\"ProductId\":7,\"Name\":\"Local Mango\",\"Price\":12.75,\"Description\":\"Synthetic\",\"CategoryName\":\"Local\",\"ImageUrl\":\"https://image.invalid/mango\",\"Count\":2}]}"
        };
        using var services = new ServiceCollection().AddSingleton<IAuthenticationService>(new StoredTokenAuthentication(token)).BuildServiceProvider();
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { RequestServices = services } };
        using var handler = new BackendApiAuthenticationHttpClientHandler(accessor) { InnerHandler = transport };
        using var client = Client(handler);
        var factory = new LocalClientFactory(client);
        var product = Assert.Single(await new ProductService(factory).GetProducts());
        Assert.Equal(7, product.ProductId);
        Assert.Equal("Local Mango", product.Name);
        Assert.Equal(12.75, product.Price);
        Assert.Equal("Synthetic", product.Description);
        Assert.Equal("Local", product.CategoryName);
        Assert.Equal("https://image.invalid/mango", product.ImageUrl);
        Assert.Equal(2, product.Count);
        Assert.Equal("Product", Assert.Single(factory.Names));
        var request = Assert.Single(transport.Requests);
        Assert.Equal("GET", request.Method);
        Assert.Equal("/api/product", request.Path);
        Assert.Equal(token is null ? "Bearer" : "Bearer " + token, request.Authorization);
    }

    [Fact]
    public async Task UnsuccessfulEnvelopeReturnsEmptyProducts()
    {
        using var transport = new LocalProductTransport { Json = "{\"IsSuccess\":false,\"Result\":null,\"Message\":\"local rejection\"}" };
        using var client = Client(transport);
        Assert.Empty(await new ProductService(new LocalClientFactory(client)).GetProducts());
        Assert.Single(transport.Requests);
    }

    [Fact]
    public async Task TransportFailurePropagates()
    {
        using var transport = new LocalProductTransport { FailTransport = true };
        using var client = Client(transport);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => new ProductService(new LocalClientFactory(client)).GetProducts());
        Assert.Equal("Local transport failure", error.Message);
        Assert.Single(transport.Requests);
    }

    [Fact]
    public async Task InvalidJsonPropagatesNewtonsoftReaderError()
    {
        using var transport = new LocalProductTransport { Json = "invalid-json" };
        using var client = Client(transport);
        await Assert.ThrowsAsync<JsonReaderException>(() => new ProductService(new LocalClientFactory(client)).GetProducts());
        Assert.Single(transport.Requests);
    }

    private static HttpClient Client(HttpMessageHandler handler) => new(handler, disposeHandler: false)
    {
        BaseAddress = new Uri("https://product.invalid"), Timeout = TimeSpan.FromSeconds(30)
    };
}
