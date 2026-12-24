using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Notifications.Results;
using Fdw.Services.Outbound;
using FdwReferenceNotifications.Teams.Registration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace FdwReferenceNotifications.Teams.Tests;

/// <summary>
/// FDW-9245: a Teams channel calls only addresses the platform administrator allows. The type states the address it calls, and a channel stored
/// before the check is refused when it sends, with the coded failure and nothing posted.
/// </summary>
public sealed class TeamsNotificationAddressTests
{

    private static readonly IGenericResult NotAllowed = GenericResult.Failure(NotificationResultCodes.ByName("NoRecipients"));

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Notifications.FDW9245")]
    public void TheTypeStatesTheDefaultWebhookAddressAsTheAddressItCalls()
    {
        var called = new TeamsNotificationType().AddressesCalled(
            new TeamsNotificationConfiguration { DefaultWebhookUrl = "https://example.webhook.office.com/webhookb2/abc" },
            NullLogger.Instance);

        called.IsSuccess.ShouldBeTrue();
        called.Value!.Count.ShouldBe(1);
        called.Value[0].Host.ShouldBe("example.webhook.office.com");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Notifications.FDW9245")]
    public void ATypeWhoseChannelStatesNoAddressCallsNone()
    {
        var called = new TeamsNotificationType().AddressesCalled(new TeamsNotificationConfiguration { DefaultWebhookUrl = null }, NullLogger.Instance);

        called.IsSuccess.ShouldBeTrue();
        called.Value!.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("not an address")]
    [InlineData("ftp://example.com/hook")]
    [InlineData("file:///etc/passwd")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Notifications.FDW9245")]
    public void AnAddressThatIsNotHttpOrHttpsIsRefusedAndTheRefusalNeverStatesIt(string address)
    {
        var called = new TeamsNotificationType().AddressesCalled(new TeamsNotificationConfiguration { DefaultWebhookUrl = address }, NullLogger.Instance);

        called.IsFailure.ShouldBeTrue();
        called.Code!.Name.ShouldBe("NotificationAddressUndetermined");
        (called.CurrentMessage ?? string.Empty).ShouldNotContain(address);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Notifications.FDW9245")]
    public async Task AChannelStoredBeforeTheCheckIsRefusedWhenItSendsAndNothingIsPosted()
    {
        var handler = new MockHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK));
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(TeamsNotificationService.ClientName)).Returns(new HttpClient(handler));
        var policy = new Mock<IOutboundAddressPolicy>(MockBehavior.Strict);
        policy.Setup(p => p.Check(It.Is<Uri>(u => u.Host == "internal.example.com"), It.IsAny<CancellationToken>())).ReturnsAsync(NotAllowed);
        var sut = new TeamsNotificationService(
            NullLogger<TeamsNotificationService>.Instance,
            factory.Object,
            new TeamsNotificationConfiguration { DefaultWebhookUrl = "https://internal.example.com/hook" },
            policy.Object);
        var request = NotificationRequest.Create("Teams").WithSubject("s").WithMessage("m").To(new[] { "https://internal.example.com/hook" }).Build();

        var result = await sut.Send(request, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Code!.Name.ShouldBe("NoRecipients");
        handler.CallCount.ShouldBe(0);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Notifications.FDW9245")]
    public async Task ARecipientASendNamesIsJudgedLikeTheChannelsOwnAddressAndOneRefusedAddressStopsEverySend()
    {
        var handler = new MockHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK));
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(TeamsNotificationService.ClientName)).Returns(new HttpClient(handler));
        var policy = new Mock<IOutboundAddressPolicy>(MockBehavior.Strict);
        policy.Setup(p => p.Check(It.Is<Uri>(u => u.Host == "allowed.example.com"), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult.Success());
        policy.Setup(p => p.Check(It.Is<Uri>(u => u.Host == "metadata.internal"), It.IsAny<CancellationToken>())).ReturnsAsync(NotAllowed);
        var sut = new TeamsNotificationService(
            NullLogger<TeamsNotificationService>.Instance,
            factory.Object,
            new TeamsNotificationConfiguration { DefaultWebhookUrl = "https://allowed.example.com/hook" },
            policy.Object);
        var request = NotificationRequest.Create("Teams").WithSubject("s").WithMessage("m")
            .To(new[] { "https://allowed.example.com/hook", "http://metadata.internal/latest" }).Build();

        var result = await sut.Send(request, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        handler.CallCount.ShouldBe(0);
    }
}
