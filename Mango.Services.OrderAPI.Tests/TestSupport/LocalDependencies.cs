using System.Net;
using Mango.MessageBus.Service.IService;
using Mango.Services.OrderAPI.Models.Dto;
using Mango.Services.OrderAPI.Service.IService;

namespace Mango.Services.OrderAPI.Tests.TestSupport;

internal sealed class MessageBusSpy : IMessageBus
{
    public List<(object Payload, string Destination)> Messages { get; } = [];
    public Task PublishMessage(object message, string topic_queue_Name)
    {
        Messages.Add((message, topic_queue_Name));
        return Task.CompletedTask;
    }
}

internal sealed class UnusedProductService : IProductService
{
    public int Calls { get; private set; }
    public Task<IEnumerable<ProductDto>> GetProducts()
    {
        Calls++;
        throw new InvalidOperationException("Unexpected ProductService call");
    }
}

internal sealed class LocalProductTransport : HttpMessageHandler
{
    public List<(string Method, string Path, string? Authorization)> Requests { get; } = [];
    public string Json { get; set; } = "{\"isSuccess\":true,\"result\":[]}";
    public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;
    public bool FailTransport { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add((request.Method.Method, request.RequestUri!.AbsolutePath, request.Headers.Authorization?.ToString()));
        if (request.RequestUri.Host != "product.invalid" || request.Method != HttpMethod.Get
            || request.RequestUri.AbsolutePath != "/api/product")
            throw new InvalidOperationException("Unexpected local Product request");
        if (FailTransport) throw new HttpRequestException("Local transport failure");
        return Task.FromResult(new HttpResponseMessage(StatusCode) { Content = new StringContent(Json) });
    }
}

internal sealed class LocalClientFactory(HttpClient client) : IHttpClientFactory
{
    public List<string> Names { get; } = [];
    public HttpClient CreateClient(string name)
    {
        Names.Add(name);
        if (name != "Product") throw new InvalidOperationException("Unexpected HTTP client name");
        return client;
    }
}
