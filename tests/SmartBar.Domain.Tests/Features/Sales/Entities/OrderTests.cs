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
        Assert.Throws<InvalidOperationException>(() => Order.Create("CMD-00001", "Table 2", Guid.Empty));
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

        Assert.Throws<InvalidOperationException>(() => order.Close());
    }

    [Fact]
    public void AssignCustomer_WhenOpen_UpdatesCustomerId()
    {
        var order = Order.Create("CMD-00001", "Walk-in");
        var customerId = Guid.NewGuid();

        order.AssignCustomer(customerId);

        Assert.Equal(customerId, order.CustomerId);
    }
}
