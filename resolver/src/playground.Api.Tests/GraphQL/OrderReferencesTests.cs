namespace playground.Api.Tests.GraphQL;

public sealed class OrderReferencesTests
{
    [Theory]
    [InlineData("CO_CS", "COL")] // Coles Online is COL in the Order subgraph
    [InlineData("co_cs", "COL")] // stored codes match case-insensitively, like EnumDataValueConverter
    [InlineData("CS", "CS")] // brick and mortar has no Order subgraph equivalent: passed through
    [InlineData("EBAY", "EBAY")] // not a sales channel of this subgraph: passed through
    public void ToOrderSalesChannelCode_WhenGivenStoredCode_ReturnsOrderSubgraphCodeOrPassesItThrough(string stored, string expected)
        => Assert.Equal(expected, OrderReferences.ToOrderSalesChannelCode(stored));

    [Fact]
    public void Create_WhenGivenStoredCode_BuildsReferenceWithOrderSubgraphCode()
        => Assert.Equal(new Order("order-1", "COL"), OrderReferences.Create("order-1", "CO_CS"));

    [Fact]
    public void TryGetValue_WhenMemberDoesNotDeclareKey_ReturnsFalse()
    {
        Assert.True(EnumMetadata.TryGetValue(ReceiptTransactionSalesChannel.ColesOnline, MetadataKeys.RafeSalesChannelCode, out var code));
        Assert.Equal("COL", code);
        Assert.False(EnumMetadata.TryGetValue(ReceiptTransactionSalesChannel.BrickMortar, MetadataKeys.RafeSalesChannelCode, out _));
    }
}
