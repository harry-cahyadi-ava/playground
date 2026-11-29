using HotChocolate.Language;
using HotChocolate.Types;

namespace playground.Api.Tests.GraphQL;

public sealed class ScalarTests
{
    [Theory]
    [InlineData("9876543210123", 13, true)]
    [InlineData("0000000000000", 13, true)]
    [InlineData("987654321012", 13, false)] // too short
    [InlineData("98765432101234", 13, false)] // too long
    [InlineData("98765432101a3", 13, false)] // not a digit
    [InlineData("", 13, false)]
    [InlineData("1234567890123456", 16, true)]
    [InlineData("١٢٣٤٥٦٧٨٩٠١٢٣٤٥٦", 16, false)] // non-ASCII digits are not accepted
    public void IsValid_WhenGivenDigitStrings_AcceptsOnlyExactLengthAsciiDigits(string value, int length, bool expected)
        => Assert.Equal(expected, FixedLengthDigitsType<FlybuysBarcodeNumber>.IsValid(value, length));

    [Fact]
    public void CoerceInputLiteral_WhenBarcodeIsValid_ReturnsRuntimeValue()
    {
        ILeafType type = new FlybuysBarcodeNumberType();

        Assert.Equal(new FlybuysBarcodeNumber("9876543210123"), type.CoerceInputLiteral(new StringValueNode("9876543210123")));
    }

    [Fact]
    public void CoerceInputLiteral_WhenMemberNumberIsInvalid_ThrowsLeafCoercionException()
    {
        ILeafType type = new FlybuysMemberNumberType();

        var exception = Assert.Throws<LeafCoercionException>(() => type.CoerceInputLiteral(new StringValueNode("123")));
        Assert.Contains("exactly 16 digits", exception.Message);
    }

    [Fact]
    public void CoerceInputLiteral_WhenMoneyLiteralIsGiven_KeepsDecimalValue()
    {
        ILeafType type = new MoneyType();

        Assert.Equal(12.35m, type.CoerceInputLiteral(new FloatValueNode(12.35m)));
        Assert.Equal(12m, type.CoerceInputLiteral(new IntValueNode(12)));
        Assert.Throws<LeafCoercionException>(() => type.CoerceInputLiteral(new StringValueNode("12.35")));
    }
}
