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

    private SubgraphHarness(ServiceProvider services, IRequestExecutor executor, RecordingReceiptRepository repository, RecordingLoggerProvider logs)
    {
        _services = services;
        Executor = executor;
        Repository = repository;
        Logs = logs;
    }

    public IRequestExecutor Executor { get; }

    public RecordingReceiptRepository Repository { get; }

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
        var logs = new RecordingLoggerProvider();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build();

        var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(logs))
            .AddDigitalReceiptsSubgraph(configuration)
            // Registered after AddDigitalReceiptsSubgraph so it replaces the default repository.
            .AddSingleton<IReceiptRepository>(repository);

        configureSchema?.Invoke(services.AddGraphQLServer());

        var provider = services.BuildServiceProvider();
        var executor = await provider.GetRequestExecutorAsync(cancellationToken: CancellationToken.None);
        return new SubgraphHarness(provider, executor, repository, logs);
    }

    /// <summary>Executes an operation, optionally as a signed-in customer, and returns the JSON response.</summary>
    public Task<JsonDocument> ExecuteAsync(
        string query,
        Dictionary<string, object?>? variables = null,
        string? ccpId = TestReceipts.CcpId)
        => ExecuteAsAsync(
            query,
            ccpId is null ? null : AuthorizationResult.Success(new UserContext { CcpId = ccpId }),
            variables);

    /// <summary>Executes an operation with the given outcome of the token validation (null: no token was sent).</summary>
    public async Task<JsonDocument> ExecuteAsAsync(
        string query,
        AuthorizationResult? authorization,
        Dictionary<string, object?>? variables = null)
    {
        var request = OperationRequestBuilder.New().SetDocument(query);

        if (variables is not null)
        {
            request.SetVariableValues(variables);
        }

        if (authorization is not null)
        {
            request.SetGlobalState(AuthorizationResult.GlobalStateKey, authorization);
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
