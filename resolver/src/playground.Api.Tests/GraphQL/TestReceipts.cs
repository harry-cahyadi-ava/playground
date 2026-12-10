
namespace playground.Api.Tests.GraphQL;

/// <summary>Test receipts. Builders keep them readable: only the properties that matter to a test are specified.</summary>
internal static class TestReceipts
{
    public const string CcpId = "ccp-1";
    public const string OrderId = "order-1";
    /// <summary>The sales channel code orders are stored with; the Order reference carries the Order subgraph's code.</summary>
    public const string OrderSalesChannelCode = "CO_CS";

    /// <summary>The Order subgraph's code for <see cref="OrderSalesChannelCode"/>.</summary>
    public const string OrderSubgraphSalesChannelCode = "COL";

    public static StoredReceipt Create(
        string id,
        DateTimeOffset? processedAt = null,
        string? ccpId = CcpId,
        string? orderId = null,
        string storeId = "store-1",
        ReceiptTransactionStoreBrand brand = ReceiptTransactionStoreBrand.ColesSupermarket,
        ReceiptTransactionSalesChannel channel = ReceiptTransactionSalesChannel.BrickMortar,
        int itemCount = 0,
        Func<ReceiptTransaction, ReceiptTransaction>? configure = null)
    {
        var transaction = new ReceiptTransaction
        {
            Id = id,
            ReceiptId = $"{id}-receipt",
            Order = orderId is null ? null : OrderReferences.Create(orderId, OrderSalesChannelCode),
            FulfilmentStore = new Store(storeId),
            ProcessedAt = processedAt ?? Day(1),
            SalesChannel = channel,
            Amount = Amount(10m),
            Items = Enumerable.Range(1, itemCount).Select(CreateItem).ToArray(),
        };

        return new StoredReceipt(configure?.Invoke(transaction) ?? transaction, ccpId, EnumDataValueConverter.ToDataValue(brand));
    }

    public static ReceiptTransactionItem CreateItem(int number)
        => new()
        {
            Details = new ReceiptTransactionItemProduct
            {
                Product = new MerchandiseProduct($"product-{number}"),
                Name = $"Item {number}",
                Quantity = 1,
                UnitPrice = number,
                TotalPrice = number,
            },
        };

    public static ReceiptTransactionAmount Amount(decimal total)
        => new()
        {
            Total = total,
            Gst = 0m,
            Savings = 0m,
            ShippingCharge = 0m,
            FinancialServicesDiscount = 0m,
            LoyaltyDiscount = 0m,
            TeamMemberDiscount = 0m,
        };

    public static DateTimeOffset Day(int day) => new(2025, 11, day, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Three receipts of <see cref="CcpId"/> (an in-store purchase, an online order and a refund against it)
    /// and one anonymous in-store receipt that nobody owns.
    /// </summary>
    public static IReadOnlyList<StoredReceipt> Sample() =>
    [
        Create("receipt-1", Day(2), storeId: "store-42", configure: t => t with
        {
            Amount = Amount(14.80m) with { Gst = 0.45m, Savings = 1.20m },
            Items =
            [
                new ReceiptTransactionItem
                {
                    Details = new ReceiptTransactionItemProduct
                    {
                        Product = new MerchandiseProduct("product-milk"),
                        Name = "Full Cream Milk 2L",
                        Quantity = 2,
                        QuantityType = ReceiptTransactionItemQuantityType.Count,
                        Uom = ReceiptTransactionItemUom.Each,
                        UnitPrice = 3.40m,
                        TotalPrice = 6.80m,
                    },
                },
                new ReceiptTransactionItem
                {
                    Details = new ReceiptTransactionItemProduct
                    {
                        Product = new MerchandiseProduct("product-apples"),
                        Name = "Pink Lady Apples",
                        Quantity = 0.8,
                        QuantityType = ReceiptTransactionItemQuantityType.Weighted,
                        UnitPrice = 6.00m,
                        TotalPrice = 4.80m,
                    },
                },
                new ReceiptTransactionItem
                {
                    Details = new ReceiptTransactionItemBag
                    {
                        Product = new MerchandiseProduct("product-bag"),
                        Quantity = 1,
                        UnitPrice = 0.15m,
                        TotalPrice = 0.15m,
                    },
                },
            ],
            Payments =
            [
                new ReceiptTransactionPayment
                {
                    Amount = 14.80m,
                    PaymentMethod = new ReceiptTransactionPaymentMethod { Type = "CARD", CardScheme = "EFTPOS", Last4Pan = "1234", TenderId = "tender-1" },
                },
            ],
            Flybuys = new ReceiptTransactionFlybuys
            {
                Barcode = new FlybuysBarcodeNumber("9876543210123"),
                MemberNumber = new FlybuysMemberNumber("1234567890123456"),
                BasePointsEarned = 14,
                BonusPointsEarned = 10,
            },
        }),
        Create("receipt-2", Day(5), orderId: OrderId, storeId: "store-100", channel: ReceiptTransactionSalesChannel.ColesOnline, configure: t => t with
        {
            InvoiceType = ReceiptTransactionInvoiceType.Creation,
            IsTaxInvoiceAvailable = true,
            Customer = new ReceiptTransactionCustomer
            {
                Customer = new Customer(CcpId),
                Name = "Sam Sample",
                Abn = "51 824 753 556",
                PoNumber = "PO-7781",
            },
            Items =
            [
                new ReceiptTransactionItem
                {
                    Details = new ReceiptTransactionItemProduct
                    {
                        Product = new MerchandiseProduct("product-bread"),
                        Name = "Wholemeal Bread",
                        Quantity = 1,
                        UnitPrice = 4.50m,
                        TotalPrice = 4.50m,
                    },
                    Promotion = new ReceiptTransactionItemPromotion { Type = "COLES_PLUS_SAVER_DISCOUNT", OriginalUnitPrice = 5.00m },
                    Substitutions =
                    [
                        new ReceiptTransactionItemProduct
                        {
                            Product = new MerchandiseProduct("product-rye-bread"),
                            Name = "Rye Bread",
                            Quantity = 1,
                            UnitPrice = 4.80m,
                            TotalPrice = 4.80m,
                        },
                    ],
                },
            ],
            Payments =
            [
                new ReceiptTransactionPayment
                {
                    Amount = 10m,
                    PaymentMethod = new ReceiptTransactionPaymentMethod { Type = "CREDIT", CardScheme = "VISA", Last4Pan = "4242", TenderId = "tender-2" },
                    Metadata = new ReceiptTransactionPaymentMetadata
                    {
                        MerchantName = "Coles Online",
                        TransactionDate = new DateTimeOffset(2025, 11, 5, 11, 59, 0, TimeSpan.Zero),
                        ResponseMessage = "Approved",
                    },
                },
            ],
        }),
        Create("receipt-3", Day(7), orderId: OrderId, storeId: "store-100", channel: ReceiptTransactionSalesChannel.ColesOnline, configure: t => t with
        {
            IsReturn = true,
            InvoiceType = ReceiptTransactionInvoiceType.Refund,
        }),
        Create("receipt-4", Day(1), ccpId: null, storeId: "store-9001", brand: ReceiptTransactionStoreBrand.Liquorland),
    ];
}
