using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace playground.Api.Tests.GraphQL;

/// <summary>Tests the loyalty client as registered by <c>AddDigitalReceiptsSubgraph</c>, with the network stubbed out.</summary>
public sealed class LoyaltyServiceClientTests : IDisposable
{
    private static readonly Uri ValidationUrl = new("https://loyalty.test/api/validate");

    private readonly List<ServiceProvider> _providers = [];

    [Fact]
    public async Task IsValidAsync_WhenServiceConfirmsNumber_PostsCcpIdAndCodeAndReturnsTrue()
    {
        HttpRequestMessage? sent = null;
        string? body = null;
        var client = CreateClient(async request =>
        {
            sent = request;
            body = await request.Content!.ReadAsStringAsync();
            return Json("""{ "valid": true }""");
        });

        Assert.True(await client.IsValidAsync("ccp-1", "ABC123", CancellationToken.None));

        Assert.Equal(HttpMethod.Post, sent!.Method);
        Assert.Equal(ValidationUrl, sent.RequestUri);
        using var json = JsonDocument.Parse(body!);
        Assert.Equal("ccp-1", json.RootElement.GetProperty("ccpId").GetString());
        Assert.Equal("ABC123", json.RootElement.GetProperty("loyaltyAssociationCode").GetString());
    }

    public static TheoryData<string, Func<HttpRequestMessage, Task<HttpResponseMessage>>, LogLevel> NotValidCases => new()
    {
        { "not owned", _ => Task.FromResult(Json("""{ "valid": false }""")), LogLevel.Information },
        { "error status", _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)), LogLevel.Warning },
        { "unreadable body", _ => Task.FromResult(Json("not json")), LogLevel.Warning },
        { "unreachable", _ => throw new HttpRequestException("connection refused"), LogLevel.Warning },
        { "timed out", _ => throw new TaskCanceledException("timeout"), LogLevel.Warning },
    };

    [Theory]
    [MemberData(nameof(NotValidCases))]
    public async Task IsValidAsync_WhenNumberIsNotConfirmed_ReturnsFalseAndLogsWithoutTheNumber(
        string _,
        Func<HttpRequestMessage, Task<HttpResponseMessage>> respond,
        LogLevel expectedLevel)
    {
        var logs = new RecordingLoggerProvider();
        var client = CreateClient(respond, logs);

        Assert.False(await client.IsValidAsync("ccp-1", "ABC123", CancellationToken.None));

        var entry = Assert.Single(logs.Entries, e => e.Category == typeof(LoyaltyServiceClient).FullName);
        Assert.Equal(expectedLevel, entry.Level);
        Assert.DoesNotContain("ABC123", entry.Message);
    }

    [Theory]
    [InlineData("https://loyalty.test/api", "validate")]
    [InlineData("https://loyalty.test/api/", "validate")]
    [InlineData("https://loyalty.test/api/", "/validate")]
    [InlineData("https://loyalty.test/api", "/validate")]
    public async Task IsValidAsync_CombinesBaseUrlAndValidationUrlPathWhateverTheSlashes(string baseUrl, string path)
    {
        Uri? requested = null;
        var client = CreateClient(
            request =>
            {
                requested = request.RequestUri;
                return Task.FromResult(Json("""{ "valid": true }"""));
            },
            baseUrl: baseUrl,
            path: path);

        await client.IsValidAsync("ccp-1", "ABC123", CancellationToken.None);

        Assert.Equal(ValidationUrl, requested);
    }

    [Fact]
    public async Task IsValidAsync_WhenCallerCancels_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        var client = CreateClient(_ =>
        {
            cancellation.Cancel();
            throw new TaskCanceledException();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.IsValidAsync("ccp-1", "ABC123", cancellation.Token));
    }

    public void Dispose() => _providers.ForEach(provider => provider.Dispose());

    private ILoyaltyValidator CreateClient(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> respond,
        RecordingLoggerProvider? logs = null,
        string baseUrl = "https://loyalty.test/api/",
        string path = "validate")
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{AuthorizationOptions.SectionName}:Authority"] = "https://issuer.test",
                [$"{AuthorizationOptions.SectionName}:Audience"] = "receipts",
                [$"{LoyaltyOptions.SectionName}:BaseUrl"] = baseUrl,
                [$"{LoyaltyOptions.SectionName}:ValidationUrlPath"] = path,
            })
            .Build();

        var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(logs ?? new RecordingLoggerProvider()))
            .AddDigitalReceiptsSubgraph(configuration);
        services.AddHttpClient<ILoyaltyValidator, LoyaltyServiceClient>()
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(respond));

        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        return provider.GetRequiredService<ILoyaltyValidator>();
    }

    private static HttpResponseMessage Json(string content)
        => new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => respond(request);
    }
}
