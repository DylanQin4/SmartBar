using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Application.Features.Sales.Orders.Commands.RemoveOrderLine;

public record RemoveOrderLineCommand(Guid OrderId, Guid LineId) : IRequest;

public class RemoveOrderLineCommandHandler(IApplicationDbContext context)
    : IRequestHandler<RemoveOrderLineCommand>
{
    public async Task Handle(RemoveOrderLineCommand request, CancellationToken cancellationToken)
    {
        var order = await context.Orders
            .Include(o => o.Lines)
            .Include(o => o.Payments)
            .SingleOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken);

        Guard.Against.NotFound(request.OrderId, order);

        order.RemoveLine(request.LineId);

        await context.SaveChangesAsync(cancellationToken);
    }
}
