using Mango.Services.OrderAPI.Models;
using Mango.Services.OrderAPI.Models.Dto;
using Mango.Services.OrderAPI.Tests.TestSupport;
using Xunit;

namespace Mango.Services.OrderAPI.Tests.Unit;

[Trait("Category", "Unit")]
public class OrderMappingTests
{
    [Fact]
    public void CartMappingUsesTotalAndProductNameAndPrice()
    {
        var mapper = MappingConfig.RegisterMaps().CreateMapper();
        var cart = OrderData.Cart();
        var header = mapper.Map<OrderHeaderDto>(cart.CartHeader);
        Assert.Equal(cart.CartHeader.CartTotal, header.OrderTotal);
        Assert.Equal(cart.CartHeader.UserId, header.UserId);
        Assert.Equal(cart.CartHeader.CouponCode, header.CouponCode);
        Assert.Equal(cart.CartHeader.Discount, header.Discount);
        Assert.Equal(cart.CartHeader.Name, header.Name);
        Assert.Equal(cart.CartHeader.Phone, header.Phone);
        Assert.Equal(cart.CartHeader.Email, header.Email);
        Assert.Equal(header.OrderTotal, mapper.Map<CartHeaderDto>(header).CartTotal);
        var detail = mapper.Map<OrderDetailsDto>(Assert.Single(cart.CartDetails!));
        Assert.Equal(7, detail.ProductId);
        Assert.Equal(2, detail.Count);
        Assert.Equal("Local Mango", detail.ProductName);
        Assert.Equal(12.75, detail.Price);
        Assert.Equal(7, mapper.Map<CartDetailsDto>(detail).ProductId);
    }

    [Fact]
    public void EntityMappingPreservesHeaderAndDetailsInBothDirections()
    {
        var mapper = MappingConfig.RegisterMaps().CreateMapper();
        var entity = OrderData.Row(17);
        var dto = mapper.Map<OrderHeaderDto>(entity);
        var restored = mapper.Map<OrderHeader>(dto);
        foreach (var item in new[] { entity, restored })
        {
            Assert.Equal(17, item.OrderHeaderId);
            Assert.Equal("local-user", item.UserId);
            Assert.Equal("LOCAL", item.CouponCode);
            Assert.Equal(1.25, item.Discount);
            Assert.Equal(24.5, item.OrderTotal);
            Assert.Equal("Local Buyer", item.Name);
            Assert.Equal("000", item.Phone);
            Assert.Equal("buyer@example.invalid", item.Email);
            Assert.Equal(entity.OrderTime, item.OrderTime);
            Assert.Equal("Pending", item.Status);
            Assert.Equal("cs_local", item.StripeSessionId);
            Assert.Equal("pi_local", item.PaymentIntentId);
            var detail = Assert.Single(item.OrderDetails);
            Assert.Equal(17, detail.OrderDetailsId);
            Assert.Equal(17, detail.OrderHeaderId);
            Assert.Equal(7, detail.ProductId);
            Assert.Equal(2, detail.Count);
            Assert.Equal("Local Mango", detail.ProductName);
            Assert.Equal(12.75, detail.Price);
        }
        Assert.Equal(17, dto.OrderHeaderId);
        Assert.Equal("Local Mango", Assert.Single(dto.OrderDetails).ProductName);
    }
}
