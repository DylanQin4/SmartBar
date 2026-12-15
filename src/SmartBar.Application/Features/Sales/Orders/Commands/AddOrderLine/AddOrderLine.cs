using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Settings.Services;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Application.Features.Sales.Orders.Commands.AddOrderLine;

public record AddOrderLineCommand : IRequest<Guid>
{
    public Guid OrderId { get; init; }
    public Guid ProductId { get; init; }
    public decimal Quantity { get; init; }

    /// <summary>Unit sold (e.g. Pack). Defaults to the product's base unit.</summary>
    public UnitOfMeasure? Unit { get; init; }
}

public class AddOrderLineCommandHandler(IApplicationDbContext context, INightPricing nightPricing)
    : IRequestHandler<AddOrderLineCommand, Guid>
{
    public async Task<Guid> Handle(AddOrderLineCommand request, CancellationToken cancellationToken)
    {
        var order = await context.Orders
            .Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken);

        Guard.Against.NotFound(request.OrderId, order);

        var product = await context.Products
            .SingleOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

        Guard.Against.NotFound(request.ProductId, product);

        if (!product.IsActive)
            throw new BuisnessRuleException($"Product {product.Name} is inactive.");

        var unit = request.Unit ?? product.BaseUnit;
        var isNight = await nightPricing.IsNightAsync(cancellationToken);
        var (unitPrice, isNightPrice) = product.GetPrice(unit, isNight);

        var line = order.AddLine(
            product.Id,
            product.Name,
            unit,
            request.Quantity,
            unitPrice,
            isNightPrice ? PriceType.Night : PriceType.Normal,
            product.ToBaseQuantity(request.Quantity, unit));

        await context.SaveChangesAsync(cancellationToken);

        return line.Id;
    }
}
