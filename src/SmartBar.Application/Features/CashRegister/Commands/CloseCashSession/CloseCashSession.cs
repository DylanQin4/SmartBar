using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Application.Features.CashRegister.Commands.CloseCashSession;

public record CloseCashSessionCommand : IRequest
{
    public Guid Id { get; init; }

    /// <summary>Cash actually counted in the till.</summary>
    public decimal CountedCash { get; init; }
}

public class CloseCashSessionCommandValidator : AbstractValidator<CloseCashSessionCommand>
{
    public CloseCashSessionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CountedCash).GreaterThanOrEqualTo(0);
    }
}

// TODO: sensitive action (BUISNESS_RULES §17): require a manager's validation once auth is wired.
public class CloseCashSessionCommandHandler(IApplicationDbContext context, IUser user, TimeProvider timeProvider)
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

        session.Close(request.CountedCash, user.Id, timeProvider.GetUtcNow().UtcDateTime);

        await context.SaveChangesAsync(cancellationToken);
    }
}
