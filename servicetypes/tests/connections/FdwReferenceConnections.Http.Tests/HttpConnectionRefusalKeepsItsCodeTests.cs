using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Connections.Http.Abstractions;
using Fdw.Services.Connections.Http.Abstractions.OptionTypes.HttpProtocolOptions;
using Fdw.Services.Outbound;
using Fdw.Services.Results;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Http.Tests;

/// <summary>
/// FDW-9244: a request the allowed-address handler refuses (the list does not allow the address, or it leaves the connection's own) is answered with that
/// refusal's own result, so its code and status reach the caller, and not as <c>RequestFailed</c> with the exception's text.
/// </summary>
public sealed class HttpConnectionRefusalKeepsItsCodeTests
{
    [Fact]
    public async Task ATestRefusedByTheAddressCheckAnswersWithTheRefusalsCode()
    {
        var refusal = Refusal("RequestLeavesConnectionAddress");

        var tested = await Connection(new Refuses(new OutboundAddressRefusedException(refusal))).TestConnection(TestContext.Current.CancellationToken);

        tested.IsFailure.ShouldBeTrue();
        tested.Code.ShouldBeSameAs(refusal.Code);
    }

    [Fact]
    public async Task AProbeRefusedInTheConnectStepWhichTheHttpStackWrappedAnswersWithTheRefusalsCode()
    {
        var refusal = Refusal("OutboundAddressNotAllowed");

        var probed = await Connection(new Refuses(new HttpRequestException("connect failed", new OutboundAddressRefusedException(refusal)))).Probe(TestContext.Current.CancellationToken);

        probed.IsFailure.ShouldBeTrue();
        probed.Code.ShouldBeSameAs(refusal.Code);
    }

    [Fact]
    public async Task AFailureThatIsNotARefusalStillAnswersRequestFailed()
    {
        var tested = await Connection(new Refuses(new HttpRequestException("connection refused"))).TestConnection(TestContext.Current.CancellationToken);

        tested.IsFailure.ShouldBeTrue();
        tested.Code.ShouldNotBeNull().Name.ShouldBe("RequestFailed");
    }

    private static IGenericResult Refusal(string code) =>
        GenericResult.Failure(ServicesResultCodes.ByName(code), ResultDetails.Create("address", "https://other.example:443/"));

    private static HttpConnection Connection(HttpMessageHandler handler)
    {
        var protocol = new Mock<IHttpProtocol>();
        protocol.Setup(p => p.Name).Returns("Rest");
        var configuration = new HttpConnectionConfiguration
        {
            Name = "Remote",
            Protocol = "Rest",
            AuthenticationType = "None",
            Lifetime = "Scoped",
            BaseUrl = "http://remote.test/api/",
        };
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://remote.test/api/") };
        var context = new HttpProtocolContext(new Mock<IGenericConfiguration>().Object, NullLoggerFactory.Instance, null, null, null);
        return new HttpConnection(NullLogger<HttpConnection>.Instance, configuration, client, protocol.Object, context);
    }

    private sealed class Refuses(Exception failure) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw failure;
    }
}
