using System.Text.Json;
using AutoMapper;
using Mango.Services.CouponAPI.Extensions;
using Mango.Services.CouponAPI;
using Mango.Services.CouponAPI.Controllers;
using Mango.Services.CouponAPI.Data;
using Mango.Services.CouponAPI.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Mango.Services.CouponAPI.Tests.TestSupport;

internal sealed class CouponHttpHost : IAsyncDisposable
{
    private readonly WebApplication _application;
    private readonly DbContextOptions<AppDbContext> _inspectionOptions;
    private readonly SaveAttemptCounter _saves;
    public HttpClient Client { get; }
    public int SaveAttempts => _saves.Attempts;

    private CouponHttpHost(WebApplication application, DbContextOptions<AppDbContext> inspectionOptions, SaveAttemptCounter saves)
    {
        _application = application;
        _inspectionOptions = inspectionOptions;
        _saves = saves;
        var addresses = application.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        Client = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(addresses.Addresses.Single()), Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public static async Task<CouponHttpHost> StartAsync(IInterceptor? additionalInterceptor = null)
    {
        var database = "coupon-tests-" + Guid.NewGuid();
        var root = new InMemoryDatabaseRoot();
        var inspectionOptions = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(database, root).Options;
        var saves = new SaveAttemptCounter();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(CouponAPIController).Assembly.GetName().Name,
            EnvironmentName = "Testing", Args = []
        });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(CouponJwt.Settings());
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDbContext<AppDbContext>(options =>
        {
            options.UseInMemoryDatabase(database, root).AddInterceptors(saves);
            if (additionalInterceptor is not null) options.AddInterceptors(additionalInterceptor);
        });
        builder.Services.AddSingleton<IMapper>(MappingConfig.RegisterMaps().CreateMapper());
        builder.AddAppAuthetication();
        builder.Services.AddAuthorization();
        builder.Services.AddControllers().AddApplicationPart(typeof(CouponAPIController).Assembly);
        var application = builder.Build();
        application.UseAuthentication();
        application.UseAuthorization();
        application.MapControllers();
        try
        {
            await using (var seed = new AppDbContext(inspectionOptions))
            {
                seed.Coupons.AddRange(new Coupon { CouponId = 1, CouponCode = "MiXeD", DiscountAmount = 12.75, MinAmount = 50 },
                    new Coupon { CouponId = 2, CouponCode = "CONTROL", DiscountAmount = 5, MinAmount = 0 });
                await seed.SaveChangesAsync();
            }
            using var startup = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await application.StartAsync(startup.Token);
            return new CouponHttpHost(application, inspectionOptions, saves);
        }
        catch
        {
            await application.DisposeAsync();
            throw;
        }
    }

    public async Task<Coupon[]> RowsAsync()
    {
        await using var db = new AppDbContext(_inspectionOptions);
        return await db.Coupons.AsNoTracking().OrderBy(p => p.CouponId).ToArrayAsync();
    }

    public async Task<string[]> SnapshotAsync() => (await RowsAsync()).Select(p => JsonSerializer.Serialize(p)).ToArray();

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
        }
    }
}
