using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Features.CustomerCredits.Entities;

namespace SmartBar.Domain.Tests.Features.CustomerCredits.Entities;

public class CustomerCreditInvoiceTests
{
    [Fact]
    public void Create_WithRemainingAmount_Succeeds()
    {
        var invoice = CustomerCreditInvoice.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CMD-0001",
            new Money(3000),
            Money.Zero(),
            new Money(3000));

        Assert.Equal("CMD-0001", invoice.OrderNumber);
        Assert.Equal(3000m, invoice.RemainingAmount.Amount);
    }

    [Fact]
    public void Create_WithoutRemainingAmount_Throws()
    {
        Assert.Throws<BuisnessRuleException>(() =>
            CustomerCreditInvoice.Create(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "CMD-0001",
                new Money(0),
                Money.Zero(),
                Money.Zero()));
    }
}
