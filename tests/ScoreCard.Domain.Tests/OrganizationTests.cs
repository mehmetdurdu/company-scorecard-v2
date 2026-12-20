using ScoreCard.Domain.Organizations;

namespace ScoreCard.Domain.Tests;

public class OrganizationTests
{
    [Fact]
    public void Create_TenantIdIsOwnId()
    {
        var id = Guid.CreateVersion7();
        var organization = Organization.Create(id, "  Boreas Mühendislik A.Ş. ");

        organization.TenantId.ShouldBe(id);
        organization.Name.ShouldBe("Boreas Mühendislik A.Ş.");
        organization.TimeZoneId.ShouldBe("Europe/Istanbul");
    }

    [Fact]
    public void Create_BlankName_Throws()
    {
        Should.Throw<ArgumentException>(() => Organization.Create(Guid.CreateVersion7(), "  "));
    }
}
