using Fdw.Commands.Data.Abstractions;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Scheduling;
using Fdw.Services.Scheduling.Abstractions;
using FdwReferenceSchedulers.Quartz.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSchedulers.Tests;

/// <summary>FDW-10906: a Quartz scheduler, whose configuration carries no tenant, is read by name under a system context of a tenant.</summary>
public sealed class QuartzSchedulerUnderASystemContextTests
{
    private const string Kind = "Quartz";
    private const string Name = "Main";

    private static readonly Guid Acme = Guid.Parse("10906000-0000-0000-0000-0000000000a1");
    private static readonly Guid Stored = Guid.Parse("10906000-0000-0000-0000-000000000003");

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AQuartzSchedulerIsReadThoughItsConfigurationHasNoTenant()
    {
        var gateway = new Mock<IConfigurationGateway>();
        gateway.SetupGet(g => g.SystemContextTenant).Returns(Acme);
        gateway.Setup(g => g.Execute<IEnumerable<DomainConfiguration>>(It.IsAny<IDataCommand>(), It.IsAny<DataStoreTarget>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IEnumerable<DomainConfiguration>>.Success(
                [new DomainConfiguration { Id = Stored, Name = Name, Domain = "Scheduler", Implementation = Kind }]));
        var gateways = new Mock<IConfigurationGatewayProvider>();
        gateways.Setup(g => g.Get(It.IsAny<string>())).Returns(GenericResult<IConfigurationGateway>.Success(gateway.Object));

        var quartz = new Mock<IImplementationConfigurationProvider<ISchedulerImplementationConfiguration>>();
        quartz.Setup(p => p.Get(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, int _, CancellationToken _) =>
                GenericResult<ISchedulerImplementationConfiguration>.Success(new QuartzSchedulerConfiguration { Id = id, InstanceName = "main", ThreadCount = 4 }));

        var schedulers = new SchedulerConfigurationProvider(
            NullLogger<SchedulerConfigurationProvider>.Instance, gateways.Object, "PlatformConfiguration", "sched", "Scheduler");
        schedulers.Register(Kind, quartz.Object).IsSuccess.ShouldBeTrue();

        var read = await schedulers.Get(Name, TestContext.Current.CancellationToken);

        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        var scheduler = read.Value.ShouldBeOfType<QuartzSchedulerConfiguration>();
        scheduler.Id.ShouldBe(Stored);
        scheduler.Name.ShouldBe(Name);
    }
}
