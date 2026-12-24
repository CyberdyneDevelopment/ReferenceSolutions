using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Fdw.Commands.Data.Abstractions;
using Fdw.Configuration;
using Fdw.Data.Abstractions;
using Fdw.Data.RowSources.Abstractions;
using Fdw.Results;
using Fdw.Services.Connections.Http.Abstractions;
using Fdw.Services.Connections.Http.Abstractions.OptionTypes.HttpProtocolOptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Http.Tests;

/// <summary>
/// FDW-4938: an HTTP connection opens a stream that reads the complete set in the paging style it states, and refuses before any request
/// when it states no style or leaves out what its style needs.
/// </summary>
public sealed class HttpConnectionOpenRecordSourceTests
{
    private readonly Remote _remote = new(rows: 23, cap: 7);

    [Fact]
    public async Task AConnectionThatStatesNoPagingStyleIsRefusedBeforeAnyRequest()
    {
        var opened = await Connection(null, []).OpenRecordSource(Query(), Container(), TestContext.Current.CancellationToken);

        opened.IsFailure.ShouldBeTrue();
        opened.CurrentMessage!.ShouldContain("states no PagingStyle");
        _remote.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task AConnectionThatLeavesOutAPropertyItsStyleNeedsIsRefusedBeforeAnyRequest()
    {
        var opened = await Connection("OffsetLimit", [("PagingLimitParameter", "top")])
            .OpenRecordSource(Query(), Container(), TestContext.Current.CancellationToken);

        opened.IsFailure.ShouldBeTrue();
        opened.CurrentMessage!.ShouldContain("'PagingOffsetParameter'");
        _remote.Requests.ShouldBeEmpty();
    }

    // FDW-10437: the stream of a container that declares no fields fails with the reason.
    [Fact]
    public async Task AContainerThatDeclaresNoFieldsIsRefusedBeforeAnyRequest()
    {
        var opened = await Connection("OffsetLimit", [("PagingOffsetParameter", "skip"), ("PagingLimitParameter", "top"), ("PagingPageSize", "7")])
            .OpenRecordSource(Query(), Container(declaresFields: false), TestContext.Current.CancellationToken);
        opened.IsSuccess.ShouldBeTrue(opened.CurrentMessage);

        List<IGenericResult<DataRecord>> read = [];
        await using (opened.Value!)
        {
            await foreach (var record in opened.Value!.Read(TestContext.Current.CancellationToken))
                read.Add(record);
        }

        var refused = read.ShouldHaveSingleItem();
        refused.IsFailure.ShouldBeTrue();
        refused.CurrentMessage!.ShouldContain("declare its fields");
        _remote.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task AStreamReadsEveryRowOfARemoteThatCapsItsPages()
    {
        var opened = await Connection("OffsetLimit", [("PagingOffsetParameter", "skip"), ("PagingLimitParameter", "top"), ("PagingPageSize", "7")])
            .OpenRecordSource(Query(), Container(), TestContext.Current.CancellationToken);
        opened.IsSuccess.ShouldBeTrue(opened.CurrentMessage);

        var rows = 0;
        await using (opened.Value!)
        {
            await foreach (var record in opened.Value!.Read(TestContext.Current.CancellationToken))
            {
                record.IsSuccess.ShouldBeTrue(record.CurrentMessage);
                rows++;
            }
        }

        rows.ShouldBe(23);
        _remote.Requests.Count.ShouldBe(5); // 7, 7, 7, 2, then the empty page that ends it
        _remote.Requests.ShouldAllBe(request => request.Query.Contains("filter=open", System.StringComparison.Ordinal));
    }

    [Fact]
    public async Task AQueryCarriedInTheRequestBodyIsRefusedForAStyleThatPages()
    {
        var opened = await Connection("OffsetLimit", [("PagingOffsetParameter", "skip"), ("PagingLimitParameter", "top")], body: true)
            .OpenRecordSource(Query(), Container(), TestContext.Current.CancellationToken);

        opened.IsFailure.ShouldBeTrue();
        opened.CurrentMessage!.ShouldContain("does not carry its query there");
        _remote.Requests.ShouldBeEmpty();
    }

    private HttpConnection Connection(string? pagingStyle, (string Name, string Value)[] properties, bool body = false)
    {
        var protocol = new Mock<IHttpProtocol>();
        protocol.Setup(p => p.Name).Returns("Rest");
        protocol.Setup(p => p.Maps(It.IsAny<string>())).Returns(true);
        protocol
            .Setup(p => p.Translate(It.IsAny<IDataCommand>(), It.IsAny<IStorageContainer>(), It.IsAny<HttpProtocolContext>(), It.IsAny<CancellationToken>()))
            .Returns<IDataCommand, IStorageContainer, HttpProtocolContext, CancellationToken>((_, _, context, _) =>
            {
                context.PagedByReader.ShouldBeTrue();
                var request = body
                    ? new HttpRequestMessage(HttpMethod.Post, new System.Uri("graphql?filter=open", System.UriKind.Relative)) { Content = new StringContent("{}") }
                    : new HttpRequestMessage(HttpMethod.Get, new System.Uri("items?filter=open", System.UriKind.Relative));
                return Task.FromResult(GenericResult<HttpRequestMessage>.Success(request));
            });
        protocol
            .Setup(p => p.TryOpenRecordSource(It.IsAny<IStorageContainer>(), It.IsAny<Stream>(), It.IsAny<IReadOnlyList<IDataField>>(), It.IsAny<ILogger?>()))
            .Returns<IStorageContainer, Stream, IReadOnlyList<IDataField>, ILogger?>((_, stream, fields, _) =>
            {
                using var document = JsonDocument.Parse(stream);
                var rows = document.RootElement.EnumerateArray()
                    .Select(row => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?> { ["id"] = row.GetInt32() })
                    .ToList();
                return GenericResult<IRecordSource<DataRecord>?>.Success(new RowListRecordSource(new RecordSchema(fields), rows));
            });

        var configuration = new HttpConnectionConfiguration
        {
            Name = "Remote",
            Protocol = "Rest",
            AuthenticationType = "None",
            Lifetime = "Scoped",
            BaseUrl = "http://remote.test/api/",
            PagingStyle = pagingStyle,
        };
        foreach (var (name, value) in properties)
            configuration.AdditionalProperties[name] = value;

        var client = new HttpClient(_remote) { BaseAddress = new System.Uri("http://remote.test/api/") };
        var context = new HttpProtocolContext(new Mock<IGenericConfiguration>().Object, NullLoggerFactory.Instance, null, null, null);
        return new HttpConnection(NullLogger<HttpConnection>.Instance, configuration, client, protocol.Object, context);
    }

    private static IQueryCommand Query()
    {
        var command = new Mock<IQueryCommand>();
        command.Setup(c => c.CommandType).Returns("Query");
        command.Setup(c => c.Paging).Returns((IPagingExpression?)null);
        return command.Object;
    }

    private static IDataContainer Container(bool declaresFields = true)
    {
        var field = new Mock<IField>();
        field.As<IDataField>().Setup(f => f.Name).Returns("id");
        var schema = new Mock<IContainerSchema>();
        schema.Setup(s => s.Fields).Returns(declaresFields ? [field.Object] : []);
        var container = new Mock<IDataContainer> { DefaultValue = DefaultValue.Mock };
        container.Setup(c => c.Schema).Returns(schema.Object);
        return container.Object;
    }

    // Holds rows 1..rows and returns at most cap of them for an offset and limit, as a JSON array.
    private sealed class Remote(int rows, int cap) : HttpMessageHandler
    {
        public List<System.Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            var query = HttpUtility.ParseQueryString(request.RequestUri!.Query);
            var skip = int.Parse(query["skip"]!, System.Globalization.CultureInfo.InvariantCulture);
            var top = int.Parse(query["top"]!, System.Globalization.CultureInfo.InvariantCulture);
            var ids = Enumerable.Range(skip + 1, System.Math.Max(0, System.Math.Min(System.Math.Min(top, cap), rows - skip)));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(ids), Encoding.UTF8, "application/json"),
            });
        }
    }
}
