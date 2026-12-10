using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace playground.Api.Tests.GraphQL;

public sealed class GraphQLExecutionOptionsTests
{
    private const string DepthKey = $"{GraphQLExecutionOptions.SectionName}:MaxExecutionDepth";
    private const string TimeoutKey = $"{GraphQLExecutionOptions.SectionName}:ExecutionTimeout";

    // Depth 4: receipts > edges > node > id (inline fragments do not count).
    private const string DepthFourQuery = "{ receipts { ... on ReceiptTransactionConnection { edges { node { id } } } } }";

    // Depth 3: receipts > edges > cursor.
    private const string DepthThreeQuery = "{ receipts { ... on ReceiptTransactionConnection { edges { cursor } } } }";

    [Fact]
    public async Task AddDigitalReceiptsSubgraph_WhenOperationIsDeeperThanMaxExecutionDepth_RejectsItBeforeExecution()
    {
        await using var harness = await SubgraphHarness.CreateAsync(settings: new Dictionary<string, string?> { [DepthKey] = "3" });

        using var result = await harness.ExecuteAsync(DepthFourQuery);

        Assert.False(result.RootElement.TryGetProperty("data", out _));
        Assert.NotEmpty(result.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Empty(harness.Repository.PageLookups);
    }

    [Fact]
    public async Task AddDigitalReceiptsSubgraph_WhenOperationIsWithinMaxExecutionDepth_ExecutesIt()
    {
        await using var harness = await SubgraphHarness.CreateAsync(settings: new Dictionary<string, string?> { [DepthKey] = "3" });

        var data = await harness.QueryAsync(DepthThreeQuery);

        Assert.Equal(3, data.GetProperty("receipts").GetProperty("edges").GetArrayLength());
    }

    [Fact]
    public async Task AddDigitalReceiptsSubgraph_WhenOperationExceedsExecutionTimeout_CancelsIt()
    {
        await using var harness = await SubgraphHarness.CreateAsync(settings: new Dictionary<string, string?> { [TimeoutKey] = "00:00:00.200" });
        harness.Repository.DelayBy(TimeSpan.FromSeconds(10));

        var started = DateTime.UtcNow;
        using var result = await harness.ExecuteAsync(DepthThreeQuery);

        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(5), "The operation was not cancelled by the configured timeout.");
        Assert.NotEmpty(result.RootElement.GetProperty("errors").EnumerateArray());
    }

    [Fact]
    public void AddDigitalReceiptsSubgraph_WhenNotConfigured_UsesDefaultLimits()
    {
        var options = BuildServices([]).GetRequiredService<IOptions<GraphQLExecutionOptions>>().Value;

        Assert.Equal(15, options.MaxExecutionDepth);
        Assert.Equal(TimeSpan.FromSeconds(30), options.ExecutionTimeout);
    }

    [Theory]
    [InlineData(DepthKey, "0", "MaxExecutionDepth must be greater than zero")]
    [InlineData(DepthKey, "-1", "MaxExecutionDepth must be greater than zero")]
    [InlineData(TimeoutKey, "00:00:00", "ExecutionTimeout must be greater than zero")]
    [InlineData(TimeoutKey, "-00:00:01", "ExecutionTimeout must be greater than zero")]
    public void AddDigitalReceiptsSubgraph_WhenLimitIsNotPositive_FailsStartupValidation(string key, string value, string message)
    {
        var services = BuildServices(new Dictionary<string, string?> { [key] = value });

        // The validator ValidateOnStart registers; the host runs it on startup, before serving any request.
        var exception = Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains(message, exception.Message);
    }

    private static ServiceProvider BuildServices(Dictionary<string, string?> settings)
    {
        // Valid authorisation and loyalty settings, so only the execution options can fail startup validation.
        settings["GraphQL:Authorization:Authority"] = "https://issuer.test";
        settings["GraphQL:Authorization:Audience"] = "receipts";
        settings[$"{LoyaltyOptions.SectionName}:BaseUrl"] = "https://loyalty.test/";
        settings[$"{LoyaltyOptions.SectionName}:ValidationUrlPath"] = "validate";

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return new ServiceCollection()
            .AddLogging()
            .AddDigitalReceiptsSubgraph(configuration)
            .BuildServiceProvider();
    }
}
