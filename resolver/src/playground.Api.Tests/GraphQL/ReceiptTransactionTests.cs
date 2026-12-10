using System.Text.Json;

namespace playground.Api.Tests.GraphQL;

public sealed class ReceiptTransactionTests
{
    private async Task<JsonElement> ReceiptAsync(string transactionId, string selection)
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var data = await harness.QueryAsync(
            $$"""{ receipt(input: { transactionId: "{{transactionId}}" }) { ... on ReceiptTransaction { {{selection}} } } }""");

        return data.GetProperty("receipt");
    }

    [Fact]
    public async Task GetReceiptAsync_WhenScalarFieldsAreSelected_ResolvesThemAndAmount()
    {
        var receipt = await ReceiptAsync(
            "receipt-2",
            "processedAt salesChannel invoiceType isTaxInvoiceAvailable isReturn amount { total gst savings shippingCharge financialServicesDiscount loyaltyDiscount teamMemberDiscount }");

        Assert.Equal("2025-11-05T12:00:00Z", receipt.GetProperty("processedAt").GetString());
        Assert.Equal("COLES_ONLINE", receipt.GetProperty("salesChannel").GetString());
        Assert.Equal("CREATION", receipt.GetProperty("invoiceType").GetString());
        Assert.True(receipt.GetProperty("isTaxInvoiceAvailable").GetBoolean());
        Assert.False(receipt.GetProperty("isReturn").GetBoolean());
        Assert.Equal(10m, receipt.GetProperty("amount").GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task GetReceiptAsync_WhenAmountIsSelected_KeepsDecimalPrecision()
    {
        var amount = (await ReceiptAsync("receipt-1", "amount { total }")).GetProperty("amount");

        // The raw text keeps the trailing zero, proving the value was never converted to a binary double.
        Assert.Equal("14.80", amount.GetProperty("total").GetRawText());
    }

    [Fact]
    public async Task GetReceiptAsync_WhenReceiptIsInStore_ReturnsNullOrder()
    {
        var receipt = await ReceiptAsync("receipt-1", "order { salesChannelOrderId } fulfilmentStore { id }");

        Assert.Equal(JsonValueKind.Null, receipt.GetProperty("order").ValueKind);
        Assert.Equal("store-42", receipt.GetProperty("fulfilmentStore").GetProperty("id").GetString());
    }

    [Fact]
    public async Task GetReceiptAsync_WhenReceiptHasCustomerDetails_ResolvesThemWithCustomerReference()
    {
        var customer = (await ReceiptAsync("receipt-2", "customer { customer { id } name abn email poNumber }")).GetProperty("customer");

        Assert.Equal(TestReceipts.CcpId, customer.GetProperty("customer").GetProperty("id").GetString());
        Assert.Equal("Sam Sample", customer.GetProperty("name").GetString());
        Assert.Equal("51 824 753 556", customer.GetProperty("abn").GetString());
        Assert.Equal("PO-7781", customer.GetProperty("poNumber").GetString());
        Assert.Equal(JsonValueKind.Null, customer.GetProperty("email").ValueKind);
    }

    [Fact]
    public async Task GetReceiptAsync_WhenReceiptHasNoCustomerDetails_ReturnsNullCustomer()
    {
        var receipt = await ReceiptAsync("receipt-1", "customer { name }");

        Assert.Equal(JsonValueKind.Null, receipt.GetProperty("customer").ValueKind);
    }

    [Fact]
    public async Task GetReceiptAsync_WhenItemDetailsAreSelected_ResolvesMatchingUnionMember()
    {
        var receipt = await ReceiptAsync(
            "receipt-1",
            """
            items {
              edges { node { details {
                __typename
                ... on ReceiptTransactionItemProduct { name quantity quantityType uom unitPrice product { id } }
                ... on ReceiptTransactionItemBag { quantity totalPrice product { id } }
              } } }
            }
            """);

        var details = receipt.GetProperty("items").GetProperty("edges").EnumerateArray()
            .Select(e => e.GetProperty("node").GetProperty("details"))
            .ToList();

        Assert.Equal(
            ["ReceiptTransactionItemProduct", "ReceiptTransactionItemProduct", "ReceiptTransactionItemBag"],
            details.Select(d => d.GetProperty("__typename").GetString()));
        Assert.Equal("Full Cream Milk 2L", details[0].GetProperty("name").GetString());
        Assert.Equal("COUNT", details[0].GetProperty("quantityType").GetString());
        Assert.Equal("EACH", details[0].GetProperty("uom").GetString());
        Assert.Equal("product-milk", details[0].GetProperty("product").GetProperty("id").GetString());
        Assert.Equal(0.8, details[1].GetProperty("quantity").GetDouble());
        Assert.Equal(0.15m, details[2].GetProperty("totalPrice").GetDecimal());
        Assert.Equal("product-bag", details[2].GetProperty("product").GetProperty("id").GetString());
    }

    [Fact]
    public async Task GetItems_WhenPaginationIsGiven_PagesWithCursorsAndResumesAfterAnyEdge()
    {
        var first = (await ReceiptAsync(
            "receipt-1",
            "items(pagination: { first: 2 }) { edges { cursor } pageInfo { hasNextPage startCursor endCursor totalCount } }"))
            .GetProperty("items");

        var firstEdges = first.GetProperty("edges");
        var firstPageInfo = first.GetProperty("pageInfo");
        Assert.Equal(2, firstEdges.GetArrayLength());
        Assert.True(firstPageInfo.GetProperty("hasNextPage").GetBoolean());
        Assert.Equal(3, firstPageInfo.GetProperty("totalCount").GetInt32());
        Assert.Equal(firstPageInfo.GetProperty("startCursor").GetString(), firstEdges[0].GetProperty("cursor").GetString());
        Assert.Equal(firstPageInfo.GetProperty("endCursor").GetString(), firstEdges[1].GetProperty("cursor").GetString());

        // Resuming from an individual edge cursor (not only the end cursor) continues right after that item.
        var cursor = firstEdges[0].GetProperty("cursor").GetString();
        var second = (await ReceiptAsync(
            "receipt-1",
            $$"""items(pagination: { first: 2, after: "{{cursor}}" }) { edges { node { details { __typename } } } pageInfo { hasNextPage hasPreviousPage } }"""))
            .GetProperty("items");

        Assert.Equal(
            ["ReceiptTransactionItemProduct", "ReceiptTransactionItemBag"],
            second.GetProperty("edges").EnumerateArray().Select(e => e.GetProperty("node").GetProperty("details").GetProperty("__typename").GetString()));
        Assert.False(second.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean());
        Assert.True(second.GetProperty("pageInfo").GetProperty("hasPreviousPage").GetBoolean());
    }

    [Fact]
    public async Task GetItems_WhenCursorIsInvalid_ReturnsCodedError()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        using var result = await harness.ExecuteAsync(
            """{ receipt(input: { transactionId: "receipt-1" }) { ... on ReceiptTransaction { items(pagination: { before: "nope" }) { edges { cursor } } } } }""");

        var error = result.RootElement.GetProperty("errors")[0];
        Assert.Equal(PaginationErrorFilter.ErrorCode, error.GetProperty("extensions").GetProperty("code").GetString());
        Assert.Contains("'before'", error.GetProperty("message").GetString());
    }

    [Fact]
    public async Task GetReceiptAsync_WhenItemHasPromotionAndSubstitutions_ResolvesThem()
    {
        var node = (await ReceiptAsync(
            "receipt-2",
            "items { edges { node { promotion { type originalUnitPrice } substitutions { name unitPrice product { id } } } } }"))
            .GetProperty("items").GetProperty("edges")[0].GetProperty("node");

        Assert.Equal("COLES_PLUS_SAVER_DISCOUNT", node.GetProperty("promotion").GetProperty("type").GetString());
        Assert.Equal(5.00m, node.GetProperty("promotion").GetProperty("originalUnitPrice").GetDecimal());

        var substitution = Assert.Single(node.GetProperty("substitutions").EnumerateArray());
        Assert.Equal("Rye Bread", substitution.GetProperty("name").GetString());
        Assert.Equal("product-rye-bread", substitution.GetProperty("product").GetProperty("id").GetString());
    }

    [Fact]
    public async Task GetReceiptAsync_WhenPaymentsAreSelected_ResolvesMethodAndMetadata()
    {
        var payment = (await ReceiptAsync(
            "receipt-2",
            "payments { amount refundAmount paymentMethod { type cardScheme last4Pan tenderId } metadata { merchantName transactionDate responseMessage } }"))
            .GetProperty("payments")[0];

        Assert.Equal(10m, payment.GetProperty("amount").GetDecimal());
        Assert.Equal(JsonValueKind.Null, payment.GetProperty("refundAmount").ValueKind);

        var method = payment.GetProperty("paymentMethod");
        Assert.Equal("CREDIT", method.GetProperty("type").GetString());
        Assert.Equal("VISA", method.GetProperty("cardScheme").GetString());
        Assert.Equal("4242", method.GetProperty("last4Pan").GetString());
        Assert.Equal("tender-2", method.GetProperty("tenderId").GetString());

        var metadata = payment.GetProperty("metadata");
        Assert.Equal("Coles Online", metadata.GetProperty("merchantName").GetString());
        Assert.Equal("2025-11-05T11:59:00Z", metadata.GetProperty("transactionDate").GetString());
        Assert.Equal("Approved", metadata.GetProperty("responseMessage").GetString());
    }

    [Fact]
    public async Task GetReceiptAsync_WhenFlybuysIsSelected_SerialisesNumbersAsStrings()
    {
        var flybuys = (await ReceiptAsync(
            "receipt-1",
            "flybuys { barcode teamMemberBarcode memberNumber basePointsEarned bonusPointsEarned pointsRedeemed }"))
            .GetProperty("flybuys");

        Assert.Equal("9876543210123", flybuys.GetProperty("barcode").GetString());
        Assert.Equal(JsonValueKind.Null, flybuys.GetProperty("teamMemberBarcode").ValueKind);
        Assert.Equal("1234567890123456", flybuys.GetProperty("memberNumber").GetString());
        Assert.Equal(14, flybuys.GetProperty("basePointsEarned").GetInt32());
        Assert.Equal(10, flybuys.GetProperty("bonusPointsEarned").GetInt32());
        Assert.Equal(JsonValueKind.Null, flybuys.GetProperty("pointsRedeemed").ValueKind);
    }
}
