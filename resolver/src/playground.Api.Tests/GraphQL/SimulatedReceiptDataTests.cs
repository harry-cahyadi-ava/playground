namespace playground.Api.Tests.GraphQL;

public sealed class SimulatedReceiptDataTests
{
    [Fact]
    public void Receipts_WhenLoaded_MapsStoredCodesToEnumMembers()
    {
        var receipts = SimulatedReceiptData.Receipts;

        var inStore = receipts[0].Transaction;
        Assert.Equal(ReceiptTransactionSalesChannel.ColesSupermarket, inStore.SalesChannel);
        var apples = Assert.IsType<ReceiptTransactionItemProduct>(inStore.Items[1].Details);
        Assert.Equal(ReceiptTransactionItemQuantityType.Weighted, apples.QuantityType);
        Assert.Equal(ReceiptTransactionItemUom.Grams, apples.Uom);

        Assert.Equal(ReceiptTransactionSalesChannel.ColesOnline, receipts[1].Transaction.SalesChannel);
        Assert.Equal(ReceiptTransactionInvoiceType.Creation, receipts[1].Transaction.InvoiceType);
        Assert.Equal(ReceiptTransactionInvoiceType.Refund, receipts[2].Transaction.InvoiceType);
    }

    [Fact]
    public void Receipts_WhenLoaded_StoreEveryBrandAsAKnownCtxCode()
    {
        foreach (var receipt in SimulatedReceiptData.Receipts)
        {
            Assert.True(
                EnumDataValueConverter.TryFromDataValue<ReceiptTransactionStoreBrand>(receipt.StoreBrand, out _),
                $"'{receipt.StoreBrand}' on {receipt.Transaction.Id} is not a known store brand ctx code.");
        }
    }
}
