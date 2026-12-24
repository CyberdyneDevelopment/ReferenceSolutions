using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Claims.Abstractions;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Etl.Abstractions.Execution;
using FdwReferenceEtlJobs.Endpoints;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// Who a run the trigger starts acts as (FDW-6144): a caller that is a person keeps their own run, a scheduled fire from a caller that is no person acts as the person its schedule's stored grant names, and
/// nothing a request states changes either. A refused grant refuses the fire.
/// </summary>
public sealed class TriggerActingPersonTests
{
    private static readonly Guid Caller = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid Granted = Guid.Parse("00000000-0000-0000-0000-0000000000a2");
    private static readonly Guid Pipeline = Guid.Parse("00000000-0000-0000-0000-0000000000b2");
    private static readonly Guid Tenant = Guid.Parse("00000000-0000-0000-0000-0000000000c3");
    private static readonly Guid Schedule = Guid.Parse("00000000-0000-0000-0000-0000000000d4");
    private static readonly Guid Run = Guid.Parse("00000000-0000-0000-0000-0000000000f6");

    private readonly Mock<IScheduleRunAs> _scheduleRunAs = new(MockBehavior.Strict);
    private IAuthenticationContext? _caller;
    private ScheduledFire? _asked;

    private TriggerActingPerson Sut(IAuthenticationContext? caller, Guid? grantsPerson = null)
    {
        _caller = caller;
        _scheduleRunAs
            .Setup(r => r.Resolve(It.IsAny<ScheduledFire>(), It.IsAny<CancellationToken>()))
            .Callback<ScheduledFire, CancellationToken>((fire, _) => _asked = fire)
            .ReturnsAsync(GenericResult<ScheduledRunPerson>.Success(new ScheduledRunPerson(grantsPerson)));
        return new TriggerActingPerson(_scheduleRunAs.Object);
    }

    private static ClaimsPrincipalAuthenticationContext PersonCaller() => new(new ClaimsPrincipal(
        new ClaimsIdentity([new Claim(ClaimDefinitions.sub.Name, Caller.ToString()), new Claim(ClaimDefinitions.tenantId.Name, Tenant.ToString())], "Test")));

    private static UnifiedTriggerRequest Request(string source, Guid? schedule) => new()
    {
        Id = Pipeline,
        TriggerSource = source,
        TenantId = Tenant,
        ScheduleId = schedule,
        RunRoles = ["etl-runner"]
    };

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AScheduledFireFromACallerThatIsNoPersonActsAsThePersonTheGrantNamesAndSaysSo()
    {
        var sut = Sut(new SystemAuthenticationContext(Tenant), Granted);

        var acting = await sut.Of(_caller!, Request("Scheduled", Schedule), "Orders", Pipeline, Tenant, Run, TestContext.Current.CancellationToken);

        acting.IsSuccess.ShouldBeTrue(acting.CurrentMessage);
        acting.Value.PersonId.ShouldBe(Granted);
        acting.Value.FromGrant.ShouldBeTrue();
        var fire = _asked.ShouldNotBeNull();
        fire.ScheduleId.ShouldBe(Schedule);
        fire.PipelineId.ShouldBe(Pipeline);
        fire.TenantId.ShouldBe(Tenant);
        fire.ExecutionId.ShouldBe(Run);
        fire.RunRoles.ShouldBe(["etl-runner"]);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AScheduleWithNoGrantActsAsNoPersonAsBefore()
    {
        var sut = Sut(new SystemAuthenticationContext(Tenant), null);

        var acting = await sut.Of(_caller!, Request("Scheduled", Schedule), "Orders", Pipeline, Tenant, Run, TestContext.Current.CancellationToken);

        acting.IsSuccess.ShouldBeTrue(acting.CurrentMessage);
        acting.Value.PersonId.ShouldBeNull();
        acting.Value.FromGrant.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ACallerThatIsAPersonKeepsTheirOwnRunAndTheGrantIsNeverAsked()
    {
        var sut = Sut(PersonCaller(), Granted);

        var acting = await sut.Of(_caller!, Request("Scheduled", Schedule), "Orders", Pipeline, Tenant, Run, TestContext.Current.CancellationToken);

        acting.IsSuccess.ShouldBeTrue(acting.CurrentMessage);
        acting.Value.PersonId.ShouldBe(Caller);
        acting.Value.FromGrant.ShouldBeFalse();
        _asked.ShouldBeNull();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AnyTriggerThatIsNotAScheduledFireActsAsNoPersonWhateverScheduleItNames()
    {
        var sut = Sut(new SystemAuthenticationContext(Tenant), Granted);

        var api = await sut.Of(_caller!, Request("Api", Schedule), "Orders", Pipeline, Tenant, Run, TestContext.Current.CancellationToken);
        var noSchedule = await sut.Of(_caller!, Request("Scheduled", null), "Orders", Pipeline, Tenant, Run, TestContext.Current.CancellationToken);

        api.Value.PersonId.ShouldBeNull();
        noSchedule.Value.PersonId.ShouldBeNull();
        _asked.ShouldBeNull();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ARefusedGrantRefusesTheFire()
    {
        _caller = new SystemAuthenticationContext(Tenant);
        _scheduleRunAs
            .Setup(r => r.Resolve(It.IsAny<ScheduledFire>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ScheduledRunPerson>.Failure(Mock.Of<IGenericMessage>(m => m.Message == "the grant has ended")));

        var acting = await new TriggerActingPerson(_scheduleRunAs.Object)
            .Of(_caller, Request("Scheduled", Schedule), "Orders", Pipeline, Tenant, Run, TestContext.Current.CancellationToken);

        acting.IsFailure.ShouldBeTrue();
    }
}
