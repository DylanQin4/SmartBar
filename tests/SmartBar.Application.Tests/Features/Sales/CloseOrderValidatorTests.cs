using SmartBar.Application.Features.Sales.Orders.Commands.CloseOrder;

namespace SmartBar.Application.Tests.Features.Sales;

public class CloseOrderValidatorTests
{
    private readonly CloseOrderCommandValidator _validator = new();

    [Fact]
    public void ExistingAndNewCustomer_Together_AreRejected()
    {
        var result = _validator.Validate(new CloseOrderCommand
        {
            OrderId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            NewCustomer = new NewCustomerInput("Rabe", null)
        });

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NewCustomer_WithoutName_IsRejected(string name)
    {
        var result = _validator.Validate(new CloseOrderCommand
        {
            OrderId = Guid.NewGuid(),
            NewCustomer = new NewCustomerInput(name, null)
        });

        Assert.False(result.IsValid);
    }

    [Fact]
    public void NewCustomer_Alone_IsValid()
    {
        var result = _validator.Validate(new CloseOrderCommand
        {
            OrderId = Guid.NewGuid(),
            NewCustomer = new NewCustomerInput("Rabe", "0340000000")
        });

        Assert.True(result.IsValid);
    }
}
