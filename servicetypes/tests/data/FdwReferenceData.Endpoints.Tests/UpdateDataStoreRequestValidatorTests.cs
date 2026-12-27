using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Fdw.Services.Data.Endpoints;
using FdwReferenceDataStores.Endpoints.Validators;
using Shouldly;
using Xunit;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// FDW-6548: the live data store update validator counts the members <see cref="UpdateDataStoreChanges"/> lists, so a body that states only the store's working areas
/// (names, or an empty list that clears them) is an update, a body that states nothing is refused, and a member added to <see cref="UpdateDataStoreRequest"/> later cannot be
/// forgotten: the list and the members the update applies nowhere together name every public property of the request.
/// </summary>
public sealed class UpdateDataStoreRequestValidatorTests
{
    private static UpdateDataStoreRequestValidator Validator() => new();

    public static IEnumerable<object[]> ChangeableNames() => UpdateDataStoreChanges.Names.Select(name => new object[] { name });

    public static IEnumerable<object[]> UnappliedNames() => UpdateDataStoreChanges.Unapplied.Select(name => new object[] { name });

    // A value of the member's own type, stated: text and numbers are given, a list is given empty (an empty list is a statement too: it clears).
    private static UpdateDataStoreRequest Stating(string member)
    {
        var request = new UpdateDataStoreRequest { Name = "Orders" };
        var property = typeof(UpdateDataStoreRequest).GetProperty(member).ShouldNotBeNull();
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        object value =
            type == typeof(string) ? "value"
            : type == typeof(int) ? 1
            : type == typeof(bool) ? true
            : type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IList<>) ? Activator.CreateInstance(typeof(List<>).MakeGenericType(type.GetGenericArguments()))!
            : throw new InvalidOperationException($"No sample value for {member} of type {type}: add one here.");
        property.SetValue(request, value);
        return request;
    }

    [Fact]
    public void WorkingPathsSentAloneAreAnAcceptedUpdate()
    {
        Validator().Validate(new UpdateDataStoreRequest { Name = "Orders", WorkingPaths = ["staging"] }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AnEmptyListOfWorkingPathsSentAloneIsAnAcceptedUpdateBecauseItClearsThem()
    {
        Validator().Validate(new UpdateDataStoreRequest { Name = "Orders", WorkingPaths = [] }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AnEmptyListOfOrganizationsSentAloneIsAnAcceptedUpdateBecauseItClearsThem()
    {
        Validator().Validate(new UpdateDataStoreRequest { Name = "Orders", VisibleToOrganizations = [] }).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShowInLineageSentAloneIsAnAcceptedUpdate(bool shown)
    {
        Validator().Validate(new UpdateDataStoreRequest { Name = "Orders", ShowInLineage = shown }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void ABodyThatStatesNothingIsStillRefusedAndTheMessageNamesWorkingPaths()
    {
        var result = Validator().Validate(new UpdateDataStoreRequest { Name = "Orders" });

        result.IsValid.ShouldBeFalse();
        result.Errors.Select(error => error.ErrorMessage).ShouldContain(UpdateDataStoreChanges.RefusalMessage);
        UpdateDataStoreChanges.RefusalMessage.ShouldContain(nameof(UpdateDataStoreRequest.WorkingPaths));
    }

    [Fact]
    public void EveryPublicPropertyOfTheRequestIsAChangeAnAppliedNothingOrTheRoutesName()
    {
        // A property added to the request is on none of these lists until someone decides which it is; this test is that decision's prompt.
        var declared = typeof(UpdateDataStoreRequest).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(property => property.Name);
        var listed = UpdateDataStoreChanges.Names.Concat(UpdateDataStoreChanges.Unapplied).Append(nameof(UpdateDataStoreRequest.Name));

        declared.ToList().ShouldBe(listed.ToList(), ignoreOrder: true);
    }

    [Theory]
    [MemberData(nameof(ChangeableNames))]
    public void EachChangeableMemberSentAloneIsAnAcceptedUpdate(string member)
    {
        Validator().Validate(Stating(member)).IsValid.ShouldBeTrue();
    }

    [Theory]
    [MemberData(nameof(UnappliedNames))]
    public void AMemberTheUpdateAppliesNowhereIsNotAnUpdateOnItsOwn(string member)
    {
        Validator().Validate(Stating(member)).IsValid.ShouldBeFalse();
    }
}
