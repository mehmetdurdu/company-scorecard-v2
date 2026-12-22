using ScoreCard.Domain.Jobs;

namespace ScoreCard.Domain.Tests;

public class JobStartDateTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    [Theory]
    [InlineData("2000-01-01")]
    [InlineData("2019-06-30")]
    [InlineData("2026-12-22")]
    [InlineData("2027-03-01")]
    [InlineData("2027-12-22")] // today + 365
    public void InRange_Accepted(string date)
    {
        var result = JobStartDate.Check(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), Today);

        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData("1999-12-31")]
    [InlineData("2027-12-23")] // today + 366
    [InlineData("2062-01-01")]
    public void OutOfRange_FieldError(string date)
    {
        var result = JobStartDate.Check(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), Today);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.FieldErrors!.Keys.ShouldBe(["startDate"]);
    }

    [Fact]
    public void Missing_FieldError()
    {
        var result = JobStartDate.Check(null, Today);

        result.Error!.FieldErrors!["startDate"][0].ShouldBe("Başlangıç tarihi zorunlu.");
    }
}
