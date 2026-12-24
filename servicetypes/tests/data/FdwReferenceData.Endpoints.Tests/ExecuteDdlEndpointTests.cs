using System.Collections.Generic;
using System.Linq;
using FastEndpoints;
using Fdw.Results;
using Fdw.Schema.Ddl.Commands;
using Fdw.Schema.Endpoints.Ddl;
using Fdw.Services.Connections.Clients.Models;
using Fdw.Services.Connections.Results;
using Fdw.Services.Data;
using FdwReferenceDdl.Endpoints;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// FDW-3617: the reference execute-ddl endpoint is the FDW base. It maps the request to the one DDL model and runs it through the DDL service,
/// which finds the connection's type; it writes no SQL and names no engine. A connection whose type offers no DDL execution is refused with a
/// client status, and a table that was made answers 200.
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class ExecuteDdlEndpointTests() : FastEndpointsUnitTests(typeof(ExecuteDdlEndpoint))
{
    private readonly Mock<ISchemaDdlService> _ddl = new();

    private ExecuteDdlEndpoint Endpoint() => Factory.Create<ExecuteDdlEndpoint>(_ddl.Object, NullLogger<ExecuteDdlEndpoint>.Instance);

    private static ExecuteDdlRequest Request() => new()
    {
        Name = "Main",
        SchemaName = "dbo",
        TableName = "Teams",
        Columns = [new DdlColumnRequest { Name = "Id", SqlType = "int", IsRequired = true, IsPrimaryKey = true, IsIdentity = true }],
    };

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task TheRequestReachesTheServiceAsTheCreateTableItAsksForAndSuccessAnswers200()
    {
        IReadOnlyList<IDdlCommand>? given = null;
        _ddl
            .Setup(s => s.Execute("Main", It.IsAny<IReadOnlyList<IDdlCommand>>(), It.IsAny<CancellationToken>()))
            .Callback<string, IReadOnlyList<IDdlCommand>, CancellationToken>((_, commands, _) => given = commands)
            .ReturnsAsync(GenericResult.Success());
        var endpoint = Endpoint();

        await endpoint.HandleAsync(Request(), TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBe(200);
        var table = given.ShouldNotBeNull().ShouldHaveSingleItem().ShouldBeOfType<CreateTableCommand>();
        table.SchemaName.ShouldBe("dbo");
        table.TableName.ShouldBe("Teams");
        table.PrimaryKeyColumns.ShouldBe(["Id"]);
        table.Columns.Single().IsIdentity.ShouldBeTrue();
        table.Columns.Single().IsNullable.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task ATypeThatOffersNoDdlExecutionIsRefusedWithAClientStatus()
    {
        _ddl
            .Setup(s => s.Execute("Main", It.IsAny<IReadOnlyList<IDdlCommand>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Failure(ConnectionsResultCodes.ByName("DdlExecutionNotOffered")));
        var endpoint = Endpoint();

        await endpoint.HandleAsync(Request(), TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBeInRange(400, 499);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task AColumnWithNoTypeIsRefusedBeforeTheServiceIsCalled()
    {
        var request = Request();
        request.Columns = [new DdlColumnRequest { Name = "Id" }];
        var endpoint = Endpoint();

        await endpoint.HandleAsync(request, TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBe(400);
        _ddl.VerifyNoOtherCalls();
    }
}
