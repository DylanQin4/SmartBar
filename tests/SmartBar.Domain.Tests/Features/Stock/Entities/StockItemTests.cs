using SmartBar.Domain.Features.Stock.Entities;
using SmartBar.Domain.Features.Stock.Enums;

namespace SmartBar.Domain.Tests.Features.Stock.Entities;

public class StockItemTests
{
    [Fact]
    public void ApplyMovement_In_IncreasesQuantity()
    {
        var item = StockItem.Create(Guid.NewGuid());

        item.ApplyMovement(24, StockDirection.In);

        Assert.Equal(24m, item.QuantityOnHand);
    }

    [Fact]
    public void ApplyMovement_Out_DecreasesQuantity()
    {
        var item = StockItem.Create(Guid.NewGuid());
        item.ApplyMovement(24, StockDirection.In);

        item.ApplyMovement(20, StockDirection.Out);

        Assert.Equal(4m, item.QuantityOnHand);
    }

    [Fact]
    public void ApplyMovement_OutBeyondStock_AllowsNegative()
    {
        var item = StockItem.Create(Guid.NewGuid());
        item.ApplyMovement(1, StockDirection.In);

        item.ApplyMovement(3, StockDirection.Out);

        Assert.Equal(-2m, item.QuantityOnHand);
        Assert.True(item.IsNegative);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ApplyMovement_NonPositiveQuantity_Throws(decimal quantity)
    {
        var item = StockItem.Create(Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => item.ApplyMovement(quantity, StockDirection.In));
    }
}
