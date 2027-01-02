using ScoreCard.Domain.Expenses;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0007, Requirement 7 (AC-5; G4): the category name — trimmed, 1–40, unique under the Turkish case rule.</summary>
public class CategoryRulesTests
{
    [Theory]
    [InlineData("kira", "Kira")]
    [InlineData("kira", "KİRA")]
    [InlineData("İzmir", "izmir")]
    [InlineData("  Maaş ", "MAAŞ")]
    [InlineData("yazılım", "YAZILIM")]
    public void Key_SameNameUnderTurkishRule_Equal(string a, string b) => CategoryRules.Key(a).ShouldBe(CategoryRules.Key(b));

    [Theory]
    [InlineData("ı", "i")]
    [InlineData("Işık", "İşik")]
    [InlineData("Kira", "Kira 2")]
    public void Key_DifferentNames_Differ(string a, string b) => CategoryRules.Key(a).ShouldNotBe(CategoryRules.Key(b));

    [Fact]
    public void Name_Trimmed_OneTo40()
    {
        CategoryRules.Check(new string('a', 40)).ShouldBeNull();
        CategoryRules.Check("  " + new string('a', 40) + "  ").ShouldBeNull();
        CategoryRules.Check(new string('a', 41))!.FieldErrors!["name"].ShouldBe(["Kategori adı en çok 40 karakter olabilir."]);
        CategoryRules.Check("  ")!.FieldErrors!["name"].ShouldBe(["Kategori adı zorunlu."]);
        CategoryRules.Name("  Ofis  ").ShouldBe("Ofis");
    }

    [Fact]
    public void Rename_SameName_NoChange_OtherName_OldAndNew()
    {
        var category = ExpenseCategory.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), " Kira ", DateTimeOffset.UnixEpoch);
        category.Name.ShouldBe("Kira");
        category.NameKey.ShouldBe("KİRA");

        category.Rename("Kira  ").ShouldBeNull();
        category.Rename("Ofis kirası").ShouldBe(new CategoryRename("Kira", "Ofis kirası"));
        category.Name.ShouldBe("Ofis kirası");
        category.NameKey.ShouldBe("OFİS KİRASI");
    }
}
