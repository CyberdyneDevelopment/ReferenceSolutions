using Fdw.Claims.Abstractions;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Context;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authentication.Abstractions.Steps;
using Fdw.Services.Authentication.Authorization;
using Fdw.Services.Authorization.Abstractions;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Users;
using Fdw.Services.Users.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;

namespace FdwReferenceAuthentication.BakePermissions.Registration.Tests.Steps;

/// <summary>
/// The steps of SignInAudience.feature (FDW-8366, FDW-9652): the real BakePermissions step, which states what a sign-in carries. The stores behind it
/// are stand-ins.
/// </summary>
[Binding]
internal sealed class SignInAudienceSteps
{
    private readonly Dictionary<string, Guid> _tenants = new(StringComparer.Ordinal);
    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly IAuthenticationContext _previous = Mock.Of<IAuthenticationContext>();
    // A plain property, not the real accessor: that one is an AsyncLocal, so what an async step sets is gone in the next step, and what
    // Execute sets never reaches its caller. Here the caller is back only if the step puts them back.
    private readonly IAuthenticationContextAccessor _accessor =
        new Mock<IAuthenticationContextAccessor>().SetupProperty(accessor => accessor.Current).Object;
    private readonly Mock<IUserPermissions> _permissions = new();
    private string _username = string.Empty;
    private string _permission = string.Empty;
    private Guid? _audience;
    private Guid? _cachedAudience;
    private bool _cached;
    private bool _unreadable;
    private bool _unknown;
    private bool? _readAsSystem;
    private IGenericResult<StepOutcome>? _signIn;
    private IGenericResult<IHost>? _start;

    [Given("the tenant {string}")]
    public void GivenATenant(string tenant) => Tenant(tenant);

    [Given("the user {string} of {string} who holds {string}")]
    public void GivenAUser(string username, string tenant, string permission)
    {
        _username = username;
        _permission = permission;
        Tenant(tenant);
    }

    [Given("the audience of {string} is the tenant {string}")]
    public void GivenAnAudience(string username, string tenant)
    {
        _username.ShouldBe(username);
        _audience = Tenant(tenant);
    }

    [Given("this host has cached {string} with the audience {string}")]
    public void GivenACachedAudience(string username, string tenant)
    {
        _username.ShouldBe(username);
        _cached = true;
        _cachedAudience = Tenant(tenant);
    }

    [Given("the users cannot be read")]
    public void GivenUnreadableUsers() => _unreadable = true;

    [Given("no user is found")]
    public void GivenNoUser() => _unknown = true;

    [When("{string} signs in to {string}")]
    public async Task WhenSignedIn(string username, string tenant)
    {
        _username.ShouldBe(username);
        var acting = new Mock<ITenant>();
        acting.SetupGet(t => t.Id).Returns(Tenant(tenant));
        // The global tenant, so the sign-in asks for one tenant's permissions and no more.
        acting.SetupGet(t => t.IsGlobal).Returns(true);
        var tenants = new Mock<ITenantProvider>();
        tenants.Setup(t => t.Get(Tenant(tenant), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<ITenant>.Success(acting.Object));
        _permissions.Setup(p => p.Get(_userId.ToString(), Tenant(tenant), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<EffectiveAuthorization>.Success(new EffectiveAuthorization([_permission], [], null)));

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton(_accessor);
        builder.Services.AddSingleton(_permissions.Object);
        builder.Services.AddSingleton(Users());
        using var host = builder.Build();
        var step = new BakePermissionsStepType();
        step.Initialize(host, null).IsSuccess.ShouldBeTrue();

        _accessor.Current = _previous;
        _signIn = await step.Execute(
            new AuthenticationContext { Principal = new Principal { Id = _userId, TenantId = Tenant(tenant) } },
            tenants.Object,
            Mock.Of<ITenantAccess>(),
            TestContext.Current.CancellationToken);
    }

    [When("a host without the users domain checks what the step needs")]
    public void WhenAHostWithoutUsersChecks()
    {
        using var host = Host.CreateApplicationBuilder().Build();
        _start = ServiceRequirements.Check(host, null, ((IServiceRequirements)new BakePermissionsStepType()).Requirements, "AuthenticationSteps");
    }

    // The served tenant is an RFC 9396 tenant detail since FDW-9652, contributed as a Local authorization_details claim: the runner grants
    // only what this platform's steps state, so a detail of any other source would never reach the token.
    [Then("the sign-in carries the tenant detail {string}")]
    public void ThenItCarriesTheTenantDetail(string tenant)
    {
        var claims = Contributed(ClaimDefinitions.authorization_details.Name);
        claims.ShouldAllBe(claim => claim.Source == ClaimSources.Local);
        var details = AuthorizationDetailClaims.Read(claims.Select(claim => claim.Value), NullLogger.Instance);
        details.IsSuccess.ShouldBeTrue(details.CurrentMessage);
        var detail = details.Value.ShouldHaveSingleItem();
        detail.Type.ShouldBe(AuthorizationDetailTypes.tenant.Name);
        detail.Identifiers.ShouldBe([Tenant(tenant).ToString()]);
    }

    [Then("the sign-in carries no tenant detail")]
    public void ThenItCarriesNoTenantDetail() => Carried(ClaimDefinitions.authorization_details.Name).ShouldBeEmpty();

    [Then("the sign-in carries the permission {string}")]
    public void ThenItCarriesThePermission(string permission) => Carried(ClaimDefinitions.perm.Name).ShouldBe([permission]);

    [Then("the permissions were asked for {string}")]
    public void ThenThePermissionsWereAskedFor(string tenant)
    {
        _permissions.Verify(p => p.Get(_userId.ToString(), Tenant(tenant), null, It.IsAny<CancellationToken>()), Times.Once);
        _permissions.VerifyNoOtherCalls();
    }

    [Then("the sign-in is refused")]
    public void ThenItIsRefused() => _signIn.ShouldNotBeNull().IsFailure.ShouldBeTrue();

    [Then("the sign-in is refused with the code {string}")]
    public void ThenItIsRefusedWith(string code)
    {
        ThenItIsRefused();
        _signIn!.Messages.Select(message => message.Code).ShouldContain(code);
    }

    [Then("the user was read in the system's own context")]
    public void ThenTheUserWasReadAsTheSystem() => _readAsSystem.ShouldBe(true);

    [Then("the caller who was in place before the sign-in is in place after it")]
    public void ThenTheCallerIsBack() => _accessor.Current.ShouldBeSameAs(_previous);

    [Then("the host does not start, with the code {string}")]
    public void ThenTheHostDoesNotStart(string code)
    {
        _start.ShouldNotBeNull().IsFailure.ShouldBeTrue();
        _start.Messages.Select(message => message.Code).ShouldContain(code);
    }

    private Guid Tenant(string name) => _tenants.TryGetValue(name, out var known) ? known : _tenants[name] = Guid.CreateVersion7();

    private IReadOnlyList<string> Carried(string type) => [.. Contributed(type).Select(claim => claim.Value)];

    private IReadOnlyList<Claim> Contributed(string type)
    {
        _signIn.ShouldNotBeNull().IsSuccess.ShouldBeTrue(_signIn.CurrentMessage);
        return [.. _signIn.Value.ShouldBeOfType<StepOutcome.Contributed>().Contribution.Claims
            .Where(claim => string.Equals(claim.Type, type, StringComparison.Ordinal))];
    }

    private IUserConfigurationProvider Users()
    {
        var users = new Mock<IUserConfigurationProvider>();
        // What this host's cache answers; a sign-in that asked it would carry the old audience, or be given one when the store cannot be read.
        if (_cached)
        {
            users.Setup(u => u.Get(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<IUserImplementationConfiguration>.Success(
                new UserImplementationConfiguration { Id = _userId, Username = _username, AudienceTenantId = _cachedAudience }));
        }

        users.Setup(u => u.GetUncached(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(() =>
        {
            _readAsSystem = _accessor.Current is { IsSystemContext: true };
            if (_unreadable)
                return GenericResult<IUserImplementationConfiguration>.Failure(new GenericMessage("the users store did not answer"));

            return GenericResult<IUserImplementationConfiguration>.Success(
                _unknown ? null! : new UserImplementationConfiguration { Id = _userId, Username = _username, AudienceTenantId = _audience });
        });
        return users.Object;
    }
}
