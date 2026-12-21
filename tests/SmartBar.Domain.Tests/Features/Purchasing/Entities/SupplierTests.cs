using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Purchasing.Constants;
using SmartBar.Domain.Features.Purchasing.Entities;

namespace SmartBar.Domain.Tests.Features.Purchasing.Entities;

public class SupplierTests
{
    [Fact]
    public void Create_TrimsNameAndPhoneAndIsActive()
    {
        var supplier = Supplier.Create("  Star  ", " 034 00 000 00 ");

        Assert.Equal("Star", supplier.Name);
        Assert.Equal("034 00 000 00", supplier.Phone);
        Assert.True(supplier.IsActive);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankPhone_IsNone(string? phone)
    {
        Assert.Null(Supplier.Create("Star", phone).Phone);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankName_Throws(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => Supplier.Create(name, null));
    }

    [Fact]
    public void Create_NameTooLong_Throws()
    {
        Assert.Throws<BuisnessRuleException>(() => Supplier.Create(new string('a', 201), null));
    }

    [Fact]
    public void Update_TrimsNameAndPhone()
    {
        var supplier = Supplier.Create("Star", "034");

        supplier.Update(" Jirama ", "  ");

        Assert.Equal("Jirama", supplier.Name);
        Assert.Null(supplier.Phone);
    }

    [Fact]
    public void Deactivate_MakesItInactive()
    {
        var supplier = Supplier.Create("Star", null);

        supplier.Deactivate();

        Assert.False(supplier.IsActive);
    }

    [Fact]
    public void CreateWalkIn_HasTheFixedId()
    {
        var walkIn = Supplier.CreateWalkIn();

        Assert.Equal(SupplierDefaults.WalkInId, walkIn.Id);
        Assert.Equal(SupplierDefaults.WalkInName, walkIn.Name);
    }
}
