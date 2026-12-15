using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.CashRegister.Services;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Application.Features.Sales.Orders.Commands.AddOrderPayment;

public record AddOrderPaymentCommand : IRequest<Guid>
{
    public Guid OrderId { get; init; }
    public decimal Amount { get; init; }
    public PaymentMethod Method { get; init; }
}

public class AddOrderPaymentCommandHandler(IApplicationDbContext context, ICashRegister cashRegister, TimeProvider timeProvider)
    : IRequestHandler<AddOrderPaymentCommand, Guid>
{
    public async Task<Guid> Handle(AddOrderPaymentCommand request, CancellationToken cancellationToken)
    {
        var order = await context.Orders
            .Include(o => o.Lines)
            .Include(o => o.Payments)
            .SingleOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken);

        Guard.Against.NotFound(request.OrderId, order);

        // §3.6: no open cash session, no payment.
        var session = await cashRegister.GetOpenSessionAsync(cancellationToken)
            ?? throw new BuisnessRuleException("No cash session is open. Open the till first.");

        var payment = order.AddPayment(request.Amount, request.Method,
            timeProvider.GetUtcNow().UtcDateTime, session.Id);
        context.OrderPayments.Add(payment);

        // Same transaction: the payment and its cash movement are saved together, or not at all.
        await cashRegister.RecordAsync(CashDirection.In, request.Method, request.Amount,
            CashMovementReason.OrderPayment, payment.Id, notes: null, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        return payment.Id;
    }
}
