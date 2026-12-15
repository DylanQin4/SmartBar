using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.CashRegister.Services;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.AddSupplierPayment;

public record AddSupplierPaymentCommand : IRequest<Guid>
{
    public Guid PurchaseOrderId { get; init; }
    public decimal Amount { get; init; }
    public PaymentMethod PaymentMethod { get; init; }
    public DateTime PaidAt { get; init; }

    /// <summary>
    /// True when the money is taken from the till (supplier passing by, paid on the spot):
    /// a cash session must be open and a cash movement is recorded. False: paid outside the till.
    /// </summary>
    public bool PaidFromTill { get; init; }
}

public class AddSupplierPaymentCommandHandler(IApplicationDbContext context, ICashRegister cashRegister)
    : IRequestHandler<AddSupplierPaymentCommand, Guid>
{
    public async Task<Guid> Handle(AddSupplierPaymentCommand request, CancellationToken cancellationToken)
    {
        var order = await context.PurchaseOrders
            .Include(o => o.Lines)
            .Include(o => o.Payments)
            .Where(o => o.Id == request.PurchaseOrderId)
            .SingleOrDefaultAsync(cancellationToken);

        Guard.Against.NotFound(request.PurchaseOrderId, order);

        var payment = order.AddPayment(
            new Money(request.Amount),
            request.PaymentMethod,
            request.PaidAt,
            request.PaidFromTill);

        // Same transaction: the payment and its cash movement are saved together, or not at all.
        if (request.PaidFromTill)
            await cashRegister.RecordAsync(CashDirection.Out, request.PaymentMethod, request.Amount,
                CashMovementReason.SupplierPayment, payment.Id, notes: null, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        return payment.Id;
    }
}
