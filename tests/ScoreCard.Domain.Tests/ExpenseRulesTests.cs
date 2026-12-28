using System.Globalization;
using ScoreCard.Domain.Expenses;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0007, Requirement 4 (AC-2): the expense bounds, both ends included, every field error in one answer.</summary>
public class ExpenseRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 20);
    private static readonly Guid Category = Guid.CreateVersion7();

    private static ExpenseInput Valid(
        string amount = "100.00", DateOnly? date = null, string? description = "Ofis kirası", Guid? category = null) =>
        new(date ?? Today, category ?? Category, description, decimal.Parse(amount, CultureInfo.InvariantCulture));

    private static IReadOnlyDictionary<string, string[]> Errors(ExpenseInput input, bool categoryFound = true) =>
        ExpenseRules.Check(input, categoryFound, Today)?.FieldErrors ?? new Dictionary<string, string[]>();

    [Theory]
    [InlineData("0.01")]
    [InlineData("4250.50")]
    [InlineData("999999999999.99")]
    public void Amount_FromOneKurusToTheMax_Accepted(string amount) => Errors(Valid(amount)).ShouldBeEmpty();

    [Theory]
    [InlineData("0", "Tutar en az ₺0,01 olmalı.")]
    [InlineData("-0.01", "Tutar en az ₺0,01 olmalı.")]
    [InlineData("1000000000000.00", "Tutar en fazla ₺999.999.999.999,99 olabilir.")]
    [InlineData("10.005", "Tutar en fazla iki ondalık hane içerebilir.")]
    public void Amount_OutOfRange_Rejected(string amount, string message)
    {
        var errors = Errors(Valid(amount));
        errors.Keys.ShouldBe(["amount"]);
        errors["amount"].ShouldBe([message]);
    }

    [Fact]
    public void Amount_NotANumber_Rejected() =>
        Errors(Valid() with { Amount = null })["amount"].ShouldBe(["Tutar bir sayı olmalı."]);

    [Fact]
    public void Date_2000ToToday_BothEndsAccepted()
    {
        Errors(Valid(date: new DateOnly(2000, 1, 1))).ShouldBeEmpty();
        Errors(Valid(date: Today)).ShouldBeEmpty();
    }

    [Fact]
    public void Date_OneDayOutside_Rejected()
    {
        Errors(Valid(date: Today.AddDays(1)))["date"].ShouldBe(["Tarih bugünden sonra olamaz."]);
        Errors(Valid(date: new DateOnly(1999, 12, 31)))["date"].ShouldBe(["Tarih 01.01.2000'den önce olamaz."]);
        Errors(Valid() with { Date = null })["date"].ShouldBe(["Tarih zorunlu."]);
    }

    [Fact]
    public void Category_MissingOrNotTheOrganizations_Rejected()
    {
        Errors(Valid() with { CategoryId = null })["categoryId"].ShouldBe(["Kategori seçin."]);
        Errors(Valid(), categoryFound: false)["categoryId"].ShouldBe(["Kategori bulunamadı."]);
    }

    [Fact]
    public void Description_TrimmedOneTo200()
    {
        Errors(Valid(description: new string('a', 200))).ShouldBeEmpty();
        Errors(Valid(description: "  " + new string('a', 200) + "  ")).ShouldBeEmpty(); // trimmed first
        Errors(Valid(description: new string('a', 201)))["description"].ShouldBe(["Açıklama en çok 200 karakter olabilir."]);
        Errors(Valid(description: "   "))["description"].ShouldBe(["Açıklama zorunlu."]);
        Errors(Valid(description: null))["description"].ShouldBe(["Açıklama zorunlu."]);
        ExpenseRules.Values(Valid(description: "  Ofis kirası  ")).Description.ShouldBe("Ofis kirası");
    }

    [Fact]
    public void EveryInvalidField_InOneAnswer()
    {
        var input = new ExpenseInput(Today.AddDays(1), null, " ", 0m);

        Errors(input).Keys.Order(StringComparer.Ordinal).ShouldBe(["amount", "categoryId", "date", "description"]);
    }
}
