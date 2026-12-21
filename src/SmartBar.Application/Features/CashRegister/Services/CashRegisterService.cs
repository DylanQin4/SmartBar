using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Entities;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Application.Features.CashRegister.Services;

public class CashRegisterService(IApplicationDbContext context, TimeProvider timeProvider) : ICashRegister
{
    public async Task<CashMovement> RecordAsync(CashDirection direction, PaymentMethod method, decimal amount,
        CashMovementReason reason, Guid? referenceId, string? notes, CancellationToken cancellationToken)
    {
        var session = await GetOpenSessionAsync(cancellationToken)
            ?? throw new BuisnessRuleException("No cash session is open. Open the till first.");

        var movement = session.Record(direction, method, amount, reason,
            timeProvider.GetUtcNow().UtcDateTime, referenceId, notes);

        // A new child of an already-tracked aggregate: make sure EF inserts it.
        context.CashMovements.Add(movement);
        return movement;
    }

    public Task<CashSession?> GetOpenSessionAsync(CancellationToken cancellationToken)
        => context.CashSessions
            .Include(s => s.Movements)
            .SingleOrDefaultAsync(s => s.Status == CashSessionStatus.Open, cancellationToken);
}
