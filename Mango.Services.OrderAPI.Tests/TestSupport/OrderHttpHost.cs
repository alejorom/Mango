using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AutoMapper;
using Mango.MessageBus.Service.IService;
using Mango.Services.OrderAPI.Controllers;
using Mango.Services.OrderAPI.Data;
using Mango.Services.OrderAPI.Extensions;
using Mango.Services.OrderAPI.Models;
using Mango.Services.OrderAPI.Service.IService;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Mango.Services.OrderAPI.Tests.TestSupport;

internal sealed class OrderHttpHost : IAsyncDisposable
{
    private readonly WebApplication _application;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly SaveAttemptCounter _saves;
    public HttpClient Client { get; }
    public MessageBusSpy Bus { get; }
    public UnusedProductService Products { get; }
    public int SaveAttempts => _saves.Attempts;

    private OrderHttpHost(WebApplication application, DbContextOptions<AppDbContext> options,
        SaveAttemptCounter saves, MessageBusSpy bus, UnusedProductService products)
    {
        _application = application;
        _options = options;
        _saves = saves;
        Bus = bus;
        Products = products;
        var addresses = application.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        Client = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(addresses.Addresses.Single()), Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public static async Task<OrderHttpHost> StartAsync()
    {
        var database = "order-tests-" + Guid.NewGuid();
        var root = new InMemoryDatabaseRoot();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(database, root).Options;
        var saves = new SaveAttemptCounter();
        var bus = new MessageBusSpy();
        var products = new UnusedProductService();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(OrderAPIController).Assembly.GetName().Name,
            EnvironmentName = "Testing", Args = []
        });
        builder.Configuration.Sources.Clear();
        var settings = OrderJwt.Settings();
        settings["TopicAndQueueNames:OrderCreatedTopic"] = "local-order-created";
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(database, root).AddInterceptors(saves));
        builder.Services.AddSingleton<IMapper>(MappingConfig.RegisterMaps().CreateMapper());
        builder.Services.AddSingleton<IMessageBus>(bus);
        builder.Services.AddSingleton<IProductService>(products);
        builder.AddAppAuthetication();
        builder.Services.AddAuthorization();
        builder.Services.AddControllers().AddApplicationPart(typeof(OrderAPIController).Assembly);
        var application = builder.Build();
        application.UseAuthentication();
        application.UseAuthorization();
        application.MapControllers();
        try
        {
            await using (var seed = new AppDbContext(options))
            {
                seed.OrderHeaders.AddRange(OrderData.Row(1), OrderData.Row(2), OrderData.Row(3, "other-user"));
                await seed.SaveChangesAsync();
            }
            using var startup = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await application.StartAsync(startup.Token);
            return new OrderHttpHost(application, options, saves, bus, products);
        }
        catch
        {
            await application.DisposeAsync();
            throw;
        }
    }

    public async Task<OrderHeader[]> RowsAsync()
    {
        await using var db = new AppDbContext(_options);
        return await db.OrderHeaders.AsNoTracking().Include(h => h.OrderDetails).OrderBy(h => h.OrderHeaderId).ToArrayAsync();
    }

    public async Task<string[]> SnapshotAsync() => (await RowsAsync()).Select(h => JsonSerializer.Serialize(new
    {
        h.OrderHeaderId, h.UserId, h.CouponCode, h.Discount, h.OrderTotal, h.Name, h.Phone, h.Email,
        h.OrderTime, h.Status, h.PaymentIntentId, h.StripeSessionId,
        Details = h.OrderDetails.OrderBy(d => d.OrderDetailsId).Select(d => new
        {
            d.OrderDetailsId, d.OrderHeaderId, d.ProductId, d.Count, d.ProductName, d.Price
        })
    })).ToArray();

    public async Task<HttpResponseMessage> SendAsync(string path, object? body = null, string kind = "reader", string method = "POST")
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        var token = OrderJwt.Create(kind);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body, body.GetType());
        return await Client.SendAsync(request);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        try
        {
            using var shutdown = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await _application.StopAsync(shutdown.Token);
        }
        finally
        {
            await _application.DisposeAsync();
            await using var db = new AppDbContext(_options);
            await db.Database.EnsureDeletedAsync();
        }
    }
}
