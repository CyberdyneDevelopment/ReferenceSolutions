using Fdw.Results;
using Fdw.Services.Authentication.Abstractions;
using Fdw.Services.Authentication.Abstractions.Context;
using Fdw.Services.Authentication.Abstractions.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authentication.Abstractions.Steps;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Users;
using Fdw.Services.Users.Abstractions;
using Fdw.Services.Users.Configuration;
using FdwReferenceAuthentication.ForeignToken;
using FdwReferenceAuthentication.ForeignToken.Registration;
using FdwReferenceAuthentication.PasswordCredential.Registration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FdwReferenceAuthentication.SignInRefusals.Tests;

/// <summary>
/// FDW-9079 (Release-Supervisor 2026-12-05: "ONE line per refused sign-in, no exception"): a step that refuses a credential writes the
/// one line its own MessageLogging method writes, and the refusal it returns carries its result code without a second write. Each test
/// runs a real step against a counting logger and reads the line: the cause and its details in the text, the message's own code as its
/// event id, and the refusal's result code on the result.
/// </summary>
[Trait("Category", "Security")]
public sealed class OneRefusedSignInOneLineTests
{
    private const int PasswordRefusedEvent = 91241;
    private const int PasswordNothingPresentedEvent = 91242;
    private const int ForeignTokenNoTokenPresentedEvent = 91161;

    [Fact]
    public async Task APasswordThatIsRefusedWritesExactlyOneLineWithTheCauseAndTheUsername()
    {
        var lines = new CountingLoggerFactory();
        var step = PasswordStep(lines, "dana", "wrong-password", isActive: false);

        var result = await step.Execute(new AuthenticationContext(), Mock.Of<ITenantProvider>(), Mock.Of<ITenantAccess>(), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Code.ShouldBe(AuthenticationResultCodes.ByName("CredentialRefused"));
        var line = lines.Lines.ShouldHaveSingleItem();
        line.EventId.Id.ShouldBe(PasswordRefusedEvent);
        line.Message.ShouldContain("Refused the credential presented for 'dana'");
        line.Message.ShouldNotContain("wrong-password");
    }

    [Fact]
    public async Task APasswordThatIsNotPresentedWritesExactlyOneLine()
    {
        var lines = new CountingLoggerFactory();
        var step = PasswordStep(lines, username: null, password: null, isActive: true);

        var result = await step.Execute(new AuthenticationContext(), Mock.Of<ITenantProvider>(), Mock.Of<ITenantAccess>(), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Code.ShouldBe(AuthenticationResultCodes.ByName("CredentialNotPresented"));
        var line = lines.Lines.ShouldHaveSingleItem();
        line.EventId.Id.ShouldBe(PasswordNothingPresentedEvent);
        line.Message.ShouldContain("A username and password are required");
    }

    [Fact]
    public async Task ATokenThatIsNotPresentedWritesExactlyOneLineWithTheIssuer()
    {
        var lines = new CountingLoggerFactory();
        var step = ForeignTokenStep(lines, token: null);

        var result = await step.Execute(new AuthenticationContext(), Mock.Of<ITenantProvider>(), Mock.Of<ITenantAccess>(), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Code.ShouldBe(AuthenticationResultCodes.ByName("CredentialNotPresented"));
        var line = lines.Lines.ShouldHaveSingleItem();
        line.EventId.Id.ShouldBe(ForeignTokenNoTokenPresentedEvent);
        line.Message.ShouldContain("https://idp.example/");
    }

    private static PasswordCredentialStepType PasswordStep(CountingLoggerFactory lines, string? username, string? password, bool isActive)
    {
        var user = new Mock<IUserImplementationConfiguration>();
        user.SetupGet(u => u.IsActive).Returns(isActive);
        var users = new Mock<IUserConfigurationProvider>();
        users.Setup(u => u.Get("dana", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IUserImplementationConfiguration>.Success(user.Object));
        var presented = new Mock<IPasswordCredentialAccessor>();
        presented.SetupGet(p => p.Username).Returns(username);
        presented.SetupGet(p => p.Password).Returns(password);

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<IAuthenticationContextAccessor>(new AuthenticationContextAccessor());
        builder.Services.AddSingleton(users.Object);
        builder.Services.AddSingleton(presented.Object);
        builder.Services.AddSingleton(Mock.Of<ITenantResolver>());
        var step = new PasswordCredentialStepType();
        step.Initialize(builder.Build(), lines);
        lines.Lines.Clear();

        return (PasswordCredentialStepType)step.BindToRequest(
            new PasswordCredentialRequestServices(() => Mock.Of<IUserCredentialService>()));
    }

    private static ForeignTokenStepType ForeignTokenStep(CountingLoggerFactory lines, string? token)
    {
        var authorities = new Mock<IForeignAuthorityConfigurationProvider>();
        authorities.Setup(a => a.Get(It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<IForeignAuthorityImplementationConfiguration>>.Success(
            [
                new ForeignAuthorityConfiguration
                {
                    Name = "partner",
                    Issuer = "https://idp.example/",
                    JwksUri = "https://idp.example/keys",
                    ValidAudiences = "reference-api",
                    ValidAlgorithms = "RS256",
                    AssertableMethods = "fed",
                    IsCurrent = true,
                },
            ]));
        var presented = new Mock<IForeignTokenAccessor>();
        presented.SetupGet(p => p.Token).Returns(token);

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton(new ForeignAuthorityReader(authorities.Object));
        builder.Services.AddSingleton(Mock.Of<ISigningKeyProvider>());
        builder.Services.AddSingleton(presented.Object);
        var step = new ForeignTokenStepType();
        step.Initialize(builder.Build(), lines);
        lines.Lines.Clear();
        return step;
    }
}
