using System.Text.Json;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Http.Tests;

/// <summary>
/// FDW-5014: the body the console sends to create or test an HTTP connection states the paging style in its configuration and the style's
/// Paging... settings in the flat authentication dictionary, beside the method's keys. The Http connection type's endpoint behaviour, which
/// create and test-config both bind with, reads both, accepts and shows the style's settings, and refuses a key neither the style nor the
/// method expects.
/// </summary>
public sealed class HttpConnectionTypePagingEndpointTests
{
    private static readonly IConnectionEndpointBehavior<IConnectionImplementationConfiguration> Behavior = new HttpConnectionType().EndpointBehavior;

    [Fact]
    public void TheConsolesBodyBindsTheStyleAndItsSettings()
    {
        var bound = Behavior.Bind(Body("OffsetLimit", """{ "PagingOffsetParameter": "skip", "PagingLimitParameter": "top", "PagingPageSize": "50" }"""), NullLogger.Instance);

        bound.IsSuccess.ShouldBeTrue(bound.CurrentMessage);
        var http = bound.Value.ShouldBeOfType<HttpConnectionConfiguration>();
        http.PagingStyle.ShouldBe("OffsetLimit");
        http.AdditionalProperties["PagingOffsetParameter"].ShouldBe("skip");
        http.AdditionalProperties["PagingLimitParameter"].ShouldBe("top");
        http.AdditionalProperties["PagingPageSize"].ShouldBe("50");
    }

    [Fact]
    public void AKeyTheStatedStyleDoesNotExpectIsRefused()
    {
        var bound = Behavior.Bind(Body("SingleResponse", """{ "PagingOffsetParameter": "skip" }"""), NullLogger.Instance);

        bound.IsFailure.ShouldBeTrue();
        bound.CurrentMessage!.ShouldContain("PagingOffsetParameter");
    }

    [Fact]
    public void TheStylesSettingsAreShownAsTheyAre()
    {
        var stored = new HttpConnectionConfiguration
        {
            Name = "Remote",
            BaseUrl = "https://remote.test/",
            Protocol = "Rest",
            AuthenticationType = "None",
            Lifetime = "Scoped",
            PagingStyle = "BodyNextLink",
        };
        stored.AdditionalProperties["PagingNextLinkPath"] = "@odata.nextLink";

        var shown = Behavior.Project(stored, NullLogger.Instance);

        shown.IsSuccess.ShouldBeTrue(shown.CurrentMessage);
        shown.Value!["pagingStyle"]!.GetValue<string>().ShouldBe("BodyNextLink");
        shown.Value["additionalProperties"]!["PagingNextLinkPath"]!.GetValue<string>().ShouldBe("@odata.nextLink");
    }

    [Fact]
    public void AStyleChangeThatBlanksTheOldStylesSettingsIsAccepted()
    {
        // The console's edit sends the new style and "" for the old style's settings the new one does not read; a merge keeps every key it
        // has seen, so the blank keys stay and must not refuse the save (FDW-5014).
        var stored = new HttpConnectionConfiguration
        {
            Name = "Remote",
            BaseUrl = "https://remote.test/",
            Protocol = "Rest",
            AuthenticationType = "None",
            Lifetime = "Scoped",
            PagingStyle = "OffsetLimit",
        };
        stored.AdditionalProperties["PagingOffsetParameter"] = "skip";
        stored.AdditionalProperties["PagingLimitParameter"] = "top";

        using var patch = JsonDocument.Parse("""
            { "pagingStyle": "LinkHeader", "authentication": { "PagingOffsetParameter": "", "PagingLimitParameter": "", "PagingPageSizeParameter": "per_page" } }
            """);
        var merged = Behavior.Merge(patch.RootElement.Clone(), stored, NullLogger.Instance);

        merged.IsSuccess.ShouldBeTrue(merged.CurrentMessage);
        var http = merged.Value.ShouldBeOfType<HttpConnectionConfiguration>();
        http.PagingStyle.ShouldBe("LinkHeader");
        http.AdditionalProperties["PagingPageSizeParameter"].ShouldBe("per_page");
        http.AdditionalProperties["PagingOffsetParameter"].ShouldBe(string.Empty);
    }

    [Fact]
    public void AStyleChangeThatLeavesTheOldStylesSettingsFilledIsRefused()
    {
        var stored = new HttpConnectionConfiguration
        {
            Name = "Remote",
            BaseUrl = "https://remote.test/",
            Protocol = "Rest",
            AuthenticationType = "None",
            Lifetime = "Scoped",
            PagingStyle = "OffsetLimit",
        };
        stored.AdditionalProperties["PagingOffsetParameter"] = "skip";

        using var patch = JsonDocument.Parse("""{ "pagingStyle": "LinkHeader" }""");
        var merged = Behavior.Merge(patch.RootElement.Clone(), stored, NullLogger.Instance);

        merged.IsFailure.ShouldBeTrue();
        merged.CurrentMessage!.ShouldContain("PagingOffsetParameter");
    }

    private static JsonElement Body(string pagingStyle, string authentication)
    {
        using var document = JsonDocument.Parse($$"""
            {
              "baseUrl": "https://remote.test/",
              "protocol": "Rest",
              "authenticationType": "None",
              "lifetime": "Scoped",
              "pagingStyle": "{{pagingStyle}}",
              "authentication": {{authentication}}
            }
            """);
        return document.RootElement.Clone();
    }
}
