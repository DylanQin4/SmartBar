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

public class CreateProductCommandHandler(IApplicationDbContext context)
    : IRequestHandler<CreateProductCommand, Guid>
{
    private const string CodePrefix = "PRD-";
    private const int MaxAttempts = 5;

    public async Task<Guid> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var dbContext = (DbContext)context;

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var code = await GenerateNextCode(cancellationToken);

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

            try
            {
                await context.SaveChangesAsync(cancellationToken);
                return entity.Id;
            }
            catch (DbUpdateException) when (attempt < MaxAttempts)
            {
                // Concurrent creation took the same code: retry with the next one.
                dbContext.Entry(entity).State = EntityState.Detached;
            }
        }

        throw new InvalidOperationException("Unable to allocate a unique product code");
    }

    private async Task<string> GenerateNextCode(CancellationToken cancellationToken)
    {
        var codes = await context.Products
            .AsNoTracking()
            .Where(p => p.Code.StartsWith(CodePrefix))
            .Select(p => p.Code)
            .ToListAsync(cancellationToken);

        var max = codes
            .Select(c => int.TryParse(c[CodePrefix.Length..], out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"{CodePrefix}{max + 1:0000}";
    }
}
