using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Catalog.Products.Common;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Catalog.ValueObjects;

namespace SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;

public record CreateProductCommand : IRequest<Guid>, IProductFields
{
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

public class CreateProductCommandHandler(IApplicationDbContext context, INumberSequence sequence)
    : IRequestHandler<CreateProductCommand, Guid>
{
    public async Task<Guid> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var code = Product.FormatCode(await sequence.NextAsync(NumberSequence.ProductCode, cancellationToken));

        var entity = Product.Create(
            code,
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

        context.Products.Add(entity);
        await context.SaveChangesAsync(cancellationToken);

        return entity.Id;
    }
}
