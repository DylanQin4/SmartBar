using SmartBar.Domain.Common;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Domain.Features.CashRegister.Entities;

/// <summary>
/// A day (or shift) of the single till: opened with a float, receives every money movement,
/// closed with a cash count. Only one session can be open at a time.
/// </summary>
public class CashSession : AggregateRoot
{
    private readonly List<CashMovement> _movements = new();

    public CashSessionStatus Status { get; private set; }
    public DateTime OpenedAt { get; private set; }
    public string? OpenedBy { get; private set; }
    public decimal OpeningFloat { get; private set; }

    public DateTime? ClosedAt { get; private set; }
    public string? ClosedBy { get; private set; }
    public string? ClosedApprovedBy { get; private set; }

    /// <summary>Theoretical cash at closing (frozen when the session closes).</summary>
    public decimal? ExpectedCash { get; private set; }
    public decimal? CountedCash { get; private set; }

    /// <summary>CountedCash − ExpectedCash: negative means cash is missing.</summary>
    public decimal? Variance { get; private set; }

    public IReadOnlyList<CashMovement> Movements => _movements.AsReadOnly();

    /// <summary>
    /// Set by every movement so that recording a movement also updates the session row:
    /// combined with <see cref="Version"/>, a movement and a close (or two cash-outs) that
    /// overlap cannot both succeed on a stale view of the session.
    /// </summary>
    public DateTime? LastMovementAt { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin).</summary>
    public uint Version { get; private set; }

    private CashSession() { } // EF Core

    public static CashSession Open(decimal openingFloat, string? openedBy, DateTime openedAt)
    {
        Guard.AgainstNegative(openingFloat, nameof(openingFloat));

        return new CashSession
        {
            Id = Guid.NewGuid(),
            Status = CashSessionStatus.Open,
            OpeningFloat = openingFloat,
            OpenedBy = openedBy,
            OpenedAt = openedAt
        };
    }

    public CashMovement Record(CashDirection direction, PaymentMethod method, decimal amount,
        CashMovementReason reason, DateTime date, Guid? referenceId = null, string? notes = null)
    {
        EnsureOpen();
        Guard.AgainstInvalidEnum(direction, nameof(direction));
        Guard.AgainstInvalidEnum(method, nameof(method));
        Guard.AgainstInvalidEnum(reason, nameof(reason));
        Guard.AgainstNegativeOrZero(amount, nameof(amount));

        notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (notes?.Length > CashMovement.NotesMaxLength)
            throw new ArgumentException($"Notes cannot exceed {CashMovement.NotesMaxLength} characters.", nameof(notes));

        if (reason == CashMovementReason.CashTransfer)
        {
            if (method != PaymentMethod.Cash)
                throw new BuisnessRuleException("A cash transfer can only be made in cash.");
            if (notes is null)
                throw new BuisnessRuleException("A cash transfer needs a note saying where the money comes from or goes to.");
        }

        // The till cannot physically give more cash than it holds.
        if (direction == CashDirection.Out && method == PaymentMethod.Cash && amount > ExpectedCashNow())
            throw new BuisnessRuleException(
                $"Not enough cash in the till ({ExpectedCashNow()} Ar) to take out {amount} Ar. Bring cash in first.");

        var movement = new CashMovement(Id, date, direction, method, amount, reason, referenceId, notes);
        _movements.Add(movement);
        LastMovementAt = date;
        return movement;
    }

    public decimal CashIn => Total(PaymentMethod.Cash, CashDirection.In);
    public decimal CashOut => Total(PaymentMethod.Cash, CashDirection.Out);
    public decimal MobileMoneyIn => Total(PaymentMethod.MobileMoney, CashDirection.In);
    public decimal MobileMoneyOut => Total(PaymentMethod.MobileMoney, CashDirection.Out);

    /// <summary>Opening float + cash in − cash out. Mobile Money is tracked apart and never counted.</summary>
    public decimal ExpectedCashNow() => OpeningFloat + CashIn - CashOut;

    public void Close(decimal countedCash, string? closedBy, DateTime closedAt, string? approvedBy = null)
    {
        EnsureOpen();
        Guard.AgainstNegative(countedCash, nameof(countedCash));

        ExpectedCash = ExpectedCashNow();
        CountedCash = countedCash;
        Variance = countedCash - ExpectedCash;
        ClosedBy = closedBy;
        ClosedApprovedBy = approvedBy;
        ClosedAt = closedAt;
        Status = CashSessionStatus.Closed;
    }

    private decimal Total(PaymentMethod method, CashDirection direction)
        => _movements.Where(m => m.Method == method && m.Direction == direction).Sum(m => m.Amount);

    private void EnsureOpen()
    {
        if (Status != CashSessionStatus.Open)
            throw new BuisnessRuleException("The cash session is closed.");
    }
}
