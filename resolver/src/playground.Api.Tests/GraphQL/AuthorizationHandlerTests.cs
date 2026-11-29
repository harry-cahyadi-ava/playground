using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace playground.Api.Tests.GraphQL;

public sealed class AuthorizationHandlerTests : IDisposable
{
    private const string Issuer = "https://issuer.test";
    private const string Audience = "receipts";

    private readonly RSA _rsa = RSA.Create(2048);
    private readonly RsaSecurityKey _key;

    public AuthorizationHandlerTests() => _key = new RsaSecurityKey(_rsa) { KeyId = "key-1" };

    public void Dispose() => _rsa.Dispose();

    private AuthorizationHandler CreateHandler(
        IConfigurationManager<OpenIdConnectConfiguration>? manager = null,
        string issuer = "",
        ILogger<AuthorizationHandler>? logger = null)
        => new(
            Options.Create(new AuthorizationOptions { Authority = Issuer, Issuer = issuer, Audience = Audience }),
            manager ?? new StaticConfigurationManager<OpenIdConnectConfiguration>(ConfigurationWith(_key)),
            logger ?? NullLogger<AuthorizationHandler>.Instance);

    private static OpenIdConnectConfiguration ConfigurationWith(SecurityKey key)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
        configuration.SigningKeys.Add(key);
        return configuration;
    }

    private string CreateToken(
        string? subject = "ccp-1",
        string[]? roles = null,
        string issuer = Issuer,
        string audience = Audience,
        TimeSpan? expiresIn = null,
        SecurityKey? signingKey = null)
    {
        var claims = new Dictionary<string, object> { ["roles"] = roles ?? ["receipts.read"] };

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

    [Fact]
    public async Task ValidateAsync_WhenTokenIsValid_ReturnsSubClaimAsCcpId()
    {
        var result = await CreateHandler().ValidateAsync(CreateToken("ccp-42"), ["receipts.read"], CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("ccp-42", result.User!.CcpId);
    }

    [Fact]
    public async Task ValidateAsync_WhenTokenHasNoSubClaim_SucceedsWithoutCcpId()
    {
        var result = await CreateHandler().ValidateAsync(CreateToken(subject: null), [], CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Null(result.User!.CcpId);
    }

    [Fact]
    public async Task ValidateAsync_WhenTokenIsMissingARequiredRole_ReturnsForbidden()
    {
        var token = CreateToken(roles: ["receipts.read"]);

        var result = await CreateHandler().ValidateAsync(token, ["receipts.read", "receipts.write"], CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthorizationFailure.Forbidden, result.Failure);
    }

    [Fact]
    public async Task ValidateAsync_WhenTokenHoldsEveryRequiredRole_Succeeds()
    {
        var token = CreateToken(roles: ["receipts.read", "receipts.write", "other"]);

        Assert.True((await CreateHandler().ValidateAsync(token, ["receipts.read", "receipts.write"], CancellationToken.None)).Succeeded);
    }

    [Fact]
    public async Task ValidateAsync_WhenTokenIsSignedWithAnUnknownKey_ReturnsUnauthenticated()
    {
        using var other = RSA.Create(2048);

        await AssertUnauthenticatedAsync(CreateToken(signingKey: new RsaSecurityKey(other) { KeyId = "other" }));
    }

    [Theory]
    [InlineData("wrong-audience", Issuer)]
    [InlineData(Audience, "https://evil.test")]
    public async Task ValidateAsync_WhenTokenIsForAnotherAudienceOrIssuer_ReturnsUnauthenticated(string audience, string issuer)
        => await AssertUnauthenticatedAsync(CreateToken(audience: audience, issuer: issuer));

    [Fact]
    public async Task ValidateAsync_WhenTokenIsExpired_ReturnsUnauthenticated()
        => await AssertUnauthenticatedAsync(CreateToken(expiresIn: TimeSpan.FromMinutes(-10)));

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("a.b.c")]
    public async Task ValidateAsync_WhenTokenIsMalformed_ReturnsUnauthenticated(string token)
        => await AssertUnauthenticatedAsync(token);

    [Fact]
    public async Task ValidateAsync_WhenIssuerIsConfigured_UsesItInsteadOfTheDiscoveredIssuer()
    {
        const string configured = "https://configured-issuer.test/";
        var handler = CreateHandler(issuer: configured);

        Assert.True((await handler.ValidateAsync(CreateToken(issuer: configured), [], CancellationToken.None)).Succeeded);
        Assert.False((await handler.ValidateAsync(CreateToken(issuer: Issuer), [], CancellationToken.None)).Succeeded);
    }

    [Fact]
    public async Task ValidateAsync_WhenSigningKeyWasRotated_ReloadsKeysAndSucceeds()
    {
        using var rotated = RSA.Create(2048);
        var newKey = new RsaSecurityKey(rotated) { KeyId = "key-2" };
        var manager = new RotatingConfigurationManager(ConfigurationWith(_key), ConfigurationWith(newKey));

        var result = await CreateHandler(manager).ValidateAsync(CreateToken(signingKey: newKey), [], CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(1, manager.Refreshes);
    }

    [Fact]
    public async Task ValidateAsync_WhenAuthorityIsUnreachable_ReturnsUnauthenticatedAndLogsError()
    {
        using var logs = new RecordingLoggerProvider();
        using var loggerFactory = logs.CreateFactory();
        var handler = CreateHandler(new UnreachableConfigurationManager(), logger: loggerFactory.CreateLogger<AuthorizationHandler>());

        var result = await handler.ValidateAsync(CreateToken(), [], CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthorizationFailure.Unauthenticated, result.Failure);
        Assert.Equal("The access token cannot be validated at the moment. Please try again later.", result.Message);

        var entry = Assert.Single(logs.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains(Issuer, entry.Message);
        Assert.IsType<InvalidOperationException>(entry.Exception);
    }

    private async Task AssertUnauthenticatedAsync(string token)
    {
        var result = await CreateHandler().ValidateAsync(token, [], CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthorizationFailure.Unauthenticated, result.Failure);
        // The reason must not leak to the caller.
        Assert.Equal("The access token is not valid.", result.Message);
    }

    // Serves the old keys until a refresh is requested, like an authority that has just rotated its signing keys.
    private sealed class RotatingConfigurationManager(OpenIdConnectConfiguration before, OpenIdConnectConfiguration after)
        : IConfigurationManager<OpenIdConnectConfiguration>
    {
        public int Refreshes { get; private set; }

        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel)
            => Task.FromResult(Refreshes == 0 ? before : after);

        public void RequestRefresh() => Refreshes++;
    }

    // Like ConfigurationManager when the discovery document cannot be fetched (IDX20803).
    private sealed class UnreachableConfigurationManager : IConfigurationManager<OpenIdConnectConfiguration>
    {
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel)
            => throw new InvalidOperationException("IDX20803: Unable to obtain configuration.");

        public void RequestRefresh()
        {
        }
    }
}
