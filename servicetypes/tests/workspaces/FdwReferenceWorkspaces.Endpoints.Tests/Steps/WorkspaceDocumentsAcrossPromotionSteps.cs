using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using FastEndpoints;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Results;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Reqnroll;
using FdwReference.Tests;

namespace FdwReferenceWorkspaces.Endpoints.Tests.Steps;

/// <summary>
/// The steps of WorkspaceDocumentsAcrossPromotion.feature (FDW-8984): the real list route of a workspace's documents, routed as a host routes it, asking the promotion
/// sources which workspaces a thing was promoted out of. Only the stores behind it (the workspaces, the documents, the promotion sources) and the access decision are
/// stood in for; the documents double filters by workspace and subject as the document service does, newest upload first.
/// </summary>
[Binding]
internal sealed class WorkspaceDocumentsAcrossPromotionSteps(HostAnswer hostAnswer) : IAsyncDisposable
{
    private const string UserHeader = "X-Test-User";
    private const string DataSetKind = "DataSet";

    private readonly Dictionary<string, Guid> _workspaceIds = [];
    private readonly List<WorkspaceDocumentItem> _documents = [];
    private readonly Dictionary<string, string> _promotedInto = new(StringComparer.Ordinal);
    private readonly HashSet<string> _unreadable = new(StringComparer.Ordinal);
    private readonly HashSet<string> _undecidable = new(StringComparer.Ordinal);
    private readonly Guid _dataSetId = Guid.NewGuid();
    private readonly CallerAccessor _caller = new();
    private WebApplication? _app;

    [Given("a host serving the documents of the workspaces {string}, {string} and {string}")]
    public async Task Hosted(string first, string second, string third)
    {
        foreach (var workspace in new[] { first, second, third })
            _workspaceIds[workspace] = Guid.NewGuid();

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(new ExceptionsToTestOutput());
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication(HeaderScheme.Name)
            .AddScheme<AuthenticationSchemeOptions, HeaderScheme>(HeaderScheme.Name, _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(ListWorkspaceDocumentsEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(ListWorkspaceDocumentsEndpoint);
        });

        var workspaces = Workspaces();
        builder.Services.AddSingleton(workspaces);
        builder.Services.AddSingleton(Documents());
        builder.Services.AddSingleton(Sources(workspaces));
        builder.Services.AddSingleton<IAuthenticationContextAccessor>(_caller);
        builder.Services.AddSingleton(Access());

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        FastEndpointsTestHost.Serve(_app, routePrefix: "api/v1", configurator: null);
        await _app.StartAsync(TestContext.Current.CancellationToken);
    }

    [Given("{string} holds the document {string} about the data set")]
    public void HoldsAbout(string workspace, string title) => Hold(workspace, title, [new WorkspaceDocumentSubject(DataSetKind, _dataSetId)]);

    [Given("{string} holds the document {string} about nothing")]
    public void HoldsAboutNothing(string workspace, string title) => Hold(workspace, title, []);

    [Given("the data set was promoted out of {string} into {string}")]
    public void WasPromoted(string source, string target) => _promotedInto[source] = target;

    [Given("the reader may not read the documents of {string}")]
    public void MayNotRead(string workspace) => _unreadable.Add(workspace);

    [Given("the right to read the documents of {string} cannot be decided")]
    public void CannotBeDecided(string workspace) => _undecidable.Add(workspace);

    [When("{string} lists the documents of {string}")]
    public async Task Lists(string user, string workspace) => await Send(user, $"/api/v1/workspaces/{workspace}/documents");

    [When("{string} lists the documents of {string} about the data set")]
    public async Task ListsAbout(string user, string workspace)
        => await Send(user, $"/api/v1/workspaces/{workspace}/documents?subjectKind={DataSetKind}&subjectId={_dataSetId}");

    [When("{string} lists the documents of {string} about the subject kind {string} alone")]
    public async Task ListsAboutKindAlone(string user, string workspace, string subjectKind)
        => await Send(user, $"/api/v1/workspaces/{workspace}/documents?subjectKind={subjectKind}");

    [Then("the documents listed are {string}")]
    public void Listed(string titles)
    {
        hostAnswer.Response.ShouldNotBeNull().StatusCode.ShouldBe(HttpStatusCode.OK, hostAnswer.Body);
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        string.Join(", ", answer.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()))
            .ShouldBe(titles, hostAnswer.Body);
    }

    [Then("the document {string} is marked with the workspace {string}")]
    public void MarkedWith(string title, string workspace)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        var document = answer.RootElement.GetProperty("items").EnumerateArray().Single(i => string.Equals(i.GetProperty("title").GetString(), title, StringComparison.Ordinal));
        document.GetProperty("workspaceName").GetString().ShouldBe(workspace, hostAnswer.Body);
        document.GetProperty("workspaceId").GetGuid().ShouldBe(_workspaceIds[workspace], hostAnswer.Body);
    }

    [Then("the answer does not mention {string}")]
    public void DoesNotMention(string text) => hostAnswer.Body.ShouldNotContain(text, Case.Sensitive, hostAnswer.Body);

    public async ValueTask DisposeAsync()
    {
        if (_app is null)
            return;

        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private void Hold(string workspace, string title, IReadOnlyList<WorkspaceDocumentSubject> subjects) =>
        _documents.Add(new WorkspaceDocumentItem(
            Guid.NewGuid(), title, 1, title, DateTimeOffset.UnixEpoch.AddMinutes(_documents.Count), _workspaceIds[workspace], workspace, subjects));

    private async Task Send(string user, string route)
    {
        _caller.Current = Context(Guid.NewGuid());
        using var client = _app.ShouldNotBeNull().GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(route, UriKind.Relative));
        request.Headers.Add(UserHeader, user);

        hostAnswer.Response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        hostAnswer.Body = await hostAnswer.Response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static IAuthenticationContext Context(Guid userId)
    {
        var context = new Mock<IAuthenticationContext>();
        context.SetupGet(c => c.UserId).Returns(userId.ToString());
        context.SetupGet(c => c.IsAuthenticated).Returns(true);
        return context.Object;
    }

    private IWorkspaceConfigurationProvider Workspaces()
    {
        var all = _workspaceIds.Select(w =>
        {
            var workspace = new Mock<IWorkspaceImplementationConfiguration>();
            workspace.SetupGet(x => x.Id).Returns(w.Value);
            workspace.SetupGet(x => x.Name).Returns(w.Key);
            workspace.SetupGet(x => x.IsDeleted).Returns(false);
            return workspace.Object;
        }).ToList();

        var provider = new Mock<IWorkspaceConfigurationProvider>();
        provider
            .Setup(p => p.Get(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string name, CancellationToken _) =>
                GenericResult<IWorkspaceImplementationConfiguration>.Success(all.Single(w => string.Equals(w.Name, name, StringComparison.Ordinal))));
        return provider.Object;
    }

    // The sources of the workspace asked about: the chain of promotions, nearest first, as the promotion record gives it. Every one of them is viewable here.
    private IPromotionSources Sources(IWorkspaceConfigurationProvider workspaces)
    {
        var sources = new Mock<IPromotionSources>();
        sources
            .Setup(s => s.ViewableSources(It.IsAny<IWorkspaceImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IWorkspaceImplementationConfiguration workspace, string _, Guid _, CancellationToken _) =>
            {
                List<IWorkspaceImplementationConfiguration> chain = [];
                var current = workspace.Name;
                while (_promotedInto.Any(p => string.Equals(p.Value, current, StringComparison.Ordinal)))
                {
                    current = _promotedInto.First(p => string.Equals(p.Value, current, StringComparison.Ordinal)).Key;
                    chain.Add(workspaces.Get(current, CancellationToken.None).Result.Value!);
                }

                return GenericResult<IReadOnlyList<IWorkspaceImplementationConfiguration>>.Success(chain);
            });
        return sources.Object;
    }

    // The document service's list: the documents of the workspaces asked for, about the subject when one is stated, newest upload first.
    private IWorkspaceDocuments Documents()
    {
        var documents = new Mock<IWorkspaceDocuments>();
        documents
            .Setup(d => d.List(It.IsAny<IReadOnlyList<IWorkspaceImplementationConfiguration>>(), It.IsAny<WorkspaceDocumentSubject?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<IWorkspaceImplementationConfiguration> asked, WorkspaceDocumentSubject? subject, CancellationToken _) =>
                GenericResult<IReadOnlyList<WorkspaceDocumentItem>>.Success(
                [
                    .. _documents
                        .Where(d => asked.Any(w => w.Id == d.WorkspaceId) && (subject is null || d.Subjects.Contains(subject)))
                        .OrderByDescending(d => d.UploadedAt),
                ]));
        return documents.Object;
    }

    // Every caller may view every workspace; the reading of a workspace's documents is refused, or cannot be decided, for the ones the scenario says.
    private IWorkspaceAccessPolicy Access()
    {
        var policy = new Mock<IWorkspaceAccessPolicy>();
        policy
            .Setup(p => p.MayViewItems(It.IsAny<IWorkspaceImplementationConfiguration>(), "Document", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Success());
        policy
            .Setup(p => p.MayReadItems(It.IsAny<IWorkspaceImplementationConfiguration>(), "Document", It.IsAny<CancellationToken>()))
            .ReturnsAsync((IWorkspaceImplementationConfiguration workspace, string _, CancellationToken _) =>
                _undecidable.Contains(workspace.Name)
                    ? GenericResult.Failure(
                        WorkspacesResultCodes.ByName("WorkspaceAccessUndetermined"), NullLogger.Instance,
                        ResultDetails.Create("name", workspace.Name, "reason", "the policy could not be asked"))
                    : _unreadable.Contains(workspace.Name)
                        ? GenericResult.Failure(
                            WorkspacesResultCodes.ByName("WorkspaceReadNotPermitted"), NullLogger.Instance,
                            ResultDetails.Create("name", workspace.Name, "reason", "the caller may not read the workspace"))
                        : GenericResult.Success());
        return policy.Object;
    }

    /// <summary>
    /// Writes every exception the host logs to the test output. The host answers an exception its endpoint throws with a 500 that carries a reference id and no text, so
    /// a failed scenario would otherwise say a route failed and not why.
    /// </summary>
    private sealed class ExceptionsToTestOutput : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new Writer(categoryName);

        public void Dispose()
        {
        }

        private sealed class Writer(string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (exception is not null)
                    TestContext.Current.SendDiagnosticMessage($"{category}: {formatter(state, exception)}{Environment.NewLine}{exception}");
            }
        }
    }

    /// <summary>The caller the next request is made by, which the endpoints read the user from.</summary>
    private sealed class CallerAccessor : IAuthenticationContextAccessor
    {
        public IAuthenticationContext? Current { get; set; }
    }

    /// <summary>Authenticates a caller who names a user in one header; no header, no identity.</summary>
    private sealed class HeaderScheme(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "Test";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserHeader, out var user))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, user.ToString())], Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
        }
    }
}
