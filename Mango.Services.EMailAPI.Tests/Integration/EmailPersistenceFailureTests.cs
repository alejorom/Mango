using Mango.Services.EMailAPI.Tests.TestSupport;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Mango.Services.EMailAPI.Tests.Integration;

[Trait("Category", "Integration")]
public class EmailPersistenceFailureTests
{
    [Theory]
    [InlineData("cart", "cart@example.invalid")]
    [InlineData("registration", "<<uncorreo>>@<<dominio>>.com")]
    [InlineData("order", "dotnetmastery@gmail.com")]
    public async Task SaveFailureLogsOriginalExceptionAndRecipientThenPropagatesWithoutRow(string notification, string recipient)
    {
        var failure = new FailingEmailSave();
        await using var fixture = new EmailFixture(failure);
        Assert.Empty(await fixture.RowsAsync());
        Func<Task> operation = notification switch
        {
            "cart" => () => fixture.Service.EmailCartAndLog(EmailData.Cart()),
            "registration" => () => fixture.Service.RegisterUserEmailAndLog("registrant@example.invalid"),
            "order" => () => fixture.Service.LogOrderPlaced(EmailData.Order()),
            _ => throw new ArgumentOutOfRangeException(nameof(notification))
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(operation);

        Assert.Same(failure.Failure, error);
        Assert.Equal(1, failure.AsyncAttempts);
        Assert.Equal(0, failure.SyncAttempts);
        Assert.Empty(await fixture.RowsAsync());
        var log = Assert.Single(fixture.Logger.Entries);
        Assert.Equal(LogLevel.Error, log.Level);
        Assert.Same(error, log.Exception);
        Assert.Equal("DB persistence failed for email: " + recipient, log.Message);
        Assert.Equal(recipient, log.Properties["Email"]);
        Assert.Equal("DB persistence failed for email: {Email}", log.Properties["{OriginalFormat}"]);
    }
}
