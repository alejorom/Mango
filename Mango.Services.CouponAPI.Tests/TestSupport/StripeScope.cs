using System.Net;
using Stripe;
using Xunit;

namespace Mango.Services.CouponAPI.Tests.TestSupport;

[CollectionDefinition("Stripe serial", DisableParallelization = true)]
public sealed class StripeCollection;

internal sealed class StripeScope : IDisposable
{
    private readonly IStripeClient _previous = StripeConfiguration.StripeClient;
    public LocalStripeTransport Transport { get; } = new();

    public StripeScope() => StripeConfiguration.StripeClient = new StripeClient(
        "sk_test_local_only", httpClient: Transport, apiBase: "https://stripe.invalid");

    public void Dispose() => StripeConfiguration.StripeClient = _previous;
}

internal sealed class LocalStripeTransport : Stripe.IHttpClient
{
    private readonly Queue<(string Method, string Path, string Json)> _expected = new();
    public List<(string Method, string Path, string Body)> Requests { get; } = [];

    public void Expect(string method, string path, string json) => _expected.Enqueue((method, path, json));
    public int Pending => _expected.Count;

    public Task<StripeStreamedResponse> MakeStreamingRequestAsync(StripeRequest request, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("Unexpected local Stripe streaming request");

    public async Task<StripeResponse> MakeRequestAsync(StripeRequest request, CancellationToken cancellationToken = default)
    {
        using var content = request.Content;
        var body = content is null ? "" : await content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.Method.Method, request.Uri.AbsolutePath, body));
        if (request.Uri.Host != "stripe.invalid" || !_expected.TryDequeue(out var expected)
            || request.Method.Method != expected.Method || request.Uri.AbsolutePath != expected.Path)
            throw new InvalidOperationException("Unexpected local Stripe request");
        using var response = new HttpResponseMessage(HttpStatusCode.OK);
        return new StripeResponse(HttpStatusCode.OK, response.Headers, expected.Json);
    }
}
