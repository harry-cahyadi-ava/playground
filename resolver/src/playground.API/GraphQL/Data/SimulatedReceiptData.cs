using playground.API.GraphQL.Scalars;
using playground.API.GraphQL.Types;
using static playground.API.GraphQL.Data.EnumDataValueConverter;

namespace playground.API.GraphQL.Data;

/// <summary>
/// Hard-coded receipts that let the subgraph run locally until a real data source is connected
/// (served by <see cref="InMemoryReceiptRepository"/>). Enum fields are written as the codes the data source stores
/// and mapped with <see cref="EnumDataValueConverter"/>, as a real data-source client would map its rows.
/// </summary>
internal static class SimulatedReceiptData
{
    public const string CcpId = "ccp-1";
    public const string OnlineOrderId = "order-1001";
    public const string OnlineSalesChannelCode = "CO_CS";

    private static readonly ReceiptTransactionAmount NoAmount = new()
    {
        Total = 0m,
        Gst = 0m,
        Savings = 0m,
        ShippingCharge = 0m,
        FinancialServicesDiscount = 0m,
        LoyaltyDiscount = 0m,
        TeamMemberDiscount = 0m,
    };

    // An in-store purchase only links the customer; an online order also captures their details for the tax invoice.
    private static readonly ReceiptTransactionCustomer InStoreCustomer = new() { Customer = new Customer(CcpId) };

    private static readonly ReceiptTransactionCustomer OnlineCustomer = new()
    {
        Customer = new Customer(CcpId),
        Name = "Sam Sample",
        Email = "sam.sample@example.com",
        Address = "1 Sample Street, Melbourne VIC 3000",
        Abn = "51 824 753 556",
        PoNumber = "PO-7781",
    };

    public static IReadOnlyList<StoredReceipt> Receipts { get; } =
    [
        // In-store purchase paid by card, with Flybuys points and a bag.
        new StoredReceipt(
            Transaction: new ReceiptTransaction
            {
                Id = "0042202511020915001",
                ReceiptId = "1001",
                FulfilmentStore = new Store("0042"),
                Customer = InStoreCustomer,
                ProcessedAt = new DateTimeOffset(2025, 11, 2, 9, 15, 0, TimeSpan.Zero),
                SalesChannel = FromNullableDataValue<ReceiptTransactionSalesChannel>("CS"),
                Amount = NoAmount with { Total = 11.75m, Gst = 0.45m, Savings = 1.20m },
                Items =
                [
                    new ReceiptTransactionItem
                    {
                        Details = new ReceiptTransactionItemProduct
                        {
                            Product = new MerchandiseProduct("product-milk"),
                            Name = "Full Cream Milk 2L",
                            Quantity = 2,
                            QuantityType = FromNullableDataValue<ReceiptTransactionItemQuantityType>("0"),
                            UnitPrice = 3.40m,
                            Uom = FromNullableDataValue<ReceiptTransactionItemUom>("ea"),
                            TotalPrice = 6.80m,
                        },
                    },
                    new ReceiptTransactionItem
                    {
                        Details = new ReceiptTransactionItemProduct
                        {
                            Product = new MerchandiseProduct("product-apples"),
                            Name = "Pink Lady Apples",
                            Quantity = 800,
                            QuantityType = FromNullableDataValue<ReceiptTransactionItemQuantityType>("1"),
                            UnitPrice = 0.006m,
                            Uom = FromNullableDataValue<ReceiptTransactionItemUom>("g"),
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
                        Amount = 11.75m,
                        PaymentMethod = new ReceiptTransactionPaymentMethod
                        {
                            Type = "CARD",
                            CardScheme = "VISA",
                            Last4Pan = "4242",
                            TenderId = "tender-1",
                        },
                    },
                ],
                Flybuys = new ReceiptTransactionFlybuys
                {
                    Barcode = new FlybuysBarcodeNumber("9876543210123"),
                    MemberNumber = new FlybuysMemberNumber("1234567890123456"),
                    BasePointsEarned = 11,
                    BonusPointsEarned = 10,
                },
            },
            CcpId: CcpId,
            StoreBrand: "SMKT_CS"),

        // Online order with a substituted item, a promotion and a tax invoice.
        new StoredReceipt(
            Transaction: new ReceiptTransaction
            {
                Id = "CO_CS_order-1001_created.json",
                ReceiptId = OnlineOrderId,
                Order = OrderReferences.Create(OnlineOrderId, OnlineSalesChannelCode),
                FulfilmentStore = new Store("0100"),
                Customer = OnlineCustomer,
                ProcessedAt = new DateTimeOffset(2025, 11, 5, 18, 30, 0, TimeSpan.Zero),
                SalesChannel = FromNullableDataValue<ReceiptTransactionSalesChannel>("CO_CS"),
                Amount = NoAmount with { Total = 19.70m, Gst = 0.70m, Savings = 0.50m, ShippingCharge = 12m },
                InvoiceType = FromNullableDataValue<ReceiptTransactionInvoiceType>("CREATED"),
                IsTaxInvoiceAvailable = true,
                Items =
                [
                    new ReceiptTransactionItem
                    {
                        Details = new ReceiptTransactionItemProduct
                        {
                            Product = new MerchandiseProduct("product-bread"),
                            Name = "Wholemeal Bread",
                            Quantity = 1,
                            QuantityOrdered = 1,
                            QuantityType = FromNullableDataValue<ReceiptTransactionItemQuantityType>("0"),
                            UnitPrice = 4.50m,
                            TotalPrice = 4.50m,
                            Taxable = false,
                        },
                        Promotion = new ReceiptTransactionItemPromotion { Type = "COLES_PLUS_SAVER_DISCOUNT", OriginalUnitPrice = 5.00m },
                    },
                    new ReceiptTransactionItem
                    {
                        Details = new ReceiptTransactionItemProduct
                        {
                            Product = new MerchandiseProduct("product-oat-milk"),
                            Name = "Oat Milk 1L",
                            Quantity = 1,
                            QuantityOrdered = 1,
                            QuantityType = FromNullableDataValue<ReceiptTransactionItemQuantityType>("0"),
                            UnitPrice = 3.20m,
                            TotalPrice = 3.20m,
                            Taxable = true,
                        },
                        Substitutions =
                        [
                            new ReceiptTransactionItemProduct
                            {
                                Product = new MerchandiseProduct("product-almond-milk"),
                                Name = "Almond Milk 1L",
                                Quantity = 1,
                                UnitPrice = 3.80m,
                                TotalPrice = 3.80m,
                            },
                        ],
                    },
                ],
                Payments =
                [
                    new ReceiptTransactionPayment
                    {
                        Amount = 19.70m,
                        PaymentMethod = new ReceiptTransactionPaymentMethod
                        {
                            Type = "CREDIT",
                            CardScheme = "VISA",
                            Last4Pan = "4242",
                            TenderId = "tender-2",
                        },
                        Metadata = new ReceiptTransactionPaymentMetadata
                        {
                            MerchantName = "Coles Online",
                            MerchantState = "VIC",
                            MerchantCountry = "AU",
                            TransactionDate = new DateTimeOffset(2025, 11, 5, 18, 29, 0, TimeSpan.Zero),
                            AuthorizationCode = "A1B2C3",
                            ResponseCode = "00",
                            ResponseMessage = "Approved",
                        },
                    },
                ],
                Flybuys = new ReceiptTransactionFlybuys { MemberNumber = new FlybuysMemberNumber("1234567890123456"), BasePointsEarned = 19 },
            },
            CcpId: CcpId,
            StoreBrand: "SMKT_CS"),

        // Partial refund against the same online order.
        new StoredReceipt(
            Transaction: new ReceiptTransaction
            {
                Id = "CO_CS_order-1001_refunded.json",
                ReceiptId = OnlineOrderId,
                Order = OrderReferences.Create(OnlineOrderId, OnlineSalesChannelCode),
                FulfilmentStore = new Store("0100"),
                Customer = OnlineCustomer,
                ProcessedAt = new DateTimeOffset(2025, 11, 7, 10, 0, 0, TimeSpan.Zero),
                SalesChannel = FromNullableDataValue<ReceiptTransactionSalesChannel>("CO_CS"),
                IsReturn = true,
                InvoiceType = FromNullableDataValue<ReceiptTransactionInvoiceType>("REFUNDED"),
                Amount = NoAmount with { Total = -4.50m },
                Items =
                [
                    new ReceiptTransactionItem
                    {
                        Details = new ReceiptTransactionItemProduct
                        {
                            Product = new MerchandiseProduct("product-bread"),
                            Name = "Wholemeal Bread",
                            Quantity = -1,
                            UnitPrice = 4.50m,
                            TotalPrice = -4.50m,
                            IsReturn = true,
                        },
                    },
                ],
                Payments =
                [
                    new ReceiptTransactionPayment
                    {
                        Amount = 0m,
                        RefundAmount = 4.50m,
                        PaymentMethod = new ReceiptTransactionPaymentMethod
                        {
                            Type = "CREDIT",
                            CardScheme = "VISA",
                            Last4Pan = "4242",
                            TenderId = "tender-3",
                        },
                    },
                ],
                Flybuys = new ReceiptTransactionFlybuys { MemberNumber = new FlybuysMemberNumber("1234567890123456"), PointsDeducted = 4 },
            },
            CcpId: CcpId,
            StoreBrand: "SMKT_CS"),

        // Anonymous in-store liquor purchase paid in cash: no customer, so it is never returned.
        new StoredReceipt(
            Transaction: new ReceiptTransaction
            {
                Id = "9001202510202005001",
                ReceiptId = "2001",
                FulfilmentStore = new Store("9001"),
                ProcessedAt = new DateTimeOffset(2025, 10, 20, 20, 5, 0, TimeSpan.Zero),
                SalesChannel = FromNullableDataValue<ReceiptTransactionSalesChannel>("CS"),
                Amount = NoAmount with { Total = 25.00m, Gst = 2.27m },
                Payments =
                [
                    new ReceiptTransactionPayment
                    {
                        Amount = 25.00m,
                        PaymentMethod = new ReceiptTransactionPaymentMethod { Type = "CASH", TenderId = "tender-4" },
                        ChangeReturned = true,
                        CashRoundingApplied = true,
                    },
                ],
            },
            CcpId: null,
            StoreBrand: "LIQ_LL"),
    ];
}
