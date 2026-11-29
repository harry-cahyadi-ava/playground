
namespace playground.Api.Tests.GraphQL;

public sealed class InMemoryReceiptRepositoryTests
{
    private static readonly ReceiptUserContext Customer = new(TestReceipts.CcpId);

    private static readonly PageRequest AllItems = new(First: 100);

    private static async Task<IEnumerable<string>> ListAsync(
        IEnumerable<StoredReceipt> receipts,
        ReceiptFilterInput? filter = null)
    {
        var page = await new InMemoryReceiptRepository(receipts).GetPageAsync(Customer, filter, AllItems, CancellationToken.None);
        return page.Items.Select(r => r.Id);
    }

    [Fact]
    public async Task GetPageAsync_WhenReceiptsExist_KeepsSourceOrderAndExcludesAnonymousReceipts()
    {
        var ids = await ListAsync(
        [
            TestReceipts.Create("b", TestReceipts.Day(1)),
            TestReceipts.Create("a", TestReceipts.Day(1)),
            TestReceipts.Create("c", TestReceipts.Day(3)),
            TestReceipts.Create("anonymous", TestReceipts.Day(9), ccpId: null),
        ]);

        Assert.Equal(["b", "a", "c"], ids);
    }

    [Fact]
    public async Task GetPageAsync_WhenFiltersAreCombined_ReturnsIntersectionWithInclusiveDateRange()
    {
        StoredReceipt[] receipts =
        [
            TestReceipts.Create("early", TestReceipts.Day(1), channel: ReceiptTransactionSalesChannel.ColesOnline),
            TestReceipts.Create("from", TestReceipts.Day(2), channel: ReceiptTransactionSalesChannel.ColesOnline),
            TestReceipts.Create("to", TestReceipts.Day(4), channel: ReceiptTransactionSalesChannel.ColesOnline),
            TestReceipts.Create("in-store", TestReceipts.Day(3)),
            TestReceipts.Create("late", TestReceipts.Day(5), channel: ReceiptTransactionSalesChannel.ColesOnline),
        ];

        var ids = await ListAsync(receipts, new ReceiptFilterInput
        {
            SalesChannel = ReceiptTransactionSalesChannel.ColesOnline,
            DateFrom = TestReceipts.Day(2),
            DateTo = TestReceipts.Day(4),
        });

        Assert.Equal(["from", "to"], ids);
    }

    [Fact]
    public async Task GetPageAsync_WhenFilteringByOrderStoreAndBrand_ReturnsOnlyExactMatches()
    {
        StoredReceipt[] receipts =
        [
            TestReceipts.Create("match", orderId: "o-1", storeId: "s-1", brand: ReceiptTransactionStoreBrand.Liquorland),
            TestReceipts.Create("other-order", orderId: "o-2", storeId: "s-1", brand: ReceiptTransactionStoreBrand.Liquorland),
            TestReceipts.Create("no-order", storeId: "s-1", brand: ReceiptTransactionStoreBrand.Liquorland),
            TestReceipts.Create("other-store", orderId: "o-1", storeId: "s-2", brand: ReceiptTransactionStoreBrand.Liquorland),
            TestReceipts.Create("other-brand", orderId: "o-1", storeId: "s-1"),
        ];

        var ids = await ListAsync(receipts, new ReceiptFilterInput
        {
            OrderIds = ["o-1", "o-3"],
            StoreId = "s-1",
            StoreBrand = ReceiptTransactionStoreBrand.Liquorland,
        });

        Assert.Equal(["match"], ids);
    }

    [Fact]
    public async Task GetPageAsync_WhenOrderIdListIsEmpty_ReturnsNoReceipts()
        => Assert.Empty(await ListAsync(TestReceipts.Sample(), new ReceiptFilterInput { OrderIds = [] }));

    [Fact]
    public async Task GetPageAsync_WhenPageIsSmallerThanResults_ReturnsRequestedPageWithTotalCount()
    {
        var page = await new InMemoryReceiptRepository(TestReceipts.Sample()).GetPageAsync(Customer, null, new PageRequest(First: 1), CancellationToken.None);

        Assert.Equal(["receipt-1"], page.Items.Select(r => r.Id));
        Assert.Equal(3, page.PageInfo.TotalCount);
        Assert.True(page.PageInfo.HasNextPage);
    }

    [Fact]
    public async Task GetByIdsAsync_WhenIdsAreMissingOrNotOwned_ReturnsOnlyOwnedReceipts()
    {
        var result = await new InMemoryReceiptRepository(TestReceipts.Sample()).GetByIdsAsync(
            Customer,
            ["receipt-1", "receipt-4", "missing"],
            CancellationToken.None);

        Assert.Equal(["receipt-1"], result.Keys);
    }
}
