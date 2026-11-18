using Mango.Services.OrderAPI.Models;
using Mango.Services.OrderAPI.Models.Dto;
using Mango.Services.OrderAPI.Utility;

namespace Mango.Services.OrderAPI.Tests.TestSupport;

internal static class OrderData
{
    public static CartDto Cart(double total = 24.126) => new()
    {
        CartHeader = new CartHeaderDto
        {
            UserId = "local-user", CouponCode = "LOCAL", Discount = 1.25, CartTotal = total,
            Name = "Local Buyer", Phone = "000", Email = "buyer@example.invalid"
        },
        CartDetails = [new CartDetailsDto { ProductId = 7, Count = 2, Product = Product() }]
    };

    public static ProductDto Product() => new()
    {
        ProductId = 7, Name = "Local Mango", Price = 12.75, Description = "Synthetic",
        CategoryName = "Local", ImageUrl = "https://image.invalid/mango"
    };

    public static OrderHeader Row(int id, string user = "local-user") => new()
    {
        OrderHeaderId = id, UserId = user, CouponCode = "LOCAL", Discount = 1.25, OrderTotal = 24.5,
        Name = "Local Buyer", Phone = "000", Email = "buyer@example.invalid",
        OrderTime = new DateTime(2026, 1, 1, 12, 0, 0), Status = SD.Status_Pending,
        StripeSessionId = "cs_local", PaymentIntentId = "pi_local",
        OrderDetails = [new OrderDetails { OrderDetailsId = id, OrderHeaderId = id, ProductId = 7,
            Count = 2, ProductName = "Local Mango", Price = 12.75 }]
    };

    public static StripeRequestDto StripeRequest(double discount = 1.25) => new()
    {
        ApprovedUrl = "https://app.invalid/approved", CancelUrl = "https://app.invalid/cancelled",
        OrderHeader = new OrderHeaderDto
        {
            OrderHeaderId = 1, UserId = "local-user", CouponCode = "LOCAL", Discount = discount,
            OrderTotal = 24.5, OrderDetails = [new OrderDetailsDto
            {
                ProductId = 7, ProductName = "Local Mango", Product = Product(), Count = 2, Price = 12.75
            }]
        }
    };
}
