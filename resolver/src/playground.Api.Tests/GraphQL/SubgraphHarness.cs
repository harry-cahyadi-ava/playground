using System.Security.Claims;
using System.Text.Json;
using HotChocolate;
using HotChocolate.Execution;
using HotChocolate.Execution.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace playground.Api.Tests.GraphQL;

/// <summary>Builds the real subgraph (every registration from <c>AddDigitalReceiptsSubgraph</c>) around a chosen set of receipts.</summary>
internal sealed class SubgraphHarness : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    private SubgraphHarness(ServiceProvider services, IRequestExecutor executor, RecordingReceiptRepository repository, FakeLoyaltyValidator loyalty, RecordingLoggerProvider logs)
    {
        _services = services;
        Executor = executor;
        Repository = repository;
        Loyalty = loyalty;
        Logs = logs;
    }

    public IRequestExecutor Executor { get; }

    public RecordingReceiptRepository Repository { get; }

    /// <summary>The loyalty validator the resolvers use; it rejects every number until one is accepted.</summary>
    public FakeLoyaltyValidator Loyalty { get; }

    /// <summary>Everything the subgraph logged.</summary>
    public RecordingLoggerProvider Logs { get; }

    /// <param name="receipts">The receipts the repository serves; <see cref="TestReceipts.Sample"/> by default.</param>
    /// <param name="settings">Configuration values, e.g. <see cref="ServiceCollectionExtensions.AllowIntrospectionKey"/>.</param>
    /// <param name="configureSchema">Extra schema configuration, e.g. test-only root fields.</param>
    public static async Task<SubgraphHarness> CreateAsync(
        IEnumerable<StoredReceipt>? receipts = null,
        IDictionary<string, string?>? settings = null,
        Action<IRequestExecutorBuilder>? configureSchema = null)
    {
        var repository = new RecordingReceiptRepository(new InMemoryReceiptRepository(receipts ?? TestReceipts.Sample()));
        var loyalty = new FakeLoyaltyValidator();
        var logs = new RecordingLoggerProvider();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{AuthorizationOptions.SectionName}:Authority"] = "https://issuer.test",
                [$"{AuthorizationOptions.SectionName}:Audience"] = "receipts",
                [$"{LoyaltyOptions.SectionName}:BaseUrl"] = "https://loyalty.test/",
                [$"{LoyaltyOptions.SectionName}:ValidationUrlPath"] = "validate",
            })
            .AddInMemoryCollection(settings ?? new Dictionary<string, string?>())
            .Build();

        var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(logs))
            .AddDigitalReceiptsSubgraph(configuration)
            // Registered after AddDigitalReceiptsSubgraph so they replace the default repository and loyalty client.
            .AddSingleton<IReceiptRepository>(repository)
            .AddSingleton<ILoyaltyValidator>(loyalty);

        configureSchema?.Invoke(services.AddGraphQLServer());

        var provider = services.BuildServiceProvider();
        var executor = await provider.GetRequestExecutorAsync(cancellationToken: CancellationToken.None);
        return new SubgraphHarness(provider, executor, repository, loyalty, logs);
    }

    /// <summary>Executes an operation, optionally as a signed-in customer, and returns the JSON response.</summary>
    /// <param name="ccpId">The signed-in customer's CCP id; null for an anonymous caller.</param>
    public Task<JsonDocument> ExecuteAsync(
        string query,
        Dictionary<string, object?>? variables = null,
        string? ccpId = TestReceipts.CcpId)
        => ExecuteAsAsync(query, ccpId is null ? TestUsers.Anonymous : TestUsers.Customer(ccpId), variables);

    /// <summary>Executes an operation as the given caller, as authenticated by JwtBearer.</summary>
    public async Task<JsonDocument> ExecuteAsAsync(
        string query,
        ClaimsPrincipal user,
        Dictionary<string, object?>? variables = null)
    {
        var request = OperationRequestBuilder.New().SetDocument(query).SetUser(user);

        if (variables is not null)
        {
            request.SetVariableValues(variables);
        }

        var result = await Executor.ExecuteAsync(request.Build(), CancellationToken.None);
        return JsonDocument.Parse(result.ToJson());
    }

    /// <summary>Executes an operation that must succeed and returns its <c>data</c>.</summary>
    public async Task<JsonElement> QueryAsync(
        string query,
        Dictionary<string, object?>? variables = null,
        string? ccpId = TestReceipts.CcpId)
    {
        var result = await ExecuteAsync(query, variables, ccpId);
        Assert.False(result.RootElement.TryGetProperty("errors", out var errors), errors.ToString());
        return result.RootElement.GetProperty("data");
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
