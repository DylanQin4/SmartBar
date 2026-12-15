using SmartBar.Application.Features.Catalog.Products.Queries.GetProductById;
using SmartBar.Application.Features.Catalog.Products.Queries.GetProducts;
using SmartBar.Domain.Features.Catalog.Entities;

namespace SmartBar.Application.Features.Catalog.Products.Mappers;

public static class ProductMapper
{
    public static ProductDto ToDto(this Product entity)
        => new(
            entity.Id,
            entity.Code,
            entity.Barcode,
            entity.Name,
            entity.CategoryId,
            entity.Type,
            entity.IsStockable,
            entity.BaseUnit,
            entity.SellingPrice.Amount,
            entity.NightPrice?.Amount,
            entity.IsActive);

    public static ProductDetailDto ToDetailDto(this Product entity)
        => new(
            entity.Id,
            entity.Code,
            entity.Barcode,
            entity.Name,
            entity.CategoryId,
            entity.Type,
            entity.IsStockable,
            entity.BaseUnit,
            entity.SellingPrice.Amount,
            entity.NightPrice?.Amount,
            entity.LowStockThreshold,
            entity.IsActive,
            entity.BottleVolumeMl,
            entity.PourBottlePrice?.Amount,
            entity.Units
                .OrderBy(u => u.QuantityInBaseUnit)
                .Select(u => new ProductUnitDto(u.Unit, u.QuantityInBaseUnit, u.SellingPrice, u.NightPrice))
                .ToList(),
            entity.Created,
            entity.CreatedBy,
            entity.LastModified,
            entity.LastModifiedBy);
}
