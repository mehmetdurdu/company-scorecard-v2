using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Tests;

public class AllocationTests
{
    private static readonly DateOnly Start = new(2026, 10, 15);
    private static readonly Period October = new(2026, 10);

    private static Money M(decimal amount) => Money.Create(amount).Value;

    private static IReadOnlyList<PlanLine> Equal(decimal total, int n, Period? first = null) =>
        Allocation.EqualInstallments(M(total), n, first ?? October, Start).Value;

    [Fact]
    public void EqualInstallments_775000By6_RemainderOnTheLast()
    {
        var lines = Equal(775_000m, 6);

        lines.Select(l => l.Amount).ShouldBe([129_166.66m, 129_166.66m, 129_166.66m, 129_166.66m, 129_166.66m, 129_166.70m]);
        lines.Select(l => l.Period.ToString()).ShouldBe(["2026-10", "2026-11", "2026-12", "2027-01", "2027-02", "2027-03"]);
        Allocation.Sum(lines).ShouldBe(775_000m);
    }

    [Fact]
    public void EqualInstallments_285000By3_AllEqual()
    {
        Equal(285_000m, 3).Select(l => l.Amount).ShouldBe([95_000m, 95_000m, 95_000m]);
    }

    [Theory]
    [InlineData(1_000, 6)]
    [InlineData(100, 7)]
    [InlineData(999_999_999_999, 120)]
    [InlineData(1, 100)]
    [InlineData(1.01, 3)]
    public void EqualInstallments_SumIsExact_LastIsLargest_DifferenceUnderNKurus(decimal total, int n)
    {
        var lines = Equal(total, n, new Period(2026, 10));

        Allocation.Sum(lines).ShouldBe(total);
        var installment = lines[0].Amount;
        lines.Take(n - 1).ShouldAllBe(l => l.Amount == installment);
        lines[^1].Amount.ShouldBeGreaterThanOrEqualTo(installment);
        (lines[^1].Amount - installment).ShouldBeLessThan(n * 0.01m);
        lines.ShouldAllBe(l => l.Amount >= 0.01m && decimal.Round(l.Amount, 2) == l.Amount);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(120)]
    public void EqualInstallments_BoundaryCounts_Accepted(int n)
    {
        Equal(120_000m, n, new Period(2026, 10)).Count.ShouldBe(n);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(121)]
    [InlineData(0)]
    public void EqualInstallments_CountOutOfRange_FieldError(int n)
    {
        var result = Allocation.EqualInstallments(M(120_000m), n, October, Start);

        result.Error!.FieldErrors!["installments"][0].ShouldBe("Taksit sayısı 2 ile 120 arasında olmalı.");
    }

    [Fact]
    public void EqualInstallments_FewerKurusThanInstallments_Rejected()
    {
        Allocation.EqualInstallments(M(1m), 100, October, Start).IsSuccess.ShouldBeTrue();

        var result = Allocation.EqualInstallments(M(1m), 101, October, Start);

        result.Error!.FieldErrors!["installments"][0].ShouldBe("Taksit sayısı bu tutar için çok büyük.");
    }

    [Fact]
    public void EqualInstallments_LastPastTheHorizon_Rejected()
    {
        var result = Allocation.EqualInstallments(M(120_000m), 2, October.AddMonths(120), Start);

        result.Error!.FieldErrors!["installments"][0].ShouldBe("Son taksit başlangıçtan 120 ay sonrasını aşamaz.");
    }

    [Fact]
    public void OneTime_WholeAmountInThePeriod()
    {
        var lines = Allocation.OneTime(M(310_000m), new Period(2026, 6), Start).Value;

        lines.ShouldBe([new PlanLine(new Period(2026, 6), 310_000m)]);
    }

    [Fact]
    public void Manual_StartsWithTheStartMonthAndTheWholeAmount()
    {
        var lines = Allocation.FromTemplate(AllocationTemplate.Manual, M(285_000m), null, null, Start).Value;

        lines.ShouldBe([new PlanLine(October, 285_000m)]);
    }

    [Fact]
    public void Total_OffByOneKurus_Rejected()
    {
        var under = Allocation.CheckLines([new(October, 100_000m), new(October.AddMonths(1), 184_999.99m)], M(285_000m), Start);
        var over = Allocation.CheckLines([new(October, 100_000m), new(October.AddMonths(1), 185_000.01m)], M(285_000m), Start);

        under.Error!.Code.ShouldBe("revenue-plan/total-mismatch");
        under.Error.FieldErrors!["total"][0].ShouldBe("Satırların toplamı sözleşme tutarından ₺0,01 eksik.");
        over.Error!.FieldErrors!["total"][0].ShouldBe("Satırların toplamı sözleşme tutarından ₺0,01 fazla.");
    }

    [Fact]
    public void Total_MismatchMessage_WholeLira()
    {
        var result = Allocation.CheckLines([new(October, 290_000m)], M(285_000m), Start);

        result.Error!.FieldErrors!["total"][0].ShouldBe("Satırların toplamı sözleşme tutarından ₺5.000 fazla.");
    }

    [Fact]
    public void LineBounds_Accepted()
    {
        var latest = Period.From(Start).AddMonths(120);

        var smallest = Allocation.CheckLines([new(Period.Earliest, 0.01m), new(October, 0.99m)], M(1m), Start);
        var largest = Allocation.CheckLines([new(latest, 999_999_999_999m)], M(999_999_999_999m), Start);

        smallest.IsSuccess.ShouldBeTrue();
        largest.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void LineBounds_EveryInvalidLineInOneResponse()
    {
        var result = Allocation.CheckLines(
            [
                new(October, 0m),
                new(October, -5m),
                new(October, 10.555m),
                new(October, null),
                new(new Period(1999, 12), 1m),
                new(Period.From(Start).AddMonths(121), 1m),
                new(null, 1m),
                new(October, 1_000_000_000_000m),
            ],
            M(285_000m),
            Start);

        var fields = result.Error!.FieldErrors!;
        fields["lines[0].amount"][0].ShouldBe("Satır tutarı en az ₺0,01 olmalı.");
        fields["lines[1].amount"][0].ShouldBe("Satır tutarı en az ₺0,01 olmalı.");
        fields["lines[2].amount"][0].ShouldBe("Tutar en fazla iki ondalık hane içerebilir.");
        fields["lines[3].amount"][0].ShouldBe("Tutar bir sayı olmalı.");
        fields["lines[4].period"][0].ShouldBe("Dönem Ocak 2000 ile başlangıçtan 120 ay sonrası arasında olmalı.");
        fields["lines[5].period"][0].ShouldBe("Dönem Ocak 2000 ile başlangıçtan 120 ay sonrası arasında olmalı.");
        fields["lines[6].period"][0].ShouldBe("Dönem zorunlu.");
        fields["lines[7].amount"][0].ShouldBe("Tutar en fazla 999.999.999.999 olabilir.");
        fields.ShouldNotContainKey("total"); // the total is judged only once the lines are valid
    }

    [Theory]
    [InlineData(0)]
    [InlineData(121)]
    public void LineCount_OutOfRange_Rejected(int count)
    {
        var lines = Enumerable.Range(0, count).Select(_ => new PlanLineInput(October, 1m)).ToList();

        var result = Allocation.CheckLines(lines, M(count == 0 ? 1m : count), Start);

        result.Error!.FieldErrors!["lines"][0].ShouldBe("Plan en az 1, en çok 120 satır içerir.");
    }

    [Fact]
    public void LineCount_120_Accepted()
    {
        var lines = Enumerable.Range(0, 120).Select(i => new PlanLineInput(October.AddMonths(i), 1m)).ToList();

        Allocation.CheckLines(lines, M(120m), Start).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void CheckLines_OrderedByPeriodThenEntry_SamePeriodTwiceAllowed()
    {
        var result = Allocation.CheckLines(
            [new(October.AddMonths(1), 85_000m), new(October, 100_000m), new(October, 100_000.5m - 0.5m)],
            M(285_000m),
            Start);

        result.Value.ShouldBe([new PlanLine(October, 100_000m), new PlanLine(October, 100_000m), new PlanLine(October.AddMonths(1), 85_000m)]);
    }

    // Spec 0005, Requirement 6, plan R3: templates plan the amount left once lines are collected, under ₺1 too.
    [Fact]
    public void Template_OnRemaining_EqualInstallments_CutsToTheKurus()
    {
        var lines = Allocation.EqualInstallments(190_000m, 3, new Period(2026, 11), Start).Value;

        lines.Select(l => l.Amount).ShouldBe([63_333.33m, 63_333.33m, 63_333.34m]);
        lines.Sum(l => l.Amount).ShouldBe(190_000m);
    }

    [Fact]
    public void Template_OnRemaining_UnderOneLira()
    {
        Allocation.OneTime(0.50m, October, Start).Value.Single().Amount.ShouldBe(0.50m);
        Allocation.EqualInstallments(0.50m, 50, October, Start).Value.ShouldAllBe(l => l.Amount == 0.01m);
        Allocation.EqualInstallments(0.50m, 51, October, Start).Error!.FieldErrors!["installments"][0]
            .ShouldBe("Taksit sayısı bu tutar için çok büyük.");
    }

    [Fact]
    public void Template_OnRemaining_MoneyOverloadsUnchanged() =>
        Allocation.FromTemplate(AllocationTemplate.OneTime, M(285_000m), null, October, Start).Value
            .ShouldBe(Allocation.FromTemplate(AllocationTemplate.OneTime, 285_000m, null, October, Start).Value);
}
