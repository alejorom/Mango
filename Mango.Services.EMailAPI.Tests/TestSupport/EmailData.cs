using Mango.Services.EMailAPI.Message;
using Mango.Services.EMailAPI.Models.Dto;

namespace Mango.Services.EMailAPI.Tests.TestSupport;

internal static class EmailData
{
    public static CartDto Cart(int nullProducts = 0)
    {
        var details = new List<CartDetailsDto>
        {
            new() { ProductId = 7, Count = 3, Product = new ProductDto
            {
                ProductId = 7, Name = "Local Mango", Price = 12.75, Description = "Synthetic Mango",
                CategoryName = "Local", ImageUrl = "https://image.invalid/mango"
            } },
            new() { ProductId = 8, Count = 2, Product = new ProductDto
            {
                ProductId = 8, Name = "Local Tea", Price = 5.5, Description = "Synthetic Tea",
                CategoryName = "Local", ImageUrl = "https://image.invalid/tea"
            } }
        };
        for (var index = 0; index < nullProducts; index++)
            details.Add(new CartDetailsDto { ProductId = 100 + index, Count = 9, Product = null });
        return new CartDto
        {
            CartHeader = new CartHeaderDto
            {
                CartHeaderId = 11, UserId = "local-user", CouponCode = "LOCAL", Discount = 1.25,
                CartTotal = 49.25, Name = "Local Buyer", Phone = "000", Email = "cart@example.invalid"
            },
            CartDetails = details
        };
    }

    public static RewardsMessage Order() => new() { OrderId = 73, UserId = "local-user", RewardsActivity = 25 };
}
