using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Features.Sales.Entities;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Domain.Tests.Features.Sales.Entities;

public class OrderTests
{
    private static readonly Guid ProductId = Guid.NewGuid();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutLabel_Throws(string? label)
    {
        Assert.ThrowsAny<ArgumentException>(() => Order.Create("CMD-00001", label!));
    }

    [Fact]
    public void Create_EmptyCustomerId_Throws()
    {
        Assert.Throws<BuisnessRuleException>(() => Order.Create("CMD-00001", "Table 2", Guid.Empty));
    }

    [Fact]
    public void Create_Valid_Succeeds()
    {
        var order = Order.Create("CMD-00001", "  Voiture rouge  ");

        Assert.Equal(OrderStatus.Open, order.Status);
        Assert.Equal("Voiture rouge", order.Label);
        Assert.Null(order.CustomerId);
        Assert.Equal(0m, order.TotalNet.Amount);
    }

    [Fact]
    public void AddLine_RecalculatesTotals()
    {
        var order = Order.Create("CMD-00001", "Table 1");

        order.AddLine(ProductId, "THB", UnitOfMeasure.Piece, 2, new Money(3000), PriceType.Normal, 2);

        Assert.Single(order.Lines);
        Assert.Equal(6000m, order.TotalGross.Amount);
        Assert.Equal(6000m, order.TotalNet.Amount);
    }

    [Fact]
    public void RemoveLine_RecalculatesTotals()
    {
        var order = Order.Create("CMD-00001", "Table 1");
        var line = order.AddLine(ProductId, "THB", UnitOfMeasure.Piece, 2, new Money(3000), PriceType.Normal, 2);

        order.RemoveLine(line.Id);

        Assert.Empty(order.Lines);
        Assert.Equal(0m, order.TotalNet.Amount);
    }

    [Fact]
    public void Close_FromOpen_Succeeds()
    {
        var order = Order.Create("CMD-00001", "Table 1");

        order.Close();

        Assert.Equal(OrderStatus.Closed, order.Status);
        Assert.NotNull(order.ClosedAt);
    }

    [Fact]
    public void Close_WhenAlreadyClosed_Throws()
    {
        var order = Order.Create("CMD-00001", "Table 1");
        order.Close();

        Assert.Throws<BuisnessRuleException>(() => order.Close());
    }

    [Fact]
    public void AssignCustomer_WhenOpen_UpdatesCustomerId()
    {
        var order = Order.Create("CMD-00001", "Walk-in");
        var customerId = Guid.NewGuid();

        order.AssignCustomer(customerId);

        Assert.Equal(customerId, order.CustomerId);
    }

    private static readonly Guid SessionId = Guid.NewGuid();
    private static readonly DateTime PaidAt = new(2026, 12, 15, 9, 0, 0, DateTimeKind.Utc);

    private static Order OrderOf(decimal total)
    {
        var order = Order.Create("CMD-00001", "Table 1");
        order.AddLine(ProductId, "THB", UnitOfMeasure.Piece, 1, new Money(total), PriceType.Normal, 1);
        return order;
    }

    [Fact]
    public void AddPayment_UpdatesPaidAndRemaining()
    {
        var order = OrderOf(6000);

        order.AddPayment(4000, PaymentMethod.Cash, PaidAt, SessionId);
        var payment = order.AddPayment(2000, PaymentMethod.MobileMoney, PaidAt, SessionId);

        Assert.Equal(2, order.Payments.Count);
        Assert.Equal(6000m, order.PaidAmount.Amount);
        Assert.Equal(0m, order.RemainingAmount.Amount);
        Assert.Equal(order.Id, payment.OrderId);
        Assert.Equal(SessionId, payment.CashSessionId);
    }

    [Fact]
    public void AddPayment_AboveRemaining_Throws()
    {
        var order = OrderOf(6000);
        order.AddPayment(5000, PaymentMethod.Cash, PaidAt, SessionId);

        Assert.Throws<BuisnessRuleException>(() => order.AddPayment(1001, PaymentMethod.Cash, PaidAt, SessionId));
        Assert.Equal(5000m, order.PaidAmount.Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void AddPayment_NotPositive_Throws(decimal amount)
    {
        Assert.Throws<BuisnessRuleException>(() => OrderOf(6000).AddPayment(amount, PaymentMethod.Cash, PaidAt, SessionId));
    }

    [Fact]
    public void AddPayment_OnClosedOrder_Throws()
    {
        var order = OrderOf(6000);
        order.Close();

        Assert.Throws<BuisnessRuleException>(() => order.AddPayment(1000, PaymentMethod.Cash, PaidAt, SessionId));
    }

    [Fact]
    public void RemoveLine_AfterPayment_Throws()
    {
        var order = OrderOf(6000);
        order.AddPayment(1000, PaymentMethod.Cash, PaidAt, SessionId);

        Assert.Throws<BuisnessRuleException>(() => order.RemoveLine(order.Lines.Single().Id));
        Assert.Single(order.Lines);
    }
}
