using SmartBar.Domain.Features.Catalog.Enums;

namespace SmartBar.Application.Features.Catalog.Products.Queries.GetProductById;

public record ProductDetailDto(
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
    int LowStockThreshold,
    bool IsActive,
    int? BottleVolumeMl,
    decimal? PourBottlePrice,
    IReadOnlyList<ProductUnitDto> Units,
    DateTimeOffset Created,
    string? CreatedBy,
    DateTimeOffset LastModified,
    string? LastModifiedBy);

public record ProductUnitDto(
    UnitOfMeasure Unit,
    decimal QuantityInBaseUnit,
    decimal? SellingPrice,
    decimal? NightPrice);
