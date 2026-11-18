using System.ComponentModel.DataAnnotations;
using Mango.Services.CouponAPI.Models;
using Mango.Services.CouponAPI.Models.Dto;
using Xunit;

namespace Mango.Services.CouponAPI.Tests.Unit;

[Trait("Category", "Unit")]
public class CouponContractTests
{
    [Theory]
    [InlineData(null, 1, 0, "CouponCode")]
    [InlineData("", 1, 0, "CouponCode")]
    [InlineData(" ", 1, 0, "CouponCode")]
    [InlineData("SAVE", 0, 0, "DiscountAmount")]
    [InlineData("SAVE", -1, 0, "DiscountAmount")]
    [InlineData("SAVE", 0.009, 0, "DiscountAmount")]
    [InlineData("SAVE", 1, -1, "MinAmount")]
    [InlineData("SAVE", 0.01, 0, null)]
    [InlineData("SAVE", 20, 100, null)]
    public void AnnotationsEnforceImplementedBounds(string? code, double discount, int minimum, string? member)
    {
        var dto = new CouponDto { CouponCode = code!, DiscountAmount = discount, MinAmount = minimum };
        var errors = new List<ValidationResult>();
        Assert.Equal(member is null, Validator.TryValidateObject(dto, new ValidationContext(dto), errors, true));
        if (member is null) Assert.Empty(errors);
        else Assert.Contains(errors, error => error.MemberNames.Contains(member));
    }

    [Fact]
    public void RealMappingPreservesEveryFieldInBothDirections()
    {
        var config = MappingConfig.RegisterMaps();
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();
        var dto = new CouponDto { CouponId = 17, CouponCode = "MiXeD", DiscountAmount = 12.75, MinAmount = 50 };
        var entity = mapper.Map<Coupon>(dto);
        Assert.Equal(dto.CouponId, entity.CouponId);
        Assert.Equal(dto.CouponCode, entity.CouponCode);
        Assert.Equal(dto.DiscountAmount, entity.DiscountAmount);
        Assert.Equal(dto.MinAmount, entity.MinAmount);
        var roundTrip = mapper.Map<CouponDto>(entity);
        Assert.Equal(dto.CouponId, roundTrip.CouponId);
        Assert.Equal(dto.CouponCode, roundTrip.CouponCode);
        Assert.Equal(dto.DiscountAmount, roundTrip.DiscountAmount);
        Assert.Equal(dto.MinAmount, roundTrip.MinAmount);
    }
}
