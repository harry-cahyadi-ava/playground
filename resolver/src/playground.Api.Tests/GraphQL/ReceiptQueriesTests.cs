using System.Text.Json;

namespace playground.Api.Tests.GraphQL;

public sealed class ReceiptQueriesTests
{
    private static IEnumerable<string?> NodeIds(JsonElement connection)
        => connection.GetProperty("edges").EnumerateArray().Select(e => e.GetProperty("node").GetProperty("id").GetString());

    [Fact]
    public async Task GetReceiptAsync_WhenCustomerOwnsReceipt_ReturnsTransaction()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var data = await harness.QueryAsync(
            """{ receipt(input: { transactionId: "receipt-2" }) { __typename ... on ReceiptTransaction { id receiptId order { salesChannelOrderId salesChannelCode } fulfilmentStore { id } } } }""");

        var receipt = data.GetProperty("receipt");
        Assert.Equal("ReceiptTransaction", receipt.GetProperty("__typename").GetString());
        Assert.Equal("receipt-2", receipt.GetProperty("id").GetString());
        Assert.Equal("receipt-2-receipt", receipt.GetProperty("receiptId").GetString());
        Assert.Equal(TestReceipts.OrderId, receipt.GetProperty("order").GetProperty("salesChannelOrderId").GetString());
        Assert.Equal(TestReceipts.OrderSubgraphSalesChannelCode, receipt.GetProperty("order").GetProperty("salesChannelCode").GetString());
        Assert.Equal("store-100", receipt.GetProperty("fulfilmentStore").GetProperty("id").GetString());
    }

    [Theory]
    [InlineData("ccp-2", "receipt-1")] // belongs to another customer
    [InlineData(TestReceipts.CcpId, "missing")] // does not exist
    [InlineData(TestReceipts.CcpId, "receipt-4")] // anonymous in-store receipt: no customer owns it
    public async Task GetReceiptAsync_WhenReceiptIsMissingOrNotOwned_ReturnsNullWithoutErrors(string ccpId, string transactionId)
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        // QueryAsync fails the test if the response carries any errors.
        var data = await harness.QueryAsync(
            $$"""{ receipt(input: { transactionId: "{{transactionId}}" }) { id } }""",
            ccpId: ccpId);

        Assert.Equal(JsonValueKind.Null, data.GetProperty("receipt").ValueKind);
    }

    [Fact]
    public async Task GetReceiptAsync_WhenRequestedManyTimesInOneOperation_LoadsWithSingleRepositoryCall()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var data = await harness.QueryAsync(
            """
            {
              first: receipt(input: { transactionId: "receipt-1" }) { ... on ReceiptTransaction { id } }
              second: receipt(input: { transactionId: "receipt-2" }) { ... on ReceiptTransaction { id } }
              again: receipt(input: { transactionId: "receipt-1" }) { ... on ReceiptTransaction { id } }
            }
            """);

        Assert.Equal("receipt-1", data.GetProperty("first").GetProperty("id").GetString());
        Assert.Equal("receipt-2", data.GetProperty("second").GetProperty("id").GetString());
        Assert.Equal("receipt-1", data.GetProperty("again").GetProperty("id").GetString());

        // One batch, and the repeated id is only asked for once.
        var lookup = Assert.Single(harness.Repository.IdLookups);
        Assert.Equal(["receipt-1", "receipt-2"], lookup.TransactionIds.Order());
    }

    [Fact]
    public async Task GetReceiptsAsync_WhenNoInputIsGiven_ReturnsSourceOrderWithPageInfo()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var data = await harness.QueryAsync(
            """
            {
              receipts {
                ... on ReceiptTransactionConnection {
                  edges { cursor node { id } }
                  pageInfo { hasNextPage hasPreviousPage startCursor endCursor totalCount }
                }
              }
            }
            """);

        var connection = data.GetProperty("receipts");
        var edges = connection.GetProperty("edges");
        var pageInfo = connection.GetProperty("pageInfo");

        Assert.Equal(["receipt-1", "receipt-2", "receipt-3"], NodeIds(connection));
        Assert.False(pageInfo.GetProperty("hasNextPage").GetBoolean());
        Assert.False(pageInfo.GetProperty("hasPreviousPage").GetBoolean());
        Assert.Equal(3, pageInfo.GetProperty("totalCount").GetInt32());
        Assert.Equal(pageInfo.GetProperty("startCursor").GetString(), edges[0].GetProperty("cursor").GetString());
        Assert.Equal(pageInfo.GetProperty("endCursor").GetString(), edges[2].GetProperty("cursor").GetString());
    }

    [Fact]
    public async Task GetReceiptsAsync_WhenFilterAndPaginationAreGiven_ReturnsMatchingPage()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var data = await harness.QueryAsync(
            """
            {
              receipts(input: {
                filter: { salesChannel: COLES_ONLINE, dateFrom: "2025-11-01T00:00:00Z" }
                pagination: { first: 1 }
              }) { ... on ReceiptTransactionConnection { edges { node { id } } pageInfo { hasNextPage totalCount } } }
            }
            """);

        var connection = data.GetProperty("receipts");
        Assert.Equal(["receipt-2"], NodeIds(connection));
        Assert.True(connection.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean());
        Assert.Equal(2, connection.GetProperty("pageInfo").GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task GetReceiptsAsync_WhenFollowingEndCursor_ReturnsNextPage()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        const string query = """
            query($after: String) {
              receipts(input: { pagination: { first: 2, after: $after } }) {
                ... on ReceiptTransactionConnection { edges { node { id } } pageInfo { hasNextPage hasPreviousPage endCursor } }
              }
            }
            """;

        var first = (await harness.QueryAsync(query)).GetProperty("receipts");
        var after = first.GetProperty("pageInfo").GetProperty("endCursor").GetString();
        var second = (await harness.QueryAsync(query, new() { ["after"] = after })).GetProperty("receipts");

        Assert.Equal(["receipt-1", "receipt-2"], NodeIds(first));
        Assert.Equal(["receipt-3"], NodeIds(second));
        Assert.False(second.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean());
        Assert.True(second.GetProperty("pageInfo").GetProperty("hasPreviousPage").GetBoolean());
    }

    [Fact]
    public async Task GetReceiptsAsync_WhenFilterIsPassedAsVariables_CoercesIdsEnumsAndDates()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var variables = new Dictionary<string, object?>
        {
            ["input"] = new Dictionary<string, object?>
            {
                ["filter"] = new Dictionary<string, object?>
                {
                    ["orderIds"] = new[] { TestReceipts.OrderId },
                    ["storeBrand"] = "COLES_SUPERMARKET",
                    ["dateTo"] = "2025-11-06T00:00:00Z",
                },
            },
        };

        var data = await harness.QueryAsync(
            "query($input: ReceiptsInput) { receipts(input: $input) { ... on ReceiptTransactionConnection { edges { node { id } } } } }",
            variables);

        Assert.Equal(["receipt-2"], NodeIds(data.GetProperty("receipts")));
    }

    [Fact]
    public async Task GetReceiptsAsync_WhenAliasedWithDifferentArguments_ResolvesEachIndependently()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var data = await harness.QueryAsync(
            """
            {
              head: receipts(input: { pagination: { first: 1 } }) { ... on ReceiptTransactionConnection { edges { node { id } } } }
              tail: receipts(input: { pagination: { last: 1 } }) { ... on ReceiptTransactionConnection { edges { node { id } } } }
            }
            """);

        Assert.Equal(["receipt-1"], NodeIds(data.GetProperty("head")));
        Assert.Equal(["receipt-3"], NodeIds(data.GetProperty("tail")));
    }

    [Fact]
    public async Task GetReceiptsAsync_WhenCustomerHasNoReceipts_ReturnsEmptyConnection()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var data = await harness.QueryAsync(
            "{ receipts { ... on ReceiptTransactionConnection { edges { cursor } pageInfo { hasNextPage startCursor totalCount } } } }",
            ccpId: "nobody");

        var connection = data.GetProperty("receipts");
        Assert.Equal(0, connection.GetProperty("edges").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, connection.GetProperty("pageInfo").GetProperty("startCursor").ValueKind);
        Assert.Equal(0, connection.GetProperty("pageInfo").GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task ReceiptQueries_WhenLoyaltyAssociationCodeBelongsToCustomer_PassesTrimmedCodeAndSkipsBlankCodes()
    {
        await using var harness = await SubgraphHarness.CreateAsync();
        harness.Loyalty.Accept(TestReceipts.CcpId, "ABC123");

        await harness.QueryAsync(
            """
            {
              receipt(input: { transactionId: "receipt-1", loyaltyAssociationCode: "  ABC123  " }) { __typename }
              receipts(input: { loyaltyAssociationCode: "  " }) { __typename }
            }
            """);

        Assert.Equal(new ReceiptUserContext(TestReceipts.CcpId, "ABC123"), Assert.Single(harness.Repository.IdLookups).User);
        Assert.Equal(new ReceiptUserContext(TestReceipts.CcpId), Assert.Single(harness.Repository.PageLookups).User);
        // Only the non-blank code is sent for validation.
        Assert.Equal([(TestReceipts.CcpId, "ABC123")], harness.Loyalty.Calls);
    }

    [Fact]
    public async Task ReceiptQueries_WhenLoyaltyAssociationCodeDoesNotBelongToCustomer_DropsCodeAndStillReturnsReceipts()
    {
        await using var harness = await SubgraphHarness.CreateAsync();
        harness.Loyalty.Accept("ccp-2", "ABC123");

        var data = await harness.QueryAsync(
            """
            {
              receipt(input: { transactionId: "receipt-1", loyaltyAssociationCode: "ABC123" }) { ... on ReceiptTransaction { id } }
              receipts(input: { loyaltyAssociationCode: "ABC123" }) { __typename }
            }
            """);

        Assert.Equal("receipt-1", data.GetProperty("receipt").GetProperty("id").GetString());
        Assert.Equal(new ReceiptUserContext(TestReceipts.CcpId), Assert.Single(harness.Repository.IdLookups).User);
        Assert.Equal(new ReceiptUserContext(TestReceipts.CcpId), Assert.Single(harness.Repository.PageLookups).User);
    }

    [Fact]
    public async Task ReceiptQueries_WhenNoCustomerIsSignedIn_ReturnsAuthRequiredInRootErrorsWithoutCallingRepository()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        using var result = await harness.ExecuteAsync(
            """{ receipt(input: { transactionId: "receipt-1" }) { __typename } receipts { __typename } }""",
            ccpId: null);

        Assert.Equal(JsonValueKind.Null, result.RootElement.GetProperty("data").ValueKind);
        var errors = result.RootElement.GetProperty("errors").EnumerateArray().ToList();
        Assert.Equal(["receipt", "receipts"], errors.Select(e => e.GetProperty("path")[0].GetString()).Order());
        Assert.All(errors, error =>
        {
            Assert.Equal(ReceiptErrorCodes.AuthRequired, error.GetProperty("extensions").GetProperty("code").GetString());
            Assert.Equal(AuthErrorFilter.AuthRequiredMessage, error.GetProperty("message").GetString());
        });
        Assert.Empty(harness.Repository.IdLookups);
        Assert.Empty(harness.Repository.PageLookups);
    }

    [Fact]
    public async Task ReceiptQueries_WhenCallerHasNoCcpIdOrLacksARequiredRole_ReturnsNotAuthorizedWithoutCallingRepository()
    {
        await using var harness = await SubgraphHarness.CreateAsync(
            settings: new Dictionary<string, string?> { [$"{AuthorizationOptions.SectionName}:RequiredRoles:0"] = "receipts.read" });

        using var noCcpId = await harness.ExecuteAsAsync("{ receipts { __typename } }", TestUsers.Customer(ccpId: null, "receipts.read"));
        using var noRole = await harness.ExecuteAsAsync("{ receipts { __typename } }", TestUsers.Customer());

        foreach (var result in new[] { noCcpId, noRole })
        {
            var error = Assert.Single(result.RootElement.GetProperty("errors").EnumerateArray());
            Assert.Equal(ReceiptErrorCodes.NotAuthorized, error.GetProperty("extensions").GetProperty("code").GetString());
        }

        Assert.Empty(harness.Repository.PageLookups);
    }

    [Fact]
    public async Task ReceiptQueries_WhenCallerHoldsEveryRequiredRole_ReturnsTheirReceipts()
    {
        await using var harness = await SubgraphHarness.CreateAsync(
            settings: new Dictionary<string, string?> { [$"{AuthorizationOptions.SectionName}:RequiredRoles:0"] = "receipts.read" });

        using var result = await harness.ExecuteAsAsync(
            "{ receipts { pageInfo { totalCount } } }",
            TestUsers.Customer(TestReceipts.CcpId, "receipts.read", "other"));

        Assert.False(result.RootElement.TryGetProperty("errors", out var errors), errors.ToString());
        Assert.Equal(3, result.RootElement.GetProperty("data").GetProperty("receipts").GetProperty("pageInfo").GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task ReceiptQueries_WhenRepositoryFails_ReturnsUpstreamErrorInRootErrorsWithoutDetails()
    {
        await using var harness = await SubgraphHarness.CreateAsync();
        harness.Repository.FailWith(new InvalidOperationException("database is down"));
        using var activity = new System.Diagnostics.Activity("request").Start();

        using var result = await harness.ExecuteAsync(
            """{ receipt(input: { transactionId: "receipt-1" }) { __typename } receipts { __typename } }""");

        var errors = result.RootElement.GetProperty("errors").EnumerateArray().ToList();
        Assert.Equal(["receipt", "receipts"], errors.Select(e => e.GetProperty("path")[0].GetString()).Order());
        Assert.All(errors, error =>
        {
            Assert.Equal(ReceiptErrorCodes.UpstreamError, error.GetProperty("extensions").GetProperty("code").GetString());
            Assert.Equal(activity.TraceId.ToString(), error.GetProperty("extensions").GetProperty("traceId").GetString());
        });
        Assert.DoesNotContain("database is down", result.RootElement.GetRawText());
    }

    [Fact]
    public async Task GetReceiptsAsync_WhenRequestTimesOut_LogsWarning()
    {
        await using var harness = await SubgraphHarness.CreateAsync(
            settings: new Dictionary<string, string?> { [$"{GraphQLExecutionOptions.SectionName}:ExecutionTimeout"] = "00:00:00.200" });
        harness.Repository.DelayBy(TimeSpan.FromSeconds(10));

        using var result = await harness.ExecuteAsync("{ receipts { __typename } }");

        var entry = Assert.Single(harness.Logs.Entries, e => e.Message.Contains("was cancelled"));
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Warning, entry.Level);
        Assert.Contains(TestReceipts.CcpId, entry.Message);
    }

    [Theory]
    [InlineData("first: 101", "between 0 and 100")]
    [InlineData("last: -1", "between 0 and 100")]
    [InlineData("after: \"nope\"", "'after' is not valid")]
    public async Task GetReceiptsAsync_WhenPaginationIsInvalid_ReturnsCodedErrorWithoutCallingRepository(string pagination, string message)
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        using var result = await harness.ExecuteAsync(
            $$"""{ receipts(input: { pagination: { {{pagination}} } }) { __typename } }""");

        var error = result.RootElement.GetProperty("errors")[0];
        Assert.Equal(PaginationErrorFilter.ErrorCode, error.GetProperty("extensions").GetProperty("code").GetString());
        Assert.Contains(message, error.GetProperty("message").GetString());
        Assert.DoesNotContain(nameof(InvalidPaginationException), result.RootElement.GetRawText());
        Assert.Empty(harness.Repository.PageLookups);
    }
}
