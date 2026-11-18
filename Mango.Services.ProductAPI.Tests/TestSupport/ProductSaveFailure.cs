using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Mango.Services.ProductAPI.Tests.TestSupport;

internal sealed class ProductSaveFailure : SaveChangesInterceptor
{
    public const string Detail = "private synthetic persistence detail";
    public int Attempts { get; private set; }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Attempts++;
        throw new InvalidOperationException(Detail);
    }
}
