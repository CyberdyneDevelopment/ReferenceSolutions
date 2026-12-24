using System;
using System.Collections.Generic;
using Fdw.Services.Etl.Abstractions.Execution;
using FdwReferenceEtlJobs.Endpoints;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// The start the trigger, the webhook trigger and the approval of a held run hand the pipeline layer (FDW-6131): the run as the trigger prepared it,
/// started as the execution the trigger opened, so the pipeline layer opens no second record and reads no value again.
/// </summary>
public sealed class PipelineStartsTests
{
    private static readonly Guid Run = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid Pipeline = Guid.Parse("00000000-0000-0000-0000-0000000000b2");
    private static readonly Guid Tenant = Guid.Parse("00000000-0000-0000-0000-0000000000c3");
    private static readonly Guid Schedule = Guid.Parse("00000000-0000-0000-0000-0000000000d4");

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public void APreparedRunIsStartedAsTheExecutionItsTriggerOpenedWithEverythingItsRequestCarries()
    {
        var values = new Dictionary<string, object?> { ["Limit"] = 42 };
        var request = new PipelineExecutionRequest
        {
            ExecutionId = Run,
            PipelineId = Pipeline,
            PipelineName = "Orders",
            TriggerSource = "Scheduled",
            RunRoles = ["etl-runner"],
            TenantId = Tenant,
            Parameters = values,
            ScheduleName = "Nightly",
            ScheduleId = Schedule,
            TimeoutSeconds = 600,
            TestRowsPerSource = 5
        };

        var start = PipelineStarts.Of(request, Tenant);

        start.PipelineId.ShouldBe(Pipeline);
        start.PipelineName.ShouldBeNull();
        start.TriggerSource.ShouldBe("Scheduled");
        start.TenantId.ShouldBe(Tenant);
        start.RunRoles.ShouldBe(new[] { "etl-runner" });
        start.Parameters.ShouldBeEmpty();
        start.ParentExecutionId.ShouldBeNull();
        start.ScheduleName.ShouldBe("Nightly");
        start.ScheduleId.ShouldBe(Schedule);
        start.TimeoutSeconds.ShouldBe(600);
        start.TestRowsPerSource.ShouldBe(5);
        start.AwaitCompletion.ShouldBeFalse();
        var opened = start.Opened.ShouldNotBeNull();
        opened.ExecutionId.ShouldBe(Run);
        opened.ResolvedParameters.ShouldBeSameAs(values);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void AStartTheTriggerHandsNamesNoPersonSoThePipelineLayerTakesItFromTheCallerAlone()
    {
        var request = new PipelineExecutionRequest
        {
            ExecutionId = Run,
            PipelineId = Pipeline,
            PipelineName = "Orders",
            TriggerSource = "Api",
            RunRoles = ["etl-runner"],
            TenantId = Tenant,
            PersonId = Guid.Parse("00000000-0000-0000-0000-0000000000e5")
        };

        PipelineStarts.Of(request, Tenant).PersonId.ShouldBeNull();
    }

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    [InlineData(true)]
    [InlineData(false)]
    public void AnApprovalReleasesTheHeldRunAsThePersonWhoAskedForItNotAsTheApprover(bool askedByAPerson)
    {
        Guid? requester = askedByAPerson ? Guid.Parse("00000000-0000-0000-0000-0000000000e5") : null;
        var request = new PipelineExecutionRequest
        {
            ExecutionId = Run,
            PipelineId = Pipeline,
            PipelineName = "Orders",
            TriggerSource = "Api",
            RunRoles = ["etl-runner"],
            TenantId = Tenant,
            PersonId = requester
        };

        var start = PipelineStarts.Release(request, Tenant);

        start.PersonId.ShouldBe(requester);
        var opened = start.Opened.ShouldNotBeNull();
        opened.ExecutionId.ShouldBe(Run);
        opened.ReleasesHeldRun.ShouldBeTrue();
        PipelineStarts.Of(request, Tenant).Opened.ShouldNotBeNull().ReleasesHeldRun.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void AScheduledFireWhoseGrantNamesAPersonIsStartedAsThatPersonAndMarkedAsTheGrantsPerson()
    {
        var person = Guid.Parse("00000000-0000-0000-0000-0000000000e5");
        var request = new PipelineExecutionRequest
        {
            ExecutionId = Run,
            PipelineId = Pipeline,
            PipelineName = "Orders",
            TriggerSource = "Scheduled",
            RunRoles = ["etl-runner"],
            TenantId = Tenant,
            Parameters = new Dictionary<string, object?>(),
            ScheduleId = Schedule,
            PersonId = person
        };

        var start = PipelineStarts.Granted(request, Tenant);

        start.PersonId.ShouldBe(person);
        start.Opened.ShouldNotBeNull().ActsAsGrantedPerson.ShouldBeTrue();
        start.Opened.ReleasesHeldRun.ShouldBeFalse();
        PipelineStarts.Of(request, Tenant).Opened.ShouldNotBeNull().ActsAsGrantedPerson.ShouldBeFalse();
    }
}
