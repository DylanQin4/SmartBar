using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Catalog.Products.Common;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Catalog.ValueObjects;

namespace SmartBar.Application.Features.Catalog.Products.Commands.UpdateProduct;

public record UpdateProductCommand : IRequest, IProductFields
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Barcode { get; init; }
    public Guid CategoryId { get; init; }
    public ProductType Type { get; init; }
    public UnitOfMeasure BaseUnit { get; init; }
    public decimal SellingPrice { get; init; }
    public decimal? NightPrice { get; init; }
    public int LowStockThreshold { get; init; }
    public int? BottleVolumeMl { get; init; }
    public decimal? PourBottlePrice { get; init; }
}

public class UpdateProductCommandHandler(IApplicationDbContext context)
    : IRequestHandler<UpdateProductCommand>
{
    public async Task Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var entity = await context.Products
            .SingleOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        Guard.Against.NotFound(request.Id, entity);

        // Stock, purchases and sales are recorded in the base unit: changing it would corrupt them.
        if (entity.ChangesStockUnit(request.Type, request.BaseUnit) && await HasHistoryAsync(entity.Id, cancellationToken))
            throw new BuisnessRuleException(
                "The base unit or stock tracking cannot change once the product has stock, purchases or sales.");

        entity.Update(
            request.Name,
            request.CategoryId,
            request.Type,
            request.BaseUnit,
            new Money(request.SellingPrice),
            request.NightPrice.ToMoney(),
            request.LowStockThreshold,
            request.Barcode,
            request.BottleVolumeMl,
            request.PourBottlePrice.ToMoney());

        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task<bool> HasHistoryAsync(Guid productId, CancellationToken cancellationToken)
        => await context.StockMovements.AnyAsync(m => m.ProductId == productId, cancellationToken)
           || await context.StockItems.AnyAsync(s => s.ProductId == productId, cancellationToken)
           || await context.PurchaseLines.AnyAsync(l => l.ProductId == productId, cancellationToken)
           || await context.OrderLines.AnyAsync(l => l.ProductId == productId, cancellationToken);
}
