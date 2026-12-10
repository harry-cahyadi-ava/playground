using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using AuthorizationPolicyBuilder = Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace playground.Api.Tests.GraphQL;

/// <summary>
/// Sends real bearer tokens through ASP.NET Core authentication to the GraphQL endpoint, and checks the error codes a
/// caller gets for each kind of rejected token.
/// </summary>
public sealed class AuthenticationTests : IDisposable
{
    private const string Issuer = "https://issuer.test";
    private const string Audience = "receipts";
    private const string HostIssuer = "https://host-issuer.test";
    private const string HostAudience = "rest-api";
    private const string RequiredRole = "receipts.read";
    private const string ReceiptsQuery = """{"query":"{ receipts { pageInfo { totalCount } } }"}""";

    private readonly RSA _rsa = RSA.Create(2048);
    private readonly RsaSecurityKey _key;

    public AuthenticationTests() => _key = new RsaSecurityKey(_rsa) { KeyId = "key-1" };

    public void Dispose() => _rsa.Dispose();

    [Fact]
    public async Task Receipts_WhenTokenIsValid_ReturnsTheCustomersReceipts()
    {
        await using var host = await TestHost.StartAsync(StaticAuthority());

        var json = await host.PostAsync($"Bearer {CreateToken()}", ReceiptsQuery);

        Assert.False(json.RootElement.TryGetProperty("errors", out var errors), errors.ToString());
        Assert.Equal(3, json.RootElement.GetProperty("data").GetProperty("receipts").GetProperty("pageInfo").GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Basic abc")]
    [InlineData("Bearer ")]
    public async Task Receipts_WhenNoBearerTokenIsSent_ReturnsAuthRequired(string? header)
    {
        await using var host = await TestHost.StartAsync(StaticAuthority());

        AssertError(await host.PostAsync(header, ReceiptsQuery), ReceiptErrorCodes.AuthRequired, AuthErrorFilter.AuthRequiredMessage);
    }

    [Fact]
    public async Task Receipts_WhenTokenHasExpired_ReturnsAuthTokenExpired()
    {
        await using var host = await TestHost.StartAsync(StaticAuthority());

        var json = await host.PostAsync($"Bearer {CreateToken(expiresIn: TimeSpan.FromMinutes(-10))}", ReceiptsQuery);

        AssertError(json, ReceiptErrorCodes.AuthTokenExpired, AuthErrorFilter.TokenExpiredMessage);
    }

    [Theory]
    [InlineData("wrong-audience")]
    [InlineData("unknown-key")]
    [InlineData("malformed")]
    public async Task Receipts_WhenTokenIsNotValid_ReturnsAuthTokenInvalid(string problem)
    {
        using var otherRsa = RSA.Create(2048);
        var token = problem switch
        {
            "wrong-audience" => CreateToken(audience: "another-api"),
            "unknown-key" => CreateToken(signingKey: new RsaSecurityKey(otherRsa) { KeyId = "other" }),
            _ => "not.a.jwt",
        };
        await using var host = await TestHost.StartAsync(StaticAuthority());

        AssertError(await host.PostAsync($"Bearer {token}", ReceiptsQuery), ReceiptErrorCodes.AuthTokenInvalid, AuthErrorFilter.TokenInvalidMessage);
    }

    [Theory]
    [InlineData("ccp-1", new string[0])]
    [InlineData(null, new[] { RequiredRole })]
    public async Task Receipts_WhenTokenLacksARequiredRoleOrCcpId_ReturnsNotAuthorized(string? subject, string[] roles)
    {
        await using var host = await TestHost.StartAsync(StaticAuthority());

        var json = await host.PostAsync($"Bearer {CreateToken(subject, roles)}", ReceiptsQuery);

        var error = Assert.Single(json.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal(ReceiptErrorCodes.NotAuthorized, error.GetProperty("extensions").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Receipts_WhenAuthorityIsUnreachable_ReturnsUpstreamError()
    {
        // The real ConfigurationManager, whose discovery document cannot be fetched.
        var unreachable = new ConfigurationManager<OpenIdConnectConfiguration>(
            $"{Issuer}/.well-known/openid-configuration", new OpenIdConnectConfigurationRetriever(), new UnreachableDocumentRetriever());
        await using var host = await TestHost.StartAsync(unreachable);

        var json = await host.PostAsync($"Bearer {CreateToken()}", ReceiptsQuery);

        AssertError(json, ReceiptErrorCodes.UpstreamError, AuthErrorFilter.AuthorityUnavailableMessage);
    }

    [Fact]
    public async Task Receipts_WhenIssuerIsConfigured_AcceptsTokensFromIt()
    {
        const string configured = "https://configured-issuer.test/";
        await using var host = await TestHost.StartAsync(StaticAuthority(), configured);

        var json = await host.PostAsync($"Bearer {CreateToken(issuer: configured)}", ReceiptsQuery);

        Assert.False(json.RootElement.TryGetProperty("errors", out var errors), errors.ToString());
    }

    [Theory]
    [InlineData("""{"query":"{ __typename }"}""")]
    [InlineData("""{"query":"{ _service { sdl } }"}""")]
    public async Task OpenFields_WhenTokenHasExpired_StillWork(string query)
    {
        await using var host = await TestHost.StartAsync(StaticAuthority());

        var json = await host.PostAsync($"Bearer {CreateToken(expiresIn: TimeSpan.FromMinutes(-10))}", query);

        Assert.False(json.RootElement.TryGetProperty("errors", out var errors), errors.ToString());
    }

    [Fact]
    public async Task HostWithItsOwnBearerScheme_KeepsItsDefaultSchemeClaimMappingAndTokensApartFromGraphQL()
    {
        using var hostRsa = RSA.Create(2048);
        var hostKey = new RsaSecurityKey(hostRsa) { KeyId = "host-key" };
        await using var host = await TestHost.StartAsync(
            StaticAuthority(),
            configureHost: builder => AddHostBearerScheme(builder, hostKey),
            mapHost: MapRestEndpoint);
        var hostToken = $"Bearer {CreateToken(issuer: HostIssuer, audience: HostAudience, signingKey: hostKey)}";
        var graphQLToken = $"Bearer {CreateToken()}";

        // The REST API authenticates with the host's default "Bearer" scheme and its default claim mapping (sub becomes
        // ClaimTypes.NameIdentifier), and does not accept the GraphQL token.
        Assert.Equal((HttpStatusCode.OK, TestReceipts.CcpId), await host.SendAsync(HttpMethod.Get, "/rest/me", hostToken));
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsync(HttpMethod.Get, "/rest/me", graphQLToken)).Status);

        // GraphQL authenticates with its own scheme only, and does not accept the host's token.
        var graphQL = await host.PostAsync(graphQLToken, ReceiptsQuery);
        Assert.False(graphQL.RootElement.TryGetProperty("errors", out var errors), errors.ToString());
        AssertError(await host.PostAsync(hostToken, ReceiptsQuery), ReceiptErrorCodes.AuthTokenInvalid, AuthErrorFilter.TokenInvalidMessage);
    }

    [Fact]
    public async Task HostFallbackPolicy_DoesNotApplyToGraphQL()
    {
        await using var host = await TestHost.StartAsync(
            StaticAuthority(),
            configureHost: builder => builder.Services.AddAuthorizationBuilder()
                .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build()),
            mapHost: app => app.MapGet("/rest/open", () => "ok"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsync(HttpMethod.Get, "/rest/open", null)).Status);

        var json = await host.PostAsync(null, """{"query":"{ __typename }"}""");
        Assert.False(json.RootElement.TryGetProperty("errors", out var errors), errors.ToString());
    }

    // A host application's own JWT authentication: the default "Bearer" scheme, for another issuer and audience, with
    // the default claim mapping.
    private static void AddHostBearerScheme(WebApplicationBuilder builder, SecurityKey hostKey)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = HostIssuer };
        configuration.SigningKeys.Add(hostKey);

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                jwt.Audience = HostAudience;
                jwt.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            });
    }

    private static void MapRestEndpoint(WebApplication app)
        => app.MapGet("/rest/me", (ClaimsPrincipal user) => user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty)
            .RequireAuthorization();

    private static void AssertError(JsonDocument json, string code, string message)
    {
        var error = Assert.Single(json.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal(code, error.GetProperty("extensions").GetProperty("code").GetString());
        Assert.Equal(message, error.GetProperty("message").GetString());
        Assert.Equal("receipts", error.GetProperty("path")[0].GetString());
    }

    private StaticConfigurationManager<OpenIdConnectConfiguration> StaticAuthority()
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
        configuration.SigningKeys.Add(_key);
        return new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
    }

    private string CreateToken(
        string? subject = TestReceipts.CcpId,
        string[]? roles = null,
        string issuer = Issuer,
        string audience = Audience,
        TimeSpan? expiresIn = null,
        SecurityKey? signingKey = null)
    {
        var claims = new Dictionary<string, object> { ["roles"] = roles ?? [RequiredRole] };

        if (subject is not null)
        {
            claims["sub"] = subject;
        }

        var expires = DateTime.UtcNow + (expiresIn ?? TimeSpan.FromMinutes(10));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            NotBefore = expires - TimeSpan.FromHours(1),
            Expires = expires,
            SigningCredentials = new SigningCredentials(signingKey ?? _key, SecurityAlgorithms.RsaSha256),
        });
    }

    // Like HttpDocumentRetriever when the authority is down.
    private sealed class UnreachableDocumentRetriever : IDocumentRetriever
    {
        public Task<string> GetDocumentAsync(string address, CancellationToken cancel)
            => throw new IOException($"Unable to reach {address}.");
    }

    /// <summary>The app as Program.cs builds it, with the authority's discovery document replaced.</summary>
    private sealed class TestHost(WebApplication app) : IAsyncDisposable
    {
        /// <param name="configureHost">Registers what a host application adds around the subgraph, e.g. its own authentication.</param>
        /// <param name="mapHost">Maps the host application's own endpoints, e.g. REST APIs.</param>
        public static async Task<TestHost> StartAsync(
            IConfigurationManager<OpenIdConnectConfiguration> authority,
            string issuer = "",
            Action<WebApplicationBuilder>? configureHost = null,
            Action<WebApplication>? mapHost = null)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{AuthorizationOptions.SectionName}:Authority"] = Issuer,
                [$"{AuthorizationOptions.SectionName}:Issuer"] = issuer,
                [$"{AuthorizationOptions.SectionName}:Audience"] = Audience,
                [$"{AuthorizationOptions.SectionName}:RequiredRoles:0"] = RequiredRole,
            });
            configureHost?.Invoke(builder);
            builder.Services.AddDigitalReceiptsSubgraph(builder.Configuration);
            // Registered after AddDigitalReceiptsSubgraph so they replace the defaults.
            builder.Services.AddSingleton<IReceiptRepository>(new InMemoryReceiptRepository(TestReceipts.Sample()));
            builder.Services.PostConfigure<JwtBearerOptions>(GraphQLPolicy.AuthenticationScheme, jwt => jwt.ConfigurationManager = authority);

            var app = builder.Build();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapGraphQLEndpoint();
            mapHost?.Invoke(app);
            await app.StartAsync(CancellationToken.None);
            return new TestHost(app);
        }

        public async Task<JsonDocument> PostAsync(string? authorization, string query)
            => JsonDocument.Parse((await SendAsync(HttpMethod.Post, "/graphql", authorization, query)).Body);

        public async Task<(HttpStatusCode Status, string Body)> SendAsync(HttpMethod method, string path, string? authorization, string? json = null)
        {
            using var request = new HttpRequestMessage(method, path);

            if (json is not null)
            {
                request.Content = new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
            }

            if (authorization is not null)
            {
                request.Headers.TryAddWithoutValidation("Authorization", authorization);
            }

            using var response = await app.GetTestClient().SendAsync(request, CancellationToken.None);
            return (response.StatusCode, await response.Content.ReadAsStringAsync(CancellationToken.None));
        }

        public async ValueTask DisposeAsync()
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }
}
