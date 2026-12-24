using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Notifications.Results;
using Fdw.Services.Outbound;
using FdwReferenceNotifications.Email.Registration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace FdwReferenceNotifications.Email.Tests;

/// <summary>
/// FDW-9245: an Email channel connects only to an e-mail server the platform administrator allows, as smtp://host:port, and sends only to
/// recipients whose domain the platform administrator allows. A channel stored before the check is refused when it sends, nothing is opened.
/// </summary>
public sealed class EmailNotificationAddressTests
{
    private static readonly IGenericResult Refusal = GenericResult.Failure(NotificationResultCodes.ByName("NoRecipients"));

    private static EmailNotificationConfiguration Channel() => new() { SmtpHost = "mail.example.com", SmtpPort = 587, FromAddress = "from@example.com" };

    private static INotificationRequest Request(params string[] recipients) =>
        NotificationRequest.Create("Email").WithSubject("s").WithMessage("m").To(recipients).Build();

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Notifications.FDW9245")]
    public void TheTypeStatesTheEmailServerAsTheSmtpAddressItCalls()
    {
        var called = new EmailNotificationType().AddressesCalled(Channel(), NullLogger.Instance);

        called.IsSuccess.ShouldBeTrue();
        called.Value!.Count.ShouldBe(1);
        called.Value[0].ShouldBe(new Uri("smtp://mail.example.com:587"));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Notifications.FDW9245")]
    public void AChannelWithNoEmailServerStatedIsRefusedWhenItIsSaved()
    {
        var called = new EmailNotificationType().AddressesCalled(new EmailNotificationConfiguration { SmtpHost = string.Empty, SmtpPort = 0 }, NullLogger.Instance);

        called.IsFailure.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Notifications.FDW9245")]
    public async Task AnEmailServerThatIsNotListedIsRefusedBeforeAnyConnectionAndNoRecipientIsJudged()
    {
        var addresses = new Mock<IOutboundAddressPolicy>(MockBehavior.Strict);
        addresses.Setup(a => a.Check(It.Is<Uri>(u => u == new Uri("smtp://mail.example.com:587")), It.IsAny<CancellationToken>())).ReturnsAsync(Refusal);
        var domains = new Mock<IRecipientDomainPolicy>(MockBehavior.Strict);
        var sut = new EmailNotificationService(NullLogger<EmailNotificationService>.Instance, Channel(), addresses.Object, domains.Object);

        var result = await sut.Send(Request("to@example.com"), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Code!.Name.ShouldBe("NoRecipients");
        domains.VerifyNoOtherCalls();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Notifications.FDW9245")]
    public async Task ARecipientWhoseDomainIsNotListedIsRefusedBeforeAnyConnection()
    {
        var domains = new Mock<IRecipientDomainPolicy>(MockBehavior.Strict);
        domains.Setup(d => d.Check("to@elsewhere.example.org", It.IsAny<CancellationToken>())).ReturnsAsync(Refusal);
        var sut = new EmailNotificationService(NullLogger<EmailNotificationService>.Instance, Channel(), new AllowEveryAddress(), domains.Object);

        var result = await sut.Send(Request("to@elsewhere.example.org"), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Code!.Name.ShouldBe("NoRecipients");
    }
}
