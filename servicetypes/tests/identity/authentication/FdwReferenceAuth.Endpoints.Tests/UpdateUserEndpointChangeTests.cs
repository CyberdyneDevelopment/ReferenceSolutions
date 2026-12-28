using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Results;
using Fdw.Services.Users;
using Fdw.Services.Users.Configuration;
using Fdw.Services.Users.Endpoints;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceAuth.Endpoints.Tests;

/// <summary>
/// A change to a user's email or active state is made on the user as stored (FDW-8366). The copy the endpoint finds the user with can be old,
/// and written back whole it would undo a newer audience, password or lockout.
/// </summary>
public sealed class UpdateUserEndpointChangeTests
{
    private static readonly Guid Larosai = Guid.CreateVersion7();

    private readonly UserImplementationConfiguration _stored = new()
    {
        Id = Guid.CreateVersion7(),
        Username = "dana",
        Email = "old@example.test",
        IsActive = true,
        Salt = "newer-salt",
        FailedLoginCount = 5,
    };

    private readonly Mock<IUserConfigurationProvider> _users = new();

    [Theory]
    [InlineData("new@example.test", null, "new@example.test", true)]
    [InlineData(null, false, "old@example.test", false)]
    [InlineData("new@example.test", false, "new@example.test", false)]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task OnlyTheFieldsGivenChangeOnTheStoredUser(string? email, bool? isActive, string expectedEmail, bool expectedActive)
    {
        FindsAnOldCopy();
        _users.Setup(u => u.Change(_stored.Id, It.IsAny<Func<IUserImplementationConfiguration, IGenericResult>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Func<IUserImplementationConfiguration, IGenericResult> change, CancellationToken _) =>
            {
                change(_stored).IsSuccess.ShouldBeTrue();
                return GenericResult<IUserImplementationConfiguration>.Success(_stored);
            });

        var updated = await Send(email, isActive);

        updated.IsSuccess.ShouldBeTrue(updated.CurrentMessage);
        _stored.Email.ShouldBe(expectedEmail);
        _stored.IsActive.ShouldBe(expectedActive);
        _stored.AudienceTenantId.ShouldBeNull();
        _stored.Salt.ShouldBe("newer-salt");
        _stored.FailedLoginCount.ShouldBe(5);
        ShouldNotHaveUpdatedWhole();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AConflictIsAnsweredAsItIsAndNotSentAgain()
    {
        FindsAnOldCopy();
        var conflict = new GenericMessage("another change got there first");
        _users.Setup(u => u.Change(_stored.Id, It.IsAny<Func<IUserImplementationConfiguration, IGenericResult>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IUserImplementationConfiguration>.Failure(conflict));

        var updated = await Send("new@example.test", null);

        updated.IsFailure.ShouldBeTrue();
        updated.Messages.ShouldContain(message => ReferenceEquals(message, conflict));
        _users.Verify(
            u => u.Change(_stored.Id, It.IsAny<Func<IUserImplementationConfiguration, IGenericResult>>(), It.IsAny<CancellationToken>()),
            Times.Once);
        ShouldNotHaveUpdatedWhole();
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task ALookupThatFailsKeepsItsCode()
    {
        var code = ServicesResultCodes.ByName("ConfigurationNotFound");
        _users.Setup(u => u.Get("dana", It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<IUserImplementationConfiguration>.Failure(code));

        var updated = await Send("new@example.test", null);

        updated.IsFailure.ShouldBeTrue();
        updated.Code.ShouldBe(code);
        ShouldNotHaveUpdatedWhole();
    }

    // The copy a cache answers: from before the audience was cleared, the password replaced and the user locked out.
    private void FindsAnOldCopy()
        => _users.Setup(u => u.Get("dana", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IUserImplementationConfiguration>.Success(new UserImplementationConfiguration
            {
                Id = _stored.Id,
                Username = "dana",
                Email = "old@example.test",
                IsActive = true,
                Salt = "older-salt",
                AudienceTenantId = Larosai,
            }));

    private void ShouldNotHaveUpdatedWhole()
        => _users.Verify(
            u => u.Update(
                It.IsAny<IUserImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);

    private Task<IGenericResult> Send(string? email, bool? isActive)
        => new Probe(_users.Object).RunUpdate(
            new UpdateUserRequest { IdOrName = "dana", Email = email, IsActive = isActive }, TestContext.Current.CancellationToken);

    private sealed class Probe(IUserConfigurationProvider users) : UpdateUserEndpoint(users, NullLogger<UpdateUserEndpoint>.Instance)
    {
        public Task<IGenericResult> RunUpdate(UpdateUserRequest request, CancellationToken cancellationToken) => Update(request, cancellationToken);
    }
}
