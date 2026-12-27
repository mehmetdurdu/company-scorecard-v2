using System.Globalization;
using ScoreCard.Domain.Targets;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0006, Requirements 3 and 14 (AC-2): the target bounds, empty ≠ ₺0, every field error in one answer.</summary>
public class TargetRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);

    private static TargetInput[] Months(params (int Index, TargetInput Input)[] set)
    {
        var months = Enumerable.Repeat(TargetInput.Empty, 12).ToArray();
        foreach (var (index, input) in set)
        {
            months[index] = input;
        }

        return months;
    }

    private static TargetInput[] NoQuarters => Enumerable.Repeat(TargetInput.Empty, 4).ToArray();

    private static TargetInput Amount(string text) => TargetInput.Of(decimal.Parse(text, CultureInfo.InvariantCulture));

    private static string[] Fields(TargetInput[] months, TargetInput[] quarters) =>
        TargetRules.Check(months, quarters)?.FieldErrors?.Keys.Order(StringComparer.Ordinal).ToArray() ?? [];

    [Theory]
    [InlineData("0")]
    [InlineData("0.01")]
    [InlineData("80000")]
    [InlineData("999999999999.99")]
    public void Bounds_FromZeroToTheMax_Accepted(string amount)
    {
        Fields(Months((0, Amount(amount))), NoQuarters).ShouldBeEmpty();
        Fields(Months(), [Amount(amount), TargetInput.Empty, TargetInput.Empty, TargetInput.Empty]).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("-0.01", "Hedef ₺0'dan küçük olamaz.")]
    [InlineData("1000000000000.00", "Hedef en fazla ₺999.999.999.999,99 olabilir.")]
    [InlineData("10.005", "Hedef en fazla iki ondalık hane içerebilir.")]
    public void Bounds_OutOfRange_Rejected(string amount, string message)
    {
        var error = TargetRules.Check(Months((10, Amount(amount))), NoQuarters);
        error!.FieldErrors!.Keys.ShouldBe(["months[10]"]);
        error.FieldErrors["months[10]"].ShouldBe([message]);
    }

    [Fact]
    public void Bounds_NotANumber_Rejected() =>
        TargetRules.Check(Months((3, new TargetInput(null, NotANumber: true))), NoQuarters)!.FieldErrors!["months[3]"]
            .ShouldBe(["Hedef bir sayı olmalı."]);

    [Fact]
    public void Bounds_EmptyIsValid_AndIsNotZero()
    {
        Fields(Months(), NoQuarters).ShouldBeEmpty();
        TargetInput.Empty.Amount.ShouldBeNull();
        TargetInput.Of(0m).Amount.ShouldBe(0m);
        TargetInput.Empty.ShouldNotBe(TargetInput.Of(0m));
    }

    [Fact]
    public void Bounds_EveryInvalidField_InOneAnswer()
    {
        var months = Months((0, Amount("-1")), (5, Amount("1.234")), (11, new TargetInput(null, true)));
        TargetInput[] quarters = [TargetInput.Empty, TargetInput.Empty, TargetInput.Empty, Amount("1000000000000")];
        Fields(months, quarters).ShouldBe(["months[0]", "months[11]", "months[5]", "quarters[3]"]);
    }

    [Fact]
    public void Bounds_WrongCount_Rejected()
    {
        Fields(Months().Take(11).ToArray(), NoQuarters).ShouldBe(["months"]);
        Fields(Months(), NoQuarters.Take(3).ToArray()).ShouldBe(["quarters"]);
        TargetRules.Check(null, null)!.FieldErrors!.Keys.Order(StringComparer.Ordinal).ShouldBe(["months", "quarters"]);
    }

    [Theory]
    [InlineData(2025, true)]
    [InlineData(2026, true)]
    [InlineData(2027, true)]
    [InlineData(2024, false)]
    [InlineData(2028, false)]
    public void Window_PreviousCurrentNext(int year, bool expected) => TargetRules.IsInWindow(year, Today).ShouldBe(expected);

    [Fact]
    public void Window_ListsThreeYears_OldestFirst() => TargetRules.Window(Today).ShouldBe([2025, 2026, 2027]);
}
