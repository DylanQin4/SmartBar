using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Application.Features.Sales.Orders.Commands.AddOrderLine;

public record AddOrderLineCommand : IRequest<Guid>
{
    public Guid OrderId { get; init; }
    public Guid ProductId { get; init; }
    public decimal Quantity { get; init; }
}

public class AddOrderLineCommandHandler(IApplicationDbContext context)
    : IRequestHandler<AddOrderLineCommand, Guid>
{
    private static readonly TimeOnly NightStartTime = new(21, 0);

    public async Task<Guid> Handle(AddOrderLineCommand request, CancellationToken cancellationToken)
    {
        var order = await context.Orders
            .Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken);

        Guard.Against.NotFound(request.OrderId, order);

        var product = await context.Products
            .SingleOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

        Guard.Against.NotFound(request.ProductId, product);

        var currentTime = TimeOnly.FromDateTime(DateTime.UtcNow);
        var unitPrice = product.GetPriceAt(currentTime, NightStartTime);
        var priceType = product.NightPrice is not null && currentTime >= NightStartTime
            ? PriceType.Night
            : PriceType.Normal;
        var stockEquivalentQty = product.ConvertToBaseUnit(request.Quantity, product.BaseUnit);

        var line = order.AddLine(
            request.ProductId,
            product.Name,
            request.Quantity,
            unitPrice,
            priceType,
            stockEquivalentQty);

        await context.SaveChangesAsync(cancellationToken);

        return line.Id;
    }
}
