using System.Net;
using System.Text;
using DriverAgent;
using Microsoft.Extensions.AI;
using Xunit;

namespace LocalAI.Tests;

public class DriverApiClientTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_stores_the_returned_token()
    {
        string? query = null;
        var (api, session) = CreateApi(request =>
        {
            query = request.RequestUri!.Query;
            return Json("""{"token":"abc-123"}""");
        }, token: null);

        var token = await api.LoginAsync(42, "p&ss word", "device-1", 1.5, Ct);

        Assert.Equal("abc-123", token);
        Assert.Equal("abc-123", session.Token);
        Assert.True(session.IsSignedIn);
        var parsed = System.Web.HttpUtility.ParseQueryString(query!);
        Assert.Equal("42", parsed["number"]);
        Assert.Equal("p&ss word", parsed["password"]);
        Assert.Equal("device-1", parsed["deviceID"]);
        Assert.Equal("1.5", parsed["appVersion"]);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "")]
    [InlineData(HttpStatusCode.Forbidden, "")]
    [InlineData(HttpStatusCode.InternalServerError, "FaultException: Unknown driver (Fault Detail)\n\nHEADERS\n=======")]
    [InlineData(HttpStatusCode.OK, """{"token":""}""")]
    [InlineData(HttpStatusCode.OK, "[]")]
    public async Task Login_without_a_token_is_rejected_as_invalid_credentials(HttpStatusCode status, string body)
    {
        var (api, session) = CreateApi(_ => new HttpResponseMessage(status) { Content = new StringContent(body) }, token: null);

        var ex = await Assert.ThrowsAsync<DriverAuthenticationException>(() => api.LoginAsync(42, "wrong", "device-1", 1.0, Ct));

        Assert.Equal("Invalid driver number or password.", ex.Message);
        Assert.False(session.IsSignedIn);
    }

    [Fact]
    public async Task Unreachable_service_is_reported_as_a_connection_failure()
    {
        var (api, _) = CreateApi(_ => throw new HttpRequestException("connection refused"));

        await Assert.ThrowsAsync<DriverConnectionException>(() => api.LoginAsync(42, "pw", "device-1", 1.0, Ct));
    }

    [Fact]
    public async Task Timeout_is_reported_as_a_connection_failure()
    {
        var (api, _) = CreateApi(_ => throw new TaskCanceledException("timed out"));

        await Assert.ThrowsAsync<DriverConnectionException>(() => api.LoginAsync(42, "pw", "device-1", 1.0, Ct));
    }

    [Fact]
    public async Task Caller_cancellation_is_not_reported_as_a_connection_failure()
    {
        using var cts = new CancellationTokenSource();
        var (api, _) = CreateApi((_, ct) => Task.FromCanceled<HttpResponseMessage>(ct));
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.LoginAsync(42, "pw", "device-1", 1.0, cts.Token));
    }

    [Fact]
    public async Task Calls_before_login_fail_without_reaching_the_service()
    {
        var requests = 0;
        var (api, _) = CreateApi(_ => { requests++; return Json("{}"); }, token: null);

        await Assert.ThrowsAsync<DriverAuthenticationException>(() => api.GetAsync("Driver/Summary", ct: Ct));

        Assert.Equal(0, requests);
    }

    [Fact]
    public async Task Server_errors_keep_their_status_code_and_first_fault_line()
    {
        var (api, _) = CreateApi(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("FaultException: Error code 2099 - bad data\n\nHEADERS\n=======\nHost: example")
        });

        var ex = await Assert.ThrowsAsync<DriverApiException>(() => api.GetAsync("Delivery", ct: Ct));

        Assert.Equal(HttpStatusCode.InternalServerError, ex.StatusCode);
        Assert.IsNotType<DriverAuthenticationException>(ex);
        Assert.Contains("Error code 2099", ex.Message);
        Assert.DoesNotContain("HEADERS", ex.Message);
    }

    [Fact]
    public async Task Expired_session_during_a_tool_call_reaches_the_caller_and_drops_the_turn()
    {
        // The real API reports an unknown or expired token as a 500 "Unknown driver" fault.
        var (api, _) = CreateApi(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("FaultException: Unknown driver") });
        var model = new FakeChatClient(messages => messages.Any(m => m.Contents.OfType<FunctionResultContent>().Any())
            ? Updates(new ChatResponseUpdate(ChatRole.Assistant, "done"))
            : Updates(new ChatResponseUpdate(ChatRole.Assistant, [new FunctionCallContent("c1", "get_daily_summary")])));
        var session = DriverChatSession.Create(model, maxTurns: 6, new DriverTools(api).Create());

        await Assert.ThrowsAsync<DriverAuthenticationException>(async () =>
        {
            await foreach (var _ in session.StreamAsync("how am I doing?", Ct)) { }
        });

        Assert.Single(session.History);
    }

    private static (DriverApiClient Api, DriverSession Session) CreateApi(Func<HttpRequestMessage, HttpResponseMessage> respond, string? token = "existing-token") =>
        CreateApi((request, _) => Task.FromResult(respond(request)), token);

    private static (DriverApiClient Api, DriverSession Session) CreateApi(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond, string? token = "existing-token")
    {
        var session = new DriverSession { Token = token };
        var http = new HttpClient(new StubHandler(respond)) { BaseAddress = new Uri("http://fake.driver.test/") };
        return (new DriverApiClient(http, session), session);
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static async IAsyncEnumerable<ChatResponseUpdate> Updates(params ChatResponseUpdate[] updates)
    {
        foreach (var update in updates)
            yield return update;
        await Task.CompletedTask;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }
}
