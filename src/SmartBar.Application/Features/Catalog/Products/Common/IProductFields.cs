using SmartBar.Domain.Features.Catalog.Enums;

namespace SmartBar.Application.Features.Catalog.Products.Common;

/// <summary>Fields shared by CreateProduct and UpdateProduct.</summary>
public interface IProductFields
{
    string Name { get; }
    string? Barcode { get; }
    Guid CategoryId { get; }
    ProductType Type { get; }
    UnitOfMeasure BaseUnit { get; }
    decimal SellingPrice { get; }
    decimal? NightPrice { get; }
    int LowStockThreshold { get; }
    int? BottleVolumeMl { get; }
    decimal? PourBottlePrice { get; }
}
