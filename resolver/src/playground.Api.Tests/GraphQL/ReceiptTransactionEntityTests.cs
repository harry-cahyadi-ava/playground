using System.Text.Json;

namespace playground.Api.Tests.GraphQL;

/// <summary>Verifies how other subgraphs resolve <see cref="ReceiptTransaction"/> entities through <c>_entities</c>.</summary>
public sealed class ReceiptTransactionEntityTests
{
    private const string EntitiesQuery = """
        query($representations: [_Any!]!) {
          _entities(representations: $representations) { ... on ReceiptTransaction { id receiptId fulfilmentStore { id } } }
        }
        """;

    private static Dictionary<string, object?> Representations(params string[] ids)
        => new()
        {
            ["representations"] = ids
                .Select(id => new Dictionary<string, object?> { ["__typename"] = "ReceiptTransaction", ["id"] = id })
                .ToList(),
        };

    [Fact]
    public async Task ResolveReferenceAsync_WhenCustomerOwnsReceipt_ReturnsTransaction()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var data = await harness.QueryAsync(EntitiesQuery, Representations("receipt-2"));

        var receipt = data.GetProperty("_entities")[0];
        Assert.Equal("receipt-2", receipt.GetProperty("id").GetString());
        Assert.Equal("receipt-2-receipt", receipt.GetProperty("receiptId").GetString());
        Assert.Equal("store-100", receipt.GetProperty("fulfilmentStore").GetProperty("id").GetString());
    }

    [Fact]
    public async Task ResolveReferenceAsync_WhenReceiptIsMissingOrNotOwned_ReturnsNullWithoutErrors()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        // receipt-4 is anonymous, so no customer owns it. QueryAsync fails the test if there are any errors.
        var entities = (await harness.QueryAsync(EntitiesQuery, Representations("receipt-1", "missing", "receipt-4")))
            .GetProperty("_entities");

        Assert.Equal("receipt-1", entities[0].GetProperty("id").GetString());
        Assert.Equal(JsonValueKind.Null, entities[1].ValueKind);
        Assert.Equal(JsonValueKind.Null, entities[2].ValueKind);
    }

    [Fact]
    public async Task ResolveReferenceAsync_WhenReceiptBelongsToAnotherCustomer_ReportsItLikeAMissingOne()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var data = await harness.QueryAsync(EntitiesQuery, Representations("receipt-1"), ccpId: "ccp-2");

        Assert.Equal(JsonValueKind.Null, data.GetProperty("_entities")[0].ValueKind);
    }

    [Fact]
    public async Task ResolveReferenceAsync_WhenNoCustomerIsSignedIn_ReturnsAuthRequiredWithoutCallingRepository()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        using var result = await harness.ExecuteAsync(EntitiesQuery, Representations("receipt-1"), ccpId: null);

        var error = Assert.Single(result.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal(ReceiptErrorCodes.AuthRequired, error.GetProperty("extensions").GetProperty("code").GetString());
        Assert.Equal(AuthErrorFilter.AuthRequiredMessage, error.GetProperty("message").GetString());
        Assert.Empty(harness.Repository.IdLookups);
    }

    [Fact]
    public async Task ResolveReferenceAsync_WhenCallerLacksARequiredRole_ReturnsNotAuthorizedWithoutCallingRepository()
    {
        await using var harness = await SubgraphHarness.CreateAsync(
            settings: new Dictionary<string, string?> { [$"{AuthorizationOptions.SectionName}:RequiredRoles:0"] = "receipts.read" });

        using var result = await harness.ExecuteAsAsync(EntitiesQuery, TestUsers.Customer(), Representations("receipt-1"));

        var error = Assert.Single(result.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal(ReceiptErrorCodes.NotAuthorized, error.GetProperty("extensions").GetProperty("code").GetString());
        Assert.Empty(harness.Repository.IdLookups);
    }

    [Fact]
    public async Task ResolveReferenceAsync_WhenManyReceiptsAreReferenced_LoadsThemWithSingleRepositoryCall()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        await harness.ExecuteAsync(EntitiesQuery, Representations("receipt-1", "receipt-2", "receipt-3", "missing"));

        var lookup = Assert.Single(harness.Repository.IdLookups);
        Assert.Equal(TestReceipts.CcpId, lookup.User.CcpId);
        Assert.Equal(["missing", "receipt-1", "receipt-2", "receipt-3"], lookup.TransactionIds.Order());
    }
}
