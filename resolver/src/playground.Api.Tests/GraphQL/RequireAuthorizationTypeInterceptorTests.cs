using HotChocolate.Types;
using Microsoft.Extensions.DependencyInjection;

namespace playground.Api.Tests.GraphQL;

/// <summary>
/// Verifies that root fields require authorisation by default, using a test-only root field that, unlike the receipt
/// queries, has no <see cref="UnauthorizedError"/> in its result.
/// </summary>
public sealed class RequireAuthorizationTypeInterceptorTests
{
    private const string SecretQuery = "{ secret }";

    private static Task<SubgraphHarness> CreateHarnessAsync()
        => SubgraphHarness.CreateAsync(configureSchema: schema => schema.AddTypeExtension<TestOnlyQueries>());

    [Fact]
    public async Task OnAfterResolveRootType_WhenCallerIsAuthorized_ResolvesOtherRootFields()
    {
        await using var harness = await CreateHarnessAsync();

        var data = await harness.QueryAsync(SecretQuery, ccpId: TestReceipts.CcpId);

        Assert.Equal("secret", data.GetProperty("secret").GetString());
    }

    [Fact]
    public async Task OnAfterResolveRootType_WhenNoTokenIsSent_ReturnsUnauthenticatedErrorForOtherRootFields()
    {
        await using var harness = await CreateHarnessAsync();

        using var result = await harness.ExecuteAsAsync(SecretQuery, authorization: null);

        AssertRejected(result, RequireAuthorizationTypeInterceptor.UnauthenticatedCode, "A signed-in caller is required for this field.");
    }

    [Theory]
    [InlineData(AuthorizationFailure.Unauthenticated, RequireAuthorizationTypeInterceptor.UnauthenticatedCode)]
    [InlineData(AuthorizationFailure.Forbidden, RequireAuthorizationTypeInterceptor.ForbiddenCode)]
    public async Task OnAfterResolveRootType_WhenTokenIsRejected_ReturnsMatchingErrorForOtherRootFields(AuthorizationFailure failure, string code)
    {
        await using var harness = await CreateHarnessAsync();

        using var result = await harness.ExecuteAsAsync(SecretQuery, AuthorizationResult.Fail(failure, "Rejected."));

        AssertRejected(result, code, "Rejected.");
    }

    [Fact]
    public async Task OnAfterResolveRootType_WhenNoTokenIsSent_LeavesReceiptQueriesToReturnUnauthorizedError()
    {
        await using var harness = await CreateHarnessAsync();

        using var result = await harness.ExecuteAsAsync(
            """{ receipt(input: { transactionId: "receipt-1" }) { __typename } receipts { __typename } }""",
            authorization: null);

        Assert.False(result.RootElement.TryGetProperty("errors", out _));
        var data = result.RootElement.GetProperty("data");
        Assert.Equal("UnauthorizedError", data.GetProperty("receipt").GetProperty("__typename").GetString());
        Assert.Equal("UnauthorizedError", data.GetProperty("receipts").GetProperty("__typename").GetString());
    }

    [Theory]
    [InlineData("{ __typename }")]
    [InlineData("{ _service { sdl } }")]
    public async Task OnAfterResolveRootType_WhenNoTokenIsSent_LeavesBuiltInFieldsOpen(string query)
    {
        await using var harness = await CreateHarnessAsync();

        using var result = await harness.ExecuteAsAsync(query, authorization: null);

        Assert.False(result.RootElement.TryGetProperty("errors", out var errors), errors.ToString());
    }

    [Theory]
    [InlineData(typeof(Task<IReceiptResponse>), true)]
    [InlineData(typeof(ValueTask<IReceiptsResponse>), true)]
    [InlineData(typeof(UnauthorizedError), true)]
    [InlineData(typeof(Task<ReceiptTransaction>), false)]
    [InlineData(typeof(string), false)]
    [InlineData(typeof(object), false)] // an untyped result must not opt out of authorisation
    [InlineData(null, false)]
    public void ReportsUnauthorizedInResult_WhenGivenAResultType_DetectsWhetherItCanBeAnUnauthorizedError(Type? resultType, bool expected)
        => Assert.Equal(expected, RequireAuthorizationTypeInterceptor.ReportsUnauthorizedInResult(resultType));

    private static void AssertRejected(System.Text.Json.JsonDocument result, string code, string message)
    {
        var root = result.RootElement;
        Assert.True(root.TryGetProperty("errors", out var errors), root.GetRawText());

        var error = Assert.Single(errors.EnumerateArray());
        Assert.Equal(code, error.GetProperty("extensions").GetProperty("code").GetString());
        Assert.Equal(message, error.GetProperty("message").GetString());
        Assert.Equal(["secret"], error.GetProperty("path").EnumerateArray().Select(p => p.GetString()));

        // The field resolves to null (and, being non-null, nulls its parent): the resolver never runs.
        Assert.DoesNotContain("\"secret\"", root.GetProperty("data").GetRawText().Replace("\"secret\":null", string.Empty));
    }

    [ExtendObjectType(OperationTypeNames.Query)]
    public sealed class TestOnlyQueries
    {
        public string GetSecret() => "secret";
    }
}
