using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Common.Security;

namespace SmartBar.Application.Features.Sales.Orders.Commands.RemoveOrderLine;

public record RemoveOrderLineCommand(Guid OrderId, Guid LineId, ApprovalCredentials? Approval = null) : IRequest, ISensitiveRequest;

public class RemoveOrderLineCommandHandler(IApplicationDbContext context, IApprovalService approval)
    : IRequestHandler<RemoveOrderLineCommand>
{
    public async Task Handle(RemoveOrderLineCommand request, CancellationToken cancellationToken)
    {
        var order = await context.Orders
            .Include(o => o.Lines)
            .Include(o => o.Payments)
            .SingleOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken);

        Guard.Against.NotFound(request.OrderId, order);

        await approval.ApproveAsync(request.Approval, cancellationToken);
        order.RemoveLine(request.LineId);

        await context.SaveChangesAsync(cancellationToken);
    }
}
