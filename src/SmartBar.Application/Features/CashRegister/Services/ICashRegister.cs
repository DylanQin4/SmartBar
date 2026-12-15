using SmartBar.Domain.Features.CashRegister.Entities;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Application.Features.CashRegister.Services;

/// <summary>
/// Entry point for every module that moves money (sales, credit repayments, expenses, salaries):
/// records the movement in the open cash session. The caller saves, in its own transaction.
/// </summary>
public interface ICashRegister
{
    /// <exception cref="Domain.Exceptions.BuisnessRuleException">No cash session is open.</exception>
    Task<CashMovement> RecordAsync(CashDirection direction, PaymentMethod method, decimal amount,
        CashMovementReason reason, Guid? referenceId, string? notes, CancellationToken cancellationToken);

    /// <summary>The open session with its movements (tracked), or null.</summary>
    Task<CashSession?> GetOpenSessionAsync(CancellationToken cancellationToken);
}
