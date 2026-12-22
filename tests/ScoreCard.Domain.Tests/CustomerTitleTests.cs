using ScoreCard.Domain.Customers;

namespace ScoreCard.Domain.Tests;

public class CustomerTitleTests
{
    [Theory]
    [InlineData("Liman İşletmesi", "liman işletmesi")]
    [InlineData("Liman İşletmesi", "LİMAN İŞLETMESİ")]
    [InlineData("Liman İşletmesi", "LIMAN IŞLETMESI")]
    [InlineData("Liman İşletmesi", "  liman işletmesi  ")]
    [InlineData("Kuzey Enerji", "kuzey enerjı")]
    public void NormalizeTitle_CaseDottedIAndSpaces_Equal(string a, string b)
    {
        Customer.NormalizeTitle(a).ShouldBe(Customer.NormalizeTitle(b));
    }

    [Fact]
    public void NormalizeTitle_DifferentTitles_Differ()
    {
        Customer.NormalizeTitle("Liman İşletmesi").ShouldNotBe(Customer.NormalizeTitle("Ege Liman İşletmeleri"));
    }

    [Fact]
    public void Create_Limits()
    {
        var now = DateTimeOffset.UnixEpoch;
        Customer.Create(Guid.NewGuid(), Guid.NewGuid(), new string('a', 200), new string('b', 200), now).IsSuccess.ShouldBeTrue();
        Customer.Create(Guid.NewGuid(), Guid.NewGuid(), new string('a', 201), null, now).Error!.FieldErrors!.ShouldContainKey("customerTitle");
        Customer.Create(Guid.NewGuid(), Guid.NewGuid(), "  ", null, now).Error!.FieldErrors!.ShouldContainKey("customerTitle");
        Customer.Create(Guid.NewGuid(), Guid.NewGuid(), "x", new string('b', 201), now).Error!.FieldErrors!.ShouldContainKey("customerContact");
    }
}
