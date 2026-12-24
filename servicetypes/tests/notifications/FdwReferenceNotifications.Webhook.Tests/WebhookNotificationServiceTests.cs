using System.Net;
using Fdw.Abstractions;
using Fdw.Results;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq.Protected;

namespace FdwReferenceNotifications.Webhook.Tests;

/// <summary>
/// Tests for WebhookNotificationService behavior.
/// </summary>
public sealed class WebhookNotificationServiceTests
{
    private static WebhookNotificationConfiguration BuildConfig(
        string? url = "https://hooks.example.com/notify",
        string? payloadTemplate = null) =>
        new()
        {
            Url = url,
            Method = "POST",
            ContentType = "application/json",
            TimeoutSeconds = 30,
            RetryCount = 0,
            PayloadTemplate = payloadTemplate
        };

    private static NotificationRequest BuildRequest(string message = "Test message") =>
        new(
            channelName: "Webhook",
            recipients: new[] { "https://hooks.example.com" },
            subject: "Test Subject",
            message: message,
            priority: NotificationPriorities.Normal);

    private static (WebhookNotificationService service, Mock<HttpMessageHandler> handler) BuildServiceWithHandler(
        WebhookNotificationConfiguration config,
        HttpStatusCode responseCode = HttpStatusCode.OK)
    {
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(responseCode)
            {
                Content = new StringContent("{\"ok\": true}")
            });

        var httpClient = new HttpClient(handlerMock.Object);
        var httpClientFactoryMock = new Mock<IHttpClientFactory>();
        httpClientFactoryMock
            .Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(httpClient);

        var logger = NullLogger<WebhookNotificationService>.Instance;
        var service = new WebhookNotificationService(logger, httpClientFactoryMock.Object, Mock.Of<ISecretManagerProvider>(), new AuthenticationContextAccessor(), config);

        return (service, handlerMock);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ServiceTypeIsNotification()
    {
        // Why "Notification" and not "Webhook": IPlatformService.ServiceType is the service
        // CATEGORY, not the specific implementation kind -- every notification implementation
        // (Console, Teams, Webhook) returns the same category. Channel is what distinguishes them.
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config);

        service.ServiceType.ShouldBe("Notification");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void IsAvailableWhenUrlIsConfigured()
    {
        // Arrange
        var config = BuildConfig(url: "https://hooks.example.com");
        var (service, _) = BuildServiceWithHandler(config);

        // Assert
        service.IsAvailable.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void IsNotAvailableWhenUrlIsNull()
    {
        // Arrange
        var config = BuildConfig(url: null);
        var (service, _) = BuildServiceWithHandler(config);

        // Assert
        service.IsAvailable.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void IsNotAvailableWhenUrlIsEmpty()
    {
        // Arrange
        var config = BuildConfig(url: string.Empty);
        var (service, _) = BuildServiceWithHandler(config);

        // Assert
        service.IsAvailable.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ChannelIsWebhookChannel()
    {
        // Arrange
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config);

        // Assert
        service.Channel.ShouldNotBeNull();
        service.Channel.Name.ShouldBe("Webhook");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void IdIsNonEmptyGuid()
    {
        // Arrange
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config);

        // Assert
        service.Id.ShouldNotBeNullOrEmpty();
        Guid.TryParse(service.Id, out _).ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ValidateReturnsFailureWhenUrlIsNotConfigured()
    {
        // Arrange
        var config = BuildConfig(url: null);
        var (service, _) = BuildServiceWithHandler(config);
        var request = BuildRequest();

        // Act
        var result = service.Validate(request);

        // Assert
        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ValidateReturnsFailureWhenMessageIsEmpty()
    {
        // Arrange
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config);
        var request = BuildRequest(message: string.Empty);

        // Act
        var result = service.Validate(request);

        // Assert
        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ValidateReturnsFailureWhenUrlIsInvalid()
    {
        // Arrange
        var config = BuildConfig(url: "not-a-valid-url");
        var (service, _) = BuildServiceWithHandler(config);
        var request = BuildRequest();

        // Act
        var result = service.Validate(request);

        // Assert
        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ValidateReturnsSuccessForValidRequest()
    {
        // Arrange
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config);
        var request = BuildRequest();

        // Act
        var result = service.Validate(request);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task SendPostsHttpRequestToConfiguredUrl()
    {
        // Arrange
        var config = BuildConfig();
        var (service, handlerMock) = BuildServiceWithHandler(config);
        var request = BuildRequest();

        // Act
        var result = await service.Send(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        handlerMock.Protected().Verify(
            "SendAsync",
            Times.Once(),
            ItExpr.Is<HttpRequestMessage>(r => r.RequestUri!.ToString() == "https://hooks.example.com/notify"),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task SendReturnsSuccessForOkResponse()
    {
        // Arrange
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config, HttpStatusCode.OK);
        var request = BuildRequest();

        // Act
        var result = await service.Send(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task SendReturnsFailedNotificationResultForBadResponse()
    {
        // Arrange
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config, HttpStatusCode.InternalServerError);
        var request = BuildRequest();

        // Act
        var result = await service.Send(request, TestContext.Current.CancellationToken);

        // Assert
        // The outer GenericResult is Success (Send doesn't throw), but the notification result indicates failure
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task SendHandlesHttpExceptionGracefully()
    {
        // Arrange
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Connection refused"));

        var httpClientFactoryMock = new Mock<IHttpClientFactory>();
        httpClientFactoryMock
            .Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(new HttpClient(handlerMock.Object));

        var config = BuildConfig();
        var service = new WebhookNotificationService(
            NullLogger<WebhookNotificationService>.Instance,
            httpClientFactoryMock.Object,
            Mock.Of<ISecretManagerProvider>(), new AuthenticationContextAccessor(),
            config);

        var request = BuildRequest();

        // Act
        var result = await service.Send(request, TestContext.Current.CancellationToken);

        // Assert - Exception is caught and returned as failure, not rethrown
        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P2")]
    [Trait("Category", "Api")]
    public async Task SendWithPayloadTemplateReplacesTokens()
    {
        // Arrange
        const string template = "{\"text\": \"{subject}: {body}\", \"type\": \"{type}\"}";
        var config = BuildConfig(payloadTemplate: template);
        string? body = null;

        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .Returns(async (HttpRequestMessage req, CancellationToken cancellationToken) =>
            {
                // Why the body is read here: the client disposes the request and its content when the send completes, so a read after Send throws.
                body = await req.Content!.ReadAsStringAsync(cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK);
            });

        var httpClientFactoryMock = new Mock<IHttpClientFactory>();
        httpClientFactoryMock
            .Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(new HttpClient(handlerMock.Object));

        var service = new WebhookNotificationService(
            NullLogger<WebhookNotificationService>.Instance,
            httpClientFactoryMock.Object,
            Mock.Of<ISecretManagerProvider>(), new AuthenticationContextAccessor(),
            config);

        var request = BuildRequest("Hello World");

        // Act
        await service.Send(request, TestContext.Current.CancellationToken);

        // Assert - payload should have tokens replaced
        body.ShouldNotBeNull();
        body.ShouldContain("Test Subject");
        body.ShouldContain("Hello World");
        body.ShouldNotContain("{subject}");
        body.ShouldNotContain("{body}");
    }

    [Fact]
    [Trait("Priority", "P2")]
    [Trait("Category", "Api")]
    public async Task SendWithoutPayloadTemplateUsesDefaultJsonPayload()
    {
        // Arrange
        var config = BuildConfig(payloadTemplate: null);
        string? body = null;

        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .Returns(async (HttpRequestMessage req, CancellationToken cancellationToken) =>
            {
                // Why the body is read here: the client disposes the request and its content when the send completes, so a read after Send throws.
                body = await req.Content!.ReadAsStringAsync(cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK);
            });

        var httpClientFactoryMock = new Mock<IHttpClientFactory>();
        httpClientFactoryMock
            .Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(new HttpClient(handlerMock.Object));

        var service = new WebhookNotificationService(
            NullLogger<WebhookNotificationService>.Instance,
            httpClientFactoryMock.Object,
            Mock.Of<ISecretManagerProvider>(), new AuthenticationContextAccessor(),
            config);

        var request = BuildRequest();

        // Act
        await service.Send(request, TestContext.Current.CancellationToken);

        // Assert - payload should be standard JSON
        body.ShouldNotBeNull();
        body.ShouldContain("\"subject\"");
        body.ShouldContain("\"body\"");
        body.ShouldContain("\"type\"");
        body.ShouldContain("\"timestamp\"");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task ExecuteTypedReturnsFailureForUnsupportedCommand()
    {
        // Arrange
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config);
        var unsupportedCommand = new Mock<IGenericCommand>().Object;

        // Act
        var result = await service.Execute<INotificationResult>(unsupportedCommand, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task ExecuteNonGenericReturnsFailureForUnsupportedCommand()
    {
        // Arrange
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config);
        var unsupportedCommand = new Mock<IGenericCommand>().Object;

        // Act
        var result = await service.Execute(unsupportedCommand, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task ExecuteNonGenericReturnsSuccessForValidRequest()
    {
        // Arrange
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config);
        var request = BuildRequest();

        // Act
        var result = await service.Execute(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ConstructorThrowsWhenLoggerIsNull()
    {
        // Arrange
        var config = BuildConfig();
        var httpClientFactory = new Mock<IHttpClientFactory>().Object;

        // Act & Assert
        Should.Throw<ArgumentNullException>(() =>
            new WebhookNotificationService(null!, httpClientFactory, Mock.Of<ISecretManagerProvider>(), new AuthenticationContextAccessor(), config));
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ConstructorThrowsWhenHttpClientFactoryIsNull()
    {
        // Arrange
        var config = BuildConfig();

        // Act & Assert
        Should.Throw<ArgumentNullException>(() =>
            new WebhookNotificationService(
                NullLogger<WebhookNotificationService>.Instance,
                null!,
                Mock.Of<ISecretManagerProvider>(), new AuthenticationContextAccessor(),
                config));
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ConstructorThrowsWhenConfigurationIsNull()
    {
        // Arrange
        var httpClientFactory = new Mock<IHttpClientFactory>().Object;

        // Act & Assert
        Should.Throw<ArgumentNullException>(() =>
            new WebhookNotificationService(
                NullLogger<WebhookNotificationService>.Instance,
                httpClientFactory,
                Mock.Of<ISecretManagerProvider>(), new AuthenticationContextAccessor(),
                null!));
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void DisposeDoesNotThrow()
    {
        // Arrange
        var config = BuildConfig();
        var (service, _) = BuildServiceWithHandler(config);

        // Act & Assert
        Should.NotThrow(() => service.Dispose());
    }

    private const string SecretValueText = "s3cr3t-value-for-the-test";

    // The request the service sent, for the header the secret travels in.
    private static (WebhookNotificationService service, List<HttpRequestMessage> sent) BuildSecretService(
        WebhookNotificationConfiguration config,
        Mock<ISecretManagerProvider> secretManagers,
        AuthenticationContextAccessor? accessor = null)
    {
        var sent = new List<HttpRequestMessage>();
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Callback<HttpRequestMessage, CancellationToken>((message, _) => sent.Add(message))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK));
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(new HttpClient(handlerMock.Object));
        var service = new WebhookNotificationService(
            NullLogger<WebhookNotificationService>.Instance, factory.Object, secretManagers.Object, accessor ?? new AuthenticationContextAccessor(), config);
        return (service, sent);
    }

    private static Mock<ISecretManagerProvider> SecretManagerHolding(string name, string key, string value)
    {
        var manager = new Mock<ISecretManager>();
        manager.Setup(m => m.Execute(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<SecretValue>.Success(new SecretValue(key, value)));
        var provider = new Mock<ISecretManagerProvider>();
        provider.Setup(p => p.Get(name, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ISecretManager>.Success(manager.Object));
        return provider;
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANamedSecretIsSentInTheWebhookSecretHeader()
    {
        var config = BuildConfig();
        config.SecretManagerName = "Main";
        config.SecretKeyName = "partner-hook";
        config.SecretReferenceStatedBy = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000001");
        var (service, sent) = BuildSecretService(config, SecretManagerHolding("Main", "partner-hook", SecretValueText));

        var result = await service.Send(BuildRequest(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        var request = sent.ShouldHaveSingleItem();
        request.Headers.GetValues(WebhookNotificationService.SecretHeader).ShouldBe([SecretValueText]);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task TheManagerAndTheSecretAStatedReferenceNamesAreReadInThePlatformsScopeAndTheCallersSessionIsBackAfter()
    {
        var accessor = new AuthenticationContextAccessor();
        var caller = new Mock<IAuthenticationContext>();
        caller.SetupGet(c => c.IsSystemContext).Returns(false);
        accessor.Current = caller.Object;
        var manager = new Mock<ISecretManager>();
        // The row policy answers a manager and a secret of the system tenant to the system context only.
        manager.Setup(m => m.Execute(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => accessor.Current?.IsSystemContext == true
                ? GenericResult<SecretValue>.Success(new SecretValue("partner-hook", SecretValueText))
                : GenericResult<SecretValue>.Failure(new Fdw.Messages.GenericMessage("no such secret")));
        var provider = new Mock<ISecretManagerProvider>();
        provider.Setup(p => p.Get("Main", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => accessor.Current?.IsSystemContext == true
                ? GenericResult<ISecretManager>.Success(manager.Object)
                : GenericResult<ISecretManager>.Failure(new Fdw.Messages.GenericMessage("no such manager")));
        var config = BuildConfig();
        config.SecretManagerName = "Main";
        config.SecretKeyName = "partner-hook";
        config.SecretReferenceStatedBy = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000001");
        var (service, sent) = BuildSecretService(config, provider, accessor);

        var result = await service.Send(BuildRequest(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        sent.ShouldHaveSingleItem().Headers.GetValues(WebhookNotificationService.SecretHeader).ShouldBe([SecretValueText]);
        accessor.Current.ShouldBeSameAs(caller.Object);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AServiceThatNamesNoSecretSendsNoSecretHeader()
    {
        var secretManagers = new Mock<ISecretManagerProvider>();
        var (service, sent) = BuildSecretService(BuildConfig(), secretManagers);

        var result = await service.Send(BuildRequest(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        sent.ShouldHaveSingleItem().Headers.Contains(WebhookNotificationService.SecretHeader).ShouldBeFalse();
        secretManagers.Verify(p => p.Get(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AServiceWhoseSecretReferenceNoPlatformAdministratorStatedReadsNoSecretAndSendsNothing()
    {
        var config = BuildConfig();
        config.SecretManagerName = "Main";
        config.SecretKeyName = "partner-hook";
        var secretManagers = new Mock<ISecretManagerProvider>();
        var (service, sent) = BuildSecretService(config, secretManagers);

        var result = await service.Send(BuildRequest(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.CurrentMessage.ShouldNotBeNull().ShouldContain("no platform administrator stated");
        sent.ShouldBeEmpty();
        secretManagers.Verify(p => p.Get(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Main", null, "SecretKeyName")]
    [InlineData(null, "partner-hook", "SecretManagerName")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AServiceThatNamesHalfASecretSendsNothingAndNamesTheMissingHalf(string? manager, string? key, string missing)
    {
        var config = BuildConfig();
        config.SecretManagerName = manager;
        config.SecretKeyName = key;
        var secretManagers = new Mock<ISecretManagerProvider>();
        var (service, sent) = BuildSecretService(config, secretManagers);

        var result = await service.Send(BuildRequest(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.CurrentMessage.ShouldNotBeNull().ShouldContain(missing);
        sent.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ASecretThatCannotBeReadSendsNothingAndTheFailureNamesNoValue()
    {
        var config = BuildConfig();
        config.SecretManagerName = "Main";
        config.SecretKeyName = "partner-hook";
        config.SecretReferenceStatedBy = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000001");
        var secretManagers = new Mock<ISecretManagerProvider>();
        secretManagers.Setup(p => p.Get("Main", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ISecretManager>.Failure(Mock.Of<Fdw.Messages.IGenericMessage>()));
        var (service, sent) = BuildSecretService(config, secretManagers);

        var result = await service.Send(BuildRequest(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        (result.CurrentMessage ?? string.Empty).ShouldNotContain(SecretValueText);
        sent.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ConstructorThrowsWhenSecretManagerProviderIsNull()
    {
        var factory = new Mock<IHttpClientFactory>().Object;

        Should.Throw<ArgumentNullException>(() =>
            new WebhookNotificationService(NullLogger<WebhookNotificationService>.Instance, factory, null!, new AuthenticationContextAccessor(), BuildConfig()));
    }
}
