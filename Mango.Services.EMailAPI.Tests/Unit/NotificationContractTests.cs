using System.Text;
using Mango.Services.EMailAPI.Message;
using Mango.Services.EMailAPI.Models.Dto;
using Newtonsoft.Json;
using Xunit;

namespace Mango.Services.EMailAPI.Tests.Unit;

[Trait("Category", "Unit")]
public class NotificationContractTests
{
    [Fact]
    public void CartPayloadDeserializesHeaderDetailsProductsAndNullProduct()
    {
        const string json = """
            {
              "CartHeader": {
                "CartHeaderId": 11, "UserId": "local-user", "CouponCode": "LOCAL",
                "Discount": 1.25, "CartTotal": 38.25, "Name": "Local Buyer",
                "Phone": "000", "Email": "cart@example.invalid"
              },
              "CartDetails": [
                {
                  "CartDetailsId": 41, "CartHeaderId": 11, "ProductId": 7, "Count": 3,
                  "Product": {
                    "ProductId": 7, "Name": "Local Mango", "Price": 12.75,
                    "Description": "Synthetic", "CategoryName": "Local",
                    "ImageUrl": "https://image.invalid/mango", "Count": 2
                  }
                },
                { "CartDetailsId": 42, "CartHeaderId": 11, "ProductId": 8, "Count": 4, "Product": null }
              ]
            }
            """;
        var body = Encoding.UTF8.GetBytes(json);
        var cart = Assert.IsType<CartDto>(JsonConvert.DeserializeObject<CartDto>(Encoding.UTF8.GetString(body)));
        Assert.Equal(11, cart.CartHeader.CartHeaderId);
        Assert.Equal("local-user", cart.CartHeader.UserId);
        Assert.Equal("LOCAL", cart.CartHeader.CouponCode);
        Assert.Equal(1.25, cart.CartHeader.Discount);
        Assert.Equal(38.25, cart.CartHeader.CartTotal);
        Assert.Equal("Local Buyer", cart.CartHeader.Name);
        Assert.Equal("000", cart.CartHeader.Phone);
        Assert.Equal("cart@example.invalid", cart.CartHeader.Email);
        var details = cart.CartDetails!.ToArray();
        Assert.Equal(2, details.Length);
        Assert.Equal(41, details[0].CartDetailsId);
        Assert.Equal(11, details[0].CartHeaderId);
        Assert.Equal(7, details[0].ProductId);
        Assert.Equal(3, details[0].Count);
        var product = Assert.IsType<ProductDto>(details[0].Product);
        Assert.Equal(7, product.ProductId);
        Assert.Equal("Local Mango", product.Name);
        Assert.Equal(12.75, product.Price);
        Assert.Equal("Synthetic", product.Description);
        Assert.Equal("Local", product.CategoryName);
        Assert.Equal("https://image.invalid/mango", product.ImageUrl);
        Assert.Equal(2, product.Count);
        Assert.Equal(42, details[1].CartDetailsId);
        Assert.Equal(11, details[1].CartHeaderId);
        Assert.Equal(8, details[1].ProductId);
        Assert.Equal(4, details[1].Count);
        Assert.Null(details[1].Product);
    }

    [Fact]
    public void RegistrationPayloadIsAJsonString()
    {
        const string json = "\"registrant@example.invalid\"";
        var email = JsonConvert.DeserializeObject<string>(json);
        Assert.Equal("registrant@example.invalid", email);
    }

    [Fact]
    public void OrderPayloadDeserializesRewardsMessageFields()
    {
        const string json = """{"UserId":"local-user","RewardsActivity":25,"OrderId":73}""";
        var message = Assert.IsType<RewardsMessage>(JsonConvert.DeserializeObject<RewardsMessage>(json));
        Assert.Equal("local-user", message.UserId);
        Assert.Equal(25, message.RewardsActivity);
        Assert.Equal(73, message.OrderId);
    }
}
