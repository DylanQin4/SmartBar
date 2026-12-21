using SmartBar.Domain.Common;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Domain.Features.CashRegister.Entities;

/// <summary>One flow of money in or out of the till, always attached to a cash session.</summary>
public class CashMovement : BaseEntity
{
    public const int NotesMaxLength = 250;

    public Guid CashSessionId { get; private set; }
    public DateTime Date { get; private set; }
    public CashDirection Direction { get; private set; }
    public PaymentMethod Method { get; private set; }
    public decimal Amount { get; private set; }
    public CashMovementReason Reason { get; private set; }

    /// <summary>Id of the business record that caused the movement (payment, expense...), if any.</summary>
    public Guid? ReferenceId { get; private set; }

    public string? Notes { get; private set; }

    private CashMovement() { } // EF Core

    internal CashMovement(Guid cashSessionId, DateTime date, CashDirection direction, PaymentMethod method,
        decimal amount, CashMovementReason reason, Guid? referenceId, string? notes)
    {
        Id = Guid.NewGuid();
        CashSessionId = cashSessionId;
        Date = date;
        Direction = direction;
        Method = method;
        Amount = amount;
        Reason = reason;
        ReferenceId = referenceId;
        Notes = notes;
    }

    /// <summary>+Amount for In, −Amount for Out.</summary>
    public decimal SignedAmount => Direction == CashDirection.In ? Amount : -Amount;
}
