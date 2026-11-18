using Mango.Services.EMailAPI.Models;
using Mango.Services.EMailAPI.Tests.TestSupport;
using Xunit;

namespace Mango.Services.EMailAPI.Tests.Integration;

[Trait("Category", "Integration")]
public class EmailNotificationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CartPersistsRecipientTotalValidItemsAndOmissionNotice(int nullProducts)
    {
        await using var fixture = new EmailFixture();
        Assert.Empty(await fixture.RowsAsync());
        var cart = EmailData.Cart(nullProducts);
        var before = DateTime.Now;
        await fixture.Service.EmailCartAndLog(cart);
        var after = DateTime.Now;
        var row = Assert.Single(await fixture.RowsAsync());
        AssertAudit(row, "cart@example.invalid", before, after);
        Assert.Contains("<br/>Cart Email Requested", row.Message);
        Assert.Contains("<br/>Total " + cart.CartHeader.CartTotal, row.Message);
        Assert.Contains("<ul>", row.Message);
        Assert.Contains("</ul>", row.Message);
        Assert.Contains("<li>Local Mango x 3</li>", row.Message);
        Assert.Contains("<li>Local Tea x 2</li>", row.Message);
        Assert.Equal(2, row.Message.Split("<li>").Length - 1);
        Assert.DoesNotContain(" x 9", row.Message);
        if (nullProducts == 0) Assert.DoesNotContain("could not be included", row.Message);
        else Assert.Contains($"[{nullProducts} product(s) could not be included]", row.Message);
        Assert.Empty(fixture.Logger.Entries);
    }

    [Fact]
    public async Task RegistrationPersistsCurrentFixedRecipientAndEmailInMessage()
    {
        await using var fixture = new EmailFixture();
        var before = DateTime.Now;
        await fixture.Service.RegisterUserEmailAndLog("registrant@example.invalid");
        var after = DateTime.Now;
        var row = Assert.Single(await fixture.RowsAsync());
        AssertAudit(row, "<<uncorreo>>@<<dominio>>.com", before, after);
        Assert.Equal("User Registeration Successful. <br/> Email : registrant@example.invalid", row.Message);
        Assert.Empty(fixture.Logger.Entries);
    }

    [Fact]
    public async Task OrderPersistsCurrentFixedRecipientAndOrderId()
    {
        await using var fixture = new EmailFixture();
        var before = DateTime.Now;
        await fixture.Service.LogOrderPlaced(EmailData.Order());
        var after = DateTime.Now;
        var row = Assert.Single(await fixture.RowsAsync());
        AssertAudit(row, "dotnetmastery@gmail.com", before, after);
        Assert.Equal("New Order Placed. <br/> Order ID : 73", row.Message);
        Assert.Empty(fixture.Logger.Entries);
    }

    [Fact]
    public async Task SeparateNotificationsAppendAuditRowsAndFixturesRemainIsolated()
    {
        await using var fixture = new EmailFixture();
        await using var isolated = new EmailFixture();
        var before = DateTime.Now;
        await fixture.Service.EmailCartAndLog(EmailData.Cart());
        await fixture.Service.RegisterUserEmailAndLog("registrant@example.invalid");
        await fixture.Service.LogOrderPlaced(EmailData.Order());
        var after = DateTime.Now;
        var rows = await fixture.RowsAsync();
        Assert.Equal(3, rows.Length);
        Assert.Equal(3, rows.Select(row => row.Id).Distinct().Count());
        AssertAudit(rows[0], "cart@example.invalid", before, after);
        Assert.Contains("Local Mango x 3", rows[0].Message);
        AssertAudit(rows[1], "<<uncorreo>>@<<dominio>>.com", before, after);
        Assert.Contains("registrant@example.invalid", rows[1].Message);
        AssertAudit(rows[2], "dotnetmastery@gmail.com", before, after);
        Assert.Contains("Order ID : 73", rows[2].Message);
        Assert.Empty(await isolated.RowsAsync());
        Assert.Empty(fixture.Logger.Entries);
        Assert.Empty(isolated.Logger.Entries);
    }

    private static void AssertAudit(EmailLogger row, string recipient, DateTime before, DateTime after)
    {
        Assert.True(row.Id > 0);
        Assert.Equal(recipient, row.Email);
        Assert.NotEmpty(row.Message);
        Assert.NotNull(row.EmailSent);
        Assert.InRange(row.EmailSent.Value, before, after);
    }
}
