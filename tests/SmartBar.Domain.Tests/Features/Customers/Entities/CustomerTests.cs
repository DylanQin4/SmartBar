using SmartBar.Domain.Features.Customers.Entities;

namespace SmartBar.Domain.Tests.Features.Customers.Entities;

public class CustomerTests
{
    [Fact]
    public void Create_SetsNormalizedValues()
    {
        var customer = Customer.Create("  Rakoto  ", " 0340000000 ", " note ");

        Assert.Equal("Rakoto", customer.DisplayName);
        Assert.Equal("0340000000", customer.PhoneNumber);
        Assert.Equal("note", customer.Notes);
        Assert.True(customer.IsActive);
    }

    [Fact]
    public void Update_CanDeactivateCustomer()
    {
        var customer = Customer.Create("Rakoto", null, null);

        customer.Update("Rabe", "0320000000", "VIP", false);

        Assert.Equal("Rabe", customer.DisplayName);
        Assert.Equal("0320000000", customer.PhoneNumber);
        Assert.Equal("VIP", customer.Notes);
        Assert.False(customer.IsActive);
    }

    [Fact]
    public void TooLongValues_AreBusinessRuleViolations()
    {
        Assert.Throws<SmartBar.Domain.Exceptions.BuisnessRuleException>(() => Customer.Create(new string('a', 201), null, null));
        var customer = Customer.Create("Rakoto", null, null);
        Assert.Throws<SmartBar.Domain.Exceptions.BuisnessRuleException>(() => customer.Update(new string('a', 201), null, null, true));
    }
}
