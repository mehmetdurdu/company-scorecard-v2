using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Tests;

public class MoneyTests
{
    [Theory]
    [InlineData("1")]
    [InlineData("999999999999")]
    [InlineData("1840000")]
    [InlineData("1234.56")]
    public void Create_InRange_Accepted(string amount)
    {
        var value = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);
        Money.Create(value).Value.Amount.ShouldBe(value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("0.99")]
    [InlineData("1000000000000")]
    [InlineData("12.345")]
    public void Create_OutOfRangeOrTooPrecise_Rejected(string amount)
    {
        var value = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);
        var result = Money.Create(value);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Kind.ShouldBe(ErrorKind.Validation);
        result.Error.FieldErrors!.ShouldContainKey("amount");
    }
}
