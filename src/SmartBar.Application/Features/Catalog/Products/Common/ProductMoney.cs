using SmartBar.Domain.Features.Catalog.ValueObjects;

namespace SmartBar.Application.Features.Catalog.Products.Common;

internal static class ProductMoney
{
    public static Money? ToMoney(this decimal? amount) => amount.HasValue ? new Money(amount.Value) : null;
}
