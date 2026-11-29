namespace playground.Api.Tests.GraphQL;

public sealed class EnumDataValueConverterTests
{
    [Theory]
    [InlineData("CS", ReceiptTransactionSalesChannel.ColesSupermarket)]
    [InlineData("CO_CS", ReceiptTransactionSalesChannel.ColesOnline)]
    public void FromDataValue_WhenGivenSalesChannelId_ReturnsMatchingMember(string value, ReceiptTransactionSalesChannel expected)
        => Assert.Equal(expected, EnumDataValueConverter.FromDataValue<ReceiptTransactionSalesChannel>(value));

    [Theory]
    [InlineData("CREATED", ReceiptTransactionInvoiceType.Creation)]
    [InlineData("REFUNDED", ReceiptTransactionInvoiceType.Refund)]
    [InlineData("COLESPLUS_SUBSCRIPTION_REFUNDED", ReceiptTransactionInvoiceType.ColesplusSubscriptionRefund)]
    public void FromDataValue_WhenGivenInvoiceTypeId_ReturnsMatchingMember(string value, ReceiptTransactionInvoiceType expected)
        => Assert.Equal(expected, EnumDataValueConverter.FromDataValue<ReceiptTransactionInvoiceType>(value));

    [Fact]
    public void FromDataValue_WhenGivenItemIds_ReturnsMatchingMembers()
    {
        Assert.Equal(ReceiptTransactionItemUom.Grams, EnumDataValueConverter.FromDataValue<ReceiptTransactionItemUom>("g"));
        Assert.Equal(ReceiptTransactionItemQuantityType.Weighted, EnumDataValueConverter.FromDataValue<ReceiptTransactionItemQuantityType>("1"));
    }

    [Theory]
    [InlineData("CEXP_CE", ReceiptTransactionStoreBrand.ColesExpress)]
    [InlineData("SMKT_CS", ReceiptTransactionStoreBrand.ColesSupermarket)]
    [InlineData("LIQ_1C", ReceiptTransactionStoreBrand.FirstChoiceLiquor)]
    public void FromDataValue_WhenGivenStoreBrandCtx_ReturnsMatchingMember(string value, ReceiptTransactionStoreBrand expected)
        => Assert.Equal(expected, EnumDataValueConverter.FromDataValue<ReceiptTransactionStoreBrand>(value));

    [Fact]
    public void TryFromDataValue_WhenGivenStoreBrandId_ReturnsFalse()
        => Assert.False(EnumDataValueConverter.TryFromDataValue<ReceiptTransactionStoreBrand>("2", out _));

    [Fact]
    public void FromDataValue_WhenCaseDiffers_ReturnsMatchingMember()
    {
        Assert.Equal(ReceiptTransactionItemUom.Each, EnumDataValueConverter.FromDataValue<ReceiptTransactionItemUom>("EA"));
        Assert.Equal(ReceiptTransactionStoreBrand.Liquorland, EnumDataValueConverter.FromDataValue<ReceiptTransactionStoreBrand>("liq_ll"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("UNKNOWN")]
    [InlineData("COLES_ONLINE")] // the GraphQL name is not a stored value
    public void TryFromDataValue_WhenValueIsUnknownOrMissing_ReturnsFalse(string? value)
        => Assert.False(EnumDataValueConverter.TryFromDataValue<ReceiptTransactionSalesChannel>(value, out _));

    [Fact]
    public void FromDataValue_WhenValueIsUnknown_ThrowsFormatException()
    {
        var exception = Assert.Throws<FormatException>(() => EnumDataValueConverter.FromDataValue<ReceiptTransactionStoreBrand>("NOPE"));

        Assert.Contains("ReceiptTransactionStoreBrand 'ctx'", exception.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void FromNullableDataValue_WhenValueIsMissing_ReturnsNull(string? value)
        => Assert.Null(EnumDataValueConverter.FromNullableDataValue<ReceiptTransactionInvoiceType>(value));

    [Fact]
    public void FromNullableDataValue_WhenValueIsSet_ReturnsMatchingMemberOrThrowsWhenUnknown()
    {
        Assert.Equal(ReceiptTransactionInvoiceType.Amendment, EnumDataValueConverter.FromNullableDataValue<ReceiptTransactionInvoiceType>("AMENDED"));
        Assert.Throws<FormatException>(() => EnumDataValueConverter.FromNullableDataValue<ReceiptTransactionInvoiceType>("AMENDMENT"));
    }

    [Fact]
    public void ToDataValue_WhenGivenStoreBrand_ReturnsCtxAndOtherEnumsReturnId()
    {
        Assert.Equal("LIQ_VC", EnumDataValueConverter.ToDataValue(ReceiptTransactionStoreBrand.VintageCellars));
        Assert.Equal("CO_CS", EnumDataValueConverter.ToDataValue(ReceiptTransactionSalesChannel.ColesOnline));
    }

    [Fact]
    public void ToDataValue_WhenRoundTripped_ReturnsOriginalMemberForEveryEnum()
    {
        AssertRoundTrips<ReceiptTransactionSalesChannel>();
        AssertRoundTrips<ReceiptTransactionInvoiceType>();
        AssertRoundTrips<ReceiptTransactionItemUom>();
        AssertRoundTrips<ReceiptTransactionItemQuantityType>();
        AssertRoundTrips<ReceiptTransactionStoreBrand>();
    }

    // Also proves that every member carries a value for its enum's key.
    private static void AssertRoundTrips<TEnum>()
        where TEnum : struct, Enum
    {
        foreach (var member in Enum.GetValues<TEnum>())
        {
            Assert.Equal(member, EnumDataValueConverter.FromDataValue<TEnum>(EnumDataValueConverter.ToDataValue(member)));
        }
    }
}
