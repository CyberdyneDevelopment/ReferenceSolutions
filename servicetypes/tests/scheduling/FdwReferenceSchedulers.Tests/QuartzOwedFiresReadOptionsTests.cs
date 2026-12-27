using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceSchedulers.Quartz.Services;
using FdwReferenceSchedulers.Tests.Scenarios;
using Quartz;

namespace FdwReferenceSchedulers.Tests;

/// <summary>
/// FDW-10803: when an owed fire's schedule is missing from the configured list, <see cref="QuartzOwedFires"/> looks it up by
/// Id record-only -- to tell a schedule that could not be read from one that is gone, never a member another domain fills -- so
/// the look-up needs no DescriptionLanguage. Before, it read the schedule whole.
/// </summary>
public sealed class QuartzOwedFiresReadOptionsTests
{
    [Fact]
    public async Task TheByIdLookupReadsTheScheduleWithoutFilledMembers()
    {
        var items = new FireItems();
        items.Open(Guid.CreateVersion7(), DateTimeOffset.UtcNow.AddMinutes(-5));

        var engine = new Mock<IScheduler>();
        engine.Setup(e => e.GetCurrentlyExecutingJobs(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var schedules = new Mock<IScheduleConfigurationProvider>();
        // The read's answer does not matter here; a failure takes the fire no further. Both overloads answer, so the look-up
        // runs whichever one it calls; only the Verify tells the record-only read (the new 4-argument overload) from a filling one.
        schedules
            .Setup(s => s.Get(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IScheduleImplementationConfiguration>.Failure(new GenericMessage("the schedule row could not be read")));
        schedules
            .Setup(s => s.Get(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IScheduleImplementationConfiguration>.Failure(new GenericMessage("the schedule row could not be read")));

        var result = await items.Owed(schedules.Object, engine.Object)
            .SendAgain([], new Mock<ISchedulerImplementationConfiguration>().Object, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        schedules.Verify(
            s => s.Get(
                It.IsAny<Guid>(),
                It.IsAny<int>(),
                It.Is<ConfigurationReadOptions>(o => !o.FillsMembers),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
