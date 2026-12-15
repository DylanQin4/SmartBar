using SmartBar.Domain.Features.Catalog.Enums;

namespace SmartBar.Application.Features.Catalog.Products.Queries.GetProducts;

public record ProductDto(
    Guid Id,
    string Code,
    string? Barcode,
    string Name,
    Guid CategoryId,
    ProductType Type,
    bool IsStockable,
    UnitOfMeasure BaseUnit,
    decimal SellingPrice,
    decimal? NightPrice,
    bool IsActive);
