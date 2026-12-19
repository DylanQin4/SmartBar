using SmartBar.Domain.Features.CashRegister.Entities;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Application.Features.CashRegister.Common;

/// <param name="ExpectedCash">Theoretical cash: live while open, frozen at closing.</param>
public record CashSessionDto(
    Guid Id,
    CashSessionStatus Status,
    DateTime OpenedAt,
    string? OpenedBy,
    decimal OpeningFloat,
    decimal CashIn,
    decimal CashOut,
    decimal MobileMoneyIn,
    decimal MobileMoneyOut,
    decimal ExpectedCash,
    DateTime? ClosedAt,
    string? ClosedBy,
    string? ClosedApprovedBy,
    decimal? CountedCash,
    decimal? Variance);

public record CashSessionDetailDto(CashSessionDto Session, IReadOnlyList<CashMovementDto> Movements);

public record CashMovementDto(
    Guid Id,
    DateTime Date,
    CashDirection Direction,
    PaymentMethod Method,
    decimal Amount,
    CashMovementReason Reason,
    Guid? ReferenceId,
    string? Notes);

public static class CashSessionMapper
{
    public static CashSessionDto ToDto(this CashSession s) => new(
        s.Id, s.Status, s.OpenedAt, s.OpenedBy, s.OpeningFloat,
        s.CashIn, s.CashOut, s.MobileMoneyIn, s.MobileMoneyOut,
        s.ExpectedCash ?? s.ExpectedCashNow(),
        s.ClosedAt, s.ClosedBy, s.ClosedApprovedBy, s.CountedCash, s.Variance);

    public static CashSessionDetailDto ToDetailDto(this CashSession s) => new(
        s.ToDto(),
        s.Movements
            .OrderBy(m => m.Date)
            .Select(m => new CashMovementDto(m.Id, m.Date, m.Direction, m.Method, m.Amount, m.Reason, m.ReferenceId, m.Notes))
            .ToList());
}
