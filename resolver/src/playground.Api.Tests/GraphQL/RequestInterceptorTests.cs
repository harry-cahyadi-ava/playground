using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace playground.Api.Tests.GraphQL;

/// <summary>Exercises the <see cref="RequestInterceptor"/> over real HTTP requests to the GraphQL endpoint.</summary>
public sealed class RequestInterceptorTests
{
    private const string TypenameQuery = """{"query":"{ __typename }"}""";
    private const string SdlQuery = """{"query":"{ _service { sdl } }"}""";
    private const string ReceiptQueries = """{"query":"{ receipt(input: { transactionId: \"receipt-1\" }) { __typename ... on Error { message } } receipts { __typename ... on Error { message } ... on ReceiptTransactionConnection { pageInfo { totalCount } } } }"}""";

    private static AuthorizationResult SignedIn(string ccpId = TestReceipts.CcpId)
        => AuthorizationResult.Success(new UserContext { CcpId = ccpId });

    [Fact]
    public async Task OnCreateAsync_WhenBearerHeaderIsSent_PassesTokenAndRolesToHandler()
    {
        var handler = new FakeHandler(SignedIn());

        await using var host = await TestHost.StartAsync(handler);
        var response = await host.PostAsync("bearer the-token");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.Equal("Query", response.Json.RootElement.GetProperty("data").GetProperty("__typename").GetString());
        Assert.Equal("the-token", handler.Token);
        Assert.Equal(["receipts.read"], handler.RequiredRoles);
    }

    [Fact]
    public async Task OnCreateAsync_WhenTokenIsValid_ReceiptQueriesReturnTheCustomersData()
    {
        await using var host = await TestHost.StartAsync(new FakeHandler(SignedIn()));
        var data = (await host.PostAsync("Bearer the-token", ReceiptQueries)).Data();

        Assert.Equal("ReceiptTransaction", data.GetProperty("receipt").GetProperty("__typename").GetString());
        Assert.Equal("ReceiptTransactionConnection", data.GetProperty("receipts").GetProperty("__typename").GetString());
        Assert.Equal(3, data.GetProperty("receipts").GetProperty("pageInfo").GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData(TypenameQuery)]
    [InlineData(SdlQuery)]
    public async Task OnCreateAsync_WhenNoTokenIsSent_AllowsOperationsOtherThanReceiptQueries(string query)
    {
        var handler = new FakeHandler(SignedIn());

        await using var host = await TestHost.StartAsync(handler);
        var response = await host.PostAsync(null, query);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        response.Data();
        Assert.Null(handler.Token);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task OnCreateAsync_WhenNoTokenIsSent_ReceiptQueriesReturnSignInRequired(string? header)
    {
        var handler = new FakeHandler(SignedIn());

        await using var host = await TestHost.StartAsync(handler);
        var data = (await host.PostAsync(header, ReceiptQueries)).Data();

        AssertUnauthorized(data, UnauthorizedError.SignInRequired.Message);
        Assert.Null(handler.Token);
    }

    [Theory]
    [InlineData("Basic abc")]
    [InlineData("Bearer ")]
    public async Task OnCreateAsync_WhenHeaderIsNotABearerToken_ReceiptQueriesReturnUnauthorizedErrorWithoutValidating(string header)
    {
        var handler = new FakeHandler(SignedIn());

        await using var host = await TestHost.StartAsync(handler);
        var data = (await host.PostAsync(header, ReceiptQueries)).Data();

        AssertUnauthorized(data, "A Bearer token is required in the Authorization header.");
        Assert.Null(handler.Token);
    }

    [Theory]
    [InlineData(AuthorizationFailure.Unauthenticated)]
    [InlineData(AuthorizationFailure.Forbidden)]
    public async Task OnCreateAsync_WhenTokenIsRejected_ReceiptQueriesReturnUnauthorizedErrorWithTheReason(AuthorizationFailure failure)
    {
        await using var host = await TestHost.StartAsync(new FakeHandler(AuthorizationResult.Fail(failure, "Rejected.")));
        var data = (await host.PostAsync("Bearer the-token", ReceiptQueries)).Data();

        AssertUnauthorized(data, "Rejected.");
    }

    [Fact]
    public async Task OnCreateAsync_WhenTokenIsRejected_StillAllowsOperationsOtherThanReceiptQueries()
    {
        await using var host = await TestHost.StartAsync(new FakeHandler(AuthorizationResult.Fail(AuthorizationFailure.Unauthenticated, "Rejected.")));
        var data = (await host.PostAsync("Bearer the-token", TypenameQuery)).Data();

        Assert.Equal("Query", data.GetProperty("__typename").GetString());
    }

    [Fact]
    public async Task OnCreateAsync_WhenTokenHasNoCcpId_ReceiptQueriesReturnSignInRequired()
    {
        await using var host = await TestHost.StartAsync(new FakeHandler(AuthorizationResult.Success(new UserContext())));
        var data = (await host.PostAsync("Bearer the-token", ReceiptQueries)).Data();

        AssertUnauthorized(data, UnauthorizedError.SignInRequired.Message);
    }

    private static void AssertUnauthorized(JsonElement data, string message)
    {
        foreach (var field in new[] { "receipt", "receipts" })
        {
            Assert.Equal("UnauthorizedError", data.GetProperty(field).GetProperty("__typename").GetString());
            Assert.Equal(message, data.GetProperty(field).GetProperty("message").GetString());
        }
    }

    private sealed record Response(HttpStatusCode Status, JsonDocument Json)
    {
        /// <summary>The <c>data</c> of a response that must not carry any errors.</summary>
        public JsonElement Data()
        {
            Assert.False(Json.RootElement.TryGetProperty("errors", out var errors), errors.ToString());
            return Json.RootElement.GetProperty("data");
        }
    }

    private sealed class TestHost(WebApplication app) : IAsyncDisposable
    {
        public static async Task<TestHost> StartAsync(FakeHandler handler)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GraphQL:Authorization:Authority"] = "https://issuer.test",
                ["GraphQL:Authorization:Audience"] = "receipts",
                ["GraphQL:Authorization:RequiredRoles:0"] = "receipts.read",
            });
            builder.Services.AddDigitalReceiptsSubgraph(builder.Configuration);
            // Registered after AddDigitalReceiptsSubgraph so they replace the defaults.
            builder.Services.AddSingleton<IReceiptRepository>(new InMemoryReceiptRepository(TestReceipts.Sample()));
            builder.Services.AddSingleton<IAuthorizationHandler>(handler);

            var app = builder.Build();
            app.MapGraphQL();
            await app.StartAsync(CancellationToken.None);
            return new TestHost(app);
        }

        public async Task<Response> PostAsync(string? authorization, string query = TypenameQuery)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/graphql")
            {
                Content = new StringContent(query, Encoding.UTF8, new MediaTypeHeaderValue("application/json")),
            };

            if (authorization is not null)
            {
                request.Headers.TryAddWithoutValidation(RequestInterceptor.AuthorizationHeader, authorization);
            }

            using var response = await app.GetTestClient().SendAsync(request, CancellationToken.None);
            var body = await response.Content.ReadAsStringAsync(CancellationToken.None);
            return new Response(response.StatusCode, JsonDocument.Parse(body));
        }

        public async ValueTask DisposeAsync()
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private sealed class FakeHandler(AuthorizationResult result) : IAuthorizationHandler
    {
        public string? Token { get; private set; }

        public IReadOnlyCollection<string>? RequiredRoles { get; private set; }

        public ValueTask<AuthorizationResult> ValidateAsync(string token, IReadOnlyCollection<string> requiredRoles, CancellationToken cancellationToken)
        {
            Token = token;
            RequiredRoles = requiredRoles;
            return ValueTask.FromResult(result);
        }
    }
}
