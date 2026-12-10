using System.Diagnostics;
using System.Text.Json;
using HotChocolate.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace playground.Api.Tests.GraphQL;

/// <summary>
/// Verifies that unexpected execution errors are logged and carry the request's trace id, using a test-only root
/// field whose resolver throws.
/// </summary>
public sealed class ExecutionErrorLoggerTests
{
    private const string BrokenQuery = "{ broken }";

    private static Task<SubgraphHarness> CreateHarnessAsync()
        => SubgraphHarness.CreateAsync(configureSchema: schema => schema.AddTypeExtension<TestOnlyQueries>());

    [Fact]
    public async Task ResolverError_WhenResolverThrowsUnexpectedly_LogsErrorWithFieldPathAndException()
    {
        await using var harness = await CreateHarnessAsync();

        using var result = await harness.ExecuteAsync(BrokenQuery);

        Assert.True(result.RootElement.TryGetProperty("errors", out _));
        var entry = Assert.Single(harness.Logs.Entries, e => e.Category == typeof(ExecutionErrorLogger).FullName);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("Unexpected error while resolving broken.", entry.Message);
        Assert.Equal(TestOnlyQueries.FailureMessage, Assert.IsType<InvalidOperationException>(entry.Exception).Message);
    }

    [Fact]
    public async Task ResolverError_WhenErrorIsExpected_DoesNotLog()
    {
        await using var harness = await CreateHarnessAsync();

        // A coded pagination error and an authorisation rejection are the client's concern, not an incident.
        using var pagination = await harness.ExecuteAsync("{ receipts(input: { pagination: { first: 1000 } }) { __typename } }");
        using var unauthorised = await harness.ExecuteAsAsync(BrokenQuery, TestUsers.Anonymous);

        Assert.True(pagination.RootElement.TryGetProperty("errors", out _));
        Assert.True(unauthorised.RootElement.TryGetProperty("errors", out _));
        Assert.DoesNotContain(harness.Logs.Entries, e => e.Category == typeof(ExecutionErrorLogger).FullName);
    }

    [Fact]
    public async Task OnError_WhenResolverThrowsUnexpectedly_ReturnsUpstreamErrorWithoutDetails()
    {
        await using var harness = await CreateHarnessAsync();

        using var result = await harness.ExecuteAsync(BrokenQuery);

        var error = Assert.Single(result.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal(ReceiptErrorCodes.UpstreamError, error.GetProperty("extensions").GetProperty("code").GetString());
        Assert.DoesNotContain(TestOnlyQueries.FailureMessage, result.RootElement.GetRawText());
    }

    [Fact]
    public async Task OnError_WhenRequestIsTraced_AddsTraceIdToUnexpectedErrors()
    {
        await using var harness = await CreateHarnessAsync();
        using var activity = new Activity("request").Start();

        using var result = await harness.ExecuteAsync(BrokenQuery);

        var error = Assert.Single(result.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal(activity.TraceId.ToString(), error.GetProperty("extensions").GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task OnError_WhenErrorIsExpected_DoesNotAddTraceId()
    {
        await using var harness = await CreateHarnessAsync();
        using var activity = new Activity("request").Start();

        using var result = await harness.ExecuteAsync("{ receipts(input: { pagination: { first: 1000 } }) { __typename } }");

        var error = Assert.Single(result.RootElement.GetProperty("errors").EnumerateArray());
        Assert.False(error.GetProperty("extensions").TryGetProperty("traceId", out _));
    }

    [ExtendObjectType(OperationTypeNames.Query)]
    public sealed class TestOnlyQueries
    {
        public const string FailureMessage = "Something broke.";

        [HotChocolate.Authorization.Authorize]
        public string GetBroken() => throw new InvalidOperationException(FailureMessage);
    }
}
