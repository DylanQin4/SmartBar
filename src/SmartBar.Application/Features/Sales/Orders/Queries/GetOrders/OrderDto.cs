using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Application.Features.Sales.Orders.Queries.GetOrders;

public record OrderDto(
    Guid Id,
    string Number,
    string Label,
    Guid? CustomerId,
    string? CustomerName,
    OrderStatus Status,
    OrderOutcome? Outcome,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    DateTime OpenedAt,
    DateTime? ClosedAt);
