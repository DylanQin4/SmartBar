using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Common.Security;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Application.Features.CashRegister.Commands.CloseCashSession;

public record CloseCashSessionCommand : IRequest, ISensitiveRequest
{
    public Guid Id { get; init; }

    /// <summary>Cash actually counted in the till.</summary>
    public decimal CountedCash { get; init; }

    public ApprovalCredentials? Approval { get; init; }
}

public class CloseCashSessionCommandValidator : AbstractValidator<CloseCashSessionCommand>
{
    public CloseCashSessionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CountedCash).GreaterThanOrEqualTo(0);
    }
}

public class CloseCashSessionCommandHandler(IApplicationDbContext context, IUser user, IApprovalService approval, TimeProvider timeProvider)
    : IRequestHandler<CloseCashSessionCommand>
{
    public async Task Handle(CloseCashSessionCommand request, CancellationToken cancellationToken)
    {
        var session = await context.CashSessions
            .Include(s => s.Movements)
            .SingleOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        Guard.Against.NotFound(request.Id, session);

        var openOrders = await context.Orders.CountAsync(o => o.Status == OrderStatus.Open, cancellationToken);
        if (openOrders > 0)
            throw new BuisnessRuleException($"{openOrders} order(s) are still open. Close them before closing the till.");

        var approverId = await approval.ApproveAsync(request.Approval, cancellationToken);
        session.Close(request.CountedCash, user.Id, timeProvider.GetUtcNow().UtcDateTime, approverId.ToString());

        await context.SaveChangesAsync(cancellationToken);
    }
}
