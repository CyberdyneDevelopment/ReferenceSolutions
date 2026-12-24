using FdwReferenceDataSets.Endpoints.Validators;
using Fdw.Services.Data.Endpoints;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// FDW-6129: the create and update validators judge the display name and the abbreviation by FDW's own check, <c>DataSetNames.Check</c>, so a name longer than its column is
/// refused with the validation errors every other member gets and the widths are stated in one place. The tests state the lengths FDW's check enforces and copy no limit
/// into a validator: the longest passing length is found from the check, not from a number here.
/// </summary>
public sealed class DataSetNameValidationTests
{
    private static CreateDataSetRequest Create(string? displayName, string? abbreviation) => new()
    {
        Name = "Orders",
        Version = "1.0",
        DisplayName = displayName,
        Abbreviation = abbreviation,
    };

    private static UpdateDataSetRequest Update(string? displayName, string? abbreviation) => new()
    {
        Name = "Orders",
        DisplayName = displayName,
        Abbreviation = abbreviation,
    };

    // The longest text the check accepts for each name, and the shortest it refuses, found by asking it.
    private static int Longest(Func<string, bool> accepted)
    {
        var length = 0;
        while (accepted(new string('x', length + 1)))
        {
            length++;
        }

        return length;
    }

    private static readonly int DisplayNameLongest = Longest(text => DataSetNames.Check(text, null, "Orders", Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance).IsSuccess);
    private static readonly int AbbreviationLongest = Longest(text => DataSetNames.Check(null, text, "Orders", Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance).IsSuccess);

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void NamesAtTheirLongestAreAcceptedOnCreateAndUpdate()
    {
        var create = new CreateDataSetRequestValidator().Validate(Create(new string('x', DisplayNameLongest), new string('x', AbbreviationLongest)));
        var update = new UpdateDataSetRequestValidator().Validate(Update(new string('x', DisplayNameLongest), new string('x', AbbreviationLongest)));

        create.IsValid.ShouldBeTrue(string.Join("; ", create.Errors.Select(e => e.ErrorMessage)));
        update.IsValid.ShouldBeTrue(string.Join("; ", update.Errors.Select(e => e.ErrorMessage)));
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void ADisplayNameOneLongerThanTheCheckAllowsIsRefusedOnTheDisplayNameOnCreateAndUpdate()
    {
        var tooLong = new string('x', DisplayNameLongest + 1);

        new CreateDataSetRequestValidator().Validate(Create(tooLong, null)).Errors.Select(e => e.PropertyName).ShouldContain("DisplayName");
        new UpdateDataSetRequestValidator().Validate(Update(tooLong, null)).Errors.Select(e => e.PropertyName).ShouldContain("DisplayName");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void AnAbbreviationOneLongerThanTheCheckAllowsIsRefusedOnTheAbbreviationOnCreateAndUpdate()
    {
        var tooLong = new string('x', AbbreviationLongest + 1);

        new CreateDataSetRequestValidator().Validate(Create(null, tooLong)).Errors.Select(e => e.PropertyName).ShouldContain("Abbreviation");
        new UpdateDataSetRequestValidator().Validate(Update(null, tooLong)).Errors.Select(e => e.PropertyName).ShouldContain("Abbreviation");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void NamesLeftOutAreNeverRefused()
    {
        new CreateDataSetRequestValidator().Validate(Create(null, null)).Errors.Select(e => e.PropertyName).ShouldNotContain("DisplayName");
        new UpdateDataSetRequestValidator().Validate(Update(string.Empty, string.Empty)).Errors.Select(e => e.PropertyName).ShouldNotContain("Abbreviation");
    }
}
